# 여섯 하인 경쟁 독립 코드 리뷰

2026-11-26 작업 중 소스와 설계 0010을 직접 읽은 검토다. 제품 코드 수정·브라우저 사용·테스트 실행은 하지 않았다. 보고서의 반례는 소스 제어 흐름으로 확인했으며 실제 웹 재현 결과로 표현하지 않는다.

## R1 — P1: 경기 중 연결 종료/상대 퇴장 시 복구 조작이 숨겨진다

위치: `addons/game_foundation/racing/race_workbench.gd:68`, `:134`–`:135`, `:160`–`:163`, `:230`–`:237`.

재접속·퇴장·준비 버튼은 모두 lobby 안에 있다. `_refresh`의 playing은 `view_state.started and not view_state.finished`로만 계산하고 lobby를 숨긴다. 본인 연결이 끊겼을 때는 flow.prepare와 문구만 바꾸고 lobby를 다시 보이지 않는다. `_refresh`를 단순 추가하더라도 오래된 view_state가 started=true/finished=false라 여전히 숨긴다.

반례 A: 온라인 경기 시작→본인 네트워크 연결 종료→‘재접속 버튼으로 기존 경기에 복귀’ 안내가 나오지만 재접속 버튼은 hidden lobby 안이라 누를 수 없다.

반례 B: 상대가 명시적으로 나가면 서버는 room.phase=abandoned로 바꾸지만 game.started=true/game.finished=false는 유지한다. 내 클라이언트는 flow.prepare로 입력을 멈추면서 lobby를 계속 숨긴다. 결과 모달은 game.finished일 때만 표시하므로 다시 준비/퇴장할 조작이 보이지 않는다.

영향: 사용자가 게임 화면에서 복구·퇴장·재대전으로 진행하지 못한다. 신뢰할 수 있는 서버 재접속 토큰이 있어도 제품의 복귀 경로가 끊긴다.

최소 개선: lobby/복구 toolbar 표시는 권위 room.phase와 실제 연결 여부를 기준으로 한다. disconnected/abandoned이면 재접속·나가기·대기 조작을 항상 접근 가능하게 한다. socket 상태 변경 직후 UI를 갱신한다. 기존 game.started 상태만 바꾸어 문제를 숨기지 않는다.

## R2 — P2: 첫 준비 응답이 결과 모달을 다시 열고 다음 경기에도 남는다

위치: `race_workbench.gd:181`–`:183`, `:199`–`:203`, `:230`–`:237`.

finished 상태를 수신하면 `_refresh`가 항상 modal.show를 호출한다. 새 playing 상태를 받아 flow.start하는 경로에는 modal.hide가 없다.

반례: 1경기 종료→양쪽 ‘다시 선택/재대전’ 클릭→A가 준비. 서버는 B가 준비할 때까지 phase=finished인 state를 보내므로 A의 결과 모달이 다시 열린다. B가 준비하여 새 경기가 시작되면 A는 flow=PLAYING이 되지만 이전 결과 모달이 그대로 떠 있다.

영향: 재대전의 카운트다운/중앙 시야를 이전 승패 창이 가린다. 사용자는 재대전이 시작됐는지와 결과 창이 어떤 경기 것인지 구분하기 어렵다.

최소 개선: room의 round/phase 전환에 따라 modal 표시를 갱신한다. 새 playing state에서는 이전 결과 모달을 닫는다. 사용자가 이미 재대전 선택으로 결과를 닫았으면 같은 finished round의 ready/chat state만으로 다시 열지 않는다.

## R3 — P2: left ACK 처리 중 socket을 해제한 뒤 같은 poll 루프에서 접근한다

위치: `race_workbench.gd:131`–`:135`, `:238`–`:240`.

`_process`는 socket의 open 상태를 지역 bool에 담고 while 루프를 돈다. `_receive`가 left ACK를 처리하면 socket을 null로 바꾼다. 다음 while 조건은 캐시된 open=true 뒤에 `socket.get_available_packet_count()`를 호출하고, 이어지는 CLOSED 검사도 null socket을 사용할 수 있다.

반례: 연결된 방에서 나가기→서버 left ACK 수신→_receive에서 정상 초기화→현재 poll 루프가 null 인스턴스를 호출하여 SCRIPT ERROR.

영향: 퇴장마다 런타임 오류가 발생할 수 있다. ACK UI 초기화가 앞서 실행되므로 항상 화면이 멈춘다고 확대하지는 않지만 정상 종료 경로가 예외로 끝난다.

최소 개선: poll 대상의 지역 참조를 사용하고 소유 socket이 바뀌거나 null이 되면 즉시 루프/상태 검사를 중단한다. 또는 while과 이후 검사에서 socket 유효성을 각각 확인한다.

## 비공개 상태와 authority 점검

- `servants_kit.gd:178`–`:191`은 racers를 깊은 복사하고 상대 notice와 내부 axis/input_age/seq를 제거한다. last_seq는 자기 seat에만 준다. 일반 viewer는 상대 item을 받지 않고, 청각 캐릭터만 거리 조건에서 받는다.
- 함정은 자기 소유·공개 water·청각 감지 반경 조건에서만 응답 배열에 포함된다. 일반 클라이언트가 전체 traps를 받고 UI에서 숨기는 방식은 아니다. 공개 pickups와 플레이어 위치·능력 효과는 남으므로 관찰로 추론 가능한 정보와 실제 비공개 원본의 전송을 구별해야 한다. 이번 소스 검토에서 추가 직접 유출 P1/P2는 발견하지 못했다.
- `race_rooms.gd:12`–`:28`은 peer의 members seat를 사용한다. 클라이언트가 임의 player를 골라 authority 명령을 실행하는 경로는 없다. round 검증 후 kit가 단조 seq·입력 범위·bool·명령 크기를 검증하며 위치·dt·인벤토리를 클라이언트에서 받지 않는다.
- 능력 cooldown·아이템 소모·함정 접촉·승패는 kit에 있다. 서버 tick은 serve-race-rooms에서 진행하고, 두 seat가 연결되지 않으면 room.advance가 경기 시계를 진행하지 않는다. disconnect는 clear_inputs로 기존 axis/vx를 지운다. 연결 복구 후 재입력 seq는 자기 last_seq에 맞춰 증가한다.
- 기본 GFRoomService 변경은 기존 create_game 호출의 _start_game hook 추출과 선택 캐릭터의 공개 정보 추가다. 오목의 round+revision dispatch, seat/token 결합, viewer별 view 전송은 유지된다. 정적 검토에서 추가 오목 회귀 P1/P2는 보이지 않았고 실제 회귀 테스트 성공 여부는 이 리뷰가 판정하지 않는다.

코드는 리뷰 도중에도 변경될 수 있다. 위 줄 번호는 검토 시점 기준이며 수정 후에는 세 lifecycle 반례를 실제 두 클라이언트로 다시 확인해야 한다. 기본 이동·규칙 테스트 성공만으로 연결 복구와 재대전 UI의 성공을 대신할 수 없다.
