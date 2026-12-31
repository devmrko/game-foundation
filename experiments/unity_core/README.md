# Unity C# Core & Item Pickup Contract Experiment

> 사계 마장, 여섯 하인, 한수씩 체스의 코드와 그림은 각각 다른 저장소에 있습니다. 아래의 `HorseRace`, `SixServants`, `games/...` 경로는 그 저장소의 것입니다.

[0038-game-framework-boundaries.md](../../docs/design/0038-game-framework-boundaries.md)의 1·2·4단계에 맞춘 최소 실험입니다.  
기존 Godot 게임(`games/six_servants`)과 고정 SDK(`addons/game_foundation`)를 수정하지 않고, 엔진 결합 지점 정리 + 엔진 중립 계약 fixture + Unity 호환(`netstandard2.1`, 외부 패키지 없음) C# 코어를 검증합니다.

## 1. 기존 Godot 구현의 엔진 결합 지점 목록

### 공통 실행 계약 (`addons/game_foundation/kits/`)
| 파일 | 현재 Godot 결합 | 엔진 중립 계약 의미 |
|---|---|---|
| `game_kit.gd` | `RefCounted`, `@abstract`, `Dictionary`, `Array` | 5개 연산: `dispatch` / `advance` / `view` / `snapshot` / `restore` |
| `game_session.gd` | `RefCounted`, `signal changed/occurred`, `duplicate(true)`, `GFContent.is_number` | 리비전 일치 검사, 복사 격리, 저장 형식/키트 버전 검사, 원자적 실패 |
| `game_result.gd` | `RefCounted`, `Array.duplicate(true)` | `error` 문자열 + 구조화 이벤트 목록 |

### 여섯 하인 규칙 (`games/six_servants/servants_kit.gd`)
| 영역 | 위치 | 현재 Godot 결합 | 분리 방향 |
|---|---|---|---|
| 콘텐츠 로드 | L30 | `FileAccess.get_file_as_string`, `JSON.parse_string`, `res://` | 엔진 연결부가 JSON/DTO를 로드해 코어에 주입 |
| 난수 | L19, L25, L64 | `RandomNumberGenerator` | 시드/결정적 공급자 인터페이스 주입 |
| 2D 충돌 판정 | L20-22, L268-280 | `CircleShape2D`, `RectangleShape2D(220,76)`, `Transform2D`, `collide_with_motion` | 엔진 연결부가 접촉 대상 ID와 `contact_fraction`을 전달하고 규칙이 승인/거절 |
| 아이템 획득 판정 | L282-301 | `advance()`가 빈 배열 `[]` 반환, `r.notice` 한국어 문자열로만 상태 기록 | 구조화 승인/거절 이벤트 + 사유 코드(`slot_occupied`, `opening_in_progress`, `box_respawning`, `out_of_range`, `duplicate_request`, `stale_revision`) 반환 |
| 화면 효과/시각 오프셋 | `race_view.gd` L89-109, L160 | `previous` vs `state` diff 및 `me.notice` 문자열 비교로 연출 트리거; `pos.y -= 20 + sin(...)` 부유 오프셋 | UI는 규칙 이벤트와 거절 사유 코드를 소비; 부유 아이콘 중심이 충돌 중심이 되지 않도록 연결부에서 분리 |
| 입력/방/UI | `race_workbench.gd`, `race_rooms.gd`, `race_screens.gd` | `Control`, `Input.get_vector`, `WebSocketPeer`, `JavaScriptBridge`, `Tween` | 엔진별 연결부(ViewAdapter / Transport)로 유지 |

## 2. 첫 적용 단위: 아이템 획득 상호작용 계약

흐름: **접촉 감지(엔진) → 획득 요청(`pickup_request`) → 보관 가능 여부 판정(코어) → 승인/거절 이벤트 → 획득/개봉 표시(엔진 UI)**

