#!/usr/bin/env python3
"""Verify the packaged React dependency and explicitly selected Maven artifacts."""

import argparse
import hashlib
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def check_file(path, checksum):
    if not path.is_file() or hashlib.sha256(path.read_bytes()).hexdigest() != checksum:
        raise ValueError(f"Foundation dependency mismatch: {path}")


def verify(root, repositories):
    dependencies = json.loads((root / "studio/dependencies.lock.json").read_text())
    react = dependencies["react"]
    check_file(root / react["package"], react["sha256"])
    spring = dependencies.get("spring", {})
    if "bundle" in spring:
        check_file(root / spring["bundle"], spring["sha256"])
    artifacts = json.loads((root / "studio/foundation.lock.json").read_text())["artifacts"]
    for repository in repositories:
        for name, record in artifacts.items():
            version = record["version"]
            check_file(Path(repository) / "io/github/devmrko" / name / version / f"{name}-{version}.jar",
                       record["sha256"])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--repository", type=Path, action="append", default=[])
    args = parser.parse_args()
    try:
        verify(ROOT, args.repository)
    except (ValueError, OSError, KeyError) as error:
        parser.exit(1, f"{error}\n")
    print("PASS pinned Studio dependencies")


if __name__ == "__main__":
    main()
