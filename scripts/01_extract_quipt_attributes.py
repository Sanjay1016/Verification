from __future__ import annotations

import argparse
from pathlib import Path
from typing import Any

from common import infer_type, infer_unit, normalize_text, parse_xml, setup_logging, sort_rows, strip_namespace, write_csv


"""Pull Quipt XML into a simple CSV: one row per attribute with sample value and guessed type/unit."""


OUTPUT_COLUMNS = ["category", "quipt_code", "quipt_name", "sample_value", "type", "unit"]


def extract_value_text(attribute_node: Any) -> str:
    value_node = None
    for child in attribute_node:
        if strip_namespace(child.tag).lower() == "value":
            value_node = child
            break
    if value_node is None:
        return ""

    fragments: list[str] = []
    for sub in value_node.iter():
        if sub is value_node:
            continue
        if sub.text:
            fragments.append(sub.text)
    if not fragments and value_node.text:
        fragments.append(value_node.text)
    return normalize_text(" ".join(fragments))


def extract_attributes_from_xml(path: Path) -> list[dict[str, str]]:
    root = parse_xml(path)
    category = normalize_text(root.attrib.get("category")) or path.stem.lower()
    rows: list[dict[str, str]] = []
    seen: set[tuple[str, str]] = set()

    for node in root.iter():
        if strip_namespace(node.tag).lower() != "attribute":
            continue

        code = ""
        name = ""
        for child in node:
            child_name = strip_namespace(child.tag).lower()
            if child_name == "code":
                code = normalize_text(child.text)
            elif child_name == "name":
                name = normalize_text(child.text)

        if not code and not name:
            continue

        sample_value = extract_value_text(node)
        if sample_value == "":
            # TODO: Confirm whether empty values should be filtered or retained for specific categories.
            sample_value = ""
        key = (code.upper(), name.lower())
        if key in seen:
            continue
        seen.add(key)

        row = {
            "category": category,
            "quipt_code": code,
            "quipt_name": name,
            "sample_value": sample_value,
            "type": infer_type(sample_value),
            "unit": infer_unit(name, sample_value),
        }
        rows.append(row)

    return rows


def main() -> int:
    parser = argparse.ArgumentParser(description="Extract Quipt attributes into quipt_attributes.csv")
    parser.add_argument(
        "--input-dir",
        type=Path,
        default=Path("data/raw/QuiptData"),
        help="Directory containing Quipt XML files",
    )
    parser.add_argument(
        "--output",
        type=Path,
        default=Path("data/processed/quipt_attributes.csv"),
        help="Output CSV path",
    )
    parser.add_argument("--log-file", type=Path, default=Path("logs/01_extract_quipt_attributes.log"))
    parser.add_argument("--verbose", action="store_true")
    args = parser.parse_args()

    logger = setup_logging(args.log_file, verbose=args.verbose, logger_name="data_prep.quipt")
    if not args.input_dir.exists():
        logger.error("Input directory does not exist: %s", args.input_dir)
        return 1

    all_rows: list[dict[str, str]] = []
    xml_files = sorted(args.input_dir.rglob("*.xml"))
    if not xml_files:
        logger.error("No XML files found in %s", args.input_dir)
        return 1

    for xml_path in xml_files:
        try:
            rows = extract_attributes_from_xml(xml_path)
            all_rows.extend(rows)
            logger.info("Parsed %s rows from %s", len(rows), xml_path)
        except Exception as exc:  # pylint: disable=broad-except
            logger.exception("Failed to parse %s: %s", xml_path, exc)
            return 1

    deterministic = sort_rows(all_rows, ["category", "quipt_code", "quipt_name", "sample_value"])
    write_csv(args.output, deterministic, OUTPUT_COLUMNS)
    logger.info(
        "Wrote %s rows to %s from %s XML files",
        len(deterministic),
        args.output,
        len(xml_files),
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
