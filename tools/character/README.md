# 캐릭터 만들기 도구

처음이면 [캐릭터 그림 만들기](../../docs/character-guide.md)를 먼저 봅니다. ComfyUI 설치부터 그림을 고르는 데까지 순서대로 적혀 있습니다.

캐릭터 외형을 정의 파일 하나로 적고, 로컬 ComfyUI로 시안을 만들어 고른 뒤 게임에 넣습니다. Godot, Unity, Studio가 같은 정의를 씁니다. 계획과 단계는 [0042 설계](../../docs/design/0042-character-creation.md)에 있습니다.

## 순서

1. 정의 파일을 씁니다(예: `examples/stretch.json`).
2. `summary_ko`(한국어 외형 설명)를 사람에게 확인받고 `confirmed`를 `true`로 바꿉니다. 확인 전에는 생성을 거부합니다.
3. 시안 3장을 만들고 모아 보기 한 장으로 고릅니다.
4. 고른 후보의 번호를 `*-provenance.json`의 `chosen`에 적고 게임 폴더로 옮깁니다.

```sh
python tools/character/character.py check    tools/character/examples/stretch.json
python tools/character/character.py prompt   tools/character/examples/stretch.json --pose running
python tools/character/character.py generate tools/character/examples/stretch.json --out out/stretch --count 3
```

`generate`는 로컬 ComfyUI(주소 8188)가 켜져 있어야 합니다. ComfyUI 폴더는 환경 변수 `COMFY_ROOT`나 `tools/comfy-root.txt`(저장소에 올리지 않음) 첫 줄에 적습니다. Pillow가 필요합니다.

## 게임 프로필

그리기 전에 게임의 제약을 파일 하나로 정합니다(`profiles/`). `generate`에 `--profile`로 넘깁니다.

```sh
python tools/character/game_profile.py tools/character/profiles/derby.json
```

| 필드 | 뜻 |
|---|---|
| `engine`, `kind` | godot 또는 unity, 2d 또는 3d |
| `screen.max_height` | 지원할 가장 큰 화면 높이(px). 이 크기에서 흐려지면 검사에서 거부합니다 |
| `screen.design_height` | 2D 게임의 기준 화면 높이 |
| `sprite` | 그리는 높이, 프레임 크기, 여백, 동작별 프레임 수, 용량 |
| `model` | 키(m), 카메라 시야각과 가장 가까운 거리, 뼈대, 쉬는 자세, 동시에 보이는 수, 텍스처, 거리별 면 수(`lods`), 용량 |
| `sources` | 값을 가져온 곳. 게임에서 재지 않은 값은 "제안값"으로 적습니다 |

`generate`는 2D의 프레임 높이와 여백, 3D의 그림체(render)를, `comfy3d.py --profile`은 면 수와 텍스처를, `model.py`는 키·텍스처·면 수·용량·뼈대를 프로필에서 읽습니다.

## 기준 시트

정면, 오른쪽 보는 옆, 뒤, 왼쪽 보는 옆을 한 장에 그립니다.

```sh
python tools/character/character.py generate tools/character/examples/stretch.json --profile tools/character/profiles/derby.json --pose sheet --out build/character/stretch-sheet
```

장당 약 1분 걸립니다. 사람 수, 키, 앞뒤 폭을 자동으로 점검해 `*-provenance.json`의 `problems`에 적습니다. 얼굴, 옷, 가방 위치가 네 면에서 같은지는 사람이 봐야 합니다.

## 정의 파일

| 필드 | 뜻 |
|---|---|
| `schema_version` | 1 |
| `id`, `name` | 영문 식별자, 표시 이름 |
| `kind` | person, animal, creature, object |
| `summary_ko` | 사람이 확인할 한국어 외형 설명 |
| `look.body`, `look.outfit`, `look.hair` | 생성에 쓰는 영어 문장(하나 이상) |
| `look.accessories` | 장신구 목록. 비우면 "장신구 없음"을 지시합니다 |
| `palette` | 대표 색 `#RRGGBB` 목록 |
| `style` | 그림체 문장 |
| `parts` | 3D 완성에 쓰는 부위별 색과 위치(선택) |
| `exaggerate` | 3D에서 더 키울 부위와 배율(선택). `ears`, `belly`, 1~3 |
| `signature` | 특징 동작(선택). `move`는 stretch, inflate, dodge, shiver, `amount`는 세기(기본 1) |
| `detail` | 만화풍 단계에서 옷의 단추·자수·테두리를 남기는 정도(선택). 0~1, 기본 0(단색에 가깝게) |
| `arms_out` | 동작에서 팔을 몸 바깥으로 벌리는 각도(선택). 0~60. 배가 큰 인물의 팔이 옷에 박히지 않게 합니다 |
| `parts.*.trunk` | true면 그 부위가 팔다리를 따라 당겨지지 않습니다(선택). 조끼처럼 몸통에 붙은 옷에 씁니다 |
| `view` | front, side(오른쪽 보는 옆모습), three_quarter |
| `confirmed` | 사람이 외형을 확인했는지 |

자세(`--pose`)는 standing, running, portrait, apose, sheet입니다.

