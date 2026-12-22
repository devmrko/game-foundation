#!/usr/bin/env bash
set -euo pipefail
project_dir="$(cd "$(dirname "$0")/.." && pwd)"
source "$project_dir/scripts/engine-check.sh"
run_engine_check --headless --editor --import --quit
run_engine_check --headless --script res://tests/run.gd
run_engine_check --headless --script res://tests/run_3d.gd
run_engine_check --headless --script res://tests/run_chess_presentation.gd
run_engine_check --headless --script res://tests/run_kits.gd
run_engine_check --headless --script res://tests/run_rooms.gd
run_engine_check --headless --script res://tests/run_play_paths.gd
run_engine_check --headless --script res://tests/run_servants.gd
run_engine_check --headless --script res://tests/run_servants_ui.gd
run_engine_check --headless --script res://tests/run_game_menu.gd
run_engine_check --headless --script res://tests/run_screen_scroll.gd
run_engine_check --headless --script res://tests/run_tooltip_readability.gd
run_engine_check --headless --script res://tests/run_inspection_ui.gd
run_engine_check --headless --script res://scripts/audit-race-balance.gd
run_engine_check --headless --script res://scripts/audit-race-effects.gd
run_engine_check --headless --script res://tests/run_touch_controls.gd
python3 -m unittest discover -s "$project_dir/tests" -p 'test_*.py'

