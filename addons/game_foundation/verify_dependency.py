"""Verify an installed addon against the consumer's foundation.lock.json."""

import argparse
import hashlib
import json
from pathlib import Path
import re


def verify(project: Path) -> list[str]:
    root = project.resolve()
    try:
        lock = json.loads((root / 'foundation.lock.json').read_text(encoding='utf-8'))
    except (OSError, ValueError) as error:
        return [f'Cannot read foundation.lock.json: {error}']
    if not isinstance(lock, dict) or not isinstance(lock.get('version'), str) or not lock['version']:
        return ['Lock must declare a Foundation version']
    entries = lock.get('files')
    if not isinstance(entries, dict) or not entries:
        return ['Lock must contain a nonempty files mapping']
    issues = []
    for name, expected in entries.items():
        path = (root / name).resolve()
        if not name.startswith('addons/game_foundation/') or not path.is_relative_to(root / 'addons/game_foundation'):
            issues.append(f'Unsafe addon path: {name}')
            continue
        if not isinstance(expected, str) or not re.fullmatch('[0-9a-f]{64}', expected):
            issues.append(f'Invalid SHA-256: {name}')
            continue
        try:
            actual = hashlib.sha256(path.read_bytes()).hexdigest()
        except OSError:
            issues.append(f'Missing/unreadable addon file: {name}')
            continue
        if actual != expected:
            issues.append(f'Modified addon file: {name}; fix upstream and reinstall intentionally')
    addon = root / 'addons/game_foundation'
    if addon.is_dir():
        for path in addon.rglob('*'):
            if not path.is_file() or '__pycache__' in path.parts or path.suffix == '.import' or path.name == '.DS_Store':
                continue
            relative = path.relative_to(root).as_posix()
            if relative not in entries:
                issues.append(f'Unexpected addon file: {relative}; keep game-owned code outside the installed addon')
    return issues


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('project', nargs='?', type=Path, default=Path.cwd())
    args = parser.parse_args()
    issues = verify(args.project)
    for issue in issues:
        print(issue)
    if not issues:
        print('PASS installed Foundation dependency hashes (not a gameplay or visual check)')
    raise SystemExit(1 if issues else 0)


if __name__ == '__main__':
    main()
