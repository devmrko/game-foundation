#!/bin/sh
# Replaces an nginx file that the site includes. Run on the web server:
#   sudo sh swap-routes.sh <new.conf> <live file, e.g. /etc/nginx/snippets/my-site.conf>
# When nginx does not accept the new file, the old one is put back and the site keeps running as before.
set -eu
[ $# -eq 2 ] || { sed -n '2,4p' "$0"; exit 1; }
NEW="$1"; LIVE="$2"; KEPT="$2.bak-$(date +%Y%m%d%H%M%S)"
[ -s "$NEW" ] || { echo "missing or empty: $NEW"; exit 1; }
if [ -f "$LIVE" ]; then cp -p "$LIVE" "$KEPT"; fi
cat "$NEW" > "$LIVE" # keeps the owner and the SELinux label of the live file
if ! nginx -t; then
  if [ -f "$KEPT" ]; then cp -p "$KEPT" "$LIVE"; else rm -f "$LIVE"; fi
  echo "nginx refused the new routes: the old ones are back"; exit 1
fi
systemctl reload nginx
if [ -f "$KEPT" ]; then echo "go back: sudo cp -p $KEPT $LIVE && sudo nginx -t && sudo systemctl reload nginx"; fi
