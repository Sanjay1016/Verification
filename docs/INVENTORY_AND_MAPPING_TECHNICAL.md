# Technical overview: shared inventory, spec alignment, and the mapping project

This document is the **single technical reference** for how inventory updates work in the demo, what code implements it, and how that relates to the **QuiptMapping** (attribute mapping + XSLT + inference) work you built earlier.

---

## 1. Two separate applications

| Component | Project | Typical URL | Responsibility |
|-----------|---------|-------------|----------------|
| **Mapping service** | `QuiptMapping.Api` | `http://localhost:5000` (or `5001` with `http_alt`) | HTTP API: **`GenerateMappingRequest`** → **`MappingService.Generate`** → attribute mappings + XSLT + validation. Same inference stack as below, exposed over REST/Swagger. |
| **Channel + inventory demo** | `QuiptMapping.ChannelInventoryDemo` | `http://localhost:5100` | Two fake storefronts (**alpha** = Aurora, **beta** = Nimbus), **one in-memory inventory**. **`purchase-by-spec`** runs the **same in-process pipeline** as `MappingService` (adapters → **`IMappingEngine.ComputeMappings`** → XSLT → validator), then applies a **small hub SKU table** on the **projected canonical attributes**. |

They run as **different processes**. The demo **does not call** `POST /api/Mapping/generate` over HTTP; it **embeds** the equivalent of `MappingService` in **`InventoryMappingPipeline`** so one `dotnet run` proves end-to-end behavior without starting the API.

```mermaid
flowchart LR
  subgraph api ["QuiptMapping.Api"]
    A[HTTP POST body] --> B[MappingService.Generate]
    B --> C[mappings + XSLT]
  end
  subgraph demo ["ChannelInventoryDemo"]
    D[channel listing JSON] --> E[ListingChannelSpecBuilder]
    E --> F[InventoryMappingPipeline.Generate]
    F --> G[IMappingEngine + XsltGenerator]
    G --> H[InferenceBackedSkuResolver]
    H --> I[projected hub attrs → SKU]
    I --> J[SharedInventoryStore.TryPurchase]
  end
```

---

## 2. How inventory updates (technical)

### 2.1 Single source of truth

All quantities live in **`SharedInventoryStore`** (`Program.cs` in the demo project). It is registered as a **singleton** in the ASP.NET Core DI container:

- One instance for the lifetime of the process.
- Both marketplace pages and all API endpoints resolve the **same** store.

### 2.2 Data model

- **`InventoryItem`**: `Sku`, `Title`, `Specs` (read-only strings for display), **`Quantity`** (mutable `int`).
- **`Seed()`** creates the initial rows (e.g. `IPHONE17PRO-256-TIT`, `IPHONE17PRO-512-BLK`, `ACCESS-USBC-2M`).

### 2.3 Concurrency

`TryPurchase`, `GetSnapshot`, and `Reset` take a **`lock (_lock)`** on a private object so two concurrent HTTP requests (e.g. double-click “Buy” or two browsers) do not corrupt `Quantity` with a lost update.

### 2.4 Purchase logic (`TryPurchase`)

Under the lock, the store:

1. Finds the line where `item.Sku` equals the requested SKU (case-insensitive).
2. If missing → failure (`Unknown SKU`).
3. If `item.Quantity < quantity` → failure (`Insufficient stock`), returns current remaining count.
4. Otherwise **`item.Quantity -= quantity`**, returns success and new remaining count.

There is **no** per-channel stock split: **alpha** and **beta** are labels for *which storefront initiated the sale*; they both mutate the **same** row for that SKU.

### 2.5 Why the other marketplace “sees” the update

Both UIs poll **`GET /api/inventory`**. That endpoint reads a **snapshot** of the same store after any purchase. No message bus or database replication—just **shared process memory** + HTTP reads.

---

## 3. Two ways to decrement stock (API)

| Endpoint | Body | When SKU is chosen |
|----------|------|-------------------|
| `POST /api/marketplace/{alpha\|beta}/purchase` | `{ "sku": "…", "quantity": 1 }` | Client already knows the hub SKU (bypasses inference for this path). |
| `POST /api/marketplace/{alpha\|beta}/purchase-by-spec` | `{ "listing": { … }, "quantity": 1 }` | **`InferenceBackedSkuResolver`**: listing → channel spec → **`InventoryMappingPipeline.Generate`** (real **`IMappingEngine`**, synonyms / ML from **`config/ml.json`**) → project listing values along **`MappingCandidate`** pairs → **deterministic SKU lookup** on hub keys → **`TryPurchase`**. |

The **storefront “Buy”** path uses **`purchase-by-spec`**.

**Note:** Each purchase runs **full XSLT generation and validation** like the API. That is correct for parity but heavier than a production “resolve SKU only” microservice.

---

## 4. Channel listings vs hub row (`GET /api/inventory`)

`GET /api/inventory` returns, for each hub line:

- `sku`, `title`, `specs`, `quantity` — the **canonical** catalog view.
- `channelListing.alpha` and `channelListing.beta` — **synthetic** JSON objects that **simulate** “how this product would be represented on Aurora vs Nimbus” (different property names and types).

Those payloads are built in **`CanonicalSpecMapper.GetListingForDisplay`** for **UI / documentation only**. They are **not** the data path used to choose rows for inference (inference rebuilds a **channel spec** from the posted listing via **`ListingChannelSpecBuilder`**).

---

## 5. The mapping project you built — what it actually does

