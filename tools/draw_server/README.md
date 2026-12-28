# 그림 요청 서버

이 저장소의 2D·3D 그림 도구(`tools/character`, `tools/scenery`)를 다른 컴퓨터에서 HTTP로 부릅니다. 요청하는 쪽에는 도구, ComfyUI, 그래픽카드가 필요 없습니다.

## 서버 켜기(그래픽카드가 있는 PC)

`tools/draw_server/start.bat`을 실행합니다. ComfyUI가 꺼져 있으면 함께 켭니다. 이 PC의 `127.0.0.1:8320`에서만 듣고, 다른 기기에는 Tailscale이 넘겨 줍니다. 아래는 한 번만 하면 됩니다.

```sh
tailscale serve --bg --tcp=8320 tcp://127.0.0.1:8320
```

끄려면 `tailscale serve --tcp=8320 off`. `tailscale funnel`(인터넷 공개)은 쓰지 않습니다.

비밀 키는 처음 켤 때 `~/.game-draw/tokens.txt`에 만듭니다. `이름=키`를 한 줄씩 적으면 기기마다 따로 줄 수 있고, 줄을 지우고 서버를 다시 켜면 그 키는 막힙니다. 저장소에 넣지 않습니다.

## 다른 컴퓨터에서 쓰기

`draw.py` 파일 하나만 복사합니다(파이썬 3.8 이상).

```sh
export DRAW_SERVER=http://<PC의 Tailscale 주소>:8320
export DRAW_TOKEN=<비밀 키>
python3 draw.py image.json --out result
```

파일을 함께 보낼 때는 `--file image=sheet.png`처럼 요청 항목 이름과 파일을 적습니다. 요청 예시는 `examples/`에 있습니다.

## 만들 수 있는 것(`kind`)

| kind | 결과 | 주요 항목 |
|---|---|---|
| `image`(기본) | 설명대로 그린 원화 PNG. `kind`를 생략하면 이것 | `prompt`(영어 권장), `w`, `h`(256~2048, 16의 배수), `cutout`, `size`, `count`(1~4), `seed`, `name` |
| `edit` | 있는 그림을 다시 그린 PNG(전체 또는 고칠 곳만) | `image`, `prompt`, `strength`(0.1~1), `region` 또는 `mask`, `cutout`, `size`, `count`, `seed`, `name` |
| `character` | 정의한 인물의 원화 PNG | `definition`, `pose`(standing, running, portrait, apose, sheet), `view`, `style`, `cutout`, `size`, `count`, `seed` |
| `scenery` | 이어지는 바닥(`tile`), 소품(`prop`), 배경(`cover`) PNG | `style`, `items` |
| `model` | 기준 시트나 그림 한 장 → GLB(뼈대 없음) | `image`, `source`(sheet, single), `triangles`, `texture`, `seed` |
| `finish` | 얼굴·뼈대·동작을 넣은 GLB | `definition`, `sheet`, `model`, `profile`, `clips` |
| `character3d` | 정의에서 완성 GLB까지 한 번에 | `definition`, `profile`, `seed`, `count`, `clips` |

- `image`, `edit`, `character`는 원화를 항상 그대로 주고, 아래 파일을 더 줍니다.
  - `"cutout": true`: 배경을 지우고 여백을 잘라낸 투명 PNG(`…-cutout.png`). `character`는 기본으로 켜져 있습니다. `image`에서는 단색 배경으로 그리게 하므로 풍경에는 쓰지 않습니다. 흰색·밝은 대상은 `"backdrop": "dark"`를 함께 적습니다.
  - `"size": 256`: 긴 쪽을 이 픽셀 수로 줄인 PNG(`…-256.png`). `cutout`이 켜져 있으면 배경을 지운 그림을 줄입니다.
  - 배경 지우기는 테두리와 이어진 단색만 지웁니다. 팔과 몸 사이처럼 막힌 틈의 배경은 남을 수 있습니다.
