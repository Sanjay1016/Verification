# Data Preparation Pipeline (No Training)

This folder contains a conservative, modular data-preparation pipeline for:

1. Extracting Quipt attributes from source XML
2. Extracting channel taxonomy attributes from Amazon/eBay JSON
3. Extracting gold positive mappings from builder XML
4. Generating positive/negative training pairs for later MiniLM fine-tuning

## Scope Guardrails

- This pipeline does **not** train any model.
- This pipeline does **not** generate any Colab notebook.
- This pipeline focuses only on parsing, normalization, and CSV generation.

## Expected Folder Structure

The scripts assume this structure (created in the repository root):

- `scripts/`
- `data/raw/`
- `data/processed/`
- `outputs/`
- `logs/`

Suggested raw input placement:

- `data/raw/QuiptData/*.xml`
- `data/raw/AmazonTaxonomy/*.json`
- `data/raw/eBayTaxonomy/*.json`
- `data/raw/QuiptToAmazonTemplates/*.xml`
- `data/raw/QuiptToEbayTemplates/*.xml`

## Parsing Strategy

### 1) Quipt XML -> `quipt_attributes.csv`

Script: `scripts/01_extract_quipt_attributes.py`

Approach:
- Parse XML using `xml.etree.ElementTree`.
- Handle XML namespaces by stripping namespace prefixes from tags.
- Traverse all `Attribute` elements and read:
  - `Code` -> `quipt_code`
  - `Name` -> `quipt_name`
  - nested `Value` text -> `sample_value`
- Infer `type` from sample value (`boolean`, `integer`, `number`, `string`, `unknown`).
- Infer `unit` using conservative regex hints (GB, inches, W, GHz, etc.).
- Deduplicate on `(quipt_code, quipt_name)` within each file category.

Output schema:
- `category`
- `quipt_code`
- `quipt_name`
- `sample_value`
- `type`
- `unit`

### 2) Channel taxonomy JSON -> `channel_attributes.csv`

Script: `scripts/02_extract_channel_attributes.py`

Approach:
- Read all JSON files under Amazon/eBay directories.
- Parse expected category object shape:
  - category: `name` / `categoryName` / `id` / filename
  - attributes: `attributes[]`
- Per attribute, map:
  - `displayName` / `name` / `key` -> `target_name`
  - `description` -> `description`
  - `required` -> normalized text bool
  - `dataType` / `type` -> `type`
  - `unit` -> `unit`
  - `enumValues` / `enums` / `values` -> `enum_values` (pipe-separated)
- Deduplicate on `(channel, category, target_name)`.

Output schema:
- `channel`
- `category`
- `target_name`
- `description`
- `required`
- `type`
- `unit`
- `enum_values`

### 3) Builder XML -> `gold_positive_pairs.csv`

Script: `scripts/03_extract_gold_positive_pairs.py`

Approach:
- Parse builder XML files (Amazon and eBay template folders).
- Apply conservative extraction on elements with tags containing `map`, `mapping`, `rule`, or `field`.
- Detect source/target only from **actual node/attribute names containing `source` / `target`**.
- Preserve raw evidence in `mapping_expression` as JSON containing:
  - element tag
  - full attribute map
  - text fragments
- Infer `target_channel` from explicit XML attributes first, then path keyword fallback (`amazon`/`ebay`).
- Deduplicate by source + target tuple.
- Assign `label = 1`.

Ambiguity handling:
- The parser includes explicit TODO comments where builder XML schema may differ.
- If extraction depends on fallback behavior, `notes` includes explicit `uncertain=...` markers.
- If no explicit source and target fields are found, the row is skipped (no guessing).
- For current builder XMLs, exact paths are:
  - `Attributes/CatalogTemplateRequest.Attribute/Properties/CatalogTemplateRequest.Property[Key='Name']/Value`
  - `Attributes/CatalogTemplateRequest.Attribute/Properties/CatalogTemplateRequest.Property[Key='Value']/Value`
  - `Global/CatalogTemplateRequest.Property` for category-like metadata (`CategoryId`, `ProductType`, `ItemType`)
- Remaining unresolved ambiguity:
  - Amazon builder files often leave `Name` blank; target attribute is inferred from the first non-XSL root tag inside `Property[Key='Value']/Value` payload.
  - Source category is not explicitly stored in builder XML and is derived from template filename (`Desktops`, `Laptops`, `SmartPhones`).

Output schema:
- `source_category`
- `quipt_code`
- `quipt_name`
- `target_channel`
- `target_category`
- `target_name`
- `mapping_expression`
- `notes`
- `label`
- `extraction_method`
- `raw_source_node`
- `raw_target_node`
- `raw_xml_snippet`
- `mapping_kind`

`mapping_kind` values:
- `attribute_mapping` (directly tied to one or more `q:Code` references)
- `derived_mapping` (expression references source context but no explicit `q:Code`)
- `constant_mapping` (fixed/static expression)
- `uncertain_mapping` (insufficient evidence for confident source attribution)