### 명령 (`dispatch`)
- `pickup_request`: `target_id`, `request_id`, `in_range`, `contact_fraction` (단일 즉시 판정)
- `pickup_batch_request`: 동일 틱 동시 접촉 후보 목록(`player_id`, `target_id`, `request_id`, `in_range`, `contact_fraction`)을 받아 `contact_fraction` 오름차순 + 동점 허용치(`0.0001`)로 공정 판정
- `consume_item`: 보관 중인 아이템 소비(테스트 및 두 번째 장르 소비 확인용)

### 거절 사유 코드 (`reason`)
UI가 별도 조건식으로 추정하지 않고 판정과 안내가 같은 코드를 공유합니다.
- `out_of_range`: 접촉/유효 범위 밖
- `box_respawning`: 상자 재생성 대기 중(`ready > 0`)
- `slot_occupied`: 이미 아이템 보관 중
- `opening_in_progress`: 다른 상자 개봉 진행 중
- `duplicate_request`: 이미 처리한 `request_id` 재수신(중복 적용 방지)
- `stale_revision`: `expected_revision` 불일치(원자적 거절)
- `unknown_target` / `unknown_player`: 유효하지 않은 식별자

### 구조화 이벤트
- `pickup_accepted`: `{ player_id, target_id, request_id, open_seconds }` (비밀 `loot` 미노출)
- `pickup_rejected`: `{ player_id, target_id, request_id, reason }`
- `pickup_opened`: `{ player_id, item_id }` (`advance`에서 개봉 완료 시 발행)
- `pickup_respawned`: `{ target_id }` (`advance`에서 상자 재생성 시 발행)

## 3. 구조 및 실행 (`spring-foundation` 계층 대응 UPM 패키지)

`devmrko/spring-foundation`의 `foundation-core` / `foundation-starter` + `interface → abstract class → 구현체` + `ErrorDescriptor` 패턴을 Unity UPM 패키지 구조에 1:1로 맞췄습니다.

- `packages/com.devmrko.game-foundation/` (단일 원본 UPM 패키지):
  - `package.json`: Unity Package Manager 매니페스트 (`com.devmrko.game-foundation` `0.1.0`)
  - `Runtime/Core/` (`GameFoundation.Core.asmdef`, `noEngineReferences: true` — 컴파일 수준에서 `UnityEngine` 참조 차단):
    - `ErrorContract.cs`: `ErrorCategory`, `IErrorDescriptor`, `ErrorDescriptor`, `GameBusinessException`, `FoundationErrors`, `PickupErrors`
    - `GameContract.cs`: `IGameKit` → `AbstractGameKit` (템플릿 경계) + `GameSession`
    - `Pickup/ItemPickupKit.cs`: 경주 비종속 아이템 접촉→승인/거절 이벤트→개봉 조정기(`ItemPickupKit : AbstractGameKit`)
    - `View/DragStepper.cs`: 좌우 끌기를 목록의 한 칸씩 선택으로 바꾸는 입력 규칙(놓은 뒤 유지 시간 포함). `View/LabelDeclutter.cs`: 우선순위대로 화면에서 겹치는 이름표를 숨기는 규칙. 사계 마장의 "끌어서 말 보기"·이름표 정리가 사용
  - `Runtime/Unity/` (`GameFoundation.Unity.asmdef` → `GameFoundation.Core`와 엔진 기본 `UnityEngine.UI` 참조):
    - `CaptureProbe.cs`: 자동 플레이 캡처 연결(`CaptureProbe`)과 포인터가 UI 위인지 확인(`PointerInput`). 브라우저 쪽 도구는 [`tools/`](tools/README.md)
