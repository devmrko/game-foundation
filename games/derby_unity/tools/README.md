# 사계 마장 확인 도구

화면 캡처·경주 측정 도구는 공통 폴더 [`experiments/unity_core/tools`](../../../experiments/unity_core/tools/README.md)에 있습니다. 시행착오 기록은 `../docs/dev-log.md`, 경주 규칙과 튜닝 근거는 `../../../docs/design/0041-horse-race-core.md`에 있습니다.

## 캡처 주소 옵션 (`DerbyCapture.cs`)

```
node ../../experiments/unity_core/tools/web-capture/cdp-capture.mjs "http://localhost:5180/?derby-capture" out/phone 390 844 3 1
```

- `derby-capture`: 시작→패독→예측→경주→결과를 사람처럼 눌러 가며 장면을 찍습니다.
- `derby-incidents`: 낙마·충돌·발걸림을 일부러 일으킵니다.
- `derby-drag=1`: 경주 26초에 화면을 좌우로 실제로 끌고 `09-watch-*`를 찍습니다.
- `derby-room=new|<코드>`, `derby-name=<이름>`: 친구 방을 만들거나 들어갑니다.
- 로컬 빌드는 `PORT=5180 node serve-webgl.mjs`로 띄웁니다.

## 친구 방 착순 비교 `room-run.sh`

PC 브라우저가 방을 만들고, 휴대폰 화면이 들어가고, 세 번째 브라우저가 경주 도중에 합류합니다. 세 화면이 서버와 같은 착순을 냈는지 출력합니다.

```
sh tools/room-run.sh "https://casualaigame.online/derby/" out/room
```

- 통과 기준: `order match` 줄의 착순이 모두 같고 `errors=0`이 세 번 나옵니다.
- 경주 코어(`HorseRace*.cs`)를 바꾸면 방 서버도 같은 코어로 다시 배포해야 이 비교가 통과합니다.
