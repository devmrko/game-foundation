# 그래픽 선택과 다른 에셋 연결

Game Foundation 0.4.2은 게임 규칙과 그래픽을 분리합니다. 기본 2D 픽셀 자산을 바로 쓰거나 Godot의 표준 자원에서 PNG·애니메이션·배경을 교체할 수 있습니다.

## 화면에서 바꾸기

1. 예제를 선택하고 `콘텐츠 편집`을 엽니다.
2. `그래픽`에서 초원 마을 또는 돌의 던전을 선택합니다.
3. `캐릭터`에서 수정할 캐릭터를 이름으로 선택하고 외형을 고릅니다.
4. `적용 후 새로 시작`을 누르고 준비 화면에서 `플레이`합니다. 원본 예제 JSON은 유지되고 편집본을 로컬 저장합니다.

테마는 `presentation.theme`, 개별 외형은 `characters.<id>.skin`에 저장됩니다. 등록된 외형은 `human_explorer`, `human_guide`, `knight`, `ranger`, `rogue`, `mage`, `goblin`입니다. 외형을 지정하지 않은 캐릭터는 테마의 기본 외형을 사용합니다. 표시색은 이름·선택 표시의 색이며 원본 그림 전체를 재색칠하지 않습니다.

테마나 캐릭터를 바꿔도 같은 장르 모듈과 물리 충돌을 사용합니다. 편집 후 진행을 새로 시작하는 정책과 콘텐츠 지문 검사는 기존과 같습니다. 이전 콘텐츠의 저장을 자동으로 옮겨 주지는 않습니다.

## 기본 자원과 출처

| 역할 | 구현·자료 |
| --- | --- |
| 캐릭터 대기·이동·피격 | Godot AnimatedSprite2D + SpriteFrames `.tres`, 생성 모험가·안내자·0x72 PNG 프레임 |
| 초원 배경 | TileMapLayer + TileSet, Kenney Tiny Town 1.1 |
| 던전 배경·물품·무기 | TileMapLayer + TileSet·Texture2D, DungeonTileset II 1.7 |
| 수집·피격·수확·득점 표시 | CPUParticles2D, Label, Tween |
| 공격 표현 | 원본 무기 PNG와 Tween 회전 |
| 효과음 | AudioStreamWAV·AudioStreamPlayer. 기본 꺼짐 |

PNG·SpriteFrames·TileSet은 Godot의 기본 지원 방식입니다. Kenney나 0x72라는 한 제작자를 업계 전체의 유일한 표준이라고 주장하지 않습니다. 현재 자산은 2D 픽셀 스타일의 출발점입니다.

청록 코트 모험가는 사용자 확인 원화의 4방향 정지 포즈와 4방향×4프레임 걷기 시트를 사용합니다. 초록 코트 안내자도 같은 화풍의 별도 원화·4방향 걷기 시트를 사용합니다. 이전 LPC 자원은 고지와 함께 보관합니다. 기존 작은 캐릭터는 좌우 방향의 대기·이동 프레임과 일부 피격 프레임을 제공합니다. 고블린의 별도 피격 프레임이 없을 때는 기본 프레임과 색상 효과를 사용합니다. 기본 모험가는 4방향×3포즈 킥을 추가로 제공합니다. 다른 외형의 킥은 기존 이동 프레임을 사용하는 대체 표현입니다. 킥에는 무기가 표시되지 않습니다. 모든 외형에 전신 공격·피격 애니메이션이 있는 것은 아닙니다. 스포츠 공·필드 표시와 작물의 성장 표현 일부는 기본 도형을 유지합니다.

라이선스와 취득 경로는 [외부 구성요소](../addons/game_foundation/THIRD_PARTY_NOTICES.md), 고정 리비전과 실제 파일 해시는 [자산 잠금 파일](../addons/game_foundation/art/assets.lock.json)을 확인하세요. 이미지 파일은 변경하지 않았고, 배치·확대·프레임 연결은 엔진 자원에서 처리합니다.

## 다른 캐릭터 PNG 연결

소비 프로젝트의 Godot 에디터에서 다음 순서로 연결할 수 있습니다. 웹 편집기의 임의 파일 업로드 기능은 아직 없습니다.

