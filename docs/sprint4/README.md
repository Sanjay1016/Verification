# Sprint 4 Documentation Pack

This folder summarizes Sprint 4 work and connects it to Sprint 3 for presentation use.

## Files

- `Sprint4_Overview_and_ChangeLog.md`  
  End-to-end summary of what changed in Sprint 4 (including today), why it matters, and final system behavior.

- `ML_Probability_vs_MiniLM.md`  
  Clear comparison of tabular ML probability (Sprint 3) vs MiniLM semantic scoring (Sprint 4), and how hybrid scoring uses both.

- `Build_and_Runtime_Errors_Log.md`  
  Consolidated error log from implementation/testing sessions, root causes, and fixes.

- `Team_Split_4_People.md`  
  Complete 4-person work split and presentation flow covering Sprint 3 -> Sprint 4.

- `Person1_Domain_Architecture_Sprint4.md`
- `Person2_Adapters_Data_Sprint4.md`
- `Person3_Inference_MiniLM_Sprint4.md`
- `Person4_ML_Artifacts_QA_Sprint4.md`
  
These are speaker-specific Sprint 4 scripts, similar to Sprint 3's person-wise docs, with exact code files to discuss.

## Scope Notes

- Sprint 3 baseline is documented in `docs/Sprint3_Overview.md`.
- Sprint 4 additions documented here include:
  - MiniLM integration and weighting in hybrid scoring
  - category-aware synonym and diagnostics improvements
  - XPath robustness improvements for real Quipt sample XML
  - template-first channel inference when channel spec is missing
  - optional external-LLM experiments were attempted during development but removed from final runtime path

