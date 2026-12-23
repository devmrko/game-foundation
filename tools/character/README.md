# 캐릭터 만들기 도구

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

`generate`는 이 PC의 ComfyUI(`D:\devkit\ComfyUI_v048\ComfyUI_windows_portable\run_nvidia_gpu.bat`, 주소 8188)가 켜져 있어야 합니다. Pillow가 필요합니다.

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
| `view` | front, side(오른쪽 보는 옆모습), three_quarter |
| `confirmed` | 사람이 외형을 확인했는지 |

자세(`--pose`)는 standing, running, portrait입니다.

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

- 결과 GLB는 ComfyUI의 `output/3d/`에 생깁니다. RTX 4070 SUPER에서 약 2분 걸립니다.
- 모델 파일 7개(약 15GB)가 ComfyUI `models/`에 있어야 합니다. 목록은 `comfy3d.py` 맨 위에 있습니다.
- `--trellis-only`는 Pixal3D 없이 돌리지만, 시험에서 색이 어둡게 바뀌어 권하지 않습니다.
- 보기: GLB와 `viewer.html`을 같은 폴더에 두고 `python -m http.server`로 연 뒤 `viewer.html?src=파일.glb`. `?capture`를 붙이면 네 방향 캡처 신호를 냅니다(`experiments/unity_core/tools/web-capture`).
- 뼈대와 동작은 없습니다. 파일이 약 50MB라 웹 게임에는 면 수를 줄여 써야 합니다.

## 검사

```sh
python -m unittest discover -s tools/character
```

정의 검사와 지시문 만들기만 확인합니다. 실제 생성은 ComfyUI가 있어야 해서 이 검사에 들어 있지 않습니다.
