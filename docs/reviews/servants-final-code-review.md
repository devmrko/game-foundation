# 여섯 하인 경쟁·공통 캐릭터 최종 독립 코드 검토

2026-11-26 안정 UI 배포 잠금 중 소스만 재검토했다. 제품·서버·브라우저를 변경하거나 실행하지 않았고, 전달받은 full test 성공을 이 리뷰의 독립 실행 결과로 주장하지 않는다. 이전 세 lifecycle 발견, 공통 프로필 검사, 수치/효과 합성, 외형 변형과 서버 redaction을 확인했다.

추가 P1은 발견하지 못했다. **P2 두 건**을 먼저 root에게 전달했다.

## F1 — P2: 유효한 한 프레임 프로필이 정지 상태 렌더링에서 실패한다

- 위치: `characters/character_rules.gd:24`; `characters/deformable_character_2d.gd:35`, `:50`, `:60`–`:61`.
- 반례: 정상 4프레임 프로필을 복사하고 presentation.frames=1로 바꾼다. validator의 허용 범위는 1~64이므로 통과하고 configure도 프레임 하나를 만든다. `update_state({"vx":0}, 0.1)`는 정지 프레임을 1로 지정한다. run의 유일한 프레임은 0이므로 get_frame_texture(run,1)이 범위를 벗어나고 이후 frame.region 접근도 실패한다.
- 영향: 정적 캐릭터 한 장을 같은 공통 외형 API에 연결하려는 정상 사용이 깨진다. 현재 네 경주 프로필은 4프레임이므로 그 샘플 전체가 즉시 고장 난다는 뜻은 아니다.
- 최소 개선: 정지 프레임은 `mini(1, frame_count-1)`로 고른다. 또는 최소 2프레임을 요구하는 계약을 validator와 문서에 맞춰야 한다. 정적 외형도 지원하려는 공통 API에는 전자가 적절하다.

## F2 — P2: 효과 중첩 순서에 따라 축소 외형과 충돌 크기가 달라진다

- 위치: `racing/servants_kit.gd:147`, `:159`, `:165`, `:180`–`:182`; `characters/character_rules.gd:54`–`:58`.
- 반례: sleep 효과가 남아 있을 때 shrink 함정에 걸린다. effects=[sleep,shrink]로 두 효과가 공존한다. appearance 합성은 shrink.scale=0.65를 적용한다. 반면 status는 effects[0].id인 sleep이고 충돌 계산은 status==shrink만 보므로 몸 반경은 16이다. 반대 순서로 effects=[shrink,sleep]이면 외형은 같지만 반경은 10이다.
- 영향: 같은 활성 효과 집합과 같은 외형인데 적용 순서에 따라 아이템/함정 접촉 판정이 달라진다. 축소가 화면에 반영돼도 먼저 걸린 sleep이 끝날 때까지 축소 충돌 효과를 얻지 못한다. 복수 효과는 add_effect가 실제 지원하므로 장래 가상의 계약만을 지적하는 것이 아니다.
- 최소 개선: 축소 활성 여부는 모든 effects에서 확인하거나 공통 합성 결과에 권위 충돌 크기를 따로 정의한다. 단일 status는 표시용 요약으로만 사용하고 판정의 정본으로 쓰지 않는다. sleep→shrink와 shrink→sleep의 충돌 결과를 비교한다.

## 이전 발견의 수정 확인

| 항목 | 현재 소스에서 확인한 수정 |
| --- | --- |
| 연결 종료/상대 퇴장 뒤 복구 조작 숨김 | race_workbench.gd:168에서 own connected와 room.phase를 playing 계산에 포함하며 :170의 별도 room_toolbar를 online/token 상태에서 유지한다. CLOSED 전환 시 _refresh도 호출한다(:140–:143). |
| 재대전 모달 잔류 | :215에서 dismissed_round를 저장하고 :194에서 같은 finished round의 모달 재등장을 막는다. 새 playing state에서 modal.hide/resume.hide를 명시한다(:246). |
| left ACK 후 null socket 접근 | :137의 패킷 루프와 :140의 CLOSED 검사에 socket!=null이 추가되어 _receive(left)가 socket을 비워도 후속 메서드를 호출하지 않는다. |
| malformed environment/states 검사와 presentation 누락 | GFCharacterRules:10–:16은 잘못된 필드 타입을 반환/continue로 차단하고 modifier/appearance를 검사한다. sprite2d의 경로·양의 프레임 수·높이·split 검사가 추가됐다(:20–:27). deformable.configure는 검사 오류 배열을 반환하고 리소스 존재/폭을 확인한다. F1은 이 보강 이후에도 남은 유효 입력의 경계값이다. |
| editor 종료 누수 최소 수정 | registry의 TYPES는 경로 문자열이고 create에서 load한다. 앞선 격리 A/B/A에서 검증한 정적 참조 절단과 일치한다. 레거시 GFContent의 .TYPES.has 사용도 유지된다. |

## 수치·표현·권위 경계

캐릭터 기본 stats와 environment/state 배율을 합성한 뒤 효과의 둔화 배율을 저항에 따라 완화한다. 현재 stout의 loaded resistance=0.4×1.75=0.7, frost의 summer/winter speed 배율, stretch active speed 배율은 JSON에서 실제 소비된다. 능력 시간도 profile.ability에서 읽는다. 모든 장르의 능력 실행을 일반화한 구현은 아니며, 경주 고유 능력은 kit의 ability ID 분기에 남아 있다.

외형은 공통 SpriteFrames와 메시 변형에서 다리·팔·배·전체 배율을 적용하고, 경주 화면이 자체 변형 메시를 복제하지 않는다. 현재 정해진 사각 시트·분할점에 맞춘 2D 변형이며 본 리깅/3D 스켈레톤이나 임의 캐릭터 체형의 자동 대응은 아니다. 기존 legacy GFActor/GFSession의 공개 상태 계약은 이 새 외형 노드로 대체하지 않았다.

view(viewer)는 서버에서 상대 item/notice와 내부 입력 정보를 제거하고, 청각 trait의 거리 조건에서 inventory와 trap 정보를 제공한다. 새 effects와 합성 appearance는 현재 걸린 상태/외형 표현의 공개 정보이고 상대의 미사용 인벤토리를 직접 담지 않는다. snapshot은 room의 내부 저장용으로 남아 있으며 socket 응답은 seat별 view를 사용한다. 이번 검토에서 새로운 비공개 인벤토리/숨은 함정의 직접 노출 P1/P2는 확인하지 못했다.

현재 config의 sense.inventory/traps 값은 모두 true이며 실제 view의 세부 공개 여부는 sense 존재·range를 사용한다. 향후 이 bool을 개별 비활성화 기능으로 공개할 경우에는 각 flag를 읽도록 계약과 소비를 맞춰야 한다. 현재 지원 샘플에 없는 설정 조합을 새 P2로 확대하지 않았다.

이 보고서는 시각적 재미·밸런스·실제 두 클라이언트 lifecycle 성공을 점수화하지 않는다. F1/F2 수정 후 그 경계 사례와 기존 QA의 안정 배포 검증을 분리하여 확인해야 한다.
