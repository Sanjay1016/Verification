"""
Build demo Quipt specs, channel specs, gold mapping files, and catalog_profiles.json
from processed CSVs (quipt_attributes, channel_attributes, gold_positive_pairs.v2).

Run from repo root:
  python scripts/05_build_catalog_demo_assets.py
"""
from __future__ import annotations

import csv
import json
import re
from collections import defaultdict
from pathlib import Path


def repo_root() -> Path:
    here = Path(__file__).resolve().parent.parent
    return here


def norm_target_category(raw: str) -> str:
    s = (raw or "").strip()
    if "<xsl:text>" in s:
        m = re.search(r"<xsl:text>([^<]+)</xsl:text>", s)
        return m.group(1).strip() if m else s
    return s


def norm_channel_key(ch: str) -> str:
    return (ch or "").strip().lower()


def norm_key(name: str) -> str:
    return (
        (name or "")
        .strip()
        .replace(" ", "_")
        .replace("-", "_")
    )


def map_quipt_type(t: str) -> str:
    x = (t or "").lower()
    if x in ("integer", "int", "number", "float", "double"):
        return "number"
    if x in ("boolean", "bool"):
        return "bool"
    return "string"


def map_channel_type(t: str) -> str:
    x = (t or "").upper()
    if "INT" in x or "NUMBER" in x or "FLOAT" in x:
        return "number"
    if "BOOL" in x:
        return "bool"
    return "string"


PROFILES = [
    {
        "profileKey": "desktops_amazon",
        "sourceCategoryKey": "desktops",
        "quiptSpecId": "desktop-pcs",
        "quiptSpecName": "Desktop Computers",
        "channel": "Amazon",
        "channelCategoryKey": "desktops",
        "channelSpecId": "PERSONAL_COMPUTER",
        "channelSpecName": "Amazon Personal Computer",
        "targetCategoryFilter": "PERSONAL_COMPUTER",
        "sampleXmlRelativePath": "data/raw/QuiptData/Desktops.xml",
        "notes": [],
    },
    {
        "profileKey": "desktops_ebay",
        "sourceCategoryKey": "desktops",
        "quiptSpecId": "desktop-pcs",
        "quiptSpecName": "Desktop Computers",
        "channel": "eBay",
        "channelCategoryKey": "desktops",
        "channelSpecId": "179",
        "channelSpecName": "eBay Desktop Computers (category 179)",
        "targetCategoryFilter": "179",
        "sampleXmlRelativePath": "data/raw/QuiptData/Desktops.xml",
        "notes": [],
    },
    {
        "profileKey": "laptops_amazon",
        "sourceCategoryKey": "laptops",
        "quiptSpecId": "laptop-pcs",
        "quiptSpecName": "Laptop Computers",
        "channel": "Amazon",
        "channelCategoryKey": "laptops",
        "channelSpecId": "NOTEBOOK_COMPUTER",
        "channelSpecName": "Amazon Notebook Computer",
        "targetCategoryFilter": "NOTEBOOK_COMPUTER",
        "sampleXmlRelativePath": "data/raw/QuiptData/Laptops.xml",
        "notes": [],
    },
    {
        "profileKey": "laptops_ebay",
        "sourceCategoryKey": "laptops",
        "quiptSpecId": "laptop-pcs",
        "quiptSpecName": "Laptop Computers",
        "channel": "eBay",
        "channelCategoryKey": "laptops",
        "channelSpecId": "177",
        "channelSpecName": "eBay PC Laptops & Netbooks (category 177)",
        "targetCategoryFilter": "177",
        "sampleXmlRelativePath": "data/raw/QuiptData/Laptops.xml",
        "notes": [],
    },
    {
        "profileKey": "smartphones_amazon",
        "sourceCategoryKey": "smartphones",
        "quiptSpecId": "smartphones",
        "quiptSpecName": "Smartphones",
        "channel": "Amazon",
        "channelCategoryKey": "smartphones",
        "channelSpecId": "CELLULAR_PHONE",
        "channelSpecName": "Amazon Cellular Phone",
        "targetCategoryFilter": "CELLULAR_PHONE",
        "sampleXmlRelativePath": "data/raw/QuiptData/Smartphones.xml",
        "notes": [
            "Smartphone sample XML in QuiptData may share structure with other categories; "
            "inspect AltTitle/attribute codes for plausibility before trusting XPath diagnostics.",
        ],
    },
    {
        "profileKey": "smartphones_ebay",
        "sourceCategoryKey": "smartphones",
        "quiptSpecId": "smartphones",
        "quiptSpecName": "Smartphones",
        "channel": "eBay",
        "channelCategoryKey": "smartphones",
        "channelSpecId": "9355",
        "channelSpecName": "eBay Cell Phones & Smartphones (category 9355)",
        "targetCategoryFilter": "9355",
        "sampleXmlRelativePath": "data/raw/QuiptData/Smartphones.xml",
        "notes": [
            "Smartphone sample XML in QuiptData may share structure with other categories; "
            "inspect AltTitle/attribute codes for plausibility before trusting XPath diagnostics.",
        ],
    },
]


