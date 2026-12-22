#!/usr/bin/env bash
set -euo pipefail
project_dir="$(cd "$(dirname "$0")/.." && pwd)"
python3 "$project_dir/addons/game_foundation/maintenance/maintenance.pyz" verify --lock "$project_dir/addons/game_foundation/maintenance/maintenance.lock.json"
# test.sh includes engine errors, state/interaction checks and packaged consumers.
bash "$project_dir/scripts/test.sh"
python3 "$project_dir/scripts/check-consumers.py"
python3 "$project_dir/scripts/check-maintenance-configs.py"
