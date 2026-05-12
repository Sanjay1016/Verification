from __future__ import annotations

import argparse
import re
from pathlib import Path
from typing import Any
import xml.etree.ElementTree as ET

from common import normalize_text, parse_xml, setup_logging, sort_rows, strip_namespace, write_csv


"""Read gold mapping XML and write confirmed Quipt↔channel pairs to CSV."""


OUTPUT_COLUMNS = [
    "source_category",
    "quipt_code",
    "quipt_name",
    "target_channel",
    "target_category",
    "target_name",
    "mapping_expression",
    "notes",
    "label",
    "extraction_method",
    "raw_source_node",
    "raw_target_node",
    "raw_xml_snippet",
    "mapping_kind",
]

CATEGORY_KEYS = ["category", "sourcecategory", "quiptcategory"]
TARGET_CATEGORY_KEYS = ["targetcategory", "channelcategory", "marketplacecategory"]
CHANNEL_KEYS = ["channel", "marketplace", "targetchannel"]
SOURCE_CODE_RE = re.compile(r"q:Attribute\s*\[\s*q:Code\s*=\s*['\"]([^'\"]+)['\"]\s*\]")


def pick_value(attributes: dict[str, str], candidates: list[str]) -> str:
    for key in candidates:
        if key in attributes and attributes[key]:
            return attributes[key]
    return ""


def normalize_attr_map(element: Any) -> dict[str, str]:
    attr_map: dict[str, str] = {}
    for key, value in element.attrib.items():
        attr_map[normalize_text(key).lower()] = normalize_text(value)
    return attr_map


def find_child_text(parent: Any, child_tag: str) -> str:
    for child in parent:
        if strip_namespace(child.tag) == child_tag:
            return normalize_text(child.text)
    return ""


def parse_properties(attribute_node: Any) -> dict[str, str]:
    """
    Exact rule:
    - CatalogTemplateRequest.Attribute/Properties/CatalogTemplateRequest.Property
      with child Key and Value nodes defines mapping entries.
    """
    properties: dict[str, str] = {}
    for child in attribute_node:
        if strip_namespace(child.tag) != "Properties":
            continue
        for prop in child:
            if strip_namespace(prop.tag) != "CatalogTemplateRequest.Property":
                continue
            key_text = ""
            value_text = ""
            for prop_child in prop:
                node_name = strip_namespace(prop_child.tag)
                if node_name == "Key":
                    key_text = normalize_text(prop_child.text)
                elif node_name == "Value":
                    value_text = normalize_text(prop_child.text)
            if key_text:
                properties[key_text] = value_text
    return properties


def parse_global_properties(root: Any) -> dict[str, str]:
    result: dict[str, str] = {}
    for child in root:
        if strip_namespace(child.tag) != "Global":
            continue
        for prop in child:
            if strip_namespace(prop.tag) != "CatalogTemplateRequest.Property":
                continue
            key_text = ""
            value_text = ""
            for prop_child in prop:
                node_name = strip_namespace(prop_child.tag)
                if node_name == "Key":
                    key_text = normalize_text(prop_child.text)
                elif node_name == "Value":
                    value_text = normalize_text(prop_child.text)
            if key_text:
                result[key_text] = value_text
    return result


def extract_target_from_value_xml(value_expression: str) -> tuple[str, str]:
    """
    Exact fallback rule for Amazon-style templates:
    - Target is first non-xsl/xml helper tag in Value XML payload.
    """
    if not value_expression:
        return "", ""
    sanitized = value_expression
    # Normalize prefixed tags/attributes so fragment can be parsed without namespace declarations.
    sanitized = re.sub(r"<(/?)([A-Za-z_][\w\-]*):", r"<\1\2_", sanitized)
    sanitized = re.sub(r"\b([A-Za-z_][\w\-]*):([A-Za-z_][\w\-]*)=", r"\1_\2=", sanitized)
    wrapped = f"<root>{sanitized}</root>"
    try:
        fragment = ET.fromstring(wrapped)
    except ET.ParseError:
        return "", ""
    for node in fragment.iter():
        if node is fragment:
            continue
        tag = strip_namespace(node.tag)
        if tag.lower().startswith("xsl_"):
            continue
        if tag.lower() in {"xsl_text", "xsl_value-of", "xsl_variable", "xsl_choose", "xsl_when", "xsl_otherwise"}:
            continue
        return tag, f"value_root_tag:{tag}"
    return "", ""


