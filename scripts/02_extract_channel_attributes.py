from __future__ import annotations

import argparse
import json
from pathlib import Path
from typing import Any

from common import normalize_text, setup_logging, sort_rows, write_csv


"""Turn channel taxonomy JSON into a CSV with one row per shop attribute."""


OUTPUT_COLUMNS = [
    "channel",
    "category",
    "target_name",
    "description",
    "required",
    "type",
    "unit",
    "enum_values",
]


def as_bool_text(value: Any) -> str:
    if isinstance(value, bool):
        return "true" if value else "false"
    if value is None:
        return ""
    return str(value).strip().lower()


def read_json_loose(path: Path) -> Any:
    return json.loads(path.read_text(encoding="utf-8"), strict=False)


def category_from_filename(path: Path) -> str:
    name = path.stem.lower()
    if "desktop" in name:
        return "desktops"
    if "laptop" in name:
        return "laptops"
    if "smartphone" in name:
        return "smartphones"
    return path.stem


def collect_enum_literals(schema: Any) -> list[str]:
    values: list[str] = []
    if isinstance(schema, dict):
        enum_values = schema.get("enum")
        if isinstance(enum_values, list):
            values.extend(normalize_text(v) for v in enum_values if normalize_text(v))
        for key in ["anyOf", "oneOf", "allOf"]:
            options = schema.get(key)
            if isinstance(options, list):
                for option in options:
                    if isinstance(option, dict):
                        if "const" in option:
                            const_val = normalize_text(option.get("const"))
                            if const_val:
                                values.append(const_val)
                        values.extend(collect_enum_literals(option))
        for nested in schema.values():
            if isinstance(nested, (dict, list)):
                values.extend(collect_enum_literals(nested))
    elif isinstance(schema, list):
        for item in schema:
            values.extend(collect_enum_literals(item))

    deduped: list[str] = []
    seen: set[str] = set()
    for value in values:
        key = value.lower()
        if key in seen:
            continue
        seen.add(key)
        deduped.append(value)
    return deduped


def extract_amazon_type_unit(schema: dict[str, Any]) -> tuple[str, str]:
    inferred_type = normalize_text(schema.get("type"))
    unit_text = ""
    items = schema.get("items")
    if isinstance(items, dict):
        item_props = items.get("properties")
        if isinstance(item_props, dict):
            value_schema = item_props.get("value")
            if isinstance(value_schema, dict):
                inferred_type = normalize_text(value_schema.get("type") or inferred_type)
            unit_schema = item_props.get("unit")
            if isinstance(unit_schema, dict):
                units = collect_enum_literals(unit_schema)
                unit_text = "|".join(units)
    if inferred_type == "array":
        inferred_type = "object_array"
    return inferred_type, unit_text


def parse_amazon_taxonomy(payload: dict[str, Any], path: Path) -> tuple[list[dict[str, str]], int]:
    rows: list[dict[str, str]] = []
    fallback_rows = 0
    category = category_from_filename(path)
    required_fields = set(payload.get("required", [])) if isinstance(payload.get("required"), list) else set()
    properties = payload.get("properties")
    if not isinstance(properties, dict):
        return rows, fallback_rows

    for target_name, schema in properties.items():
        if not isinstance(schema, dict):
            continue
        inferred_type, unit_text = extract_amazon_type_unit(schema)
        enum_values = collect_enum_literals(schema)
        if not inferred_type:
            inferred_type = "unknown"
            fallback_rows += 1
        rows.append(
            {
                "channel": "Amazon",
                "category": category,
                "target_name": normalize_text(target_name),
                "description": normalize_text(schema.get("description") or schema.get("title")),
                "required": as_bool_text(target_name in required_fields),
                "type": inferred_type,
                "unit": unit_text,
                "enum_values": "|".join(enum_values),
            }
        )
    return rows, fallback_rows


