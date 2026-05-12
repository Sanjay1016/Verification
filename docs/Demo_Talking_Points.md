# Demo talking points — mapping API response

Use this when showing a **`POST /api/mapping/generate`** response (hybrid mode + ONNX).

## What to call out (in order)

1. **Hybrid diagnostics**  
   Each selected mapping includes **`diagnostics`**: heuristic pieces (e.g. `token_overlap`, `levenshtein`, `heuristic_score`) **plus** ML fields (`ml_probability`, `hybrid_score`, `threshold`). That shows Sprint 2 rules and Sprint 3 ONNX working together.

2. **ONNX-backed probabilities**  
   Point to **`ml_probability`** (and how it feeds **`hybrid_score`** in the rationale). The model runs in-process via **`model.onnx`** — no Python in the API at request time.

3. **Generated XSLT**  
   Scroll the **`xslt`** field: stylesheet version 1.0, templates that map Quipt catalog paths into channel fields (`RAM_Size`, `Color`, etc.).

4. **Validation green**  
   Show **`validation`**: **`xsltCompiles: true`**, **`transformSucceeded: true`**, **`errors: []`**. The pipeline compiles the XSLT and runs it on the sample XML you sent.

5. **Caveat (trust but verify)**  
   If **`needsReview`** is true or **`diagnostics.xpath_warning`** appears (e.g. *“No matching node found in sample XML; using default pattern”*), say clearly:  
   **“We should review these XPaths against real production catalog XML — the transform still succeeded on the sample, but the path wasn’t proven on live-shaped data.”**

## One-line summary (elevator)

“We combine rule-based and ML scores in **`diagnostics`**, serve the model through **ONNX**, emit **XSLT 1.0**, and **validate** compile + transform — and we flag **needsReview** / **xpath** warnings when paths aren’t confirmed on real XML.”
