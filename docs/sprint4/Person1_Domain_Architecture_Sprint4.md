# Person 1: Domain, Architecture, and API Contract (Sprint 4)

**Role:** Explain architecture evolution and contract-level changes from Sprint 3 to Sprint 4.

---

## What to Say (2-3 min)

1. Sprint 4 keeps the same high-level pipeline:
   - Parse specs -> infer mappings -> generate XSLT -> validate.
2. Main architecture extension is **inference metadata and channel-template fallback handling** in API flow.
3. Mapping still returns the same core objects, but response now includes clearer decision context and warnings.
4. Domain model stability was preserved while inference logic became richer.

---

## Code Parts to Discuss (and where)

## A) API request/response contract

- Request DTO (new inference controls):
  - `inferenceMode`
  - `marketplaceHint`
  - File: `src/QuiptMapping.Api/Models/GenerateMappingRequest.cs`

- Response DTO (inference metadata):
  - `InferenceMetadataDto`
  - `GenerateMappingResponse.Inference`
  - File: `src/QuiptMapping.Api/Models/GenerateMappingResponse.cs`

## B) Controller orchestration

- Profile expansion via `catalogProfileKey`
- Template-first inference path when `channelSpec` is missing
- Response assembly with `inference` block
- File: `src/QuiptMapping.Api/Controllers/MappingController.cs`

## C) Profile registry and local deterministic inference

- Profile loading from `config/catalog_profiles.json`
- Candidate resolution for source category + marketplace hint
- File: `src/QuiptMapping.Api/Services/CatalogProfileRegistry.cs`

---

## Architecture Diagram Talking Point

Show this flow:

`API Controller -> Adapters -> Inference Engine (+ML/MiniLM) -> XsltGenerator -> XsltValidator -> Response`

Code anchors:
- `src/QuiptMapping.Api/Program.cs`
- `src/QuiptMapping.Api/Services/MappingService.cs`

---

## Key Sprint 4 Message for Person 1

Sprint 4 adds capability without breaking API fundamentals:
- deterministic template-first behavior,
- stronger inference metadata,
- preserved modular architecture.

