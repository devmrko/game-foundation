# casualaigame.online 게임 선택 페이지 + 사계 마장 배포

| 주소 | 내용 | 서빙 위치 |
| --- | --- | --- |
| `/` | 게임 선택 페이지 | 공개 VM 정적 파일 `/var/www/casual-home` |
| `/servants/` | 여섯 하인 | 기존 OKE Pod (앞의 `/servants` 를 떼고 전달) |
| `/derby/` | 사계 마장 | 공개 VM 정적 파일 `/var/www/derby` |
| `/derby-rooms` | 사계 마장 친구 방 (WebSocket) | 공개 VM `horse-race-rooms` 서비스 (127.0.0.1:5190) |
| 그 밖의 경로 (`/race-rooms` 등) | 기존 그대로 | 기존 OKE Pod |

여섯 하인 Pod·이미지는 바꾸지 않는다. 바뀌는 것은 공개 VM(158.180.86.241)의 nginx 설정에 include 한 줄과 정적 파일 두 폴더다.

## 친구 방 서버 만들기

```sh
cd <game-foundation>/experiments/unity_core
dotnet publish server/HorseRaceRooms -c Release -r linux-arm64 --self-contained true -p:PublishSingleFile=true \
  --source https://api.nuget.org/v3/index.json -o <derby_unity>/deploy/rooms-publish
gzip -c deploy/rooms-publish/horse-race-rooms > deploy/horse-race-rooms.gz
```

`horse-race-rooms.gz`와 `horse-race-rooms.service`를 함께 올리면 apply-on-vm.sh가 실행 파일을 바꾸고 서비스를 다시 시작한다. 없으면 서버는 건드리지 않는다.

## 적용

```sh
scp derby-webgl.tar.gz landing.tar.gz casualaigame-routes.conf apply-on-vm.sh <vm>:/tmp/derby-deploy/
ssh <vm> 'sudo sh /tmp/derby-deploy/apply-on-vm.sh'
```

스크립트는 설정을 백업하고, `nginx -t` 가 실패하면 원래 설정으로 되돌린다. 마지막에 다섯 경로의 응답 코드와 되돌리기 명령을 출력한다.

## 사전 확인 (2026-12-22, Windows PC)

- 같은 라우팅을 흉내 낸 로컬 서버(`/servants/` 는 실제 casualaigame.online 으로 전달)에서 헤드리스 Chrome 으로 두 게임 첫 화면 로딩 확인, 콘솔 오류 0.
- 여섯 하인 온라인 연결은 `location.host + "/race-rooms"` 라 경로 변경과 무관하다 (GameFoundationRooms.jslib). 실제 온라인 경기는 이 사전 확인에 포함되지 않았다.
- 실제 VM nginx 적용과 공개 주소 확인은 아직 하지 않았다.
