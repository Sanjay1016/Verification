"""
Export sentence-transformers/all-MiniLM-L6-v2 to ONNX for .NET OnnxRuntime:
  inputs:  input_ids [batch, seq], attention_mask [batch, seq] (int64)
  output:   sentence_embedding [batch, 384] (float32, L2-normalized mean pooling)

Also writes vocab.txt next to the model (BERT WordPiece) for Microsoft.ML.Tokenizers.BertTokenizer.

Run from repo root:
  pip install torch transformers onnx
  python tools/ml/export_minilm_embedding_onnx.py --out artifacts/minilm
"""

from __future__ import annotations

import argparse
from pathlib import Path

import torch
import torch.nn as nn
from transformers import AutoModel, AutoTokenizer


class MeanNormPool(nn.Module):
    """Matches sentence-transformers mean pooling + normalize."""

    def __init__(self, base: nn.Module) -> None:
        super().__init__()
        self.base = base

    def forward(self, input_ids: torch.Tensor, attention_mask: torch.Tensor) -> torch.Tensor:
        out = self.base(input_ids=input_ids, attention_mask=attention_mask)
        token_embeddings = out.last_hidden_state
        mask = attention_mask.unsqueeze(-1).expand(token_embeddings.size()).float()
        summed = torch.sum(token_embeddings * mask, dim=1)
        counts = torch.clamp(mask.sum(dim=1), min=1e-9)
        mean = summed / counts
        return torch.nn.functional.normalize(mean, p=2, dim=1)


def main() -> int:
    p = argparse.ArgumentParser()
    p.add_argument("--model-id", default="sentence-transformers/all-MiniLM-L6-v2")
    p.add_argument("--out", type=Path, default=Path("artifacts/minilm"))
    p.add_argument("--max-length", type=int, default=128)
    args = p.parse_args()

    out_dir: Path = args.out
    out_dir.mkdir(parents=True, exist_ok=True)

    tokenizer = AutoTokenizer.from_pretrained(args.model_id)
    # SDPA / flex path can break torch.jit trace; eager attention exports cleanly.
    base = AutoModel.from_pretrained(args.model_id, attn_implementation="eager")
    base.eval()
    wrapped = MeanNormPool(base)
    wrapped.eval()

    dummy = tokenizer(
        ["Source: Quipt | Category: laptops | Attribute code: RAMSIZE"],
        padding="max_length",
        truncation=True,
        max_length=args.max_length,
        return_tensors="pt",
    )
    input_ids = dummy["input_ids"]
    attention_mask = dummy["attention_mask"]

    onnx_path = out_dir / "minilm_embedding.onnx"
    # PyTorch 2+ defaults to dynamo exporter (needs onnxscript); legacy avoids extra deps.
    try:
        torch.onnx.export(
            wrapped,
            (input_ids, attention_mask),
            str(onnx_path),
            input_names=["input_ids", "attention_mask"],
            output_names=["sentence_embedding"],
            dynamic_axes={
                "input_ids": {0: "batch", 1: "seq"},
                "attention_mask": {0: "batch", 1: "seq"},
                "sentence_embedding": {0: "batch"},
            },
            opset_version=14,
            do_constant_folding=True,
            dynamo=False,
        )
    except TypeError:
        torch.onnx.export(
            wrapped,
            (input_ids, attention_mask),
            str(onnx_path),
            input_names=["input_ids", "attention_mask"],
            output_names=["sentence_embedding"],
            dynamic_axes={
                "input_ids": {0: "batch", 1: "seq"},
                "attention_mask": {0: "batch", 1: "seq"},
                "sentence_embedding": {0: "batch"},
            },
            opset_version=14,
            do_constant_folding=True,
        )

    tokenizer.save_pretrained(str(out_dir))
    print(f"Wrote ONNX -> {onnx_path.resolve()}")
    print(f"Wrote tokenizer files -> {out_dir.resolve()}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
