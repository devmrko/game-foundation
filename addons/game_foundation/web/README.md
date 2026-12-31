# JavaScript 규칙을 쓰는 Godot 웹 게임

규칙은 `web/*.mjs`에 두고 Godot은 화면만 그립니다. 같은 규칙을 Node 검사와 방 서버에서도 쓸 수 있습니다.

| 파일 | 하는 일 |
|---|---|
| `web_page.gd` (`GFWebPage`) | 브라우저 크기에 맞추기, 규칙 파일이 왔는지 확인하기, 규칙에 묻기 |
| `web_kit.gd` (`GFWebKit`) | 게임 실행 계약(`GFGameKit`)을 JavaScript 규칙에 연결하기 |

## 쓰는 법

`bridge.mjs`가 창에 이름 하나를 둡니다. `view`와 `dispatch`는 꼭 있어야 하고 JSON 글자로 답합니다.

```js
window.myBridge = { view: () => JSON.stringify(game.view()), dispatch: raw => JSON.stringify(game.command(JSON.parse(raw))) };
```

```gdscript
class_name GFMyKit
extends GFWebKit

func _init() -> void:
	super("my-game", "myBridge")
```

화면에서는 0.1초쯤마다 확인합니다.

```gdscript
var browser := GFWebPage.new("myBridge")

func fit() -> void:
	browser.fit(get_window())

func check(seconds: float) -> void:
	if browser.changed():
		fit()
	if session == null:
		if not browser.ready():
			notice.text = browser.wait(seconds) # 15초가 지나면 안내 글, 그 전에는 빈 글
			return
		session = GFGameSession.new(GFMyKit.new())
```

`browser.ask("save")`는 글자로, `browser.ask_data("inspect", "e4")`는 사전으로 답을 받습니다. 웹이 아니거나 함수가 없으면 빈 값이 옵니다.

`GFWebPage.leave()`는 게임을 고르는 첫 페이지(`/`)로 나갑니다. 네 게임 모두 첫 화면 오른쪽 위에 "나가기" 단추를 둡니다. Unity에서는 `WebGameNavigation.OpenSitePath("/", 사이트 주소)`를 씁니다.

웹 빌드는 `scripts/godot_web.py`의 `build(bridge="myBridge", …)`가 만듭니다.
