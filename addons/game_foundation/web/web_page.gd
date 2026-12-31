class_name GFWebPage
extends RefCounted
## The browser page around a Web game: its size, and the JavaScript rules that bridge.mjs puts on `window`.
## Every call is safe outside a Web build and before the rules have arrived.

const TOO_LATE := "파일을 다 받지 못했습니다. 페이지를 새로고침하세요."
const SMALLEST := Vector2i(300, 240)

## The window name bridge.mjs sets, for example "holdemBridge".
var bridge: String
## How long the rules may take to arrive before the player is told, in seconds.
var patience := 15.0
var fitted := Vector2i.ZERO
var waited := 0.0


func _init(bridge_name: String) -> void:
	bridge = bridge_name


static func on_web() -> bool:
	return OS.has_feature("web")


static func browser_size() -> Vector2i:
	return Vector2i(int(JavaScriptBridge.eval("window.innerWidth")), int(JavaScriptBridge.eval("window.innerHeight")))


## Leaves the game for the first page of the site, where the player picks a game.
static func leave() -> void:
	if on_web():
		JavaScriptBridge.eval("location.assign('/')")


## Draws one unit per page pixel. Call it at the start of a screen's layout.
func fit(window: Window) -> void:
	if not on_web():
		return
	fitted = browser_size()
	window.content_scale_size = fitted.max(SMALLEST)


## True when the page changed since the last fit(). Turning a phone does not always send `resized`, so ask regularly.
func changed() -> bool:
	return on_web() and browser_size() != fitted


func ready() -> bool:
	return on_web() and str(JavaScriptBridge.eval("typeof window." + bridge)) == "object"


## Call while ready() is false. Returns what to tell the player once it has taken too long, otherwise "".
func wait(seconds: float) -> String:
	waited += seconds
	return TOO_LATE if waited > patience else ""


func has(method: String) -> bool:
	return ready() and str(JavaScriptBridge.eval("typeof window.%s.%s" % [bridge, method])) == "function"


## Calls window.<bridge>.<method>(argument) and returns the answer as text; "" when there is nothing to ask.
func ask(method: String, argument = null) -> String:
	if not on_web():
		return ""
	var given := "" if argument == null else JSON.stringify(str(argument))
	var answer = JavaScriptBridge.eval("window.%s?.%s?.(%s)" % [bridge, method, given])
	return "" if answer == null else str(answer)


## The same for a method that answers with JSON; an empty dictionary when it is not one.
func ask_data(method: String, argument = null) -> Dictionary:
	var text := ask(method, argument)
	if text == "":
		return {}
	var data = JSON.parse_string(text)
	return data if data is Dictionary else {}
