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

## 검사

```sh
python -m unittest discover -s tools/character
```

정의 검사와 지시문 만들기만 확인합니다. 실제 생성은 ComfyUI가 있어야 해서 이 검사에 들어 있지 않습니다.