def extract_source_codes_from_expression(value_expression: str) -> list[str]:
    # Exact signal found in these templates: q:Attribute[q:Code='...'] in XSL XPath.
    matches = SOURCE_CODE_RE.findall(value_expression or "")
    unique: list[str] = []
    seen: set[str] = set()
    for code in matches:
        normalized = normalize_text(code)
        if normalized and normalized not in seen:
            seen.add(normalized)
            unique.append(normalized)
    return unique


def infer_source_category(path: Path) -> str:
    lower = path.stem.lower()
    if "desktop" in lower:
        return "desktops"
    if "laptop" in lower:
        return "laptops"
    if "smart" in lower:
        return "smartphones"
    return ""


def short_snippet(text: str, length: int = 280) -> str:
    normalized = normalize_text(text)
    if len(normalized) <= length:
        return normalized
    return normalized[: length - 3] + "..."


def classify_mapping_kind(
    quipt_code: str,
    mapping_expression: str,
    extraction_method: str,
    uncertain_reasons: list[str],
) -> str:
    if uncertain_reasons or extraction_method == "fallback_unresolved_target":
        return "uncertain_mapping"
    if quipt_code:
        return "attribute_mapping"

    expr = mapping_expression or ""
    has_quipt_attr_ref = "q:Catalog/q:Attributes/q:Attribute[q:Code=" in expr
    has_quipt_non_attr_ref = "q:Catalog/" in expr or "q:Condition/" in expr or "q:Brand/" in expr or "q:CountryOfOrigin/" in expr
    has_xsl_value = "<xsl:value-of" in expr

    if has_quipt_non_attr_ref or has_xsl_value or has_quipt_attr_ref:
        return "derived_mapping"
    return "constant_mapping"


def infer_channel_from_path(path: Path) -> str:
    lowered = str(path).lower()
    if "amazon" in lowered:
        return "Amazon"
    if "ebay" in lowered:
        return "eBay"
    return ""


def extract_mappings_from_file(path: Path) -> list[dict[str, str]]:
    root = parse_xml(path)
    rows: list[dict[str, str]] = []
    fallback_channel = infer_channel_from_path(path)
    source_category_from_file = infer_source_category(path)
    global_props = parse_global_properties(root)

    default_channel = fallback_channel
    default_source_category = source_category_from_file
    default_target_category = (
        normalize_text(global_props.get("CategoryId"))
        or normalize_text(global_props.get("ProductType"))
        or normalize_text(global_props.get("ItemType"))
    )

    exact_count = 0
    fallback_count = 0
    uncertain_count = 0

    for element in root.iter():
        tag = strip_namespace(element.tag).lower()
        if tag != "catalogtemplaterequest.attribute":
            continue
        properties = parse_properties(element)
        raw_name = normalize_text(properties.get("Name"))
        value_expression = normalize_text(properties.get("Value"))
        attribute_type = find_child_text(element, "Type")
        if not value_expression and not raw_name:
            continue

        extraction_method = ""
        uncertain_reasons: list[str] = []

        # Exact rule 1 (eBay templates): Name property is explicit target attribute.
        target_name = raw_name
        raw_target_node = "property:Name"
        if target_name:
            extraction_method = "exact_property_name"
        else:
            # Exact rule 2 (Amazon templates): target is the first concrete root tag in Property[Key='Value'] payload XML.
            target_name, target_method = extract_target_from_value_xml(value_expression)
            raw_target_node = target_method or "none"
            extraction_method = "exact_value_root_tag" if target_name else "fallback_unresolved_target"
            if extraction_method.startswith("fallback"):
                fallback_count += 1
            else:
                exact_count += 1

        source_codes = extract_source_codes_from_expression(value_expression)
        has_source_code_signal = bool(source_codes)
        if not source_codes:
            source_codes = [""]

        source_category = default_source_category
        target_category = default_target_category
        target_channel = default_channel

        if not target_channel:
            uncertain_reasons.append("missing_channel")
        if not source_category:
            uncertain_reasons.append("missing_source_category")
        if not target_category:
            uncertain_reasons.append("missing_target_category")
        if not target_name:
            uncertain_reasons.append("missing_target_name")
        if not value_expression:
            uncertain_reasons.append("missing_value_expression")

        if extraction_method == "exact_property_name":
            exact_count += 1

        for source_code in source_codes:
            normalized_source_code = normalize_text(source_code)
            mapping_kind = classify_mapping_kind(
                quipt_code=normalized_source_code,
                mapping_expression=value_expression,
                extraction_method=extraction_method,
                uncertain_reasons=uncertain_reasons,
            )
            notes_parts = [
                f"extracted_from={path.name}",
                f"attribute_type={attribute_type or 'unknown'}",
                f"source_code_signal={'present' if has_source_code_signal else 'absent'}",
            ]
            if uncertain_reasons:
                notes_parts.append(f"uncertain={','.join(sorted(set(uncertain_reasons)))}")
                uncertain_count += 1

            rows.append(
                {
                    "source_category": source_category,
                    "quipt_code": normalized_source_code,
                    "quipt_name": "",
                    "target_channel": target_channel,
                    "target_category": target_category,
                    "target_name": normalize_text(target_name),
                    "mapping_expression": value_expression,
                    "notes": "; ".join(notes_parts),
                    "label": "1",
                    "extraction_method": extraction_method,
                    "raw_source_node": "xpath:q:Attribute[q:Code='...']",
                    "raw_target_node": raw_target_node,
                    "raw_xml_snippet": short_snippet(value_expression),
                    "mapping_kind": mapping_kind,
                }
            )
    return rows, exact_count, fallback_count, uncertain_count


