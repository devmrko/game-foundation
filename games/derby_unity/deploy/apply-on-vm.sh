#!/bin/sh
# 공개 VM(158.180.86.241)에서 실행:  sudo sh apply-on-vm.sh
# 같은 폴더에 derby-webgl.tar.gz, landing.tar.gz, casualaigame-routes.conf 가 있어야 한다.
# 친구 방 서버를 바꿀 때는 horse-race-rooms.gz, horse-race-rooms.service 도 함께 둔다.
set -eu
HERE="$(cd "$(dirname "$0")" && pwd)"
CONF=/etc/nginx/conf.d/casualaigame.conf
SNIP=/etc/nginx/snippets/casualaigame-routes.conf
STAMP=$(date +%Y%m%d%H%M%S)

swap_dir() { # $1=target dir, $2=tar
  rm -rf "$1.new"; mkdir -p "$1.new"; tar -xzf "$2" -C "$1.new"; chmod -R a+rX "$1.new"
  rm -rf "$1.old"; if [ -d "$1" ]; then mv "$1" "$1.old"; fi; mv "$1.new" "$1"
  if command -v restorecon >/dev/null 2>&1; then restorecon -R "$1"; fi
}
swap_dir /var/www/derby "$HERE/derby-webgl.tar.gz"

# 친구 방 서버 (있을 때만): 실행 파일 교체 후 서비스 재시작
if [ -f "$HERE/horse-race-rooms.gz" ]; then
  mkdir -p /opt/horse-race-rooms
  gunzip -c "$HERE/horse-race-rooms.gz" > /opt/horse-race-rooms/horse-race-rooms.new
  chmod 755 /opt/horse-race-rooms/horse-race-rooms.new
  mv /opt/horse-race-rooms/horse-race-rooms.new /opt/horse-race-rooms/horse-race-rooms
  if command -v restorecon >/dev/null 2>&1; then restorecon -R /opt/horse-race-rooms; fi
  cp "$HERE/horse-race-rooms.service" /etc/systemd/system/horse-race-rooms.service
  systemctl daemon-reload
  systemctl enable horse-race-rooms >/dev/null 2>&1
  systemctl restart horse-race-rooms
  sleep 2
  curl -s -w "  rooms(local)\n" http://127.0.0.1:5190/derby-rooms/health || echo "친구 방 서버 응답 없음: journalctl -u horse-race-rooms"
fi
swap_dir /var/www/casual-home "$HERE/landing.tar.gz"

mkdir -p /etc/nginx/snippets
cp "$CONF" "$CONF.bak-$STAMP"
cp "$HERE/casualaigame-routes.conf" "$SNIP"
if ! grep -q "casualaigame-routes.conf" "$CONF"; then
  # 443 블록의 첫 "location / {" 앞에 include 한 줄 (80 블록은 건드리지 않는다)
  awk -v inc="    include $SNIP;" '/listen 443/{in443=1} in443 && !done && /location \/ \{/{print inc; done=1} {print}' "$CONF" > "$CONF.tmp"
  mv "$CONF.tmp" "$CONF"
fi
if ! nginx -t; then
  echo "nginx 설정 오류: 원래 설정으로 되돌립니다"; cp "$CONF.bak-$STAMP" "$CONF"; exit 1
fi
systemctl reload nginx
for p in / /servants/ /derby/ /derby/Build/WebGL.loader.js /home-assets/derby.jpg /derby-rooms/health; do
  curl -s -o /dev/null -w "%{http_code}  $p\n" --resolve casualaigame.online:443:127.0.0.1 "https://casualaigame.online$p"
done
echo "되돌리기: sudo cp $CONF.bak-$STAMP $CONF && sudo nginx -t && sudo systemctl reload nginx"