### 4) Positives + negatives -> `training_pairs.csv`

Script: `scripts/04_generate_training_pairs.py`

Approach:
- Load:
  - `quipt_attributes.csv`
  - `channel_attributes.csv`
  - `gold_positive_pairs.csv`
- Create positive rows (`label=1`) from gold pairs.
- Generate negatives per positive:
  - `hard`: same channel + same target category, different target attribute
  - `easy`: same channel, different target category
- Build `left_text` and `right_text` in inspectable prompt-style strings.
- Deduplicate rows by source/target tuple.
- Track negative provenance in `negative_type` (`hard`, `easy`, or empty for positives).

Output schema:
- `left_text`
- `right_text`
- `label`
- `source_category`
- `quipt_code`
- `quipt_name`
- `target_channel`
- `target_category`
- `target_name`
- `negative_type`

## Run Order

From repository root:

```bash
python scripts/01_extract_quipt_attributes.py
python scripts/02_extract_channel_attributes.py
python scripts/03_extract_gold_positive_pairs.py
python scripts/04_generate_training_pairs.py
```

Or run all phases in sequence with the master runner:

```bash
python scripts/run_data_prep_phases.py
```

If your raw folders are not in defaults, pass explicit arguments (example):

```bash
python scripts/01_extract_quipt_attributes.py --input-dir "path/to/QuiptData"
python scripts/02_extract_channel_attributes.py --amazon-dir "path/to/AmazonTaxonomy" --ebay-dir "path/to/eBayTaxonomy"
python scripts/03_extract_gold_positive_pairs.py --amazon-builder-dir "path/to/QuiptToAmazonTemplates" --ebay-builder-dir "path/to/QuiptToEbayTemplates"
python scripts/04_generate_training_pairs.py --hard-negatives-per-positive 3 --easy-negatives-per-positive 3
```

Master runner with custom paths:

```bash
python scripts/run_data_prep_phases.py \
  --quipt-input-dir "path/to/QuiptData" \
  --amazon-taxonomy-dir "path/to/AmazonTaxonomy" \
  --ebay-taxonomy-dir "path/to/eBayTaxonomy" \
  --amazon-builder-dir "path/to/QuiptToAmazonTemplates" \
  --ebay-builder-dir "path/to/QuiptToEbayTemplates" \
  --processed-dir "data/processed" \
  --logs-dir "logs"
```

## Logs and Output Locations

- Logs:
  - `logs/01_extract_quipt_attributes.log`
  - `logs/02_extract_channel_attributes.log`
  - `logs/03_extract_gold_positive_pairs.log`
  - `logs/04_generate_training_pairs.log`
- Processed CSVs:
  - `data/processed/quipt_attributes.csv`
  - `data/processed/channel_attributes.csv`
  - `data/processed/gold_positive_pairs.csv`
  - `data/processed/training_pairs.csv`

## Notes

- This implementation is intentionally conservative with schema assumptions.
- Where XML structure is potentially ambiguous, TODO markers are included in code.
- If builder XML schema is known/fixed, tighten `03_extract_gold_positive_pairs.py` by replacing heuristics with exact XPath/tag rules.
- CSV outputs are deterministic: rows are sorted before writing.
- Scripts are independent and each exposes explicit input/output CLI arguments.

## Colab Baseline (Pretrained MiniLM, No Fine-Tuning)

Use `scripts/colab_minilm_baseline.py` to evaluate pretrained MiniLM on `minilm_training_ready.csv`.

### In Google Colab

1. Upload `data/processed/minilm_training_ready.csv` to `/content/` (or your preferred path).
2. Upload `scripts/colab_minilm_baseline.py` to Colab.
3. Run:

```bash
pip install -q sentence-transformers scikit-learn pandas
python colab_minilm_baseline.py --csv /content/minilm_training_ready.csv
```

Optional:
- pass `--threshold 0.35` to enforce a fixed decision threshold.
- default behavior picks threshold by best F1 on the loaded dataset.

The script reports:
- pair-level: ROC-AUC, PR-AUC, accuracy, precision, recall, F1
- retrieval-style: top-1, top-3, and MRR

## Colab Fine-Tuning (MiniLM)

Use `scripts/colab_minilm_finetune.py` to fine-tune `all-MiniLM-L6-v2` on `minilm_training_ready.csv`.

### In Google Colab

```bash
pip install -q sentence-transformers scikit-learn pandas torch
python colab_minilm_finetune.py --csv /content/minilm_training_ready.csv --output-dir /content/models/minilm-schema-finetuned
```

The script:
- creates deterministic train/validation/test splits
- prints pretrained baseline metrics on test
- fine-tunes MiniLM with cosine-similarity training objective
- prints fine-tuned test metrics
- saves best model to `--output-dir`

Reload example:

```python
from sentence_transformers import SentenceTransformer
model = SentenceTransformer("/content/models/minilm-schema-finetuned")
```