def main() -> int:
    parser = argparse.ArgumentParser(description="Extract gold positive mappings from builder XML files")
    parser.add_argument(
        "--amazon-builder-dir",
        type=Path,
        default=Path("data/raw/QuiptToAmazonTemplates"),
    )
    parser.add_argument(
        "--ebay-builder-dir",
        type=Path,
        default=Path("data/raw/QuiptToEbayTemplates"),
    )
    parser.add_argument("--output", type=Path, default=Path("data/processed/gold_positive_pairs.csv"))
    parser.add_argument("--log-file", type=Path, default=Path("logs/03_extract_gold_positive_pairs.log"))
    parser.add_argument("--verbose", action="store_true")
    args = parser.parse_args()

    logger = setup_logging(args.log_file, verbose=args.verbose, logger_name="data_prep.gold")

    builder_dirs = [args.amazon_builder_dir, args.ebay_builder_dir]
    xml_files: list[Path] = []
    for folder in builder_dirs:
        if not folder.exists():
            logger.warning("Directory not found (skipping): %s", folder)
            continue
        xml_files.extend(sorted(folder.rglob("*.xml")))

    if not xml_files:
        logger.error("No builder XML files found.")
        return 1

    rows: list[dict[str, str]] = []
    files_with_zero_rows = 0
    exact_total = 0
    fallback_total = 0
    uncertain_total = 0
    for path in xml_files:
        try:
            parsed, exact_count, fallback_count, uncertain_count = extract_mappings_from_file(path)
            rows.extend(parsed)
            exact_total += exact_count
            fallback_total += fallback_count
            uncertain_total += uncertain_count
            if not parsed:
                files_with_zero_rows += 1
            logger.info(
                "Parsed %s rows from %s (exact=%s, fallback=%s, uncertain=%s)",
                len(parsed),
                path,
                exact_count,
                fallback_count,
                uncertain_count,
            )
        except Exception as exc:  # pylint: disable=broad-except
            logger.exception("Failed to parse %s: %s", path, exc)
            return 1

    deduped: list[dict[str, str]] = []
    seen: set[tuple[str, str, str, str, str, str]] = set()
    for row in rows:
        key = (
            row["source_category"].lower(),
            row["quipt_code"].lower(),
            row["target_channel"].lower(),
            row["target_category"].lower(),
            row["target_name"].lower(),
            row["mapping_expression"].lower(),
        )
        if key in seen:
            continue
        seen.add(key)
        deduped.append(row)

    if not deduped:
        logger.error("No positive pairs extracted. Verify XML schema and update parser TODOs.")
        return 1

    deterministic = sort_rows(
        deduped,
        ["target_channel", "source_category", "quipt_code", "target_category", "target_name", "mapping_expression"],
    )
    write_csv(args.output, deterministic, OUTPUT_COLUMNS)
    logger.info(
        "Wrote %s rows to %s (xml_files=%s, files_with_zero_rows=%s)",
        len(deterministic),
        args.output,
        len(xml_files),
        files_with_zero_rows,
    )
    logger.info(
        "Extraction totals: exact=%s, fallback=%s, uncertain=%s",
        exact_total,
        fallback_total,
        uncertain_total,
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
