#!/bin/sh
# Replaces a published game folder in one step and keeps the old one. Run on the web server:
#   sudo sh swap-folder.sh <build.tar.gz> <folder, e.g. /var/www/my-game> [file that must be in the build ...]
# The archive is unpacked next to the folder first, so a broken upload never reaches the players.
set -eu
[ $# -ge 2 ] || { sed -n '2,4p' "$0"; exit 1; }
TAR="$1"; DIR="${2%/}"; shift 2
case "$DIR" in /*/*) ;; *) echo "give the full path of a folder inside another one: $DIR"; exit 1;; esac
STAMP=$(date +%Y%m%d%H%M%S)
while [ -e "$DIR.old-$STAMP" ]; do sleep 1; STAMP=$(date +%Y%m%d%H%M%S); done
rm -rf "$DIR.new"; mkdir -p "$DIR.new"
tar -xzf "$TAR" -C "$DIR.new" --no-same-owner
for NAME in index.html "$@"; do [ -s "$DIR.new/$NAME" ] || { echo "missing or empty in the build: $NAME"; rm -rf "$DIR.new"; exit 1; }; done
[ "$(id -u)" != 0 ] || chown -R root:root "$DIR.new"
chmod -R u=rwX,go=rX "$DIR.new"
# With SELinux on, nginx may read only files with the web label.
if command -v getenforce >/dev/null && [ "$(getenforce)" != Disabled ]; then
  if [ -d "$DIR" ]; then chcon -R --reference="$DIR" "$DIR.new"; else restorecon -R "$DIR.new"; chcon -R -t httpd_sys_content_t "$DIR.new"; fi
fi
if [ -d "$DIR" ]; then mv "$DIR" "$DIR.old-$STAMP"; echo "old version: $DIR.old-$STAMP"; fi
mv "$DIR.new" "$DIR"; echo "replaced: $DIR"
