# 장르 필수 요소 선검증과 아케이드 레이싱 공통 틀

새 장르나 게임 기능을 구현할 때 개별 게임에 기능을 즉흥적으로 덧붙이지 않고, 먼저 장르 필수 요소를 확인해 Foundation 공통 틀로 분리한 뒤 게임에 조립하는 원칙과 아케이드 레이싱 공통 계약을 정의한다. 2026-11-29 여섯 하인 Unity 실험(`experiments/unity_core/`) 검증을 바탕으로 작성했다.

이 문서는 [엔진 위에서 장르와 콘텐츠를 조립하는 Foundation](0038-game-framework-boundaries.md)과 [재사용·품질 검사 설계](quality-contract.md)를 보완한다. 아케이드 레이싱 공통 모듈은 해당 장르에 선택 조립하며, 보드·퍼즐 등 무관한 장르에 강제하지 않는다.

## 1. 향후 모든 장르에 적용할 개발 원칙

1. **장르 필수 요소 선검증**: 새 장르·기능 구현 전에 공개 설계 자료·사례를 확인해 해당 장르에서 빠지면 완성도가 크게 떨어지는 핵심 요소를 먼저 목록화한다.
2. **공통 틀 우선 구현**: 여러 게임이 재사용할 규칙과 연출은 게임별 스크립트에 중복 작성하지 않고 Foundation 공통 인터페이스/컴포넌트로 먼저 만든다.
3. **엔진 중립 Core와 얇은 Adapter 분리**:
   - Core(`Runtime/Core`)는 엔진 참조 0건(`noEngineReferences: true`)을 유지한다.
   - Adapter(`Runtime/Unity` 등)는 게임 규칙을 복제하지 않고 `GameSession.Occurred` 이벤트 구독과 `View(viewer)` 프로젝션만으로 카메라·HUD·시각·사운드를 구동한다.
4. **설계 패턴 및 모듈 크기 상한**:
   - 규칙 교체 지점은 Strategy(`IPickupSlotPolicy`, `ICharacterAbility`, `IRankLootPolicy`, `ISlipstreamPolicy`), 공통 실행 골격은 Template Method(`AbstractGameKit`), 연출·오디오 연동은 Observer(`GameSession.Occurred`), 오류 응답은 구조화된 `ErrorDescriptor`로 통일한다.
   - 단일 거대 클래스(God-class)를 방지하기 위해 Core·Adapter 모두 파일당 500줄 이하를 자동 검사로 강제한다.
5. **조작 인체공학 기본값**: 키보드 기본 조작은 오른손 이동(방향키)·왼손 행동(`Z`/`X` 등)처럼 손 배치가 자연스럽고 보조키와 충돌하지 않도록 구성하며, HUD 안내 문구와 실제 입력 매핑을 항상 일치시킨다.
6. **증거 구분(Q6)**: 헤드리스 자동 테스트 통과와 실제 엔진 에디터 Play·화면·사운드 확인을 구분해 보고한다.

## 2. 아케이드 아이템·능력 레이싱 공통 계약 (6종)

아케이드 아이템·능력 레이싱(또는 유사 2D 탑다운 경쟁 게임)을 조립할 때 아래 6가지 공통 구성을 기본 틀로 사용한다.

| 영역 | 공통 인터페이스 / 컴포넌트 | 역할과 계약 |
|---|---|---|
| **1. 순위 기반 아이템 분배** | `IRankLootPolicy` / `RankWeightedLootPolicy` | 선두는 방어·견제, 후발·큰 격차 구간은 역전/가속 아이템 비중을 높인다. 감지 능력 보유자가 이미 미리본 상자의 극성 계약은 깨지 않는다. |
| **2. 소프트 추격 (슬립스트림)** | `ISlipstreamPolicy` / `DefaultSlipstreamPolicy` | 속도 강제 조작(하드 러버밴딩) 대신 앞 주자 후방 라인을 유지한 플레이어에게 충전 후 일시 가속을 부여한다. |
| **3. 바닥 트랙 기믹** | `TrackZoneService` / `TrackZoneDef` | 부스트 패드·둔화 구간 등 라인 선택 리스크-리턴을 플레이어별 쿨다운과 스윕 충돌로 공통 처리한다. |
| **4. 피격 후 무적 (I-Frames)** | `HitProtectionState` | 함정·장애물 피격 직후 일정 시간 무적을 부여하고 캐릭터 깜빡임으로 표시해 연쇄 피격(스턴락)을 방지한다. |
| **5. 시야 보완 HUD & 카메라 타격감** | `TrackProgressHud2D`, `CameraRig2D` | 세로 진행 미니맵(구간·내 위치·상대 위치), 화면 밖 상대 방향/거리 화살표, 슬립스트림 게이지, 속도 연동 줌, 피격/부스트 화면 흔들림을 제공한다. |
| **6. 이벤트 기반 효과음 (SFX)** | `ProceduralSfx2D` | `GameSession.Occurred` 구독으로 카운트다운·출발·상자·부스트·피격·승패 효과음을 기본 재생하며 음소거 토글(`M`)과 `RegisterClip` 커스텀 음원 교체를 지원한다. |

## 3. 자동 검증 기준 (Unity 실험 패키지 기준)

`experiments/unity_core/tests/GameFoundation.Core.Tests` 실행 시 아래 항목을 항상 함께 검증한다.

- `GameFoundation.Core.asmdef`의 `noEngineReferences: true` 및 `Runtime/Core` 내 `UnityEngine` 참조 0건
- `Runtime/Core` 및 `Runtime/Unity` 모든 `.cs` 파일 500줄 이하
- 순위별 아이템 분포 편차(후발 역전 가속 > 선두 가속), 슬립스트림 발동, 부스트 패드 적용 및 쿨다운, 피격 후 무적의 연쇄 함정 차단, 카운트다운/출발 이벤트 발행
- 캐릭터 밸런스 편차 허용 범위(12% 이내) 유지

## 4. 현재 구현 범위와 남은 항목

- **구현 및 헤드리스 검증 완료**: `experiments/unity_core/packages/com.devmrko.game-foundation/` 내 위 6종 공통 모듈과 `SixServantsRaceKit` / `SixServantsUnityDemo` 연동 (`210/210` 자동 검증 통과).
- **미검증/후속 항목**: Unity 에디터 실플레이 화면·오디오 체감 검증, Godot `addons/game_foundation/` 측 동일 계약 이식 여부 결정, 데이터 파일(`game.json`) 기반 외부 설정 로딩 연결.
