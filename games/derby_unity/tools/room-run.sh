#!/bin/sh
# Usage: room-run.sh <base-url> <outPrefix>  — browser A creates a room, B joins it, C joins late during the race.
BASE=$1; OUT=$2; C="$(dirname "$0")/../../../experiments/unity_core/tools/web-capture/cdp-capture.mjs"
rm -rf "$OUT-a" "$OUT-b" "$OUT-c"
node "$C" "$BASE?derby-capture&derby-room=new&derby-name=민트" "$OUT-a" 1280 720 > "$OUT-a.txt" 2>&1 &
CODE=""
for i in $(seq 1 60); do CODE=$(grep -o "\[DerbyCapture\] room [A-Z0-9]\{4\}" "$OUT-a/console.log" 2>/dev/null | awk '{print $3}'); [ -n "$CODE" ] && break; sleep 1; done
echo "code=$CODE"
node "$C" "$BASE?room=$CODE&derby-capture&derby-room=$CODE&derby-name=도토리" "$OUT-b" 390 844 3 1 > "$OUT-b.txt" 2>&1 &
sleep 45
node "$C" "$BASE?derby-capture&derby-room=$CODE&derby-name=늦은손님" "$OUT-c" 1280 720 > "$OUT-c.txt" 2>&1 &
wait
for k in a b c; do echo "== $k $(cat $OUT-$k.txt)"; grep -E "DerbyRoom|DerbyCapture\] (room|finished)" "$OUT-$k/console.log"; echo "errors=$(grep -ciE 'error|exception' $OUT-$k/console.log)"; done