**`QuiptMapping.Api`** (e.g. `MappingController`, `MappingService`, `config/catalog_profiles.json`, ML in `QuiptMapping.Ml`) answers:

- **“Given a Quipt spec and a channel spec, which attributes align, and what XSLT expresses that transform?”**

Core types: **`CategoryModel`**, **`MappingResult`**, **`MappingCandidate`** (`SourceKey` = Quipt-side attribute, `TargetKey` = channel-side attribute in the engine’s orientation used by `MappingService`).

That work is **schema-level alignment** plus **transform artifacts** (XSLT). **Live inventory integers** still live in an ERP / OMS / hub database; mapping tells you **how to interpret** channel payloads into your canonical model.

---

## 6. How inference is wired into inventory (current behavior)

| Step | Code | Role |
|------|------|------|
| 1 | **`HubQuiptCanonicalSpec`** | Small fixed **Quipt-side** JSON spec: canonical attributes (`storage_capacity_gb`, `device_finish`, `cable_length_meters`, `merch_class`). |
| 2 | **`ListingChannelSpecBuilder.ToChannelSpecElement`** | Converts the flat **listing** JSON into **channel spec** JSON (`id`, `attributes[]`) so **`ChannelSpecAdapter.ParseJson`** accepts it (same path as real channel specs). |
| 3 | **`InventoryMappingPipeline.Generate`** | Same sequence as **`MappingService`**: **`QuiptSpecAdapter`** + **`ChannelSpecAdapter`** → **`IMappingEngine.ComputeMappings`** (heuristic / ML / hybrid per **`config/ml.json`**) → **`IXsltGenerator`** → **`IXsltValidator`**. |
| 4 | **`InferenceBackedSkuResolver`** | For each **`MappingCandidate`** in **`Selected`**, copies the **listing’s value** for **`TargetKey`** into a dictionary under **`SourceKey`** (project onto **Quipt hub keys**). |
| 5 | **SKU table (demo)** | Interprets projected `storage_capacity_gb` + `device_finish` (+ accessory signals) into one of the three seeded SKUs. This last step is **intentionally tiny**—in production you might persist mappings, use MDM, or drive rules from approved **`GenerateMappingResponse`** payloads. |

| Question | Answer |
|----------|--------|
| Does `purchase-by-spec` use **`IMappingEngine`**? | **Yes** (in-process). |
| Does it use **XSLT generation**? | **Yes** (same call path as the API; the demo does not execute XSLT on XML listings—only generates/validates like `MappingService`). |
| Does it call **`POST /api/Mapping/generate`**? | **No** (optional future: `HttpClient` to the API for a two-process demo). |
| Is `CanonicalSpecMapper` used for SKU resolution? | **No**—only **`GetListingForDisplay`** for sample listing JSON in the UI. |

---

## 7. End-to-end sequence (`purchase-by-spec`)

1. Browser loads `/marketplace/alpha` or `/marketplace/beta`.
2. Page script calls **`GET /api/inventory`**.
3. For each row, script picks `channelListing.alpha` or `channelListing.beta`.
4. User clicks **Buy** → **`POST /api/marketplace/{platform}/purchase-by-spec`** with `{ "listing": <that object>, "quantity": 1 }`.
5. **`InferenceBackedSkuResolver`** runs **`InventoryMappingPipeline.Generate`**, projects values, resolves **hub SKU** string + **`mappingNote`**.
6. **`SharedInventoryStore.TryPurchase`** decrements that SKU’s `Quantity`.
7. The other marketplace’s next **`GET /api/inventory`** shows the lower quantity for the same `sku`.

---

## 8. Operational limits (by design)

- **In-memory only**: stopping the process resets to seed data unless you add persistence.
- **`POST /api/inventory/reset`** re-seeds quantities for demos.
- **No real marketplace APIs**: no OAuth, no Amazon SP-API, no webhooks—only local HTTP.
- **Config**: the demo copies **`config/synonyms.json`**, **`abbreviations.json`**, and **`config/ml.json`** into its output directory (same files the API uses). Run the demo from the project or solution root so ONNX paths in `ml.json` resolve like they do for the API.

---

## 9. Source file map (where to read the code)

| File / area | Role |
|-------------|------|
| `src/QuiptMapping.ChannelInventoryDemo/Program.cs` | DI (inference + ML + pipeline + resolver), routes, `SharedInventoryStore`, HTML storefronts. |
| `src/QuiptMapping.ChannelInventoryDemo/InventoryMappingPipeline.cs` | In-process equivalent of **`MappingService.Generate`**. |
| `src/QuiptMapping.ChannelInventoryDemo/InferenceBackedSkuResolver.cs` | Listing → pipeline → projection → SKU. |
| `src/QuiptMapping.ChannelInventoryDemo/ListingChannelSpecBuilder.cs` | Flat listing → channel spec JSON. |
| `src/QuiptMapping.ChannelInventoryDemo/HubQuiptCanonicalSpec.cs` | Fixed Quipt-side hub taxonomy for inference. |
| `src/QuiptMapping.ChannelInventoryDemo/CanonicalSpecMapper.cs` | **UI-only** sample listing payloads. |
| `src/QuiptMapping.Api/Services/MappingService.cs` | HTTP API’s identical orchestration (reference implementation). |
| `docs/DEPLOYMENT_AND_INVENTORY_DEMO.md` | How to run both apps, ports, env vars. |

---

*Last updated: inventory `purchase-by-spec` uses **`QuiptMapping.Inference`** (`IMappingEngine`) and the same adapter/XSLT/validation stack as **`QuiptMapping.Api`**, in-process in `Project 3`.*
