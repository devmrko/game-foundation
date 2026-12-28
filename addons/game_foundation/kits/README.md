# 다섯 개 연산으로 게임 실행하기

오목과 기존 3D 골 연습을 같은 방식으로 제어하고, 화면을 다시 작성하지 않아도 검증·저장 코드를 재사용할 수 있습니다. 새로운 키트는 GFGameKit을 상속합니다. 키트의 생성·구체 설정은 각 키트가 담당하고, 실행된 게임의 계약만 공통화합니다.

| 연산 | 의미 |
| --- | --- |
| dispatch(player, command) | 참가자의 의도를 검증하고 처리. error와 events 반환 |
| advance(seconds) | 권한 있는 실행기가 시간을 진행. 턴 게임 기본 구현은 빈 이벤트 |
| view(viewer) | 해당 사용자에게 보여 줄 상태. 서버 전체 저장 상태와 구분 |
| snapshot() | 신뢰하는 저장/운영 계층용 전체 상태 |
| restore(data) | 상태를 검증하고 성공할 때만 복원 |

GFGameSession은 위 계약을 감싸 리비전 검사·복사 격리·키트/저장 버전 검사·공통 changed/occurred 신호를 제공합니다. 네트워크 연결·인증·방·중복 요청 캐시·채팅 서버를 구현한 클래스는 아닙니다. player는 신뢰하는 실행기가 결합해야 합니다. 외부 요청의 player 문자열을 그대로 신뢰하면 안 됩니다.

```gdscript
var game = GFGameSession.new(GFGomokuKit.new({"size": 15, "win_length": 5}))
var result = game.dispatch("black", {"type": "place", "x": 7, "y": 7})
var visible = game.view("white")
var saved = game.snapshot()
var error = game.restore(saved)
```

기본 오목은 같은 기기의 2인 자유룰입니다. 금수·AI·온라인은 없습니다. 보드 크기와 연결 수를 바꿀 수 있고 저장은 합법 기보를 재실행해 복원합니다.

GFSports3DKit은 기존 물리 경기장의 어댑터입니다. 공의 충돌을 새로 구현하지 않으며 기존 골격 킥·득점·시간을 같은 인터페이스로 연결합니다. 스냅샷은 위치·공 속도·점수·시간을 포함하고 복원 시 미완료 동작을 취소합니다. 로컬 물리 상태의 JSON 복원이며 네트워크 예측/보정 구현은 아닙니다.

저장에는 GFStorage.write_json/read_json을 그대로 사용합니다. 실패한 명령/복원은 상태를 변경하지 않아야 합니다. 새 키트는 이 원자성을 자체 검증하고, view에서 비공개 정보를 제거해야 합니다. 리비전은 현재 로컬 인스턴스의 오래된 명령 검사이며 전역 이벤트 ID나 네트워크 멱등 키가 아닙니다.
