# ML training (Sprint 3)

Trains a **scikit-learn** `LogisticRegression` (with `StandardScaler`) on `artifacts/ml/dataset.csv`, exports **ONNX**, and writes metrics and plots.

## Setup (Windows)

```powershell
cd <repo-root>
python -m venv .venv
.\.venv\Scripts\Activate.ps1
pip install -r tools/ml/requirements.txt
```

## Run

From repo root (after `.\run.ps1 dataset`):

```powershell
python tools/ml/train.py
```

Outputs under `artifacts/ml/`:

| File | Description |
|------|-------------|
| `model.onnx` | ONNX model for .NET `Microsoft.ML.OnnxRuntime` |
| `metrics.json` | Train/test metrics, confusion matrix |
| `confusion_matrix.png` | Test set confusion matrix |
| `learning_curve.png` | F1 vs training size |
| `roc_curve.png` | ROC curve |
| `pr_curve.png` | Precision–recall curve |

## MiniLM for .NET API (sentence embeddings)

Hybrid scoring can blend **MiniLM** cosine similarity with the tabular ONNX classifier. Export ONNX + `vocab.txt` once:

```powershell
pip install optimum[exporters] onnx onnxscript torch transformers
$env:PYTHONIOENCODING = "utf-8"
optimum-cli export onnx --model sentence-transformers/all-MiniLM-L6-v2 --task feature-extraction artifacts/minilm_export
```

Copy **`model.onnx`**, **`model.onnx_data`** (if present — Optimum often splits weights into this file), and **`vocab.txt`** from the export folder into `artifacts/minilm/` (see `config/ml.json`: `minilmModelPath`, `minilmVocabPath`). If you copy only `model.onnx`, .NET ONNX Runtime will fail to load and diagnostics will show `minilm_status: unavailable`. Set `minilmEnabled` to `true`. The ONNX graph must expose inputs `input_ids` / `attention_mask` and output `sentence_embedding` `[batch, 384]`.

## Notes

- Feature order matches `FeatureExtractor.FeatureNames` in `QuiptMapping.Ml`.
- Pipeline (scaler + LR) is exported as a single ONNX graph.
- If Python is not installed, use `.\run.ps1 train` from the repo (requires `python` or `py` on PATH).
