---
tags:
- sentence-transformers
- sentence-similarity
- feature-extraction
- generated_from_trainer
- dataset_size:797
- loss:CosineSimilarityLoss
base_model: sentence-transformers/all-MiniLM-L6-v2
widget:
- source_sentence: 'Source: Quipt | Category: smartphones | Attribute code: LOCKEDUNLOCKED
    | Attribute name:  | Sample value:  | Type:  | Notes: extracted_from=CatalogExportTransform.SmartPhones.xml;
    attribute_type=Default; source_code_signal=present'
  sentences:
  - 'Source: Amazon | Category: desktops | Attribute: total_thunderbolt_ports | Required:
    false | Type: integer | Description: Provide the total number of Thunderbolt ports
    on the product.'
  - 'Source: eBay | Category: 9355 | Attribute: Lock Status | Required:  | Type:  |
    Description: '
  - 'Source: Amazon | Category: smartphones | Attribute: hazmat | Required: false
    | Type: string | Description: Provide hazmat information that is relevant to the
    product based on the aspect selected'
- source_sentence: 'Source: Quipt | Category: laptops | Attribute code: CPUNUM | Attribute
    name: Processor Model Number | Sample value: Intel Core i5-10210U | Type: string
    | Notes: extracted_from=CatalogExportTransform.Laptops.xml; attribute_type=Default;
    source_code_signal=present'
  sentences:
  - 'Source: Amazon | Category: desktops | Attribute: specific_uses_for_product |
    Required: false | Type: string | Description: Select from the list of suggested
    values the conditions, or usages for which the product is specifically intended.'
  - 'Source: Amazon | Category: desktops | Attribute: display | Required: false |
    Type: object_array | Description: The attribute indicates the Display of the product'
  - 'Source: Amazon | Category: laptops | Attribute: merchant_shipping_group | Required:
    false | Type: string | Description: The ship configuration group for an offer.
    The ship configuration group is created and managed by the seller through the
    ship setting UI.'
- source_sentence: 'Source: Quipt | Category: laptops | Attribute code: WIFICOMPAT
    | Attribute name: Wireless Network Compatibility | Sample value: 802.11AX | Type:
    string | Notes: extracted_from=CatalogExportTransform.Laptops.xml; attribute_type=Default;
    source_code_signal=present'
  sentences:
  - 'Source: eBay | Category: desktops | Attribute: Item Width | Required: false |
    Type: STRING | Description: FREE_TEXT'
  - 'Source: Amazon | Category: desktops | Attribute: smart_home_compatibility | Required:
    false | Type: string | Description: Provide whether the item can be controlled
    through mobile apps or voice commands as part of smart home functionality.'
  - 'Source: eBay | Category: laptops | Attribute: Release Year | Required: false
    | Type: STRING | Description: FREE_TEXT'
- source_sentence: 'Source: Quipt | Category: laptops | Attribute code: BATTYPE |
    Attribute name: Rechargeable Battery Type | Sample value: Lithium-Ion | Type:
    string | Notes: extracted_from=CatalogExportTransform.Laptops.xml; attribute_type=Default;
    source_code_signal=present'
  sentences:
  - 'Source: eBay | Category: laptops | Attribute: MPN | Required: false | Type: STRING
    | Description: FREE_TEXT'
  - 'Source: eBay | Category: laptops | Attribute: Model | Required: false | Type:
    STRING | Description: FREE_TEXT'
  - 'Source: eBay | Category: 177 | Attribute: Features | Required:  | Type:  | Description: '
- source_sentence: 'Source: Quipt | Category: desktops | Attribute code: ITEMDIMS
    | Attribute name: Item Dimensions - H x W x D (IN) | Sample value: 7 x 1.5 x 7.2
    | Type: string | Notes: extracted_from=CatalogExportTransform.Desktops.xml; attribute_type=Default;
    source_code_signal=present'
  sentences:
  - 'Source: eBay | Category: desktops | Attribute: Processor Speed | Required: false
    | Type: STRING | Description: FREE_TEXT'
  - 'Source: eBay | Category: desktops | Attribute: Processor | Required: false |
    Type: STRING | Description: FREE_TEXT'
  - 'Source: Amazon | Category: <xsl:text>PERSONAL_COMPUTER</xsl:text> | Attribute:
    item_dimensions | Required:  | Type:  | Description: '