def load_quipt_by_category(root: Path) -> dict[str, list[dict]]:
    path = root / "data" / "processed" / "quipt_attributes.csv"
    by_cat: dict[str, list[dict]] = defaultdict(list)
    with path.open(encoding="utf-8", newline="") as f:
        for row in csv.DictReader(f):
            cat = (row.get("category") or "").strip().lower()
            if not cat:
                continue
            code = (row.get("quipt_code") or "").strip()
            if not code:
                continue
            by_cat[cat].append(row)
    return by_cat


def load_channel_rows(root: Path) -> list[dict]:
    path = root / "data" / "processed" / "channel_attributes.csv"
    with path.open(encoding="utf-8", newline="") as f:
        return list(csv.DictReader(f))


def load_gold_rows(root: Path) -> list[dict]:
    path = root / "data" / "processed" / "gold_positive_pairs.v2.csv"
    with path.open(encoding="utf-8", newline="") as f:
        return list(csv.DictReader(f))


def build_quipt_spec(cat_key: str, rows: list[dict], spec_id: str, spec_name: str) -> dict:
    attrs = []
    for row in sorted(rows, key=lambda r: r.get("quipt_code") or ""):
        code = (row.get("quipt_code") or "").strip()
        name = (row.get("quipt_name") or code).strip()
        attrs.append(
            {
                "key": code,
                "displayName": name,
                "dataType": map_quipt_type(row.get("type") or ""),
                "required": False,
                "unit": (row.get("unit") or "").strip() or None,
            }
        )
    # trim None for JSON
    for a in attrs:
        if a.get("unit") is None:
            del a["unit"]
    return {"id": spec_id, "name": spec_name, "attributes": attrs}


def pick_channel_attributes(
    all_rows: list[dict],
    channel: str,
    channel_cat: str,
    wanted_targets: set[str],
    max_attrs: int = 48,
) -> list[dict]:
    ch = channel.strip()
    rows = [
        r
        for r in all_rows
        if (r.get("channel") or "").strip() == ch
        and (r.get("category") or "").strip().lower() == channel_cat.lower()
    ]
    required = [r for r in rows if (r.get("required") or "").lower() == "true"]
    by_name = {norm_key(r.get("target_name") or ""): r for r in rows}
    ordered: list[dict] = []
    seen: set[str] = set()

    def add_row(r: dict) -> None:
        k = norm_key(r.get("target_name") or "")
        if not k or k in seen:
            return
        seen.add(k)
        ordered.append(r)

    for r in required:
        add_row(r)
    for t in sorted(wanted_targets):
        if t in by_name:
            add_row(by_name[t])
    for r in rows:
        add_row(r)
        if len(ordered) >= max_attrs:
            break
    return ordered[:max_attrs]


def channel_spec_json(
    prof: dict,
    attr_rows: list[dict],
) -> dict:
    attrs = []
    for row in attr_rows:
        name = (row.get("target_name") or "").strip()
        key = norm_key(name)
        if not key:
            continue
        desc = (row.get("description") or "").strip()
        attrs.append(
            {
                "key": key,
                "displayName": desc or name.replace("_", " "),
                "dataType": map_channel_type(row.get("type") or ""),
                "required": (row.get("required") or "").lower() == "true",
            }
        )
    return {
        "id": prof["channelSpecId"],
        "name": prof["channelSpecName"],
        "attributes": attrs,
    }


