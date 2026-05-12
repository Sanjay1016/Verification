---
tags:
- sentence-transformers
- sentence-similarity
- feature-extraction
- generated_from_trainer
- dataset_size:713
- loss:CosineSimilarityLoss
base_model: sentence-transformers/all-MiniLM-L6-v2
widget:
- source_sentence: 'Source: Quipt | Category: laptops | Attribute code: CPUSPEED |
    Attribute name: Processor Speed (GHz) | Sample value: 1.6 | Type: number | Notes:
    extracted_from=CatalogExportTransform.Laptops.xml; attribute_type=Default; source_code_signal=present'
  sentences:
  - 'Source: eBay | Category: smartphones | Attribute: Chipset Model | Required: false
    | Type: STRING | Description: FREE_TEXT'
  - 'Source: eBay | Category: laptops | Attribute: Processor | Required: true | Type:
    STRING | Description: FREE_TEXT'
  - 'Source: Amazon | Category: laptops | Attribute: video_output | Required: false
    | Type: string | Description: Provide the type of video connection supported by
    the product to connect it with a display device.'
- source_sentence: 'Source: Quipt | Category: desktops | Attribute code: GENERICCOLOR
    | Attribute name: Color - Generic | Sample value: Black | Type: string | Notes:
    extracted_from=CatalogExportTransform.Desktops.xml; attribute_type=Default; source_code_signal=present'
  sentences:
  - 'Source: eBay | Category: 179 | Attribute: Color | Required:  | Type:  | Description: '
  - 'Source: Amazon | Category: desktops | Attribute: speaker_type | Required: false
    | Type: string | Description: Provide the type of speakers the item uses for audio
    output, the components that produce sound from electrical signals.'
  - 'Source: Amazon | Category: desktops | Attribute: smart_home_compatibility | Required:
    false | Type: string | Description: Provide whether the item can be controlled
    through mobile apps or voice commands as part of smart home functionality.'
- source_sentence: 'Source: Quipt | Category: desktops | Attribute code: HDTYPE |
    Attribute name: Hard Drive Interface | Sample value: PCIe NVMe | Type: string
    | Notes: extracted_from=CatalogExportTransform.Desktops.xml; attribute_type=Default;
    source_code_signal=present'
  sentences:
  - 'Source: eBay | Category: laptops | Attribute: Release Year | Required: false
    | Type: STRING | Description: FREE_TEXT'
  - 'Source: Amazon | Category: desktops | Attribute: plug | Required: false | Type:
    object_array | Description: The attribute indicates Plug of the product'
  - 'Source: eBay | Category: 177 | Attribute: Connectivity | Required:  | Type:  |
    Description: '
- source_sentence: 'Source: Quipt | Category: desktops | Attribute code: TOTAL35EXTBAY
    | Attribute name: Total 3.5" External Bays | Sample value: 0 | Type: integer |
    Notes: extracted_from=CatalogExportTransform.Desktops.xml; attribute_type=Default;
    source_code_signal=present'
  sentences:
  - 'Source: Amazon | Category: desktops | Attribute: condition_note | Required: false
    | Type: string | Description: Descriptive text explaining the actual condition
    of the item.'
  - 'Source: eBay | Category: desktops | Attribute: Model | Required: false | Type:
    STRING | Description: FREE_TEXT'
  - 'Source: eBay | Category: desktops | Attribute: Graphics Processing Type | Required:
    false | Type: STRING | Description: FREE_TEXT'
- source_sentence: 'Source: Quipt | Category: desktops | Attribute code: ITEMDIMS
    | Attribute name: Item Dimensions - H x W x D (IN) | Sample value: 7 x 1.5 x 7.2
    | Type: string | Notes: extracted_from=CatalogExportTransform.Desktops.xml; attribute_type=Default;
    source_code_signal=present'
  sentences:
  - 'Source: eBay | Category: laptops | Attribute: Connectivity | Required: false
    | Type: STRING | Description: FREE_TEXT'
  - 'Source: eBay | Category: desktops | Attribute: Model | Required: false | Type:
    STRING | Description: FREE_TEXT'
  - 'Source: eBay | Category: laptops | Attribute: Item Width | Required: false |
    Type: STRING | Description: FREE_TEXT'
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
      name: category holdout val sim
      type: category_holdout-val-sim
    metrics:
    - type: pearson_cosine
      value: 0.9373120695736852
      name: Pearson Cosine
    - type: spearman_cosine
      value: 0.6964446936172358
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
    'Source: eBay | Category: desktops | Attribute: Model | Required: false | Type: STRING | Description: FREE_TEXT',
    'Source: eBay | Category: laptops | Attribute: Item Width | Required: false | Type: STRING | Description: FREE_TEXT',
]
embeddings = model.encode(sentences)
print(embeddings.shape)
# [3, 384]

