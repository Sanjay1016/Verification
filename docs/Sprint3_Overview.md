# Sprint 3 Explained (From Zero Knowledge)

This document explains what **Sprint 3** added to the Quipt Mapping project, how it compares to **Sprint 2**, **why** we added it, and the **end-to-end workflow** you can follow. No prior knowledge of the codebase is assumed.

---

## 1. What problem does this project solve?

**Goal:** When a seller has product data in a **Quipt** catalog format and needs to publish on a **sales channel** (e.g. eBay, Amazon), attribute names often differ. For example, Quipt might use `RAMSIZE` while the channel expects `RAM_Size`.

The system:

1. Reads a **Quipt attribute spec** and a **channel attribute spec**.
2. **Decides which Quipt attribute maps to which channel attribute** (the “mapping” problem).
3. **Generates XSLT 1.0** that transforms catalog XML from Quipt’s shape into the channel’s shape.
4. **Validates** that the XSLT compiles and can transform sample XML.

Sprint 2 and Sprint 3 both serve that goal; Sprint 3 adds an **optional machine-learning layer** on top of the rule-based engine from Sprint 2.

---

## 2. What Sprint 2 already did (baseline)

Think of Sprint 2 as the **heuristic (rule-based) brain**:

| Area | What Sprint 2 provides |
|------|-------------------------|
| **Matching** | Scores pairs of attributes using token overlap, string similarity, synonyms, abbreviations, type compatibility, etc. |
| **Explainability** | Each candidate mapping can include **diagnostics** (e.g. token overlap, Levenshtein) so humans see *why* a score was chosen. |
| **Configuration** | `synonyms.json`, `abbreviations.json` — editable without code changes. |
| **API** | `POST /api/mapping/generate` — returns mappings + XSLT + validation. |
| **Quality checks** | Benchmark tests compare engine output to a **gold-mapping.json** file for accuracy/coverage metrics. |

Sprint 2 does **not** require Python or a trained model. It is deterministic given the same specs and config.

---

## 3. What Sprint 3 added (the new layer)

Sprint 3 adds **supervised machine learning** that **learns from examples** (gold mappings) and **combines** with the Sprint 2 scorer when you want it.

### 3.1 New concepts (plain language)

| Term | Meaning |
|------|--------|
| **Feature vector** | A small list of numbers describing one pair *(Quipt attribute, channel attribute)* — same signals the heuristic already uses (overlap, type match, etc.), stored in a fixed order for math. |
| **Training data** | Rows in `dataset.csv`: features + a **label** (1 = “this pair is a correct mapping”, 0 = “wrong source for this target”). Built from gold files + **negative sampling** (wrong pairs). |
| **Model** | A classifier that outputs **probability** that a pair is a true match. Exported as **`model.onnx`** so **.NET** can run it with **ONNX Runtime** (no Python at runtime in the API). |
| **Hybrid mode** | Final score blends **heuristic score** and **ML probability** with configurable weights (e.g. 70% ML, 30% heuristic). |
| **Threshold** | If ML probability is below a cutoff (e.g. 0.75), the product logic can treat the match as weak (aligned with `config/ml.json`). |

### 3.2 New or changed pieces in the repo

| Piece | Role |
|-------|------|
| **`config/ml.json`** | Turns ML on/off, sets **mode** (`heuristic_only`, `ml_only`, `hybrid`), paths, hybrid weights, training-related settings (e.g. how many negative examples per positive). |
| **`QuiptMapping.Ml` (.NET)** | **FeatureExtractor** (same features as training), **MlScorer** (loads ONNX), **HeuristicMatchScorer** / **HybridMatchScorer** / **MlOnlyMatchScorer** — pick scoring strategy from config. |
| **`QuiptMapping.DatasetTool`** | Reads gold mappings + specs, writes **`artifacts/ml/dataset.csv`**. |
| **`tools/ml/train.py` (Python)** | Trains classifier(s), compares models with cross-validation, exports **`model.onnx`**, writes **`metrics.json`** and learning/ROC/PR/confusion plots. |
| **`GET /api/Ml/status`** | Reports whether `model.onnx` exists (and related info) so operators know if ML is active. |
| **Benchmark / tests** | Benchmark can run in **heuristic_only / ml_only / hybrid** (config + env). Optional integration test when ONNX exists. |
| **`run.ps1`** | Scripted **dataset → train → evaluate → benchmark** flows. |

### 3.3 Why we added Sprint 3

| Reason | Explanation |
|--------|-------------|
| **Better discrimination on hard pairs** | Heuristics can tie or confuse similar attributes; a model trained on **your** gold data can learn patterns that pure rules miss. |
| **Same features at train and serve time** | **FeatureExtractor** matches training features — no train/serve skew by design. |
| **Optional & safe default** | If ONNX is missing or mode is `heuristic_only`, behavior stays close to Sprint 2. |
| **Explainability preserved** | Hybrid mode adds fields like `ml_probability`, `heuristic_score`, `hybrid_score` in diagnostics. |
| **Portable model** | ONNX runs inside the existing .NET API without embedding Python in production. |