## 결과물 (`--out` 폴더)

| 파일 | 내용 |
|---|---|
| `<id>-<자세>-<시드>-raw.png` | 생성 원본 |
| `<id>-<자세>-<시드>.png` | 배경을 지우고 높이(기본 256px)에 맞춘 스프라이트 |
| `<id>-<자세>-sheet.png` | 후보 모아 보기 |
| `<id>-<자세>-provenance.json` | 지시문, 시드, 모델, 걸린 시간, 고른 후보 |

배경 제거는 지시문에서 단색 배경을 요구하고 테두리에서 같은 색을 지우는 방식입니다. 캐릭터가 테두리에 닿거나 배경과 같은 색이면 덜 지워집니다.

## 3D 모델 만들기

그림 한 장으로 색 입힌 3D 모델(GLB)을 만듭니다. 원본은 3D용으로 따로 만듭니다: `generate --pose apose --view front --style render`(외곽선 없는 매끈한 렌더, A자세, 정면). 외곽선 있는 손그림을 넣으면 선이 얼룩으로 찍히고 얼굴이 뭉개집니다.

```sh
python tools/character/comfy3d.py out/stretch-3d/stretch-apose-5002-raw.png --out out/stretch-3d
```

- 4면 기준 시트로 만들 때: `comfy3d.py <시트 raw.png> --sheet --out <폴더>`. 점검에 걸린 시트는 거부합니다. 모델 `pixal3d_multiview_int8_convrot`(5.2GB)이 더 필요합니다. 약 2분 30초 걸립니다.
- 결과 GLB는 ComfyUI의 `output/3d/`에 생깁니다. RTX 4070 SUPER에서 약 2분 걸립니다.
- 모델 파일 7개(약 15GB)가 ComfyUI `models/`에 있어야 합니다. 목록은 `comfy3d.py` 맨 위에 있습니다.
- `--trellis-only`는 Pixal3D 없이 돌리지만, 시험에서 색이 어둡게 바뀌어 권하지 않습니다.
- 보기: GLB와 `viewer.html`을 같은 폴더에 두고 `python -m http.server`로 연 뒤 `viewer.html?src=파일.glb`. `?capture`를 붙이면 네 방향 캡처 신호를 냅니다(`experiments/unity_core/tools/web-capture`).
- `--profile`을 주면 프로필의 `lods` 면 수와 텍스처 크기로 하나씩 만듭니다. `--triangles`, `--texture`로 직접 정할 수도 있습니다. 주지 않으면 약 70만 면, 50MB입니다.

## 게임용으로 완성하기

승인된 시트와 위에서 만든 GLB로 색·얼굴 보정, 뼈대, 동작, 만화풍 표면, 크기·원점 맞추기를 한 번에 합니다. 약 1분 30초 걸립니다.

```sh
python tools/character/model.py build tools/character/examples/stretch-mid.json --profile tools/character/profiles/derby.json \
  --sheet <시트 raw.png> --model <폴더>/model-8000.glb --clip Idle=Idle.fbx --clip Walk=Walking.fbx --out <폴더>
python tools/character/model.py check <폴더>/stretch-mid.glb --profile tools/character/profiles/derby.json
```

| 단계(`--from`) | 하는 일 | 모듈 |
|---|---|---|
| `paint` | 시트의 색과 얼굴(정면, 양옆)을 모델에 다시 입힘. `face-compare.png`로 비교 | `face_paint.py`, `face_landmarks.py` |
| `rig` | ComfyUI SkinTokens로 뼈대 넣기(Mixamo 이름) | `rig.py` |
| `motion` | Mixamo FBX 동작을 이 몸에 옮기고 이동 속도를 잼 | `motion.py` |
| `toon` | 부위 경계와 표면 정리, 색 그림만 남김(scipy 필요) | `toon.py` |
| `finish` | 원점을 발바닥에, 크기를 미터로 맞추고 검사 | `model.py` |