# Get the similarity scores for the embeddings
similarities = model.similarity(embeddings, embeddings)
print(similarities)
# tensor([[ 1.0000, -0.0295,  0.1760],
#         [-0.0295,  1.0000,  0.8060],
#         [ 0.1760,  0.8060,  1.0000]])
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

* Dataset: `category_holdout-val-sim`
* Evaluated with [<code>EmbeddingSimilarityEvaluator</code>](https://sbert.net/docs/package_reference/sentence_transformer/evaluation.html#sentence_transformers.sentence_transformer.evaluation.EmbeddingSimilarityEvaluator)

| Metric              | Value      |
|:--------------------|:-----------|
| pearson_cosine      | 0.9373     |
| **spearman_cosine** | **0.6964** |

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

* Size: 713 training samples
* Columns: <code>sentence_0</code>, <code>sentence_1</code>, and <code>label</code>
* Approximate statistics based on the first 713 samples:
  |         | sentence_0                                                                         | sentence_1                                                                         | label                                                         |
  |:--------|:-----------------------------------------------------------------------------------|:-----------------------------------------------------------------------------------|:--------------------------------------------------------------|
  | type    | string                                                                             | string                                                                             | float                                                         |
  | details | <ul><li>min: 62 tokens</li><li>mean: 68.56 tokens</li><li>max: 82 tokens</li></ul> | <ul><li>min: 23 tokens</li><li>mean: 35.42 tokens</li><li>max: 80 tokens</li></ul> | <ul><li>min: 0.0</li><li>mean: 0.2</li><li>max: 1.0</li></ul> |
* Samples:
  | sentence_0                                                                                                                                                                                                                                                                             | sentence_1                                                                                                                                                                                                                                   | label            |
  |:---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|:---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|:-----------------|
  | <code>Source: Quipt \| Category: laptops \| Attribute code: RELEASEYEAR \| Attribute name: Release Year \| Sample value: 2020 \| Type: integer \| Notes: extracted_from=CatalogExportTransform.Laptops.xml; attribute_type=Default; source_code_signal=present</code>                  | <code>Source: eBay \| Category: laptops \| Attribute: Series \| Required: false \| Type: STRING \| Description: FREE_TEXT</code>                                                                                                             | <code>0.0</code> |
  | <code>Source: Quipt \| Category: laptops \| Attribute code: DESKTOPOS \| Attribute name: Operating System \| Sample value: Microsoft Windows 11 \| Type: string \| Notes: extracted_from=CatalogExportTransform.Laptops.xml; attribute_type=Default; source_code_signal=present</code> | <code>Source: Amazon \| Category: laptops \| Attribute: control_method \| Required: false \| Type: string \| Description: Provide the way you operate the item, like using an app or physical controls, to access its main functions.</code> | <code>0.0</code> |
  | <code>Source: Quipt \| Category: laptops \| Attribute code: USBPWR \| Attribute name: Total USB 3.0 Ports \| Sample value: 3 \| Type: integer \| Notes: extracted_from=CatalogExportTransform.Laptops.xml; attribute_type=Default; source_code_signal=present</code>                   | <code>Source: eBay \| Category: laptops \| Attribute: Maximum Resolution \| Required: false \| Type: STRING \| Description: FREE_TEXT</code>                                                                                                 | <code>0.0</code> |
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
| Epoch | Step | category_holdout-val-sim_spearman_cosine |
|:-----:|:----:|:----------------------------------------:|
| 1.0   | 23   | 0.6964                                   |


### Training Time
- **Training**: 40.5 seconds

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