- `src/GameFoundation.Core/GameFoundation.Core.csproj`: 위 `Runtime/Core/*.cs`를 그대로 컴파일하는 `netstandard2.1` 프로젝트 (파일 중복 없음)
- `fixtures/item_pickup_contract.json`: 엔진 중립 계약 입력·기대 이벤트·거절 사유·뷰어 마스킹 fixture
- `tests/GameFoundation.Core.Tests/`: `net8.0` 무의존성 실행기 — 공유 JSON fixture + 비경주 2차 소비자 + `ErrorDescriptor`/`AbstractGameKit`/UPM 경계 검증

```powershell
# 헤드리스 C# 코어·계약·패턴·UPM 경계 검증 (Unity 없이 실행)
powershell -File experiments/unity_core/test-core.ps1

```

Unity 프로젝트에서 쓰려면 `Packages/manifest.json`에 한 줄을 넣습니다. 경로는 이 저장소를 받은 위치에 맞춥니다.

```json
"com.devmrko.game-foundation": "file:../foundation/experiments/unity_core/packages/com.devmrko.game-foundation"
```

## Windows 검사 실행

`test-core.ps1`은 PATH의 `dotnet`에 SDK가 있는지 확인한 뒤 사용자 설치 경로를 검사합니다. 런타임만 설치된 `dotnet.exe`를 SDK로 잘못 판단하지 않습니다. 별도 경로는 `-DotnetPath <dotnet.exe 경로>`로 지정합니다.

좌석을 서로 바꿔도 같은 틱 시작 좌표에서 추격 가속을 계산해야 합니다. Space는 게임 행동에 배정하지 않으며, 중단·포커스 이탈 시 대기 행동을 비웁니다. 결승 연출은 실제 도착 위치와 승패를 사용하며 두 캐릭터를 같은 위치로 옮기지 않습니다.


## Native UI 사용과 검증

이 어댑터의 최소 환경은 Unity 6.6이며 기본 uGUI 2.6.0을 사용합니다. 코어의 .NET 무의존성 계약에는 uGUI를 넣지 않습니다.

`NativeUiSurface`는 비균등 화면 배율 대신 CanvasScaler 한 개의 균일 배율, safe area, 실제 레이아웃, ScrollRect, 고정 주 행동 버튼, 표준 Button의 선택·눌림·비활성 상태를 제공합니다. 메뉴 그림은 `Image.preserveAspect`로 원본 비율을 유지합니다. `TitleAndMenuHud2D`와 `ServantsMenuContent`는 여섯 하인 예제의 화면·문구이며 다른 장르의 공통 규칙으로 간주하지 않습니다.

검증 순서는 작은 메뉴 샘플 → 원본 비율·선택 표시 확인 → 세로/가로 스크롤 → 실제 마우스·터치·키보드 → 한 판의 결과입니다. 빌드 성공을 입력·디자인 검증으로 기록하지 않습니다. 브라우저 실물 배율과 DPR, 200% 글자, 화면 회전도 따로 확인하세요. 개발용 빌드와 공개 배포 빌드를 구분합니다.

## 웹 빌드

`Editor/GameBuild.cs`가 두 Unity 게임의 웹 빌드를 맡습니다. 게임의 빌드 클래스에는 다른 점만 적습니다.

```csharp
GameBuild.Describe("나의 게임", "0.1.0", runInBackground: false);
GameBuild.EnsureScene(() => EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single));
GameBuild.IncludeShaders("Standard");          // 실행 중에 만드는 재질이 쓰는 셰이더
GameBuild.Web(new WebPage { KeepInBrowser = true });
```

- 결과는 `Builds/WebGL`입니다. 빌드할 때마다 그 폴더를 비우고 새로 만듭니다.
- 웹 페이지는 `WebGLTemplates~/GameFoundation`을 `Assets/WebGLTemplates/`로 복사해 씁니다. 복사본은 커밋하지 않고, 고칠 때는 공통 쪽을 고칩니다.
- `WebPage`로 바꿀 수 있는 것: 받은 데이터를 브라우저에 남길지, 그리는 픽셀 상한, 탭이 가려진 것을 들을 게임 오브젝트, 검색용 설명.
