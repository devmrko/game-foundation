# 캐릭터·배경·이야기 제작 틀

이 문서는 **Godot 개발자용 하위 리소스 연결과 준비된 샘플 미리보기**를 설명합니다. 자연어 생성·수정·버전·게임 적용을 위한 웹 제작 화면은 원본 저장소의 studio/README.md를 참고하세요. Studio 서버/웹은 애드온 ZIP이나 소비 게임에 포함하지 않습니다. 이 파일 템플릿만으로 사용자 제작 목표가 충족되었다고 평가하지 않습니다.

2D 또는 3D 샘플을 선택해 이미 연결된 캐릭터·배경·분기 이야기를 미리 보고, 정의 파일과 원본 장면을 바꾸며 새 콘텐츠 팩을 만들 수 있습니다. 게임 규칙과 별개로 원본 소재·외형 리소스·배치 지점·이야기 ID의 연결을 관리합니다.

게임 선택 화면의 `캐릭터·배경·이야기`에서 2D/3D를 고르고 대화·선택·장소 이동을 실행합니다. 프로그래밍 없이 새 원화나 모델 자체를 제작하는 편집기는 아닙니다. 제작 도구의 결과를 받아 게임에 연결하는 틀입니다.

## 바로 쓸 파일

3D 동작 연결의 정본은 모델 profile의 idle/run/kick입니다. required_animations는 추가 존재 검사이며 동작 이름을 바꾸는 매핑이 아닙니다. 미리보기 배경은 루트의 PlayerSpawn/GuideSpawn Marker를 정의 목록에도 선언해야 합니다. 이야기의 player_character를 플레이어로 사용하며, 아직 대사에 쓰지 않은 캐릭터를 팩에 먼저 추가할 수 있습니다. 2D 인물은 이야기 position을 사용하고 3D 미리보기에서는 GuideSpawn을 기준으로 60픽셀/미터 비율로 배치합니다. 이는 자유로운 3D 맵 저작 도구가 아닙니다.

- templates/player_2d.json·guide_2d.json·archivist_2d.json: PNG/SpriteFrames/GFCharacterLook 연결.
- templates/player_3d.json·guide_3d.json·archivist_3d.json: 원본 GLB/GFCharacterModel3D와 골격 동작 연결.
- templates/world_2d.json·world_2d.tscn: TileMapLayer·배치 지점이 있는 2D 배경.
- templates/world_3d.json·world_3d.tscn: 미터 단위의 바닥 충돌·조명·카메라·배치 지점이 있는 3D 배경 시작 장면.
- templates/character_2d_brief.md·character_3d_brief.md: 외형 시안·원본 제작·내보내기·실제 동작 검토 시트.
- templates/world_2d_brief.md·world_3d_brief.md: 동선·미술·배치·충돌·카메라·검증 시트.
- templates/story_brief.md: 목표·인물·장소·사건·선택·결과의 작성 시트.
- samples/story.json: 실제 실행되는 기존 Foundation 이야기 형식.
- samples/adventure_2d.json·adventure_3d.json: 위 파일을 조합한 팩.

GFCreationPack.open으로 검사하고 make_character·make_world·make_story로 인스턴스를 만듭니다. 없는 리소스/동작/배치 지점, 차원/단위 불일치, 이야기의 누락 인물/장소를 검사합니다. 리소스의 크기·이용 조건이 미술적으로/법적으로 적절한지 자동 보장하는 검사는 아닙니다.

## 2026-11-26 공식 자료 비교와 기본 선택

현재 프로젝트에는 실제 사용 중인 Godot 리소스·기존 분기 실행기를 기본으로 유지합니다. ‘최선’은 작업 종류·비용·플랫폼에 따라 달라집니다. 다음 선택은 기존 Godot 4.7.2/웹 기반과 의존성 수, 실제 확인 범위를 기준으로 한 판단입니다.

