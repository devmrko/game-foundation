# 캐릭터 그림 만들기

글로 적은 생김새를 컴퓨터가 그림으로 그리게 하고, 마음에 드는 것을 골라 게임에 넣는 방법입니다. 처음이면 1번부터 5번까지 순서대로 하면 캐릭터 그림 한 장이 나옵니다. 3D가 필요하면 7번까지 갑니다.

터미널을 여는 법과 명령을 치는 법은 [사용 설명서 1번](manual.md#1-처음-받기)에 있습니다. 여기 나오는 명령은 모두 게임 폴더 안에서 칩니다.

## 전체 그림

| 이름 | 하는 일 |
|---|---|
| ComfyUI | 내 컴퓨터에서 그림을 그리는 프로그램. 무료이고, 설치한 뒤에는 인터넷 없이도 그립니다 |
| 모델 파일 | 그림 그리는 법을 배운 결과가 담긴 큰 파일. ComfyUI가 이것을 읽어 그립니다. ComfyUI만 설치하면 그림을 그릴 수 없습니다 |
| 정의 파일 | 캐릭터의 생김새를 적은 글 파일. 우리가 씁니다 |
| `character.py` | 정의 파일을 읽어 ComfyUI에 그림을 부탁하고, 결과의 배경을 지워 주는 도구 |

순서는 이렇습니다.

1. ComfyUI와 모델 파일을 준비합니다. 처음 한 번만 합니다.
2. 생김새를 정의 파일에 적습니다.
3. 그림을 세 장 뽑습니다.
4. 한 장을 고릅니다. 마음에 드는 것이 없으면 글을 고쳐 다시 뽑습니다.
5. 게임에 넣습니다.

**글을 먼저 정하고 그림을 뽑습니다.** 그림부터 뽑으면 무엇이 잘못됐는지 말할 기준이 없어 계속 다시 그리게 됩니다.

## 1. 준비

### 1-1. 컴퓨터 확인

- Windows와 NVIDIA 그래픽카드가 있는 컴퓨터가 필요합니다. 그래픽 메모리 12GB(RTX 4070 SUPER)에서 되는 것을 확인했습니다. 더 작은 것에서는 확인하지 않았습니다.
- 그래픽카드 이름과 메모리는 작업 관리자(Ctrl+Shift+Esc)의 **성능 → GPU**에서 봅니다. "전용 GPU 메모리"가 그래픽 메모리입니다.
- 저장 공간은 ComfyUI 외에 모델 파일만 약 19GB가 필요합니다. 3D까지 하면 약 15GB가 더 필요합니다.

그래픽카드가 없는 컴퓨터에서는 다른 컴퓨터의 ComfyUI를 빌려 쓸 수 있습니다. [그림 요청 서버](../tools/draw_server/README.md)를 봅니다.

### 1-2. ComfyUI 설치

1. [ComfyUI Windows용](https://github.com/Comfy-Org/ComfyUI/releases/latest/download/ComfyUI_windows_portable_nvidia.7z)을 받습니다. 오래된 그래픽카드(GTX 10 시리즈 이하)는 [공식 설치 안내](https://docs.comfy.org/installation/comfyui_portable_windows)에서 맞는 파일을 고릅니다.
2. [7-Zip](https://7-zip.org/)으로 압축을 풉니다. `C:/ComfyUI`처럼 짧고 한글이 없는 위치가 좋습니다.
3. 풀린 폴더를 열어 `run_nvidia_gpu.bat`과 `ComfyUI` 폴더가 함께 보이는지 확인합니다. 앞으로 이 폴더를 **ComfyUI 설치 폴더**라고 부릅니다.

### 1-3. 모델 파일 넣기

세 파일을 받아 오른쪽 폴더에 넣습니다. 폴더는 ComfyUI 설치 폴더 안에 이미 있습니다. 파일 이름은 바꾸지 않습니다.

| 파일 | 크기 | 넣을 폴더 |
|---|---|---|
| [krea2_turbo_fp8_scaled.safetensors](https://huggingface.co/Comfy-Org/Krea-2/resolve/main/diffusion_models/krea2_turbo_fp8_scaled.safetensors) | 13.1GB | `ComfyUI/models/diffusion_models` |
| [qwen3vl_4b_fp8_scaled.safetensors](https://huggingface.co/Comfy-Org/Krea-2/resolve/main/text_encoders/qwen3vl_4b_fp8_scaled.safetensors) | 5.2GB | `ComfyUI/models/text_encoders` |
| [qwen_image_vae.safetensors](https://huggingface.co/Comfy-Org/Krea-2/resolve/main/vae/qwen_image_vae.safetensors) | 0.3GB | `ComfyUI/models/vae` |

첫째는 그림을 그리고, 둘째는 우리가 적은 글을 이해하고, 셋째는 계산 결과를 눈에 보이는 그림으로 바꿉니다. 하나라도 없으면 그림이 나오지 않습니다.

### 1-4. ComfyUI 켜기

`run_nvidia_gpu.bat`을 두 번 누릅니다. 검은 창이 열리고 글이 지나갑니다. `To see the GUI go to: http://127.0.0.1:8188`이 나오면 켜진 것입니다. 브라우저가 저절로 열리기도 합니다. 그 화면은 쓰지 않으므로 닫아도 됩니다.

**검은 창은 닫지 않습니다.** 닫으면 ComfyUI가 꺼집니다. 그림을 그릴 때마다 먼저 켜 둡니다.

### 1-5. 그림 도구 설치

배경을 지우고 크기를 맞출 때 쓰는 Python 도구입니다. 터미널에서 한 번만 설치합니다.

```sh
python -m pip install pillow
```

## 2. 생김새 적기

게임 폴더 안에 `art/characters` 폴더를 만들고, 메모장 같은 편집기로 `lantern.json` 파일을 만듭니다. 아래 내용을 그대로 넣고 저장합니다. 등대를 지키는 할머니의 예입니다.

```json
{
  "schema_version": 1,
  "id": "lantern",
  "name": "등대지기",
  "kind": "person",
  "summary_ko": "키 작고 통통한 할머니. 짧은 회색 곱슬머리, 둥근 안경. 노란 비옷, 남색 바지, 빨간 장화.",
  "look": {
    "body": "short plump elderly woman with round glasses and a kind smile",
    "outfit": "yellow raincoat, navy trousers, red rubber boots",
    "hair": "short curly gray hair",
    "accessories": []
  },
  "palette": ["#f2c12e", "#2b3a67", "#c8322b"],
  "style": "hand-drawn storybook cartoon, clean ink outlines, warm flat colors",
  "view": "three_quarter",
  "confirmed": false
}
```

메모장으로 저장할 때는 **파일 형식**을 "모든 파일"로 고릅니다. 그러지 않으면 이름이 `lantern.json.txt`가 됩니다.

| 줄 | 적는 것 |
|---|---|
| `id` | 파일 이름에 쓸 이름. 영어 소문자로 시작하고, 소문자, 숫자, `_`, `-`만 씁니다 |
| `name` | 화면에 보일 이름 |
| `kind` | 사람은 `person`, 동물은 `animal`, 상상 속 생물은 `creature`, 물건은 `object` |
| `summary_ko` | 사람이 읽고 확인할 한국어 설명. 그림에는 쓰이지 않습니다 |
| `look` | 그림에 쓰이는 영어 설명. 몸(`body`), 옷(`outfit`), 머리(`hair`)를 나눠 적습니다 |
| `accessories` | 가방, 모자 같은 물건. `["brown leather bag"]`처럼 적고, 없으면 `[]`로 둡니다 |
| `palette` | 주로 쓸 색. `#`과 여섯 글자로 된 색 번호입니다. 인터넷에서 "색상 코드"를 찾으면 고를 수 있습니다 |
| `style` | 그림체. **한 게임의 캐릭터는 모두 똑같이 적습니다.** 그래야 한 사람이 그린 것처럼 보입니다 |
| `view` | 보는 방향. 앞은 `front`, 오른쪽을 보는 옆은 `side`, 비스듬한 앞은 `three_quarter` |
| `confirmed` | 생김새를 확인했는지. 처음에는 `false`로 둡니다 |

**잘 적는 법**

- 눈에 보이는 것만 적습니다. "착한 할머니"보다 "kind smile(다정한 미소)"이 그림에 나타납니다.
- 색과 모양을 함께 적습니다. "옷"이 아니라 "yellow raincoat(노란 비옷)"입니다.
- 영어가 어려우면 한국어 설명을 먼저 쓰고 번역기로 바꿉니다. `summary_ko`와 `look`의 내용이 같아야 합니다.
- 실제로 있는 사람이나 다른 작품의 캐릭터를 그대로 적지 않습니다. 게임을 공개할 수 없게 될 수 있습니다.

## 3. 확인하기

파일을 바르게 썼는지 봅니다. 아직 그림은 그리지 않습니다.

```sh
python foundation/tools/character/character.py check art/characters/lantern.json
```

- **잘됐을 때**: `통과: 등대지기 (lantern), 외형 확인 안 됨`이 나옵니다.
- **안 될 때**: `오류:` 뒤에 고칠 곳이 나옵니다. `JSON`이나 `line 5` 같은 말이 나오면 그 줄이나 바로 윗줄에서 쉼표나 따옴표가 빠졌는지 봅니다. 마지막 항목 뒤에는 쉼표를 쓰지 않습니다.

이제 `summary_ko`를 소리 내어 읽어 봅니다. 떠올린 모습과 같으면 `"confirmed": false`를 `"confirmed": true`로 바꾸고 저장합니다. 이것을 바꾸지 않으면 도구가 그림을 그리지 않습니다. 확인하지 않은 글로 그렸다가 버린 그림이 많아서 넣은 장치입니다.

## 4. 그림 뽑기

ComfyUI가 켜져 있는지 보고(1-4) 실행합니다.

```sh
python foundation/tools/character/character.py generate art/characters/lantern.json --out build/character/lantern --count 3
```

`--out` 뒤는 결과를 둘 폴더, `--count` 뒤는 뽑을 장수입니다.

- **잘됐을 때**: `후보 1/3`, `후보 2/3`, `후보 3/3`이 차례로 나오고 `모아 보기: …`로 끝납니다. RTX 4070 SUPER에서 한 장에 약 15초 걸립니다. ComfyUI를 켜고 처음 뽑을 때는 모델 파일을 읽느라 더 걸립니다.
- **안 될 때**: [8번](#8-자주-겪는-문제)을 봅니다.

`build/character/lantern` 폴더에 이런 파일이 생깁니다.

| 파일 | 내용 |
|---|---|
| `lantern-standing-sheet.png` | 세 장을 나란히 놓은 그림. **이것부터 엽니다** |
| `lantern-standing-<번호>.png` | 배경을 지우고 높이 256픽셀로 줄인 그림. 게임에 넣는 것 |
| `lantern-standing-<번호>-raw.png` | ComfyUI가 그린 큰 원본 |
| `lantern-standing-provenance.json` | 어떤 글과 번호로 그렸는지 적은 기록 |

`<번호>`는 시드라고 합니다. 같은 글이라도 시드가 다르면 다른 그림이 나옵니다. 모아 보기 그림 아래에도 `seed` 뒤에 같은 번호가 있습니다.

## 5. 고르기와 고치기

모아 보기 그림을 열고 차례로 봅니다.

1. 사람이 한 명인가. 손과 발이 이상하지 않은가.
2. 옷, 머리, 색이 적은 대로인가.
3. 작게 줄여도 누구인지 알아볼 수 있는가. 게임에서는 작게 보입니다.

**마음에 드는 것이 있으면** `lantern-standing-provenance.json`을 열어 `"chosen": null`의 `null`을 그 그림의 시드 번호로 바꿉니다. 나중에 같은 그림이 필요할 때 씁니다.

**없으면** 무엇이 다른지에 따라 다르게 합니다.

| 다른 점 | 할 일 |
|---|---|
| 글대로 나왔지만 느낌이 조금 아쉬움 | 글은 두고 4번을 다시 합니다. 시드가 바뀌어 다른 그림이 나옵니다 |
| 옷이나 색이 다름 | `look`의 그 부분을 더 자세히 적고 다시 뽑습니다. 한 번에 한 곳만 고쳐야 무엇이 효과가 있었는지 압니다 |
| 적지 않은 물건이 붙음 | `accessories`가 `[]`인지, 다른 줄에 그 물건을 떠올리게 하는 말이 있는지 봅니다 |
| 배경을 지울 때 흰 머리나 흰 옷이 함께 지워짐 | 정의 파일에 `"backdrop": "dark",` 줄을 더합니다. 어두운 배경에 그린 뒤 지웁니다 |

같은 시드로 다시 그리려면 명령 끝에 `--count 1 --seed <번호>`를 붙입니다. 글까지 같으면 같은 그림이 나옵니다.

**다른 자세**는 `--pose`로 고릅니다.

| 적는 말 | 자세 |
|---|---|
| `standing` | 서 있음. 적지 않으면 이것입니다 |
| `running` | 달리는 중 |
| `portrait` | 얼굴과 어깨 |
| `sheet` | 앞, 오른쪽, 뒤, 왼쪽을 한 장에. 3D를 만들 때 씁니다 |

```sh
python foundation/tools/character/character.py generate art/characters/lantern.json --pose running --view side --out build/character/lantern --count 3
```

자세마다 새로 그리므로 얼굴이나 옷의 작은 부분이 달라질 수 있습니다. 나란히 놓고 같은 사람으로 보이는 것을 고릅니다.

## 6. 게임에 넣기

`build` 폴더는 언제든 지울 수 있는 임시 폴더입니다. 고른 파일을 게임의 그림 폴더로 복사합니다.

| 복사할 것 | 넣을 곳 |
|---|---|
| 고른 `lantern-standing-<번호>.png` | 게임이 읽는 그림 폴더. 홀덤은 `godot/games/holdem/art`. 이름은 `lantern.png`처럼 짧게 바꿉니다 |
| 원본 `-raw.png`와 `-provenance.json` | `art/source`처럼 원본을 모으는 폴더. 나중에 크기를 바꾸거나 다시 그릴 때 필요합니다 |

그림을 넣는 것만으로 화면에 나오지는 않습니다. 화면 코드에서 그 파일 이름을 불러야 합니다. 넣은 뒤에는 웹 빌드를 만들고 실제 게임 크기로 봅니다([사용 설명서 2-4](manual.md#2-4-웹-빌드)).

256픽셀보다 크게 보여 줄 그림은 `--height 512`처럼 높이를 정해 다시 만듭니다. 고른 시드를 `--seed`에 적으면 같은 그림이 큰 크기로 나옵니다.

**공개하기 전에**

- 이 모델(Krea 2 Turbo)로 만든 그림은 만든 사람이 가집니다. 다만 돈을 버는 일에 쓰려면 회사 전체의 최근 1년 매출이 100만 달러보다 적어야 합니다. 그 이상이면 따로 계약해야 합니다. 조건은 바뀔 수 있으니 [이용 조건](https://www.krea.ai/krea-2-licensing)을 직접 확인합니다.
- 생성한 그림은 게임의 비공개 저장소에만 넣습니다. 공통 저장소(game-foundation)는 누구나 볼 수 있으므로 넣지 않습니다([생성 자산 안내](generated-assets.md)).

## 7. 3D로 만들기

사계 마장과 여섯 하인처럼 캐릭터가 입체로 움직이는 게임에만 필요합니다. 그림보다 훨씬 오래 걸리고, 중간에 사람이 확인할 것이 많습니다. 2D 게임이면 여기는 건너뜁니다.

### 7-1. 모델 파일 더 받기

1-3과 같은 방법으로 넣습니다. 폴더가 없으면 만듭니다.

| 파일 | 넣을 폴더 |
|---|---|
| [pixal3d_multiview_int8_convrot.safetensors](https://huggingface.co/Comfy-Org/Pixal3D/resolve/main/diffusion_models/pixal3d_multiview_int8_convrot.safetensors) | `ComfyUI/models/diffusion_models` |
| [trellis_2_int8_convrot.safetensors](https://huggingface.co/Comfy-Org/TRELLIS.2/resolve/main/diffusion_models/trellis_2_int8_convrot.safetensors) | `ComfyUI/models/diffusion_models` |
| [trellis_2_shape_vae_bf16.safetensors](https://huggingface.co/Comfy-Org/Pixal3D/resolve/main/vae/trellis_2_shape_vae_bf16.safetensors) | `ComfyUI/models/vae` |
| [trellis_2_texture_vae_bf16.safetensors](https://huggingface.co/Comfy-Org/Pixal3D/resolve/main/vae/trellis_2_texture_vae_bf16.safetensors) | `ComfyUI/models/vae` |
| [dino_v3_L_naf_fp32.safetensors](https://huggingface.co/Comfy-Org/Pixal3D/resolve/main/clip_vision/dino_v3_L_naf_fp32.safetensors) | `ComfyUI/models/clip_vision` |
| [birefnet.safetensors](https://huggingface.co/Comfy-Org/BiRefNet/resolve/main/background_removal/birefnet.safetensors) | `ComfyUI/models/background_removal` |
| [moge_2_vitl_normal_fp16.safetensors](https://huggingface.co/Comfy-Org/MoGe/resolve/main/geometry_estimation/moge_2_vitl_normal_fp16.safetensors) | `ComfyUI/models/geometry_estimation` |

넣은 뒤 ComfyUI를 껐다가 다시 켭니다. 그리고 3D 도구에 ComfyUI 설치 폴더의 위치를 알려 줍니다. 터미널을 새로 열 때마다 칩니다.

```sh
export COMFY_ROOT="C:/ComfyUI/ComfyUI_windows_portable"   # 예. run_nvidia_gpu.bat이 있는 폴더
```

### 7-2. 네 방향 그림 그리기

3D로 바꾸려면 앞모습만으로는 부족합니다. 뒤와 옆이 어떻게 생겼는지도 보여 줘야 합니다. 윤곽선이 있는 그림은 선이 얼룩으로 남으므로, `--style render`로 윤곽선 없는 매끈한 그림을 그립니다.

```sh
python foundation/tools/character/character.py generate art/characters/lantern.json --pose sheet --style render --out build/character/lantern-3d --count 3
```

한 장에 약 1분 걸립니다. `점검 <번호>: …`가 나온 그림은 사람 수나 키가 맞지 않는 것이라 쓰지 않습니다. 나머지 가운데 네 모습의 얼굴, 옷, 색이 같은 것을 눈으로 고릅니다.

### 7-3. 3D로 바꾸기

고른 그림의 **원본(`-raw.png`)**을 넣습니다.

```sh
python foundation/tools/character/comfy3d.py build/character/lantern-3d/lantern-sheet-<번호>-raw.png --sheet --triangles 20000 --out build/character/lantern-3d
```

`--triangles`는 표면을 이루는 삼각형 수입니다. 많을수록 자세하지만 게임이 느려집니다. 약 2분 30초 뒤 `model-20000.glb 완료 …`가 나오면 된 것입니다.

만든 모델은 브라우저에서 돌려 봅니다.

```sh
cp foundation/tools/character/viewer.html build/character/lantern-3d/
python -m http.server 8090 --directory build/character/lantern-3d
```

브라우저에서 `http://127.0.0.1:8090/viewer.html?src=model-20000.glb`를 엽니다. 마우스로 끌어 뒤와 옆까지 봅니다. 다 보면 터미널에서 Ctrl+C를 누릅니다.

### 7-4. 뼈대와 동작 넣기

여기까지 만든 모델은 서 있기만 합니다. 걷고 달리려면 몸속에 뼈대를 넣고, 얼굴을 다시 다듬고, 동작 파일을 붙여야 합니다. 이 단계는 게임마다 정할 값이 있으므로 [캐릭터 도구 안내](../tools/character/README.md#게임용으로-완성하기)를 보고 합니다.

## 8. 자주 겪는 문제

| 보이는 것 | 원인과 해결 |
|---|---|
| `ComfyUI(…)가 응답하지 않습니다` | ComfyUI가 꺼져 있습니다. `run_nvidia_gpu.bat`을 실행하고, 주소가 나온 뒤 다시 합니다 |
| `외형이 확인되지 않았습니다` | 정의 파일의 `confirmed`가 `false`입니다. 글을 확인하고 `true`로 바꿉니다([3번](#3-확인하기)) |
| `ComfyUI가 작업을 거절했습니다` | 모델 파일이 없거나 다른 폴더에 있거나 이름이 바뀐 경우가 많습니다. [1-3](#1-3-모델-파일-넣기)의 표와 하나씩 비교하고 ComfyUI를 다시 켭니다 |
| `ComfyUI가 제한 시간 안에 끝내지 못했습니다` | 5분 안에 끝나지 않았습니다. 그래픽카드를 쓰는 게임이나 프로그램을 닫고 다시 합니다 |
| `No module named 'PIL'` | 그림 도구가 없습니다. [1-5](#1-5-그림-도구-설치)를 합니다 |
| 검은 창이 바로 닫히거나 오류로 멈춤 | NVIDIA 그래픽 드라이버를 최신으로 바꿉니다. `c10.dll` 오류면 검은 창에 나온 주소의 `vc_redist`를 설치합니다 |
| `템플릿을 찾지 못했습니다` | `COMFY_ROOT`가 비었거나 틀렸습니다. [7-1](#7-1-모델-파일-더-받기)을 봅니다 |

배경, 바닥, 소품 그림은 `foundation/tools/scenery/scenery.py`로 만듭니다. 이미 있는 그림의 일부만 고치는 방법은 [그림 요청 서버 안내](../tools/draw_server/README.md#있는-그림-고치기edit)에 있습니다.