def parse_ebay_taxonomy(payload: dict[str, Any], path: Path) -> tuple[list[dict[str, str]], int]:
    rows: list[dict[str, str]] = []
    fallback_rows = 0
    category = category_from_filename(path)

    aspects = payload.get("aspects")
    if isinstance(aspects, list):
        for aspect in aspects:
            if not isinstance(aspect, dict):
                continue
            constraint = aspect.get("aspectConstraint", {})
            values = aspect.get("aspectValues", [])
            enum_values = []
            if isinstance(values, list):
                enum_values = [normalize_text(item.get("localizedValue")) for item in values if isinstance(item, dict)]
                enum_values = [value for value in enum_values if value]
            data_type = ""
            required = ""
            if isinstance(constraint, dict):
                data_type = normalize_text(constraint.get("aspectDataType"))
                required = as_bool_text(constraint.get("aspectRequired"))
            if not data_type:
                data_type = "string"
                fallback_rows += 1
            rows.append(
                {
                    "channel": "eBay",
                    "category": category,
                    "target_name": normalize_text(aspect.get("localizedAspectName")),
                    "description": normalize_text(constraint.get("aspectMode") if isinstance(constraint, dict) else ""),
                    "required": required,
                    "type": data_type,
                    "unit": "",
                    "enum_values": "|".join(enum_values),
                }
            )

    condition_policies = payload.get("itemConditionPolicies")
    if isinstance(condition_policies, list) and condition_policies:
        required = as_bool_text(condition_policies[0].get("itemConditionRequired"))
        item_conditions = condition_policies[0].get("itemConditions", [])
        condition_ids = []
        if isinstance(item_conditions, list):
            for item in item_conditions:
                if isinstance(item, dict):
                    condition_id = normalize_text(item.get("conditionId"))
                    if condition_id:
                        condition_ids.append(condition_id)
        if condition_ids:
            rows.append(
                {
                    "channel": "eBay",
                    "category": category,
                    "target_name": "Condition",
                    "description": "eBay item condition policy",
                    "required": required,
                    "type": "integer",
                    "unit": "",
                    "enum_values": "|".join(condition_ids),
                }
            )
    return rows, fallback_rows


def main() -> int:
    parser = argparse.ArgumentParser(description="Extract channel taxonomy attributes into channel_attributes.csv")
    parser.add_argument("--amazon-dir", type=Path, default=Path("data/raw/AmazonTaxonomy"))
    parser.add_argument("--ebay-dir", type=Path, default=Path("data/raw/eBayTaxonomy"))
    parser.add_argument("--output", type=Path, default=Path("data/processed/channel_attributes.csv"))
    parser.add_argument("--log-file", type=Path, default=Path("logs/02_extract_channel_attributes.log"))
    parser.add_argument("--verbose", action="store_true")
    args = parser.parse_args()

    logger = setup_logging(args.log_file, verbose=args.verbose, logger_name="data_prep.channel")
    all_rows: list[dict[str, str]] = []
    files_seen = 0
    files_with_rows = 0
    skipped_files = 0
    fallback_rows_total = 0

    for channel, folder in [("Amazon", args.amazon_dir), ("eBay", args.ebay_dir)]:
        if not folder.exists():
            logger.warning("Directory not found (skipping): %s", folder)
            continue
        for path in sorted(folder.rglob("*.json")):
            files_seen += 1
            try:
                payload = read_json_loose(path)
            except Exception as exc:  # pylint: disable=broad-except
                logger.warning("Skipping invalid JSON file %s: %s", path, exc)
                skipped_files += 1
                continue

            rows: list[dict[str, str]] = []
            fallback_rows = 0
            if channel == "Amazon" and isinstance(payload, dict):
                rows, fallback_rows = parse_amazon_taxonomy(payload, path)
            elif channel == "eBay" and isinstance(payload, dict):
                rows, fallback_rows = parse_ebay_taxonomy(payload, path)
            else:
                logger.warning("Unsupported JSON root for %s taxonomy file: %s", channel, path)
                skipped_files += 1
                continue

            if rows:
                files_with_rows += 1
            else:
                skipped_files += 1
                logger.warning("No rows extracted from file: %s", path)
            all_rows.extend(rows)
            fallback_rows_total += fallback_rows
            logger.info("Parsed %s rows from %s (fallback_rows=%s)", len(rows), path, fallback_rows)

    if not all_rows:
        logger.error("No channel attributes parsed. Check your input taxonomy JSON structure.")
        return 1

    deduped: list[dict[str, str]] = []
    seen: set[tuple[str, str, str]] = set()
    for row in all_rows:
        key = (row["channel"].lower(), row["category"].lower(), row["target_name"].lower())
        if key in seen:
            continue
        seen.add(key)
        deduped.append(row)

    deterministic = sort_rows(deduped, ["channel", "category", "target_name", "type"])
    write_csv(args.output, deterministic, OUTPUT_COLUMNS)
    logger.info(
        "Wrote %s rows to %s (json_files_seen=%s, taxonomy_files=%s, skipped_files=%s, fallback_rows=%s)",
        len(deterministic),
        args.output,
        files_seen,
        files_with_rows,
        skipped_files,
        fallback_rows_total,
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
