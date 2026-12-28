# 생성 자산 안내

AI로 만든 그림 파일은 이 저장소에 넣지 않습니다. 만드는 도구와 화면에 넣는 규칙만 둡니다.

| 빠진 파일 | 쓰는 곳 | 남아 있는 기록 |
|---|---|---|
| `addons/game_foundation/art/hero/*.png`, `guide/*.png` | 2D 템플릿의 모험가·안내자 | 같은 폴더의 `README.md`, `sources.json`(도구와 칸 배치), `layout.json`(그림 안 위치). 요청문은 남아 있지 않습니다 |
| `docs/design/assets/` | 설계 문서의 시안 | [인물 만들기](design/0042-character-creation.md) |

그림을 만드는 도구: 인물과 3D 모델 [`tools/character`](../tools/character/README.md), 배경 `tools/scenery`, 음악 `tools/audio`, 다른 PC에서 요청 [`tools/draw_server`](../tools/draw_server/README.md). 사용 목적과 과정은 [기술과 도구](tech-and-tools.md)에 있습니다.

## 임시 그림

```sh
python3 scripts/make-placeholder-assets.py
```

원본과 이름·크기가 같은 단색 그림 5장을 만듭니다. 이미 있는 파일은 바꾸지 않습니다. `scripts/setup-godot.sh`가 함께 실행합니다. 이 상태에서 `scripts/package-addon.py`로 만든 SDK 묶음에도 임시 그림이 들어갑니다.

직접 만든 그림을 쓰려면 같은 이름과 크기로 저장하고 `scripts/build-hero-art.gd`를 실행합니다.

이 파일들은 `.gitignore`에 있고, 실수로 올리면 `tests/test_tools.py`의 검사가 실패합니다.
