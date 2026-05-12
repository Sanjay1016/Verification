from __future__ import annotations

import argparse
import csv
import random
from pathlib import Path
from typing import Any

from common import normalize_text, setup_logging, sort_rows, write_csv


"""Add hard/easy negative examples next to gold pairs so we can train a yes/no matcher."""


OUTPUT_COLUMNS = [
    "left_text",
    "right_text",
    "label",
    "source_category",
    "quipt_code",
    "quipt_name",
    "target_channel",
    "target_category",
    "target_name",
    "negative_type",
]


def read_csv(path: Path) -> list[dict[str, str]]:
    with path.open("r", encoding="utf-8", newline="") as handle:
        return list(csv.DictReader(handle))


def make_left_text(row: dict[str, str], quipt_lookup: dict[tuple[str, str], dict[str, str]]) -> str:
    key = (row["source_category"].lower(), row["quipt_code"].upper())
    quipt_meta = quipt_lookup.get(key, {})
    name = row.get("quipt_name") or quipt_meta.get("quipt_name", "")
    sample_value = quipt_meta.get("sample_value", "")
    inferred_type = quipt_meta.get("type", "")
    notes = normalize_text(row.get("notes", ""))
    notes_part = f" | Notes: {notes}" if notes else ""
    return (
        f"Source: Quipt | Category: {row['source_category']} | Attribute code: {row['quipt_code']} | "
        f"Attribute name: {name} | Sample value: {sample_value} | Type: {inferred_type}{notes_part}"
    )


def make_right_text(row: dict[str, str], target_row: dict[str, str]) -> str:
    return (
        f"Source: {row['target_channel']} | Category: {row['target_category']} | "
        f"Attribute: {target_row.get('target_name', '')} | Required: {target_row.get('required', '')} | "
        f"Type: {target_row.get('type', '')} | Description: {target_row.get('description', '')}"
    )


def pick_samples(candidates: list[dict[str, str]], k: int, rng: random.Random) -> list[dict[str, str]]:
    if len(candidates) <= k:
        return candidates
    return rng.sample(candidates, k=k)


def normalize_category_alias(value: str) -> str:
    text = normalize_text(value).lower()
    if "desktop" in text or text == "179":
        return "desktops"
    if "laptop" in text or text == "177":
        return "laptops"
    if "smartphone" in text or text == "9355" or "cellular_phone" in text:
        return "smartphones"
    if "personal_computer" in text or "notebook_computer" in text:
        return ""
    return text


