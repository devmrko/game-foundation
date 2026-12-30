"""Checks that a public address serves exactly the files that were built.

    python compare_site.py <built folder> <https://example.com/game/>

Every file is downloaded and its hash compared. Exit code 1 when one differs or is missing.
"""
import hashlib
import http.client
import sys
import time
import urllib.parse
import urllib.request
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path


def differs(root, address, path):
    name = path.relative_to(root).as_posix()
    # The query keeps an old copy in a cache from answering.
    url = f"{address.rstrip('/')}/{urllib.parse.quote(name)}?check={int(time.time())}"
    try:
        with urllib.request.urlopen(urllib.request.Request(url, headers={"Accept-Encoding": "identity"}), timeout=80) as answer:
            same = hashlib.sha256(answer.read()).digest() == hashlib.sha256(path.read_bytes()).digest()
        return None if same else f"different: {name}"
    except (OSError, http.client.HTTPException) as error:
        return f"{name}: {error!r}"


def main():
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    root = Path(sys.argv[1])
    files = [path for path in root.rglob("*") if path.is_file()]
    if not files:
        sys.exit(f"no files in {root}")
    with ThreadPoolExecutor(6) as pool:
        bad = [line for line in pool.map(lambda path: differs(root, sys.argv[2], path), files) if line]
    print(f"{len(files)} files, {len(bad)} bad", *bad[:20], sep="\n")
    sys.exit(bool(bad))


if __name__ == "__main__":
    main()