pipeline_tag: sentence-similarity
library_name: sentence-transformers
metrics:
- pearson_cosine
- spearman_cosine
model-index:
- name: SentenceTransformer based on sentence-transformers/all-MiniLM-L6-v2
  results:
  - task:
      type: semantic-similarity
      name: Semantic Similarity
    dataset:
      name: channel block holdout val sim
      type: channel_block_holdout-val-sim
    metrics:
    - type: pearson_cosine
      value: 0.9627668765832741
      name: Pearson Cosine
    - type: spearman_cosine
      value: 0.6944124055322278
      name: Spearman Cosine
---

# SentenceTransformer based on sentence-transformers/all-MiniLM-L6-v2

This is a [sentence-transformers](https://www.SBERT.net) model finetuned from [sentence-transformers/all-MiniLM-L6-v2](https://huggingface.co/sentence-transformers/all-MiniLM-L6-v2). It maps sentences & paragraphs to a 384-dimensional dense vector space and can be used for retrieval.

## Model Details

### Model Description
- **Model Type:** Sentence Transformer
- **Base model:** [sentence-transformers/all-MiniLM-L6-v2](https://huggingface.co/sentence-transformers/all-MiniLM-L6-v2) <!-- at revision c9745ed1d9f207416be6d2e6f8de32d1f16199bf -->
- **Maximum Sequence Length:** 256 tokens
- **Output Dimensionality:** 384 dimensions
- **Similarity Function:** Cosine Similarity
- **Supported Modality:** Text
<!-- - **Training Dataset:** Unknown -->
<!-- - **Language:** Unknown -->
<!-- - **License:** Unknown -->

### Model Sources

- **Documentation:** [Sentence Transformers Documentation](https://sbert.net)
- **Repository:** [Sentence Transformers on GitHub](https://github.com/huggingface/sentence-transformers)
- **Hugging Face:** [Sentence Transformers on Hugging Face](https://huggingface.co/models?library=sentence-transformers)

### Full Model Architecture

```
SentenceTransformer(
  (0): Transformer({'transformer_task': 'feature-extraction', 'modality_config': {'text': {'method': 'forward', 'method_output_name': 'last_hidden_state'}}, 'module_output_name': 'token_embeddings', 'architecture': 'BertModel'})
  (1): Pooling({'embedding_dimension': 384, 'pooling_mode': 'mean', 'include_prompt': True})
  (2): Normalize({})
)
```

## Usage

### Direct Usage (Sentence Transformers)

First install the Sentence Transformers library:

```bash
pip install -U sentence-transformers
```
Then you can load this model and run inference.
```python
from sentence_transformers import SentenceTransformer

# Download from the 🤗 Hub
model = SentenceTransformer("sentence_transformers_model_id")
# Run inference
sentences = [
    'Source: Quipt | Category: desktops | Attribute code: ITEMDIMS | Attribute name: Item Dimensions - H x W x D (IN) | Sample value: 7 x 1.5 x 7.2 | Type: string | Notes: extracted_from=CatalogExportTransform.Desktops.xml; attribute_type=Default; source_code_signal=present',
    'Source: Amazon | Category: <xsl:text>PERSONAL_COMPUTER</xsl:text> | Attribute: item_dimensions | Required:  | Type:  | Description: ',
    'Source: eBay | Category: desktops | Attribute: Processor Speed | Required: false | Type: STRING | Description: FREE_TEXT',
]
embeddings = model.encode(sentences)
print(embeddings.shape)
# [3, 384]

# Get the similarity scores for the embeddings
similarities = model.similarity(embeddings, embeddings)
print(similarities)
# tensor([[ 1.0000,  0.8653, -0.1135],
#         [ 0.8653,  1.0000,  0.0337],
#         [-0.1135,  0.0337,  1.0000]])
```
<!--
### Direct Usage (Transformers)

<details><summary>Click to see the direct usage in Transformers</summary>

</details>
-->

<!--
### Downstream Usage (Sentence Transformers)

You can finetune this model on your own dataset.

<details><summary>Click to expand</summary>

</details>
-->

<!--
### Out-of-Scope Use

*List how the model may foreseeably be misused and address what users ought not to do with the model.*
-->

## Evaluation

### Metrics

#### Semantic Similarity

* Dataset: `channel_block_holdout-val-sim`
* Evaluated with [<code>EmbeddingSimilarityEvaluator</code>](https://sbert.net/docs/package_reference/sentence_transformer/evaluation.html#sentence_transformers.sentence_transformer.evaluation.EmbeddingSimilarityEvaluator)

| Metric              | Value      |
|:--------------------|:-----------|
| pearson_cosine      | 0.9628     |
| **spearman_cosine** | **0.6944** |

<!--
## Bias, Risks and Limitations

*What are the known or foreseeable issues stemming from this model? You could also flag here known failure cases or weaknesses of the model.*
-->

<!--
### Recommendations

*What are recommendations with respect to the foreseeable issues? For example, filtering explicit content.*
-->

## Training Details

### Training Dataset

#### Unnamed Dataset

* Size: 797 training samples
* Columns: <code>sentence_0</code>, <code>sentence_1</code>, and <code>label</code>
* Approximate statistics based on the first 797 samples:
  |         | sentence_0                                                                         | sentence_1                                                                         | label                                                         |
  |:--------|:-----------------------------------------------------------------------------------|:-----------------------------------------------------------------------------------|:--------------------------------------------------------------|
  | type    | string                                                                             | string                                                                             | float                                                         |
  | details | <ul><li>min: 60 tokens</li><li>mean: 68.42 tokens</li><li>max: 84 tokens</li></ul> | <ul><li>min: 23 tokens</li><li>mean: 34.31 tokens</li><li>max: 84 tokens</li></ul> | <ul><li>min: 0.0</li><li>mean: 0.2</li><li>max: 1.0</li></ul> |
* Samples:
  | sentence_0                                                                                                                                                                                                                                                                                       | sentence_1                                                                                                                                                                                                                                                              | label            |
  |:-------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|:------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|:-----------------|
  | <code>Source: Quipt \| Category: desktops \| Attribute code: TOTALDVI \| Attribute name: Total DVI Outputs \| Sample value: 0 \| Type: integer \| Notes: extracted_from=CatalogExportTransform.Desktops.xml; attribute_type=Default; source_code_signal=present</code>                           | <code>Source: eBay \| Category: laptops \| Attribute: Most Suitable For \| Required: false \| Type: STRING \| Description: FREE_TEXT</code>                                                                                                                             | <code>0.0</code> |
  | <code>Source: Quipt \| Category: desktops \| Attribute code: ITEMDIMS \| Attribute name: Item Dimensions - H x W x D (IN) \| Sample value: 7 x 1.5 x 7.2 \| Type: string \| Notes: extracted_from=CatalogExportTransform.Desktops.xml; attribute_type=Default; source_code_signal=present</code> | <code>Source: Amazon \| Category: desktops \| Attribute: graphics_card_interface \| Required: false \| Type: string \| Description: Provide the specific interface compatible with the item. The interface is the plug that connects an item with a motherboard.</code> | <code>0.0</code> |
  | <code>Source: Quipt \| Category: laptops \| Attribute code: LANPORT \| Attribute name: Total Ethernet Ports (RJ-45) \| Sample value: 1 \| Type: integer \| Notes: extracted_from=CatalogExportTransform.Laptops.xml; attribute_type=Default; source_code_signal=present</code>                   | <code>Source: eBay \| Category: 177 \| Attribute: Connectivity \| Required:  \| Type:  \| Description: </code>                                                                                                                                                          | <code>1.0</code> |
* Loss: [<code>CosineSimilarityLoss</code>](https://sbert.net/docs/package_reference/sentence_transformer/losses.html#cosinesimilarityloss) with these parameters:
  ```json
  {
      "loss_fct": "torch.nn.modules.loss.MSELoss",
      "cos_score_transformation": "torch.nn.modules.linear.Identity"
  }
  ```

### Training Hyperparameters
#### Non-Default Hyperparameters

- `per_device_train_batch_size`: 32
- `num_train_epochs`: 2
- `per_device_eval_batch_size`: 32
- `multi_dataset_batch_sampler`: round_robin

#### All Hyperparameters
<details><summary>Click to expand</summary>

- `per_device_train_batch_size`: 32
- `num_train_epochs`: 2
- `max_steps`: -1
- `learning_rate`: 5e-05
- `lr_scheduler_type`: linear
- `lr_scheduler_kwargs`: None
- `warmup_steps`: 0
- `optim`: adamw_torch_fused
- `optim_args`: None
- `weight_decay`: 0.0
- `adam_beta1`: 0.9
- `adam_beta2`: 0.999
- `adam_epsilon`: 1e-08
- `optim_target_modules`: None
- `gradient_accumulation_steps`: 1
- `average_tokens_across_devices`: True
- `max_grad_norm`: 1
- `label_smoothing_factor`: 0.0
- `bf16`: False
- `fp16`: False
- `bf16_full_eval`: False
- `fp16_full_eval`: False
- `tf32`: None
- `gradient_checkpointing`: False
- `gradient_checkpointing_kwargs`: None
- `torch_compile`: False
- `torch_compile_backend`: None
- `torch_compile_mode`: None
- `use_liger_kernel`: False
- `liger_kernel_config`: None
- `use_cache`: False
- `neftune_noise_alpha`: None
- `torch_empty_cache_steps`: None
- `auto_find_batch_size`: False
- `log_on_each_node`: True
- `logging_nan_inf_filter`: True
- `include_num_input_tokens_seen`: no
- `log_level`: passive
- `log_level_replica`: warning
- `disable_tqdm`: False
- `project`: huggingface
- `trackio_space_id`: None
- `trackio_bucket_id`: None
- `trackio_static_space_id`: None
- `per_device_eval_batch_size`: 32
- `prediction_loss_only`: True
- `eval_on_start`: False
- `eval_do_concat_batches`: True
- `eval_use_gather_object`: False
- `eval_accumulation_steps`: None
- `include_for_metrics`: []
- `batch_eval_metrics`: False
- `save_only_model`: False
- `save_on_each_node`: False
- `enable_jit_checkpoint`: False
- `push_to_hub`: False
- `hub_private_repo`: None
- `hub_model_id`: None
- `hub_strategy`: every_save
- `hub_always_push`: False
- `hub_revision`: None
- `load_best_model_at_end`: False
- `ignore_data_skip`: False
- `restore_callback_states_from_checkpoint`: False
- `full_determinism`: False
- `seed`: 42
- `data_seed`: None
- `use_cpu`: False
- `accelerator_config`: {'split_batches': False, 'dispatch_batches': None, 'even_batches': True, 'use_seedable_sampler': True, 'non_blocking': False, 'gradient_accumulation_kwargs': None}
- `parallelism_config`: None
- `dataloader_drop_last`: False
- `dataloader_num_workers`: 0
- `dataloader_pin_memory`: True
- `dataloader_persistent_workers`: False
- `dataloader_prefetch_factor`: None
- `remove_unused_columns`: True
- `label_names`: None
- `train_sampling_strategy`: random
- `length_column_name`: length
- `ddp_find_unused_parameters`: None
- `ddp_bucket_cap_mb`: None
- `ddp_broadcast_buffers`: False
- `ddp_static_graph`: None
- `ddp_backend`: None
- `ddp_timeout`: 1800
- `fsdp`: []
- `fsdp_config`: {'min_num_params': 0, 'xla': False, 'xla_fsdp_v2': False, 'xla_fsdp_grad_ckpt': False}
- `deepspeed`: None
- `debug`: []
- `skip_memory_metrics`: True
- `do_predict`: False
- `resume_from_checkpoint`: None
- `warmup_ratio`: None
- `local_rank`: -1
- `prompts`: None
- `batch_sampler`: batch_sampler
- `multi_dataset_batch_sampler`: round_robin
- `router_mapping`: {}
- `learning_rate_mapping`: {}

</details>

### Training Logs
| Epoch | Step | channel_block_holdout-val-sim_spearman_cosine |
|:-----:|:----:|:---------------------------------------------:|
| 1.0   | 25   | 0.6944                                        |


### Training Time
- **Training**: 47.3 seconds

### Framework Versions
- Python: 3.12.10
- Sentence Transformers: 5.4.1
- Transformers: 5.6.0
- PyTorch: 2.11.0+cpu
- Accelerate: 1.13.0
- Datasets: 4.8.4
- Tokenizers: 0.22.2

## Citation

### BibTeX

#### Sentence Transformers
```bibtex
@inproceedings{reimers-2019-sentence-bert,
    title = "Sentence-BERT: Sentence Embeddings using Siamese BERT-Networks",
    author = "Reimers, Nils and Gurevych, Iryna",
    booktitle = "Proceedings of the 2019 Conference on Empirical Methods in Natural Language Processing",
    month = "11",
    year = "2019",
    publisher = "Association for Computational Linguistics",
    url = "https://arxiv.org/abs/1908.10084",
}
```

<!--
## Glossary

*Clearly define terms in order to be accessible across audiences.*
-->

<!--
## Model Card Authors

*Lists the people who create the model card, providing recognition and accountability for the detailed work that goes into its construction.*
-->

<!--
## Model Card Contact

*Provides a way for people who have updates to the Model Card, suggestions, or questions, to contact the Model Card authors.*
-->