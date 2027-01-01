# 카드 게임 탁자

카드나 화투처럼 탁자에 앉아 하는 배우기 게임이 함께 쓰는 화면 부품입니다. 규칙은 넣지 않습니다.

| 부품 | 하는 일 |
|---|---|
| `GFTableStyle` | 글자·단추 색(`main`, `plain`, `quiet`), 둥근 얼굴, 낱말 중간에서 줄이 바뀌지 않는 글, 한 줄 맞춤 |
| `GFTableGround` | 어두운 방과 나무 테두리를 두른 천 탁자. `lay(page, box, rail)`로 자리를, `dye(dark, lit)`로 천 색을 정함 |
| `GFGuidePanel` | 배우는 사람에게 말하는 판. 짧은 글과 자세한 글을 단추로 바꿈 |
| `GFActionBar` | 차례에 누르는 단추. 새 단추는 잠깐 기다려, 빠르게 두 번 누른 것이 다음 질문의 답이 되지 않게 함 |
| `GFChipPile` | 칩 수를 더미로 그리고, `fly(to)`로 옮김 |
| `GFCelebration` | 맞혔거나 이겼을 때 큰 글씨와 종이 눈 |

```gdscript
var guide := GFGuidePanel.new(load("res://games/mine/art/teacher.webp"))
add_child(guide)
guide.show_guide({"tag": "1/10", "text": "누가 이길까요?"})

var actions := GFActionBar.new()
add_child(actions)
actions.chosen.connect(func(id): print(id))
actions.show_buttons([{"id": "me", "label": "나", "tone": "plain"}], "1/10", 700)
```

`show_buttons`의 두 번째 값은 지금 무엇을 묻는지를 나타내는 글입니다. 글이나 단추가 바뀌었을 때만 새 단추로 보고 기다립니다.
쓰는 곳: 섯다 배우기. 텍사스 홀덤은 같은 부품을 자기 저장소에 따로 가지고 있어, 옮기면 겹침이 없어집니다.
