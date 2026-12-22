# 방 서버 (.NET 8)

여러 사람이 같은 방에서 하는 게임을 위한 서버 모듈입니다. 게임 규칙과 방 서버를 나눠 두어, 새 게임은 규칙 클래스 하나만 만들면 됩니다.

| 모듈 | 위치 | 하는 일 | 재사용 |
|---|---|---|---|
| `IRoomGame` | `packages/.../Runtime/Core/Network/IRoomGame.cs` | 방 규칙 계약: Join, Leave, Command, Tick, State | 모든 방 게임 |
| `NamedRoomClient` | `packages/.../Runtime/Core/Network/NamedRoomClient.cs` | 클라이언트: 방 만들기·코드로 들어가기·상태 받기 (엔진·소켓 무관) | 모든 방 게임 |
| `JsonRoomTransport` + `GameFoundationRooms.jslib` | `packages/.../Runtime/Unity/`, `Plugins/WebGL/` | Unity 웹소켓 전송 (WebGL은 같은 주소의 `/race-rooms`, `/derby-rooms`만 허용) | Unity 게임 |
| `GameFoundation.Rooms` | `server/GameFoundation.Rooms/` | ASP.NET 웹소켓 방 허브: 방 코드, 연결, 상태 전송, 빈 방 정리 | 모든 방 게임 |
| `HorseRaceRoom` | `packages/.../Runtime/Core/HorseRace/HorseRaceRoom.cs` | 경마 친구 방 규칙 (예측·마감·정산) | 경마 |
| `HorseRaceRooms` | `server/HorseRaceRooms/` | 실행 파일: `app.MapRooms("/derby-rooms", ...)` 한 줄 | 경마 |

## 메시지

- 클라이언트 → 서버: `create{name}`, `join{code,name}`, `leave`, 그 밖의 게임 메시지(`IRoomGame.Command`로 전달)
- 서버 → 클라이언트: `welcome{code,name}`, `error{message}`, `left`, `state{...}`(바뀔 때와 1초마다)

## 새 게임에 붙이는 방법

1. Core에 `IRoomGame` 구현을 만든다 (엔진 코드 없이, 시간은 `now` 인자로).
2. 서버 실행 파일에서 `app.MapRooms("/<경로>", (code, now, seed) => new MyRoom(code, now, seed));`
3. 클라이언트는 `NamedRoomClient`를 `JsonRoomTransport`(또는 다른 소켓)에 연결하고 `StateReceived`에서 화면을 그린다.
4. WebGL이면 `GameFoundationRooms.jslib`의 허용 경로에 새 경로를 추가한다.

## 경마 방 서버 실행·배포

```sh
# 로컬 (127.0.0.1:5190)
dotnet run --project server/HorseRaceRooms
# 공개 VM(ARM64)용 실행 파일 하나로 묶기
dotnet publish server/HorseRaceRooms -c Release -r linux-arm64 --self-contained true -p:PublishSingleFile=true --source https://api.nuget.org/v3/index.json
```

배포 스크립트와 nginx 설정은 사계 마장 프로젝트의 `deploy/`(apply-on-vm.sh, casualaigame-routes.conf, horse-race-rooms.service)에 있습니다.

## 확인 방법

- 규칙 사전 점검: `test-core.ps1` (방 규칙 15개 포함)
- 실제 확인: 브라우저 여러 개를 같은 방에 넣어 같은 착순과 각자의 정산이 나오는지 본다. 클라이언트는 결과 때 `[DerbyRoom] order match` 또는 `MISMATCH`를 콘솔에 남긴다.