- 나머지는 게임에 넣을 파일이 필요할 때만 씁니다. 3D로 바꾸면 원화보다 품질이 떨어집니다.
- `definition`과 `profile`은 [캐릭터 도구](../character/README.md)와 같은 형식입니다. `confirmed`가 true가 아니면 거절합니다.
- `profile`은 서버에 있는 이름(`derby`)이나 내용 전체를 보냅니다. 3D에는 3d 프로필이 필요합니다.
- `image`, `mask`, `sheet`, `model`에는 `upload:번호`(올린 파일)나 `job:번호/파일이름`(앞 작업의 결과)을 적습니다.
- `clips`는 Idle, Walk, Run입니다. 동작 파일은 서버 PC에 있는 것을 씁니다(`--clips`, 기본 다운로드 폴더).
- `character3d`는 자동 점검을 통과한 첫 시트를 씁니다. 얼굴이나 옷을 직접 고르려면 `character`(pose sheet) → `model` → `finish` 순서로 나눠 요청합니다.

## 있는 그림 고치기(`edit`)

```sh
python3 draw.py edit.json --out result --file image=village.png
```

- `prompt`에는 명령("모자를 바꿔줘")이 아니라 **완성된 그림의 모습**을 영어로 적습니다. 화풍도 함께 적어야 원래 느낌이 남습니다. 말로 지시해 고치는 모델이 아닙니다.
- `region`도 `mask`도 없으면 전체를 다시 그립니다. 유지하라고 적어도 작은 부분은 조금씩 바뀝니다.
- `region`: 고칠 칸의 목록 `[[왼쪽, 위, 너비, 높이]]`(픽셀). `mask`: 그림과 같은 크기의 PNG이고 고칠 곳은 흰색, 나머지는 검은색입니다. 칠하지 않은 곳의 픽셀은 원본과 똑같습니다.
- 고칠 곳은 새 모양이 들어갈 자리까지 넉넉히 잡습니다. 모자만 바꿀 때도 머리 전체를 잡아야 이어집니다. 칸 안의 배경도 바뀌므로 배경을 지키려면 `mask`를 씁니다.
- 고칠 곳이 있을 때 `prompt`에는 그 부분과 바로 주변에 보이는 것을 적습니다. 그림 전체를 적으면 엉뚱한 것이 들어갈 수 있습니다.

| `strength` | 전체 | 고칠 곳만 |
|---|---|---|
| 0.3 | 거의 그대로, 작은 부분만 바뀜 | 변화가 작음 |
| 0.5 | 구도는 남고 계절·화풍이 바뀜(기본) | 비슷한 밝기의 색 바꾸기. 기본은 0.55 |
| 0.6 | | 모양 바꾸기 |
| 0.7 이상 | 건물·인물 위치까지 바뀜 | 크게 다른 색(청록→보라는 0.75). 주변과 어긋나기 쉬움 |

값은 마을 그림과 인물 그림 한 장씩으로 시험한 결과입니다. 얼굴은 한 장만 뽑으면 뭉개질 수 있으니 `"count": 3`으로 뽑아 고릅니다. 투명한 곳은 회색 바탕으로 바꾼 뒤 그리고, 긴 쪽이 2048픽셀을 넘으면 줄여 그린 뒤 원래 크기로 늘립니다.

## 주소

모든 요청에 `Authorization: Bearer <비밀 키>`가 필요합니다.

| 요청 | 내용 |
|---|---|
| `GET /v1/health` | ComfyUI가 켜져 있는지, 대기 수, 만들 수 있는 것 |
| `POST /v1/jobs` | 작업 접수(JSON). 202와 작업 번호 `id` |
| `GET /v1/jobs/<id>` | 상태 `QUEUED`, `RUNNING`, `DONE`, `FAILED`. 끝나면 `files` |
| `GET /v1/jobs/<id>/files/<이름>` | 결과 내려받기 |
| `GET /v1/jobs` | 최근 작업 20건 |
| `POST /v1/uploads` | PNG나 GLB 올리기(본문에 파일 그대로, 최대 64MB) |

## 동작과 한계

- 그래픽카드가 하나라 한 번에 한 작업만 합니다. 대기는 20건까지입니다.
- 작업과 결과는 `build/draw-server/`에 남고 자동으로 지우지 않습니다. 서버가 꺼지면 대기 작업은 다시 켤 때 이어지고, 하던 작업은 실패로 남습니다.
- `notes`에 `점검`이 있으면 만들어졌지만 자동 검사에서 지적된 점이 있다는 뜻입니다.
- 그림이 마음에 드는지, 네 면의 얼굴과 옷이 같은지는 사람이 봐야 합니다.

검사: `cd tools/draw_server && python -m unittest test_server`(그림 도구는 가짜로 바꿔 돌립니다).