---

## 4. Sprint 2 vs Sprint 3 — side by side

| Question | Sprint 2 | Sprint 3 |
|----------|----------|----------|
| How are scores produced? | Only rules + dictionaries | Rules **and/or** ML probability (configurable) |
| Need Python to run the API? | No | No (Python only for **training**) |
| Need a model file? | No | Optional (`artifacts/ml/model.onnx`) |
| Training data | N/A | `dataset.csv` from gold + specs |
| New API for mapping? | — | **No** — same `POST /api/mapping/generate` contract |
| New diagnostics | Heuristic components | Can include ML + hybrid fields when ML is on |

---

## 5. End-to-end workflow (what to run, in order)

Assume repo root is your project folder.

### 5.1 Daily development (no ML)

1. **Build & test:** `.\run.ps1 test` (or `dotnet build` + `dotnet test`).
2. **Run API:** `.\run.ps1 api` — try Swagger, call `POST /api/mapping/generate`.

This matches Sprint 2-style usage if ML is disabled or no model is present.

### 5.2 Full ML workflow (first time or after changing gold data)

1. **Edit / extend gold data**  
   - `samples/gold-mapping.json` (and any extra gold under `samples/gold/` if your tool uses them).  
   - Ensure Quipt + channel specs match what you map.

2. **Build the dataset** (C# tool writes labeled rows):

   ```powershell
   .\run.ps1 dataset
   ```

   Output: **`artifacts/ml/dataset.csv`**.

3. **Install Python deps** (once per machine / venv):

   ```powershell
   py -3 -m pip install -r tools\ml\requirements.txt
   ```

4. **Train the model** (Python: compares models, picks best by ROC-AUC by default, exports ONNX):

   ```powershell
   .\run.ps1 train
   ```

   Outputs include: **`artifacts/ml/model.onnx`**, **`artifacts/ml/metrics.json`**, plots under **`artifacts/ml/`** (e.g. ROC, PR, confusion matrix).

5. **Check metrics / plots**

   ```powershell
   .\run.ps1 evaluate
   ```

6. **Configure ML** — edit **`config/ml.json`** (e.g. `enabled`, `mode: hybrid`, `modelPath`, `threshold`, weights).

7. **Restart the API** and verify **`GET /api/Ml/status`** shows the model loaded.

8. **Run tests** again (including conditional ONNX integration test if `model.onnx` exists).

9. **Benchmark** mapping quality vs gold:

   ```powershell
   .\run.ps1 benchmark
   # optional mode override:
   .\run.ps1 benchmark -Mode hybrid
   ```

   Mode can also be set via **`QUIPTMAPPING_MODE`** or `config/ml.json`.

### 5.3 What each “mode” means (high level)

| Mode | Behavior |
|------|----------|
| **`heuristic_only`** | Same spirit as Sprint 2 — no ML score in the path. |
| **`ml_only`** | Uses ML probability as the match score (with sensible fallbacks if model missing). |
| **`hybrid`** | Combines heuristic + ML (weights in `ml.json`). Typical production choice when a model exists. |

---

## 6. Where things live on disk (mental map)

```
config/ml.json              ← ML on/off, mode, thresholds, paths
artifacts/ml/
  dataset.csv               ← built by DatasetTool
  model.onnx                ← built by train.py
  metrics.json              ← training metrics
  *.png                     ← plots from training
tools/ml/train.py           ← Python training
src/QuiptMapping.Ml/        ← features + ONNX inference + hybrid
```

---

## 7. Short glossary

| Term | One line |
|------|----------|
| **Gold mapping** | Human-approved “this channel field = that Quipt field” pairs — source of truth for training labels. |
| **Negative sampling** | Creating “wrong” source–target pairs labeled 0 so the model learns what *not* to map. |
| **ONNX** | Standard file format for exchanging models; .NET loads it for fast inference. |
| **ROC-AUC** | Single number summarizing how well predicted probabilities **rank** positives vs negatives (0–1 scale). Not the same as “accuracy at 0.75 threshold.” |

---

## 8. Summary

- **Sprint 2** = strong **heuristic** mapping + XSLT + validation + benchmarks.  
- **Sprint 3** = same product, plus an **optional ML path**: dataset → train ONNX → configure hybrid → same API with richer diagnostics.  
- **Workflow:** maintain gold → `dataset` → `train` → configure `ml.json` → run API and benchmarks.  
- Nothing in Sprint 3 **replaces** Sprint 2; it **extends** it when you want data-driven scoring on top of rules.

For command-level detail and example outputs, see **`README.md`** (Sprint 3 sections and benchmark).
