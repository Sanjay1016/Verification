from __future__ import annotations

import csv
import json
import logging
import re
import sys
from pathlib import Path
from typing import Any, Iterable
import xml.etree.ElementTree as ET


# Small shared helpers for the data prep scripts: logging, CSV/JSON, XML, simple type guesses.
LOGGER_NAME = "data_prep"


def setup_logging(log_path: Path, verbose: bool = False, logger_name: str = LOGGER_NAME) -> logging.Logger:
    log_path.parent.mkdir(parents=True, exist_ok=True)
    logger = logging.getLogger(logger_name)
    logger.setLevel(logging.DEBUG if verbose else logging.INFO)
    logger.handlers.clear()

    # One format for file and console; verbose turns up detail on the console.
    formatter = logging.Formatter("%(asctime)s [%(levelname)s] %(message)s")

    file_handler = logging.FileHandler(log_path, encoding="utf-8")
    file_handler.setFormatter(formatter)
    file_handler.setLevel(logging.DEBUG)
    logger.addHandler(file_handler)

    stream_handler = logging.StreamHandler()
    stream_handler.setFormatter(formatter)
    stream_handler.setLevel(logging.DEBUG if verbose else logging.INFO)
    logger.addHandler(stream_handler)
    return logger


def write_csv(output_path: Path, rows: Iterable[dict[str, Any]], fieldnames: list[str]) -> None:
    # Write columns in a fixed order; blank string if a row is missing a key.
    output_path.parent.mkdir(parents=True, exist_ok=True)
    with output_path.open("w", newline="", encoding="utf-8") as handle:
        writer = csv.DictWriter(handle, fieldnames=fieldnames)
        writer.writeheader()
        for row in rows:
            writer.writerow({key: row.get(key, "") for key in fieldnames})


def sort_rows(rows: list[dict[str, Any]], keys: list[str]) -> list[dict[str, Any]]:
    # Sort so the same data always prints in the same order (easier diffs).
    def sort_key(row: dict[str, Any]) -> tuple[str, ...]:
        return tuple(normalize_text(row.get(key, "")).lower() for key in keys)

    return sorted(rows, key=sort_key)


def read_json(path: Path) -> Any:
    with path.open("r", encoding="utf-8") as handle:
        return json.load(handle)


def load_json_files(folder: Path) -> list[tuple[Path, Any]]:
    # Load every .json under the folder; stop with a clear error if one file is broken.
    payloads: list[tuple[Path, Any]] = []
    if not folder.exists():
        return payloads
    for path in sorted(folder.rglob("*.json")):
        try:
            payloads.append((path, read_json(path)))
        except json.JSONDecodeError as exc:
            raise ValueError(f"Invalid JSON in {path}: {exc}") from exc
    return payloads


def parse_xml(path: Path) -> ET.Element:
    # Parse XML or raise a simple error that names the bad file.
    try:
        tree = ET.parse(path)
    except ET.ParseError as exc:
        raise ValueError(f"Invalid XML in {path}: {exc}") from exc
    return tree.getroot()


def strip_namespace(tag: str) -> str:
    # Strip XML namespace braces so we can compare tag names simply.
    if "}" in tag:
        return tag.split("}", 1)[1]
    return tag


def infer_type(value: str) -> str:
    # Guess string / number / true-false from a sample cell.
    if value is None:
        return "unknown"
    normalized = value.strip()
    if not normalized:
        return "unknown"
    if normalized.lower() in {"true", "false"}:
        return "boolean"
    if re.fullmatch(r"[-+]?\d+", normalized):
        return "integer"
    if re.fullmatch(r"[-+]?\d+\.\d+", normalized):
        return "number"
    return "string"


def infer_unit(name: str, sample_value: str) -> str:
    # Look for common units (GB, inches, etc.) in the name or sample text.
    text = f"{name or ''} {sample_value or ''}".lower()
    unit_patterns: list[tuple[str, str]] = [
        (r"\bgb\b", "GB"),
        (r"\btb\b", "TB"),
        (r"\binch(es)?\b|\"", "inches"),
        (r"\bmah\b", "mAh"),
        (r"\bwatt(s)?\b|\bw\b", "W"),
        (r"\bkg\b", "kg"),
        (r"\blb(s)?\b", "lb"),
        (r"\bhz\b", "Hz"),
        (r"\bmhz\b", "MHz"),
        (r"\bghz\b", "GHz"),
    ]
    for pattern, unit in unit_patterns:
        if re.search(pattern, text):
            return unit
    return ""


def normalize_text(value: Any) -> str:
    # Squash extra spaces so "same" text compares the same.
    if value is None:
        return ""
    return re.sub(r"\s+", " ", str(value)).strip()


def fail(message: str, code: int = 1) -> int:
    # Print to stderr and return a non-zero exit code for CLI scripts.
    print(message, file=sys.stderr)
    return code
