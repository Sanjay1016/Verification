# Person 2: Adapters, Data, and Category Coverage (Sprint 4)

**Role:** Explain parsing layer, profile-based data selection, and category handling improvements.

---

## What to Say (2-3 min)

1. Adapters still normalize heterogeneous input formats into canonical models.
2. Sprint 4 focuses on better category handling and profile-driven behavior.
3. Real raw/processed artifacts and profiles are now central to predictable mapping outcomes.
4. Category-aware synonyms improve cross-channel terminology matching.

---

## Code Parts to Discuss (and where)

## A) Adapter parsing (unchanged core, still crucial)

- Quipt parsing:
  - File: `src/QuiptMapping.Adapters/QuiptSpecAdapter.cs`
- Channel parsing:
  - File: `src/QuiptMapping.Adapters/ChannelSpecAdapter.cs`
- Common adapter contract:
  - File: `src/QuiptMapping.Adapters/ISpecAdapter.cs`

## B) Profile payload expansion (Sprint 4 workflow usage)

- Build request payload from profile key:
  - File: `src/QuiptMapping.Api/Services/CatalogProfilePayloadBuilder.cs`
- Registry and profile lookup:
  - File: `src/QuiptMapping.Api/Services/CatalogProfileRegistry.cs`
- Profile API endpoint:
  - File: `src/QuiptMapping.Api/Controllers/CatalogProfilesController.cs`

## C) Category-aware synonym config and loading

- Config file:
  - `config/synonyms.json`
- Dictionary loading and category-specific lookup:
  - `src/QuiptMapping.Inference/Config/SynonymDictionary.cs`

---

## Data/Artifacts to Show

- `config/catalog_profiles.json` (6 category-channel combinations)
- `samples/catalog/*` (source + channel templates)
- `data/raw/QuiptData/*` (sample XML files used for XPath verification)

---

## Key Sprint 4 Message for Person 2

Sprint 4 improved reliability through **data discipline**:
- profile-driven template resolution,
- category-aware vocabulary,
- explicit link between sample XML and mapping verification.

