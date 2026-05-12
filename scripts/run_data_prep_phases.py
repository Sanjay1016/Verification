from __future__ import annotations

import argparse
import subprocess
import sys
from pathlib import Path

from common import setup_logging


"""Run scripts 01 through 05 one after another, each in its own logged subprocess."""


def run_step(command: list[str], logger_name: str, log_file: Path, verbose: bool) -> int:
    logger = setup_logging(log_file, verbose=verbose, logger_name=logger_name)
    logger.info("Running: %s", " ".join(command))
    completed = subprocess.run(command, check=False)
    if completed.returncode != 0:
        logger.error("Step failed with exit code %s", completed.returncode)
        return completed.returncode
    logger.info("Step completed successfully")
    return 0


def main() -> int:
    parser = argparse.ArgumentParser(description="Run Phase 1-3 data-preparation pipeline in order")
    parser.add_argument("--python-executable", default=sys.executable)
    parser.add_argument("--quipt-input-dir", type=Path, default=Path("data/raw/QuiptData"))
    parser.add_argument("--amazon-taxonomy-dir", type=Path, default=Path("data/raw/AmazonTaxonomy"))
    parser.add_argument("--ebay-taxonomy-dir", type=Path, default=Path("data/raw/eBayTaxonomy"))
    parser.add_argument("--amazon-builder-dir", type=Path, default=Path("data/raw/QuiptToAmazonTemplates"))
    parser.add_argument("--ebay-builder-dir", type=Path, default=Path("data/raw/QuiptToEbayTemplates"))
    parser.add_argument("--processed-dir", type=Path, default=Path("data/processed"))
    parser.add_argument("--logs-dir", type=Path, default=Path("logs"))
    parser.add_argument("--hard-negatives-per-positive", type=int, default=2)
    parser.add_argument("--easy-negatives-per-positive", type=int, default=2)
    parser.add_argument("--seed", type=int, default=42)
    parser.add_argument("--verbose", action="store_true")
    args = parser.parse_args()

    processed_dir = args.processed_dir
    logs_dir = args.logs_dir
    processed_dir.mkdir(parents=True, exist_ok=True)
    logs_dir.mkdir(parents=True, exist_ok=True)

    steps: list[tuple[str, list[str], Path]] = [
        (
            "phase1.quipt_extract",
            [
                args.python_executable,
                "scripts/01_extract_quipt_attributes.py",
                "--input-dir",
                str(args.quipt_input_dir),
                "--output",
                str(processed_dir / "quipt_attributes.csv"),
                "--log-file",
                str(logs_dir / "01_extract_quipt_attributes.log"),
            ],
            logs_dir / "runner_phase1.log",
        ),
        (
            "phase2.channel_extract",
            [
                args.python_executable,
                "scripts/02_extract_channel_attributes.py",
                "--amazon-dir",
                str(args.amazon_taxonomy_dir),
                "--ebay-dir",
                str(args.ebay_taxonomy_dir),
                "--output",
                str(processed_dir / "channel_attributes.csv"),
                "--log-file",
                str(logs_dir / "02_extract_channel_attributes.log"),
            ],
            logs_dir / "runner_phase2.log",
        ),
        (
            "phase1.gold_extract",
            [
                args.python_executable,
                "scripts/03_extract_gold_positive_pairs.py",
                "--amazon-builder-dir",
                str(args.amazon_builder_dir),
                "--ebay-builder-dir",
                str(args.ebay_builder_dir),
                "--output",
                str(processed_dir / "gold_positive_pairs.csv"),
                "--log-file",
                str(logs_dir / "03_extract_gold_positive_pairs.log"),
            ],
            logs_dir / "runner_gold.log",
        ),
        (
            "phase3.training_pairs",
            [
                args.python_executable,
                "scripts/04_generate_training_pairs.py",
                "--quipt-csv",
                str(processed_dir / "quipt_attributes.csv"),
                "--channel-csv",
                str(processed_dir / "channel_attributes.csv"),
                "--positive-csv",
                str(processed_dir / "gold_positive_pairs.csv"),
                "--output",
                str(processed_dir / "training_pairs.csv"),
                "--hard-negatives-per-positive",
                str(args.hard_negatives_per_positive),
                "--easy-negatives-per-positive",
                str(args.easy_negatives_per_positive),
                "--seed",
                str(args.seed),
                "--log-file",
                str(logs_dir / "04_generate_training_pairs.log"),
            ],
            logs_dir / "runner_phase3.log",
        ),
    ]

    for logger_name, command, log_file in steps:
        if args.verbose:
            command.append("--verbose")
        exit_code = run_step(command, logger_name=logger_name, log_file=log_file, verbose=args.verbose)
        if exit_code != 0:
            return exit_code

    print("Data-preparation phases completed successfully.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
