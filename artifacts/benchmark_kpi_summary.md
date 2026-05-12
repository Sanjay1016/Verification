# KPI benchmark — catalog profiles vs gold mappings

Generated UTC: `2026-05-12T22:10:14.5883511Z`

## Execution notes

- **Hybrid mode**: uses `hybridWeightMl`, `hybridWeightHeuristic`, and ONNX tabular scorer when configured.
- **MiniLM is disabled for this sweep** (`minilmEnabled: false`) so KPI generation finishes quickly; rerun the single-profile `Benchmark_WithGoldMapping_ComputesMetrics` with full config for semantic MiniLM numbers.
- Mode follows **`config/ml.json`** and optional **`QUIPTMAPPING_MODE`** env override.

## KPI table (for slides)

| Profile | Channel | Display name | Gold pairs | Top-1 accuracy | Req. coverage |
|---------|---------|---------------|------------|-----------------|---------------|
| desktops_amazon | Amazon | Desktop Computers → Amazon Personal Computer | 21 | 14.3% | 0.0% |
| desktops_ebay | eBay | Desktop Computers → eBay Desktop Computers (category 179) | 22 | 22.7% | 0.0% |
| laptops_amazon | Amazon | Laptop Computers → Amazon Notebook Computer | 25 | 16.0% | 0.0% |
| laptops_ebay | eBay | Laptop Computers → eBay PC Laptops & Netbooks (category 177) | 23 | 30.4% | 50.0% |
| smartphones_amazon | Amazon | Smartphones → Amazon Cellular Phone | 21 | 0.0% | 0.0% |
| smartphones_bestbuy | Best Buy | Smartphones → Best Buy Mobile Phone (demo template) | 10 | 50.0% | 40.0% |
| smartphones_ebay | eBay | Smartphones → eBay Cell Phones & Smartphones (category 9355) | 18 | 5.6% | 40.0% |

## Roll-up lines (paste into slides)

- **Profiles evaluated:** 7
- **Gold pairs (total):** 140
- **Micro-averaged Top-1 (pool all gold pairs):** 17.9 % (25/140)
- **Mean required coverage across profiles:** 18.6 %

Single canonical benchmark (`samples/gold-mapping.json`): run `MappingBenchmarkTests` for tighter regression.

### Console summary
```
MiniLM in this sweep: off (tabular + heuristic hybrid). Mode: hybrid
desktops_amazon: Top-1 14.3% (3/21), coverage 0.0%
desktops_ebay: Top-1 22.7% (5/22), coverage 0.0%
laptops_amazon: Top-1 16.0% (4/25), coverage 0.0%
laptops_ebay: Top-1 30.4% (7/23), coverage 50.0%
smartphones_amazon: Top-1 0.0% (0/21), coverage 0.0%
smartphones_bestbuy: Top-1 50.0% (5/10), coverage 40.0%
smartphones_ebay: Top-1 5.6% (1/18), coverage 40.0%
```
