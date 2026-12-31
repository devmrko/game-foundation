#!/bin/sh
# Installs or updates a game's friend-room server. Run on the web server:
#   sudo sh install-rooms.sh <server.gz> <name.service> <http://127.0.0.1:port/path/health>
# The program goes to /opt/<name>/<name>; the one it replaces stays beside it as <name>.old.
set -eu
[ $# -eq 3 ] || { sed -n '2,4p' "$0"; exit 1; }
PACKED="$1"; UNIT="$2"; HEALTH="$3"
ROOT="${ROOT:-}" # another place than / only in tests
NAME=$(basename "$UNIT" .service); BIN="$ROOT/opt/$NAME"

# Unpacked next to the old one first: a broken upload stops here and the running server is not touched.
mkdir -p "$BIN"
gunzip -c "$PACKED" > "$BIN/$NAME.new" || { rm -f "$BIN/$NAME.new"; echo "broken upload: $PACKED"; exit 1; }
chmod 755 "$BIN/$NAME.new"
if [ -f "$BIN/$NAME" ]; then cp -p "$BIN/$NAME" "$BIN/$NAME.old"; fi
mv "$BIN/$NAME.new" "$BIN/$NAME"
if command -v restorecon >/dev/null 2>&1; then restorecon -R "$BIN"; fi

cp "$UNIT" "$ROOT/etc/systemd/system/$NAME.service"
systemctl daemon-reload
systemctl enable "$NAME" >/dev/null 2>&1
systemctl restart "$NAME"

# The first start of a new program takes a few seconds. One try waits at most 3.
TRIES="${TRIES:-20}"
while [ "$TRIES" -gt 0 ]; do
  sleep 1
  if curl -fsS --max-time 2 -w "  $NAME\n" "$HEALTH" 2>/dev/null; then exit 0; fi
  TRIES=$((TRIES - 1))
done
echo "no answer from $NAME. Look at: journalctl -u $NAME"
if [ -f "$BIN/$NAME.old" ]; then
  # Stopped first: a running program cannot be written over.
  echo "go back: sudo systemctl stop $NAME; sudo cp -p $BIN/$NAME.old $BIN/$NAME && sudo systemctl start $NAME"
fi
exit 1
