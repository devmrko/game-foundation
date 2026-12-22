# 캐릭터 특성과 외형을 설정으로 재사용하기

캐릭터마다 다른 기본 수치·환경 반응·능력 상태·버프/디버프를 같은 연산으로 합성하고, 2D 동작과 외형 변화에 연결합니다. 첫 소비 예제는 여섯 하인 경주입니다. 물을 뱉거나 함정 소유권을 바꾸는 게임 규칙은 해당 키트가 처리합니다.

## 사용하는 순서

1. `GFCharacterRules.validate(profile)`로 프로필을 검사합니다.
2. `stats(profile, environment_id, flags, effects)`로 현재 수치를 얻습니다. 원본 정의는 바뀌지 않습니다.
3. `add_effect(state, definition, profile)`와 `tick_effects(state, seconds)`로 효과를 적용·갱신·만료합니다.
4. `appearance(profile, flags, effects)`로 외형 배율을 얻고 `GFDeformableCharacter2D.update_state`에 전달합니다.

```gdscript
var state = {"effects": []}
var error = GFCharacterRules.add_effect(state, {
    "id": "small", "name": "축소", "seconds": 4.0,
    "modifiers": {"speed": 0.7, "hit_radius": 0.65},
    "appearance": {"scale": 0.65}
}, profile)
var current = GFCharacterRules.stats(profile, "winter", {"loaded": true}, state.effects)
GFCharacterRules.tick_effects(state, delta)
```

같은 효과 ID는 남은 시간을 더하지 않고 더 긴 시간으로 갱신합니다. 서로 다른 효과는 배율을 함께 적용합니다. 저항은 불리한 speed/accel/steer 배율을 완화합니다. `hit_radius`처럼 판정용 수치와 화면의 `scale`은 둘 다 설정해야 합니다. 시간 진행과 충돌 판정은 권위 실행기가 수행합니다.

`traits.debuff_immune: true`는 `polarity: debuff` 효과를 차단합니다. polarity 생략은 기존 효과와 호환되도록 debuff로 봅니다. `is_effect_immune(profile, definition)`으로 충돌 전 판정과 방어 피드백을 연결합니다. 면역인 효과는 add_effect가 오류 문자열을 반환하고 상태를 바꾸지 않습니다. 기존 두 인자 호출도 유지하며 면역이 필요하면 프로필을 전달합니다. 버프는 그대로 받으며 stats/appearance도 면역 효과의 배율을 무시합니다. 계절 반응은 별도 environment 설정으로 정합니다.

## 프로필

실제 완성 예시는 `../racing/servants.json`의 characters입니다.

| 필드 | 역할 |
|---|---|
| schema_version / id / name | 버전과 식별자·표시 이름 |
| stats | speed/accel/steer/resistance/hit_radius 등 기본 수치 |
| traits | 감지 거리·정보 종류 등 게임이 해석하는 상시 특성 |
| ability | 행동 처리기 ID·쿨다운·지속 시간 |
| environment | 환경 ID별 modifiers |
| states | active/loaded 등 상태별 modifiers/appearance |
| presentation | sprite2d 텍스처·프레임 수·높이·몸통 기준·선택 방향 텍스처 |

`GFCharacterRules`는 동화·경주 이름을 포함하지 않습니다. 환경 ID와 능력 처리기의 의미는 게임이 정합니다. `traits`는 게임별 확장을 위한 데이터이며 임의 설정만 넣으면 새로운 행동 코드가 자동 생기는 방식은 아닙니다.

## 2D 표현과 엔진 역할

`GFDeformableCharacter2D`는 Godot SpriteFrames/AtlasTexture와 MeshInstance2D를 사용합니다. 이동 거리에 따라 4포즈 등을 재생하고 멈추면 정지 프레임을 사용합니다. legs/arms/belly/scale은 발 기준으로 보간합니다. 원화의 3D 골격을 복원하는 기능은 아닙니다. 3D에서는 동일 수치·효과 설정을 소비할 수 있지만 이 2D 렌더러가 3D 애니메이션으로 자동 변환되지는 않습니다.

물리·충돌·동작 재생·입자·음향은 Godot 기본 기능을 우선합니다. 현재 경주는 평면 이동과 Shape2D의 이동 충돌 검사이며 점프/중력 플랫폼 게임은 아닙니다. [제작 기준](../CREATION_GUIDE.md)의 엔진 사용 표를 따릅니다.

## 배경과 진행 방향

`GFTrackLayout2D`는 진행/횡이동 좌표를 세로 또는 가로 화면에 투영하고 입력을 변환합니다. 세로 배경은 비율을 유지해 확대하고 카메라에 보이는 영역만 자릅니다. 가로 폭에 맞춰 그림을 비균일하게 늘리지 않습니다. 실제 사용은 `../racing/race_view.gd`를 참고하세요.

선택적 `traits.effect_durations`는 효과 ID별 지속 시간 배율(0.1~3)이다. add_effect는 복사본의 seconds/remaining에 적용하고 원본은 유지한다. 면역이면 기간 조정 전에 거부한다. 재적용도 같은 배율을 적용한다.

2D 종료 자세는 `GFDeformableCharacter2D.play_outcome("win"/"lose"/"draw"/"")`로 재사용한다. 점프/주저앉기 Tween은 게임 승패를 판정하지 않으며 빈 문자열로 취소·초기화한다.

저장/방출형 예제는 `traits.intake.resource`와 `ability.requires_resource`로 자원 선행 조건을 설명한다. 현재 경주 키트는 water1회분과 트랙 resources.water를 지원하며, 다른 자원·수량형 인벤토리가 자동 구현되는 계약은 아니다.