def main() -> int:
    parser = argparse.ArgumentParser(description="Generate training_pairs.csv with positives and negatives")
    parser.add_argument("--quipt-csv", type=Path, default=Path("data/processed/quipt_attributes.csv"))
    parser.add_argument("--channel-csv", type=Path, default=Path("data/processed/channel_attributes.csv"))
    parser.add_argument("--positive-csv", type=Path, default=Path("data/processed/gold_positive_pairs.csv"))
    parser.add_argument("--output", type=Path, default=Path("data/processed/training_pairs.csv"))
    parser.add_argument(
        "--positive-mapping-kind",
        type=str,
        default="attribute_mapping",
        help="Only use positives with this mapping_kind value",
    )
    parser.add_argument("--hard-negatives-per-positive", type=int, default=2)
    parser.add_argument("--easy-negatives-per-positive", type=int, default=2)
    parser.add_argument("--seed", type=int, default=42)
    parser.add_argument("--log-file", type=Path, default=Path("logs/04_generate_training_pairs.log"))
    parser.add_argument("--verbose", action="store_true")
    args = parser.parse_args()

    logger = setup_logging(args.log_file, verbose=args.verbose, logger_name="data_prep.training_pairs")
    rng = random.Random(args.seed)

    required_inputs = [args.quipt_csv, args.positive_csv]
    for input_path in required_inputs:
        if not input_path.exists():
            logger.error("Missing required input file: %s", input_path)
            return 1

    quipt_rows = read_csv(args.quipt_csv)
    channel_rows = read_csv(args.channel_csv) if args.channel_csv.exists() else []
    positive_rows = read_csv(args.positive_csv)
    filtered_positive_rows = [
        row for row in positive_rows if normalize_text(row.get("mapping_kind", "")) == args.positive_mapping_kind
    ]
    logger.info(
        "Using %s/%s positive rows with mapping_kind=%s",
        len(filtered_positive_rows),
        len(positive_rows),
        args.positive_mapping_kind,
    )
    if not filtered_positive_rows:
        logger.error("No positives available after mapping_kind filter.")
        return 1

    if not channel_rows:
        logger.warning("Channel CSV missing/empty; deriving target pool from filtered positives only.")
        derived_channel_rows: list[dict[str, str]] = []
        seen_targets: set[tuple[str, str, str]] = set()
        for row in filtered_positive_rows:
            key = (
                normalize_text(row.get("target_channel", "")).lower(),
                normalize_text(row.get("target_category", "")).lower(),
                normalize_text(row.get("target_name", "")).lower(),
            )
            if not all(key) or key in seen_targets:
                continue
            seen_targets.add(key)
            derived_channel_rows.append(
                {
                    "channel": normalize_text(row.get("target_channel", "")),
                    "category": normalize_text(row.get("target_category", "")),
                    "target_name": normalize_text(row.get("target_name", "")),
                    "required": "",
                    "type": "",
                    "description": "",
                }
            )
        channel_rows = derived_channel_rows
        logger.info("Derived %s target rows from positives", len(channel_rows))

    quipt_lookup: dict[tuple[str, str], dict[str, str]] = {}
    for row in quipt_rows:
        key = (normalize_text(row.get("category", "")).lower(), normalize_text(row.get("quipt_code", "")).upper())
        quipt_lookup[key] = row

    by_channel_and_category: dict[tuple[str, str], list[dict[str, str]]] = {}
    by_channel: dict[str, list[dict[str, str]]] = {}
    by_channel_and_source_category: dict[tuple[str, str], list[dict[str, str]]] = {}
    for row in channel_rows:
        channel = normalize_text(row.get("channel", ""))
        category = normalize_text(row.get("category", ""))
        by_channel_and_category.setdefault((channel.lower(), category.lower()), []).append(row)
        by_channel.setdefault(channel.lower(), []).append(row)
        source_alias = normalize_category_alias(category)
        if source_alias:
            by_channel_and_source_category.setdefault((channel.lower(), source_alias), []).append(row)

    dataset: list[dict[str, Any]] = []
    seen: set[tuple[str, str, str, str, str]] = set()
    positives_added = 0
    hard_added = 0
    easy_added = 0
    incomplete_positives = 0

    for pos in filtered_positive_rows:
        source_category = normalize_text(pos.get("source_category", ""))
        quipt_code = normalize_text(pos.get("quipt_code", ""))
        target_channel = normalize_text(pos.get("target_channel", ""))
        target_category = normalize_text(pos.get("target_category", ""))
        target_name = normalize_text(pos.get("target_name", ""))

        if not all([source_category, quipt_code, target_channel, target_category, target_name]):
            logger.warning("Skipping incomplete positive row: %s", pos)
            incomplete_positives += 1
            continue

        positive_target = {
            "target_name": target_name,
            "required": "",
            "type": "",
            "description": "",
        }
        for candidate in by_channel_and_category.get((target_channel.lower(), target_category.lower()), []):
            if normalize_text(candidate.get("target_name", "")).lower() == target_name.lower():
                positive_target = candidate
                break

        positive_row = {
            "left_text": make_left_text(pos, quipt_lookup),
            "right_text": make_right_text(pos, positive_target),
            "label": "1",
            "source_category": source_category,
            "quipt_code": quipt_code,
            "quipt_name": normalize_text(pos.get("quipt_name", "")),
            "target_channel": target_channel,
            "target_category": target_category,
            "target_name": target_name,
            "negative_type": "",
        }
        positive_key = (
            positive_row["source_category"].lower(),
            positive_row["quipt_code"].upper(),
            positive_row["target_channel"].lower(),
            positive_row["target_category"].lower(),
            positive_row["target_name"].lower(),
        )
        if positive_key not in seen:
            seen.add(positive_key)
            dataset.append(positive_row)
            positives_added += 1

        category_pool = by_channel_and_category.get((target_channel.lower(), target_category.lower()), [])
        if not category_pool:
            category_pool = by_channel_and_source_category.get((target_channel.lower(), source_category.lower()), [])
        hard_candidates = [
            candidate
            for candidate in category_pool
            if normalize_text(candidate.get("target_name", "")).lower() != target_name.lower()
        ]
        hard_samples = pick_samples(hard_candidates, args.hard_negatives_per_positive, rng)

        broad_pool = by_channel.get(target_channel.lower(), [])
        easy_candidates = [
            candidate
            for candidate in broad_pool
            if normalize_text(candidate.get("category", "")).lower() != target_category.lower()
        ]
        easy_samples = pick_samples(easy_candidates, args.easy_negatives_per_positive, rng)

        for neg_type, samples in [("hard", hard_samples), ("easy", easy_samples)]:
            for target in samples:
                candidate_name = normalize_text(target.get("target_name", ""))
                if not candidate_name:
                    continue

                row = {
                    "left_text": make_left_text(pos, quipt_lookup),
                    "right_text": make_right_text(
                        {
                            "target_channel": target_channel,
                            "target_category": normalize_text(target.get("category", "")),
                        },
                        target,
                    ),
                    "label": "0",
                    "source_category": source_category,
                    "quipt_code": quipt_code,
                    "quipt_name": normalize_text(pos.get("quipt_name", "")),
                    "target_channel": target_channel,
                    "target_category": normalize_text(target.get("category", "")),
                    "target_name": candidate_name,
                    "negative_type": neg_type,
                }
                key = (
                    row["source_category"].lower(),
                    row["quipt_code"].upper(),
                    row["target_channel"].lower(),
                    row["target_category"].lower(),
                    row["target_name"].lower(),
                )
                if key in seen:
                    continue
                seen.add(key)
                dataset.append(row)
                if neg_type == "hard":
                    hard_added += 1
                else:
                    easy_added += 1

    if not dataset:
        logger.error("No training rows generated. Check upstream CSV files.")
        return 1

    deterministic = sort_rows(
        dataset,
        ["label", "source_category", "quipt_code", "target_channel", "target_category", "target_name", "negative_type"],
    )
    write_csv(args.output, deterministic, OUTPUT_COLUMNS)
    logger.info(
        "Wrote %s rows to %s (positives=%s, hard_negatives=%s, easy_negatives=%s, skipped_incomplete=%s)",
        len(deterministic),
        args.output,
        positives_added,
        hard_added,
        easy_added,
        incomplete_positives,
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