def gold_mappings_for_profile(gold_rows: list[dict], prof: dict) -> dict[str, str]:
    ch = prof["channel"]
    sk = prof["sourceCategoryKey"]
    tfilter = prof["targetCategoryFilter"]
    m: dict[str, str] = {}
    for row in gold_rows:
        if (row.get("source_category") or "").strip().lower() != sk:
            continue
        if (row.get("target_channel") or "").strip() != ch:
            continue
        if norm_target_category(row.get("target_category") or "") != tfilter:
            continue
        src = (row.get("quipt_code") or "").strip()
        tgt = norm_key(row.get("target_name") or "")
        if not src or not tgt:
            continue
        m[tgt] = src
    return m


def main() -> int:
    root = repo_root()
    quipt_by = load_quipt_by_category(root)
    channel_rows = load_channel_rows(root)
    gold_rows = load_gold_rows(root)

    out_catalog = root / "samples" / "catalog"
    out_gold = root / "samples" / "gold" / "by-profile"
    out_catalog.mkdir(parents=True, exist_ok=True)
    out_gold.mkdir(parents=True, exist_ok=True)

    quipt_written: set[str] = set()
    profiles_out: list[dict] = []

    for prof in PROFILES:
        sk = prof["sourceCategoryKey"]
        ck = prof["channelCategoryKey"]
        quipt_rows = quipt_by.get(sk, [])
        if not quipt_rows:
            raise SystemExit(f"No quipt_attributes for category {sk}")

        gold_map = gold_mappings_for_profile(gold_rows, prof)
        wanted = set(gold_map.keys())
        ch_attr_rows = pick_channel_attributes(channel_rows, prof["channel"], ck, wanted)

        quipt_path = f"samples/catalog/quipt-{sk}.json"
        if sk not in quipt_written:
            spec = build_quipt_spec(sk, quipt_rows, prof["quiptSpecId"], prof["quiptSpecName"])
            (root / quipt_path).parent.mkdir(parents=True, exist_ok=True)
            (root / quipt_path).write_text(
                json.dumps(spec, indent=2, ensure_ascii=False) + "\n", encoding="utf-8"
            )
            quipt_written.add(sk)

        ch_name = prof["channel"].lower().replace(" ", "")
        ch_path = f"samples/catalog/channel-{ch_name}-{ck}.json"
        (root / ch_path).write_text(
            json.dumps(channel_spec_json(prof, ch_attr_rows), indent=2, ensure_ascii=False)
            + "\n",
            encoding="utf-8",
        )

        gold_path = f"samples/gold/by-profile/{prof['profileKey']}.json"
        gold_obj = {
            "description": f"Gold mappings derived from gold_positive_pairs.v2.csv for {prof['profileKey']}",
            "categoryId": prof["quiptSpecId"],
            "channelId": prof["channelSpecId"],
            "mappings": dict(sorted(gold_map.items())),
        }
        (root / gold_path).write_text(
            json.dumps(gold_obj, indent=2, ensure_ascii=False) + "\n", encoding="utf-8"
        )

        profiles_out.append(
            {
                "profileKey": prof["profileKey"],
                "displayName": f"{prof['quiptSpecName']} → {prof['channelSpecName']}",
                "sourceCategoryKey": sk,
                "channelName": prof["channel"],
                "channelCategoryKey": ck,
                "quiptSpecRelativePath": quipt_path,
                "channelSpecRelativePath": ch_path,
                "goldMappingRelativePath": gold_path,
                "sampleXmlRelativePath": prof["sampleXmlRelativePath"],
                "quiptSpecId": prof["quiptSpecId"],
                "channelSpecId": prof["channelSpecId"],
                "notes": prof.get("notes", []),
            }
        )

    reg_path = root / "config" / "catalog_profiles.json"
    reg_path.write_text(
        json.dumps({"profiles": profiles_out, "schemaVersion": 1}, indent=2, ensure_ascii=False)
        + "\n",
        encoding="utf-8",
    )
    print(f"Wrote {reg_path} with {len(profiles_out)} profiles")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
