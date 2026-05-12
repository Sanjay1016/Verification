# Build and Runtime Errors Log (Sprint 4)

This file captures the major errors encountered while implementing and testing Sprint 4 work, with root cause and fix.

---

## 1) Build lock errors (most frequent)

### Symptoms

- `MSB3026` warnings (copy retry due to locked file)
- `MSB3027` errors (retry count exceeded)
- `MSB3021` errors (cannot access file used by another process)

Example lock owner observed:

- `QuiptMapping.Api (PID 16276)` holding `src/QuiptMapping.Api/bin/Release/*.dll`

### Root cause

API process was running while Release build/test tried to overwrite binaries in the same output folder.

### Fix

- Stop API process before Release build/test, or
- Run tests/build in Debug while API process uses another config/output path.

---

## 2) API request shape errors

### Symptoms

- `Either quiptSpec, quiptSpecXml, or catalogProfileKey must be provided`
- `Either channelSpec, channelSpecXml, or catalogProfileKey must be provided`

### Root cause

- Request body not matching expected shape, or
- Missing channel spec without valid inference inputs.

### Fix

- Added request converter support and better hints.
- Added template-first channel inference path.

---

## 3) XPath fallback warnings

### Symptoms

- `xpath_warning: "No matching node found in sample XML; using default pattern"`

### Root cause

- Placeholder/empty sample XML, or
- Pattern/value extraction too narrow for typed value nodes and real XML structure.

### Fix

- Extended XPath resolver to support typed `Value` children.
- Improved value reading and node scanning behavior.
- Added additional diagnostics for source verification.

---

## 4) Scoring behavior inconsistencies uncovered

### Symptoms

- `score` below threshold but review flag inconsistencies seen in some responses during iterative changes.

### Root cause

- Different threshold references across layers/diagnostics during intermediate implementation.

### Fix status

- Final recommendation: keep one threshold source of truth and align:
  - candidate review decision
  - warnings generation
  - diagnostics threshold reporting

---

## 5) Test execution interruptions

### Symptoms

- Long-running test commands manually interrupted.

### Root cause

- Broad test/build commands issued while API process running and/or with active file locks.

### Fix

- Use focused test filters for changed areas.
- Prefer Debug test runs when API instance is active.

---

## 6) External LLM fallback experiments

### Symptoms

- Additional complexity and runtime instability risk while prototyping external fallback paths.

### Root cause

- External dependency introduces network/key/config failure modes.

### Final outcome

- External fallback experiments were removed from final runtime path.
- Final code path is deterministic local template-first inference.

---

## 7) Operational lessons for tomorrow demo

1. Stop API before Release rebuild.
2. Keep one terminal for API, another for tests.
3. Use real sample XML, not placeholders.
4. Use focused test filters for fast validation.
5. Keep inference deterministic for predictable demos.

