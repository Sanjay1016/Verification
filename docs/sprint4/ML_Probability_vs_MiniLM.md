# ML Probability vs MiniLM (Sprint 3 -> Sprint 4)

## 1) Short answer

- **ML probability** (Sprint 3) answers:  
  "Given engineered features for this source-target pair, how likely is it a correct mapping?"

- **MiniLM score** (Sprint 4) answers:  
  "How semantically similar are the source and target texts in embedding space?"

Both are useful but different. Sprint 4 combines them in hybrid scoring.

---

## 2) Inputs and modeling style

| Aspect | ML Probability (Sprint 3) | MiniLM (Sprint 4) |
|---|---|---|
| Model type | Tabular classifier ONNX | Sentence embedding ONNX |
| Input | Engineered numeric features | Text pair embeddings/cosine similarity |
| Feature source | Token overlap, Levenshtein, type compatibility, enum overlap, etc. | Raw semantic meaning from text encoding |
| Strength | Precise on known feature patterns | Better semantic generalization |
| Weakness | Depends on feature engineering quality | Can be broad/noisy without domain constraints |

---

## 3) How they are combined now

Current hybrid path computes:

1. Heuristic score
2. ML probability
3. MiniLM semantic score
4. Effective ML branch score (`ml_effective`) from ML + MiniLM blend
5. Final hybrid score from effective ML + heuristic blend

Key config controls in `config/ml.json`:

- `hybridWeightMl`
- `hybridWeightHeuristic`
- `minilmHybridWeight`
- `threshold`

---

## 4) Diagnostics to explain decisions

Common fields you will see:

- `ml_probability` - tabular model confidence
- `minilm_cosine` - raw cosine similarity
- `minilm_semantic_score` - normalized semantic score
- `ml_effective` - ML+MiniLM blended value
- `hybrid_score` - final ranking/decision score
- `threshold` - review/acceptance threshold reference

---

## 5) Practical interpretation

- If `ml_probability` is high but `minilm_semantic_score` is low, the mapping may rely on hand-crafted feature coincidences.
- If `minilm_semantic_score` is high but heuristics are weak, mapping may be semantically plausible but structurally risky.
- Strong mappings typically have agreement across:
  - heuristic overlap
  - ML probability
  - MiniLM semantic score

---

## 6) Why Sprint 4 needed MiniLM

Sprint 3 already had accurate tabular modeling on available labels.  
Sprint 4 added MiniLM to improve semantic understanding on harder phrasing differences and reduce dependence on surface token similarity alone.

This is especially useful when:

- attribute names differ strongly across source/channel ecosystems
- synonyms are incomplete
- display names contain richer natural-language semantics than keys