- `--from toon`처럼 중간부터 다시 할 수 있습니다. 앞 단계 파일은 `--out` 폴더에 남아 있어야 합니다.
- 결과는 `<id>.glb`와 `<id>.json`입니다. JSON의 `travel_speed`(m/s)로 움직여야 발이 미끄러지지 않습니다.
- 동작 파일은 Mixamo에서 T자세, In Place로 받은 이진 FBX입니다.
- 정의에 `parts`가 있어야 합니다. 부위마다 시트에서 보이는 색(`colour`, 0~255)과 나올 수 있는 위치(`where`)를 적습니다. 위치는 키에 대한 비율이고 `y`는 발에서부터, `x`는 몸 가운데에서부터입니다. `hair`와 `skin`은 꼭 있어야 합니다.
- 얼굴 인식 모델 `models/detection/mediapipe_face_fp32.safetensors`(huggingface.co/Comfy-Org/mediapipe, Apache 2.0)가 필요합니다. 정면만 인식을 쓰고, 옆은 이마·코·턱 윤곽으로 맞춥니다.
- 머리가 희거나 밝으면 정의에 `"backdrop": "dark"`를 적습니다. 밝은 배경에서는 머리가 배경과 함께 지워져 `check`가 막습니다. 흰 옷과 검은 신발이 같이 있으면 어두운 배경도 못 쓰므로 `"middle"`(중간 회색)을 적습니다.
- 사람 얼굴이 아닌 캐릭터는 `paint` 단계에서 멈춥니다. 아직 다루지 않습니다.
- 같은 몸에 다른 머리를 붙이려면 두 캐릭터를 각각 위 명령으로 만든 뒤 `swap.py`를 씁니다(약 10초). 정의의 `swap`에 머리 모델에서 가져올 부위와 위치를 적습니다. 목도리처럼 목을 덮는 부위를 적으면 그 밑에 이음새를 숨기고, `hair`와 `skin`만 적으면 맨목끼리 둘레를 맞춰 잇습니다(`neck.py`). 두 모델의 쉬는 자세가 같아야 합니다. 머리카락이나 옷깃이 목을 다 덮어 맨살 단면이 없으면 멈춥니다. 뼈대와 동작은 몸 쪽 것을 쓰고 옷 색은 새 정의의 색으로 바뀝니다.
  `python tools/character/swap.py <정의> --head <머리 폴더>/04-toon.glb --body <몸 폴더>/04-toon.glb --body-definition <몸 정의> --profile <프로필> --out <폴더>`
- 그림 모델은 큰 귀나 큰 배를 얌전하게 그립니다. 모자란 만큼은 정의의 `exaggerate`에 배율을 적으면 `toon` 단계에서 그 부위만 키웁니다(`exaggerate.py`).
- 특징 동작은 완성된 `04-toon.glb`와 `facts.json`이 있는 폴더에 `signature.py`를 실행해 넣습니다(약 10초). 결과는 그 폴더의 `signature/`에 생기고, 원래 동작(Idle, Walk, Run)도 함께 들어 있습니다.
  `python tools/character/signature.py <정의> --run <폴더> --profile <프로필> --clip Idle=Idle.fbx --clip Walk=Walking.fbx --clip Run=Running.fbx`

  | `move` | 제자리 동작 | 이동 동작 | 추가 동작 |
  |---|---|---|---|
  | `stretch` | `Stretch` 팔다리가 길어졌다 돌아옴 | `StretchRun` 길어진 채 좌우로 비틀거리며 달림 | |
  | `inflate` | `Inflate` 배가 부풀었다가 내뿜음 | `FullWalk` 부푼 배로 뒤뚱뒤뚱 걸음 | `JetRun` 물을 뿜으며 빠르게 달림 |
  | `dodge` | `Listen` 귀를 세우고 좌우를 들음 | `DodgeRun` 좌우로 몸을 던져 피하며 달림 | 평소에는 기본 `Run`을 씁니다 |
  | `shiver` | `Shiver` 팔을 감싸고 떪 | `ShiverWalk` 떨며 종종걸음 | `WinterRun` 가슴을 펴고 빠르게 달림 |

  크기가 바뀌는 부위에는 자식이 없는 보조 뼈를 더하고 그 뼈의 크기만 바꿉니다. 자식이 있는 뼈를 늘리면 아래쪽 뼈까지 비틀립니다. 충돌 범위는 바뀌지 않으므로 게임에서 따로 정해야 합니다.
- Unity(내장 렌더 파이프라인)에서는 `engines/unity/CharacterToon.shader`를 `Resources`에 넣고 `_MainTex`에 GLB의 `baseColorTexture`를 연결합니다. 외곽선은 화면에서 최소 1픽셀을 유지합니다.

### 2D 직교 화면 게임에 넣기

`experiments/unity_core` 패키지의 `CharacterModel3D`가 완성된 GLB를 스프라이트 게임 안에 그립니다. 여섯 하인이 이 방법을 씁니다.

1. 게임의 `Resources/<폴더>/Model.glb`에 완성본을, 셰이더 파일을 `Resources`에 둡니다. Unity 프로젝트에 `com.unity.cloud.gltfast`가 있어야 합니다.
2. `CharacterModel3D.TryCreate(폴더, 셰이더, 부모, 그리는 순서, 깊이, 1m당 화면 단위)`로 만들고, 매 프레임 `Play(동작, 속도, 방향, 크기, 색, 시간)`을 부릅니다. 파일이 없으면 null을 돌려주므로 기존 2D 그림을 쓰면 됩니다.
3. 어떤 상태에서 어떤 동작을 쓸지는 게임이 정합니다. 예: `Runtime/Core/Race/ServantMotion.cs`.

몸을 32도 눕혀 화면 위쪽을 진행 방향으로 쓰고, 겹치는 인물끼리는 깊이를 다르게 줍니다. 옆으로 크게 뛰는 동작은 판정 위치에서 0.3m 안에 머물게 합니다. 장면에 방향광이 하나 있어야 합니다.

## 검사

```sh
python -m unittest discover -s tools/character
```

정의·프로필 검사, 지시문, 기준 시트 점검, 완성 모델 검사(원점·키·텍스처·뼈대·미끄러짐)를 확인합니다. 실제 생성과 뼈대는 ComfyUI가 있어야 해서 이 검사에 들어 있지 않습니다.