| 작업 | 기본 흐름 | 비교한 대안과 범위 |
| --- | --- | --- |
| 2D 캐릭터 | 원본 편집 파일 → 투명 PNG → SpriteFrames/GFCharacterLook | [Aseprite 스프라이트시트](https://aseprite.org/docs/sprite-sheet/)는 프레임·태그·내보내기를 위한 도구 후보. Aseprite 자동 실행/JSON importer는 이번에 추가하지 않음 |
| 2D 배경 | TileSet·TileMapLayer와 네이티브 .tscn, 충돌/배치 지점 분리 | [TileMapLayer](https://docs.godotengine.org/en/stable/classes/class_tilemaplayer.html)는 현재 엔진 기본 지원. [LDtk](https://ldtk.io/)는 자동 타일·엔티티 배치가 필요한 별도 레벨 편집 후보이며 importer를 아직 포함하지 않음 |
| 3D 캐릭터 | Blender 등 원본 → GLB/glTF → GFCharacterModel3D | [Godot 권장 3D 형식](https://docs.godotengine.org/en/stable/tutorials/assets_pipeline/importing_3d_scenes/available_formats.html)은 glTF 2.0. .blend 직접 가져오기는 Blender 설치가 필요해 배포 기본은 GLB. 기존 KayKit을 실제 샘플로 유지 |
| 3D 배경 | 모듈형 .tscn + 충돌·조명·카메라·배치 지점 | [GridMap](https://docs.godotengine.org/en/stable/tutorials/3d/using_gridmaps.html)은 격자형 도시/던전 확장 후보. 현재 샘플은 네이티브 시작 장면이며 지형 생성기·도시 제작기·내비게이션 자동 베이크는 없음 |
| Godot 대화/조건 | 기존 GFSession의 검사된 JSON 분기를 이번 기본 실행기로 재사용 | [Dialogue Manager](https://github.com/nathanhoad/godot_dialogue_manager)는 텍스트 중심 비선형 대화 편집 우선 비교 후보. 확인한 README는 4 계열에 Godot 4.6+를 요구. 설치·실행·어댑터 검증은 아직 안 함 |
| 대화 연출/비주얼 노벨 | 원화·초상·효과·연출 요구를 먼저 기록 | [Dialogic](https://dialogic.pro/)는 대화/비주얼 노벨 중심 후보. 이번 런타임에 포함하지 않았고 기존 JSON을 자동 변환하지 않음 |
| 긴 분기 서사 | 작가용 원본과 게임 효과 연결을 분리 | [Ink/Inky](https://www.inklestudios.com/ink/)는 집필·즉시 미리보기·JSON 출력에 적합한 비교 대상. Ink JSON과 Foundation JSON은 다르며 Godot 연동은 별도 검증 필요 |

위 자료의 기능은 공식 문서/README를 확인한 내용입니다. 도구 간 품질·속도·사용성을 직접 비교 측정한 결과는 아닙니다. 새 도구를 자동 설치하거나 완전 호환이라고 표시하지 않습니다.

## 캐릭터 만들기

1. 역할·체형·머리·복장·색·시점·실제 크기를 작성합니다. 좋은 공식 참조에서 적용할 특징을 구체적으로 적습니다.
2. 기준 캐릭터 한 개와 필요한 짧은 동작부터 확인합니다. 기본 사람 외형은 승인된 2D 모험가와 별도의 KayKit 3D이며 자동 변환한 같은 인물이 아닙니다.
3. 2D는 알파·방향·프레임·발 기준·필터·소켓 위치를 맞춥니다. 3D는 축·1단위=1m·피벗·재질·골격·대기/이동/행동 이름·접촉 시점을 맞춥니다. 리깅 재지정이 자동으로 된다고 가정하지 않습니다.
4. source에 원작자/원본·버전/해시·사용 조건을 기록합니다. AI 원화는 투명 배경·셀 경계·일관성을 확인하고 3D 모델/골격을 완성한 것으로 세지 않습니다.
5. 실제 배경과 플레이어·안내자를 함께 놓고 크기·명암·가림·동작을 검토합니다.

2D의 skin은 현재 Foundation의 방향/행동 방식을 선택하며 profile은 외형·프레임·표시 높이를 담습니다. 기본 idle/run/hit 별칭을 유지합니다. 생성 프로젝트에는 정의 JSON과 외형 .tres를 content/에 복사해 공통 라이브러리 원본을 직접 편집하지 않게 합니다.

## 배경 만들기

장소 ID, 크기·단위, 통행 가능 영역, 실제 충돌, 시작/인물/출구 배치 지점, 카메라, 전경 가림, 이야기 조건을 작성합니다. 2D 타일의 이음새·타일 크기, 3D 모듈의 연결·축·원점을 먼저 맞춥니다. 장식과 충돌/내비게이션을 분리하고 시작 지점이 막혀 있지 않은지 실제 실행으로 확인합니다.

현재 2D 샘플의 나무·건물은 장식입니다. 이야기 팩의 장애물 정보와 소재 미리보기의 장식/배치는 별개이며 자동으로 충돌로 변환하지 않습니다. 3D 기본 배경은 충돌 바닥을 제공하지만 실제 도시·코트·트랙을 만드는 완성 키트는 아닙니다.

## 이야기 만들기

story_brief.md로 등장인물의 목적→사건→선택→조건→결과를 작성하고 story.json에서 안정 ID로 연결합니다. 현재 make_story는 기존 GFSession을 재사용합니다. 이야기의 인물/장소 ID를 2D/3D 소재에 연결해 미리보기에서 같은 대화·조건·장소 전환을 시험할 수 있습니다.

3D 소재 미리보기에는 기존 이야기의 논리만 연결합니다. GFSession의 2D 위치를 3D 물리 좌표로 저장하거나 변환하지 않습니다. 자유 이동하는 3D 게임 전체에 퀘스트·전투·저장을 통합한 기능과 구분합니다. 시간·장르별 목표·연출 이벤트의 통합은 후속 키트 어댑터가 맡습니다.

새로 만들 때는 앞의 templates와 samples를 복사하거나 프로젝트 생성기의 adventure2d/adventure3d를 사용합니다. 생성된 content/game.json·character_brief.md·world_brief.md·캐릭터/배경 정의·외형 .tres·배경 .tscn·story.json·story_brief.md를 편집합니다. 모델·프레임·엔진 기능은 버전이 고정된 애드온에서 재사용합니다.
