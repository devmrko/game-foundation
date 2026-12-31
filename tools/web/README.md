# 웹 게임 도구

엔진과 상관없이 웹으로 만든 게임을 열어 보고, 눌러 보고, 올리는 도구입니다. Node 22 이상과 Python 3.10 이상이 필요합니다.

| 파일 | 하는 일 |
|---|---|
| `serve.mjs` | 빌드한 폴더를 이 PC에서 공개 서버처럼 엽니다. 친구 방 연결도 방 서버로 넘깁니다 |
| `browser.mjs` | 화면 없는 Chrome을 켜 두고 몇 번씩 나눠 눌러 봅니다 |
| `cdp.mjs` | 위 도구와 게임별 자동 시험이 함께 쓰는 브라우저 조종 코드. 새 시험은 이것을 불러 씁니다 |
| `sheet.py` | 캡처 여러 장을 옆으로 붙여 한 장으로 만듭니다(Pillow 필요) |
| `swap-folder.sh` | 공개 서버에서 게임 폴더를 한 번에 바꾸고 이전 것을 남깁니다 |
| `install-rooms.sh` | 공개 서버에서 친구 방 서버를 설치하거나 바꾸고, 대답하는지 확인합니다 |
| `swap-routes.sh` | 공개 서버에서 nginx 경로 파일을 바꿉니다. nginx가 거절하면 되돌립니다 |
| `compare_site.py` | 공개 주소의 파일이 빌드한 것과 똑같은지 하나씩 비교합니다 |

## 열어 보기

```sh
node tools/web/serve.mjs build/web 8088
node tools/web/serve.mjs build/web 8088 my-rooms=5190      # /my-rooms 웹소켓은 5190 포트의 방 서버로
DROP=bridge.mjs:1 node tools/web/serve.mjs build/web 8088  # bridge.mjs 전송을 처음 한 번 끊기
```

`DROP`은 파일 하나가 끊겨도 게임이 다시 받는지 볼 때 씁니다.

## 눌러 보기

```sh
node tools/web/browser.mjs open 9701
node tools/web/browser.mjs 9701 390x844:phone go:http://127.0.0.1:8088/ wait:8000 shot:title.png
node tools/web/browser.mjs 9701 390x844:phone click:195,390 wait:1500 shot:next.png
node tools/web/browser.mjs 9701 close
```

- 브라우저가 계속 켜져 있으므로, 화면을 보고 다음에 누를 곳을 정할 수 있습니다. 순서가 정해진 반복 확인은 [`cdp-play.mjs`](../../experiments/unity_core/tools/README.md)가 맞습니다.
- `:phone`을 붙이면 마우스 대신 터치를 보냅니다. 실제 휴대폰 검사를 대신하지는 않습니다.
- 마지막 줄에 콘솔 오류 수가 나옵니다. 오류가 있으면 종료 코드가 2입니다.
- 끝나면 `close`로 닫습니다. 임시 프로필도 지워집니다.

## 올리기

```sh
tar czf game.tar.gz -C build/web .
scp game.tar.gz tools/web/swap-folder.sh <서버>:/tmp/
ssh <서버> 'sudo sh /tmp/swap-folder.sh /tmp/game.tar.gz /var/www/my-game licenses/index.html'
python tools/web/compare_site.py build/web https://example.com/my-game/
```

- 압축을 옆 폴더에 먼저 풀고, 꼭 있어야 하는 파일을 확인한 뒤 바꿉니다. 빠진 것이 있으면 지금 게임은 그대로입니다.
- 친구 방 서버와 경로도 바꿀 때:

```sh
sudo sh install-rooms.sh my-rooms.gz my-rooms.service http://127.0.0.1:5193/my-rooms/health
sudo sh swap-routes.sh new-routes.conf /etc/nginx/snippets/my-site.conf
```

- 되돌리기: 출력에 나온 `.old-<시각>` 폴더의 이름을 원래대로 바꿉니다.
- 검사: `python -m unittest tests.test_web_tools`. `swap-folder.sh` 검사는 Windows에서 건너뛰고, `install-rooms.sh`와 `swap-routes.sh`는 서버 명령을 흉내 내어 검사합니다. SELinux가 켜진 서버에서 이 파일 자체를 돌려 본 기록은 아직 없습니다. 같은 순서의 게임별 스크립트는 쓰고 있습니다.

서버 주소와 접속 키는 저장소에 적지 않습니다.
