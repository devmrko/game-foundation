# 방 서버 (.NET 8)

> 사계 마장, 여섯 하인, 한수씩 체스의 코드와 그림은 각각 다른 저장소에 있습니다. 아래의 `HorseRace`, `SixServants`, `games/...` 경로는 그 저장소의 것입니다.

여러 사람이 같은 방에서 하는 게임을 위한 서버 모듈입니다. 게임 규칙과 방 서버를 나눠 두어, 새 게임은 규칙 클래스 하나만 만들면 됩니다.

| 모듈 | 위치 | 하는 일 | 재사용 |
|---|---|---|---|
| `IRoomGame` | `packages/.../Runtime/Core/Network/IRoomGame.cs` | 방 규칙 계약: Join, Leave, Command, Tick, State | 모든 방 게임 |
| `NamedRoomClient` | `packages/.../Runtime/Core/Network/NamedRoomClient.cs` | 클라이언트: 방 만들기·코드로 들어가기·상태 받기 (엔진·소켓 무관) | 모든 방 게임 |
| `JsonRoomTransport` + `GameFoundationRooms.jslib` | `packages/.../Runtime/Unity/`, `Plugins/WebGL/` | Unity 웹소켓 전송 (WebGL은 같은 주소의 `/<이름>-rooms` 경로만 허용) | Unity 게임 |
| `GameFoundation.Rooms` | `server/GameFoundation.Rooms/` | ASP.NET 웹소켓 방 허브: 방 코드, 연결, 상태 전송, 빈 방 정리 | 모든 방 게임 |
| `GameFoundation.Rooms.Script` | `server/GameFoundation.Rooms.Script/` | JavaScript로 쓴 규칙을 서버에서 실행(Jint). 화면과 서버가 같은 규칙 파일을 쓴다 | JavaScript 규칙이 있는 게임 |
| `RoomClient` | `web/rooms/room-client.mjs` | 브라우저용 클라이언트: 방 만들기·들어가기, 끊기면 다시 연결, 새로고침 뒤 같은 자리 | 웹 게임 |
| `TableRoom`, `RoomView`, `RoomPage` | `web/rooms/` | 카드 게임의 친구 방: 사람·끊김·시간·나가기(서버), 기다리는 화면과 초대(화면). 게임은 카드와 베팅만 더한다 | 차례대로 하는 웹 게임 |
| `SnapshotTimeline` | `packages/.../Runtime/Core/View/SnapshotTimeline.cs` | 고르지 않게 도착하는 위치를 부드럽게 이어 그림 | 실시간 게임 |

## 메시지

- 클라이언트 → 서버: `create{name}`, `join{code,name}`, `leave`, 그 밖의 게임 메시지(`IRoomGame.Command`로 전달)
- `ping`은 살아 있다는 신호이고 답은 없다. `RoomHub.Options.SilentSeconds`를 정하면 그동안 아무것도 보내지 않은 연결을 끊는다. 전원이 꺼진 휴대폰은 끊긴다고 알리지 않기 때문이다. `web/rooms`는 스스로 보낸다. 신호를 보내지 않는 클라이언트를 쓰는 게임은 0(끊지 않음)으로 둔다.
- 서버 → 클라이언트: `welcome{code,name}`, `error{message}`, `left`, `state{...}`(바뀔 때와 1초마다)

## 새 게임에 붙이는 방법

1. Core에 `IRoomGame` 구현을 만든다 (엔진 코드 없이, 시간은 `now` 인자로).
2. 서버 실행 파일은 한 줄이다: `RoomServer.Run(args, "/<경로>", <포트>, (code, now, seed) => new MyRoom(code, now, seed));` 다른 주소도 함께 여는 서버를 만들 때만 `app.MapRooms(...)`를 직접 쓴다.
3. 클라이언트는 `NamedRoomClient`를 `JsonRoomTransport`(또는 다른 소켓)에 연결하고 `StateReceived`에서 화면을 그린다.
4. WebGL이면 경로 이름을 `-rooms`로 끝낸다.

## 규칙이 JavaScript일 때

규칙 파일이 `createRoom(code, now, rng)`을 내보내면 됩니다. 돌려주는 방에는 `join`, `leave`, `command`, `tick`, `idle`, `state`가 있어야 합니다. 파일은 실행 파일에 넣고(EmbeddedResource) `ScriptRooms`에 넘깁니다. 텍사스 홀덤의 `server/HoldemRooms`가 예입니다.

- 난수 `rng`는 서버가 예측할 수 없는 값으로 넣어 줍니다.
- 한 사람의 연결은 여러 개일 수 있습니다. `join`과 `leave`는 연결마다 한 번씩 불립니다. 나갔다 다시 들어온 뒤에 옛 연결의 `leave`가 늦게 올 수 있습니다.
- Jint는 BSD-2-Clause, 그 안의 Acornima는 BSD-3-Clause입니다.

## 실시간 게임일 때

- `RoomHub.Options`의 `PumpSeconds`를 규칙 단계보다 짧게 한다(기본 0.2초는 턴·예측 게임용).
- 상태 전송은 기다리지 않는다. 느린 사람은 중간 상태를 건너뛰고 최신 상태만 받는다. 10초 동안 받지 못하면 연결을 끊는다.
- 코스처럼 시드로 다시 만들 수 있는 것은 보내지 않는다.
- 참가 이름을 클라이언트가 만든 비밀값으로 쓰면 재접속 확인을 겸한다. `NameLength`를 늘리고 상태에는 이름을 넣지 않는다.

## 실행과 묶기

실행 파일 프로젝트는 게임 저장소에 둔다. 사계 마장의 `server/HorseRaceRooms`가 가장 짧은 예다.

```sh
dotnet run --project <서버 프로젝트>
# 리눅스 ARM64용 실행 파일 하나로 묶기
dotnet publish <서버 프로젝트> -c Release -r linux-arm64 --self-contained true -p:PublishSingleFile=true --source https://api.nuget.org/v3/index.json
```

공개 서버에 설치하고 바꾸는 것은 `tools/web/install-rooms.sh`가 한다. systemd 파일은 게임 저장소의 `deploy/`에 둔다.

## 확인 방법

- 규칙 사전 점검: `test-core.ps1`
- 실제 확인: 브라우저 여러 개를 같은 방에 넣어 같은 착순과 각자의 정산이 나오는지 본다.