1. 재배포 조건을 확인한 PNG 또는 스프라이트시트를 프로젝트에 넣습니다.
2. SpriteFrames 자원을 만들고 `idle`, `run`, `hit` 애니메이션을 구성합니다. 여러 PNG를 넣거나 SpriteFrames의 스프라이트시트 프레임 추가 기능으로 영역을 선택할 수 있습니다.
3. 대기·이동은 반복, 피격은 일회성으로 설정하고 `.tres`로 저장합니다.
4. 공통 기반에 새 외형을 추가할 때는 `GFArtLibrary.SKINS`와 `frames_for`가 찾는 `<id>_frames.tres`를 함께 갱신합니다. 소비 프로젝트마다 공통 로직을 복제하지 않습니다.
5. 콘텐츠의 `skin`을 새 ID로 바꾸고 `bash scripts/test.sh`와 실제 화면에서 크기·기준점·애니메이션을 확인합니다.

모험가의 `<id>_look.tres`는 GFCharacterLook 리소스이며 표시 높이 112px·발 기준·여백·필터·무기 위치를 관리합니다. 원화와 걷기 시트의 해상도가 달라도 같은 발 위치와 표시 높이를 사용합니다. 안내자는 같은 리소스로 100px 표시 높이와 어깨 옆 상호작용 표시를 관리하며, 기존 작은 캐릭터는 2배·y=-18을 유지합니다. 충돌 반지름 14와 게임 규칙은 별도입니다. 새 자산은 먼저 [제작 원칙](../addons/game_foundation/CREATION_GUIDE.md)을 따릅니다.

## 다른 배경 연결

`presentation/resources/meadow.tres`와 `dungeon.tres`는 `GFArtTheme` 자원입니다. Godot Inspector에서 TileSet·바닥 타일·기본 외형·소품·효과색을 확인할 수 있습니다. 타일맵은 16px 원본을 2배 확대해 32px 셀로 배치합니다.

새 테마를 만들면 자원 ID를 `GFArtLibrary.THEMES`에도 등록합니다. 현재 두 테마의 장식 배치는 `GFTerrain`에서 제공합니다. 임의 맵 파일을 자동으로 받아들이는 에디터는 아직 없으며, 배경 장식은 충돌을 만들지 않습니다. 통행을 막는 장애물은 콘텐츠의 `obstacles`로 따로 정의합니다.

## 공통 효과 연결

장르 규칙은 이미지 경로 대신 `feedback(kind, position)` 신호를 알립니다. 공통 표현 계층이 `collect`, `hit`, `hurt`, `plant`, `water`, `harvest`, `goal`, `reward`, `kick`을 받아 파티클·문구·선택적 소리를 재생합니다. 규칙이 장르별 그래픽 파일을 직접 참조하지 않도록 유지합니다.

## 배포와 재생성

표준 `.tres` 자원은 소스에 포함되므로 소비 프로젝트에서 별도 변환 도구가 필요하지 않습니다. 포함한 원본 에셋으로 기본 자원을 다시 만들 때만 다음 명령을 사용합니다.

```sh
bash scripts/godot.sh --headless --editor --import --quit
bash scripts/godot.sh --headless --script res://scripts/build-art.gd
```

이 명령은 기본 SpriteFrames·테마 자원을 다시 쓰므로, 직접 편집한 자원을 보존하려면 다른 이름으로 복제해 등록하세요. `python3 scripts/package-addon.py`와 프로젝트 생성기는 PNG·TRES·폰트·출처·라이선스를 함께 포함합니다.


## 승인 모험가 리소스 다시 만들기

`art/hero/` 또는 `art/guide/`의 PNG를 변경했을 때만 `scripts/build-hero-art.gd`를 실행합니다. PNG는 수정하지 않고 알파 영역을 읽어 AtlasTexture의 영역·여백을 설정합니다. 생성 원화와 원본 메타데이터·해시는 패키지에 포함됩니다. 보관된 이전 LPC 크레딧과 기존 CC0 고지도 유지합니다.

```sh
bash scripts/godot.sh --headless --script res://scripts/build-hero-art.gd
```

개발용 렌더링 확인은 그래픽 장치를 사용할 수 있는 환경에서 `scripts/render-character-preview.gd`로 `build/character-preview.png`를 생성합니다. 이것은 같은 GFWorld/GFActor를 그린 비교 장면이며 브라우저 수동 조작 확인과 구분합니다.

킥은 GFActor.start_action의 AnimationPlayer가 준비·접촉·마무리를 재생하며, 스포츠 모듈이 접촉 콜백에서 거리·방향·경기 상태를 확인하고 공 속도를 갱신합니다. 접촉은 0.10초, 전체 동작은 0.36초이며 동작 중 이동·연타는 막습니다. 공의 회전 무늬·짧은 잔상은 표현만 담당합니다.
