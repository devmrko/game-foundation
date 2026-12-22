#!/usr/bin/env bash
# Shared by tests/export: Godot can return 0 after a script compilation error.
run_engine_check() {
  local engine_log
  engine_log="$(mktemp)"
  local engine_status=0
  bash "$project_dir/scripts/godot.sh" "$@" > "$engine_log" 2>&1 || engine_status=$?
  cat "$engine_log"
  if grep -Eq 'SCRIPT ERROR:|^ERROR:' "$engine_log"; then
    engine_status=1
  fi
  rm -f "$engine_log"
  return "$engine_status"
}
