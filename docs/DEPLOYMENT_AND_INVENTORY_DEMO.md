# Deployment and dual-marketplace inventory demo

This repo contains two runnable web pieces:

| App | Default URL | Purpose |
|-----|-------------|---------|
| **QuiptMapping.Api** | `http://localhost:5000` | Attribute mapping + XSLT (main project) |
| **QuiptMapping.ChannelInventoryDemo** | `http://localhost:5100` | **Additional work:** two dummy “marketplaces” with **one shared in-memory inventory** |

They are **separate processes** so you can run mapping on one port and the inventory hub on another (simulates hosting services on different endpoints).

---

## Mapping API — different host or port

### Option A: Visual Studio / `dotnet run` profile

- Default: profile **`http`** → port **5000** (`src/QuiptMapping.Api/Properties/launchSettings.json`).
- Alternate: profile **`http_alt`** → port **5001**.

```powershell
cd "…\Project 3"
dotnet run --project src\QuiptMapping.Api\QuiptMapping.Api.csproj -c Release --launch-profile http_alt
```

### Option B: Environment variable (Kestrel)

Any URL(s) Kestrel should bind to:

```powershell
$env:ASPNETCORE_URLS = "http://0.0.0.0:5001"
dotnet run --project src\QuiptMapping.Api\QuiptMapping.Api.csproj -c Release --no-build
```

Use `http://0.0.0.0:PORT` to listen on all interfaces (reachable from other machines if firewall allows). Replace `PORT` with your chosen number.

### Option C: IIS / Docker / cloud

- Publish: `dotnet publish src\QuiptMapping.Api\QuiptMapping.Api.csproj -c Release -o ./publish/api`
- Point the site’s **physical path** at `publish\api` and set **ASPNETCORE_URLS** or IIS bindings to your hostname + port.
- Ensure `config\` (synonyms, ml.json, catalog_profiles, api_security) is deployed next to the DLLs (the csproj already copies config into output).

---

## Shared inventory demo (two dummy ecommerce fronts)

**What it proves:** Two storefronts send **different JSON field names** per product (like real marketplaces). The hub runs a small **spec → canonical SKU** step (stand-in for Quipt-style catalog alignment), then decrements **one** shared quantity so the other site shows the new stock.

### Inference vs `QuiptMapping.Api`

`POST /api/marketplace/{alpha|beta}/purchase-by-spec` runs the **same core stack** as `MappingService` in-process (`QuiptMapping.Adapters` → **`IMappingEngine`** from `QuiptMapping.Inference` → `QuiptMapping.XsltGen` → `QuiptMapping.Validation`), with **`config/ml.json`** controlling heuristic vs ML/hybrid. It does **not** HTTP-call `QuiptMapping.Api`; that remains optional if you want two processes. `CanonicalSpecMapper` is **UI-only** (sample listing JSON per row).

### Run

```powershell
cd "…\Project 3"
.\run.ps1 inventory-demo
```

This builds **only** the demo in **Debug** (so it still works while `QuiptMapping.Api` is running and has locked **Release** DLLs under `QuiptMapping.Api\bin`).

`.\run.ps1 inventory-demo` **stops any already-running** `QuiptMapping.ChannelInventoryDemo` process before building, so the `.exe` in `bin\Debug` is not locked (MSB3026). To skip that behavior: `$env:QUIPTMAPPING_INVENTORY_DEMO_NO_KILL = "1"`. If the build still fails, stop the demo yourself (**Ctrl+C** in its terminal, or `Stop-Process -Name QuiptMapping.ChannelInventoryDemo -Force`).

If **Buy** fails with “no attribute pairs” or similar, set **`$env:QUIPTMAPPING_MODE = "heuristic_only"`** before starting the demo so ONNX/hybrid scores do not suppress matches (same variable as the mapping API).

Alternative without `run.ps1`:

```powershell
dotnet run --project src\QuiptMapping.ChannelInventoryDemo\QuiptMapping.ChannelInventoryDemo.csproj -c Debug
```

Open **http://localhost:5100/** (or whatever URL the console prints if you override `ASPNETCORE_URLS`).

- **Aurora Market:** `/marketplace/alpha`
- **Nimbus Bazaar:** `/marketplace/beta`

### API (for scripts or integration tests)

- `GET /api/inventory` → each item includes **`channelListing.alpha`** and **`channelListing.beta`**: the JSON each dummy marketplace would send (different shapes for the same hub row).
- **`POST /api/marketplace/{alpha|beta}/purchase-by-spec`** (used by the storefront **Buy** button)  
  Body: `{ "listing": { ... channel-native attributes ... }, "quantity": 1 }`  
  Response includes **`resolvedSku`** and a short **`mappingNote`** when mapping succeeds.
- `POST /api/marketplace/alpha/purchase` or `.../beta/purchase` — optional shortcut: body `{ "sku": "IPHONE17PRO-256-TIT", "quantity": 1 }` (skips spec mapping).
- `POST /api/inventory/reset` → re-seed demo quantities

### Limitations (by design)

- **In-memory only** — restart clears sales; no database or Quipt/IQ Reseller connection.
- **Spec mapper** is hard-coded demo rules, not the ML/heuristic/XSLT pipeline from `QuiptMapping.Api`.
- Seeded SKUs include **IPHONE17PRO-256-TIT** and **IPHONE17PRO-512-BLK** plus a sample accessory.

---

## Relation to Quipt’s real platform

Quipt’s production story (centralized commerce, ~20 channels, real-time sync) is much larger than this demo. This **ChannelInventoryDemo** is a **teaching / prototype** slice: one hub, two channels, **spec-shaped listings → canonical SKU →** immediate quantity consistency after purchase.
