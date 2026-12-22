# 신규 경주 연결 뒤 editor 종료 누수의 독립 진단

2026-11-26. 제품 소스와 브라우저를 수정/사용하지 않고 `/private/tmp/gf-leak-review-509da6d` 격리 사본에서 Godot 4.7.2 headless editor 종료를 비교했다. 최초 sandbox 실행의 에디터 설정 저장 오류는 근거에서 제외했고, 필요한 설정 저장 권한을 승인받은 동일 명령으로 비교했다.

## 결과

| 대조 | 조건 | 실제 종료 결과 |
| --- | --- | --- |
| 기준 | git archive 509da6d, 기존 소스 | 16 resources/font RID 누수 없음 |
| 디렉터리 추가만 | 기준 + 신규 racing/characters | 누수 없음 |
| 신규 실행 연결 A | 위 사본 + 현재 launcher, 일치하는 feedback 시그니처와 room hook | ParseError 없이 16 resources + FontAdvanced RID 누수 |
| 최소 변형 B | A에서 registry.gd의 const preload를 경로 문자열로만 변경하고 create에서 load | 16 resources/font RID 누수 및 ERROR 없음 |
| 원본 복원 A | B의 registry만 원본 static preload로 복구 | 다시 16 resources + FontAdvanced RID 누수 |

A→B→A를 같은 격리 프로젝트/엔진/런처에서 비교했다. ‘기존부터 있던 무해한 경고’로 분류할 근거가 없다. 기본 로그의 `Orphan StringName: Node` 하나는 B와 기준에도 존재하지만 이번 16 resources/font RID 오류와 구분한다.

## 원인과 최소 수정

정적 의존성은 다음 고리로 연결된다.

`GFContent → GFModules.TYPES const preload → action.gd → GFActor → typed GFSession → GFContent`

신규 GFServantsKit는 GFContent의 integer_valid/is_number만 쓰지만 같은 스크립트가 module registry와 기존 2D actor/session 그래프를 로드한다. 신규 런처에서 경주 workbench를 참조하여 실제 컴파일 의존성에 추가한 뒤 레거시 그래프가 회수되지 않는다. 누수 목록도 modules/registry/content/session/actor/art_library/font 집합으로 일치한다. 엔진 내부의 정확한 refcount 사이클 구현까지 디버깅한 것은 아니지만, **registry의 정적 Script 참조를 끊는 한 파일 변형이 오류를 제거한다는 인과 대조**는 확인했다.

제품에 적용할 최소 수정안은 다음이다.

```gdscript
const TYPES = {
    "arcade": "res://addons/game_foundation/modules/arcade.gd",
    # 나머지 네 종류도 Script preload 대신 동일 경로 문자열
}

static func create(id: String) -> GFModule:
    return load(TYPES[id]).new() if TYPES.has(id) else null
```

저장소의 `.TYPES` 외부 사용은 GFContent의 `.has` 검사뿐이었다. 따라서 현재 소비자는 값이 Script인 것에 의존하지 않는다. 새 캐시나 임의 clear를 추가할 필요도 없다. 일반 회귀·생성 프로젝트·패키징 검사는 제품 수정 후 별도로 수행해야 한다. 숫자 검증을 장르 콘텐츠 로더와 분리하는 개선은 유용하지만 이번 종료 오류의 최소 수정에 필수는 아니다.

## 증거 로그

- `build/reviews/leak-diagnosis/baseline-clean.log`
- `build/reviews/leak-diagnosis/static-preload-leak.log`
- `build/reviews/leak-diagnosis/lazy-load-clean.log`
- `build/reviews/leak-diagnosis/static-restored-leak.log`

격리 사본의 중간 실험에서 새 경주의 feedback 3인자 호출과 기준 2인자 메서드가 맞지 않아 ParseError가 난 실행은 이 결과에서 제외했다. 위 A/B/A는 해당 시그니처를 일치시켜 ParseError 없이 수행한 결과다.

## 새 공통 캐릭터 API에서 별도로 확인한 P2

`characters/character_rules.gd:10`–`:16`은 environment/states가 Dictionary가 아니라고 오류를 쌓은 뒤 같은 값을 계속 순회·인덱싱한다. 잘못된 JSON 타입을 검사 오류 배열로 돌려주는 대신 런타임 오류가 날 수 있다. 해당 필드의 타입 실패 시 그 내부 검사를 건너뛰어야 한다.

또한 validator는 presentation의 세부 계약을 검사하지 않으므로 presentation={} 또는 frames=0을 허용한다. 소비자인 `deformable_character_2d.gd:24`, `:30`, `:44`는 texture/frames와 양의 frame 수를 전제한다. texture 존재/종류, frames 양의 정수, height 양수, body_split 허용 범위를 같은 검사 경계에서 확인해야 한다. 현재 trusted JSON이 정상인 것과 새 공통 validator가 안전한 것은 별개다. 이 항목은 소스로 확인한 검사-소비 불일치이며 잘못된 프로필을 실제 엔진에 투입해 실행한 검증은 하지 않았다.
