class_name GFWorkbenchTools
extends RefCounted
## Authoring/settings UI. Rules and file validation remain in reusable services.

var _host: WeakRef
var _web_callback: JavaScriptObject

func open_credits() -> void:
	var host = _host.get_ref()
	var modal = host._modal("자산 출처", Vector2i(730, 650), "credits")
	var text = TextEdit.new()
	text.editable = false
	text.wrap_mode = TextEdit.LINE_WRAPPING_BOUNDARY
	text.size_flags_vertical = Control.SIZE_EXPAND_FILL
	text.text = "모험가 캐릭터 · 생성 자산\n\n" + FileAccess.get_file_as_string("res://addons/game_foundation/art/hero/README.md")
	text.text += "\n\n안내자 · 생성 자산\n\n" + FileAccess.get_file_as_string("res://addons/game_foundation/art/guide/README.md")
	text.text += "\n\n보관된 이전 LPC 자산\n\n" + FileAccess.get_file_as_string("res://addons/game_foundation/art/lpc/CREDITS.txt")
	text.text += "\n\n배경·기존 외형 · CC0\nKenney Tiny Town · https://kenney.nl/assets/tiny-town\n0x72 DungeonTileset II · https://0x72.itch.io/dungeontileset-ii\n\n한글 폰트 · Noto Sans KR, SIL Open Font License 1.1\n"
	modal.column.add_child(text)
	host._button("닫기", func(): host._close_modal(modal.window, "credits"), modal.column)
	modal.window.popup_centered()

func _init(host: GFWorkbench) -> void:
	_host = weakref(host)

func open_clone() -> void:
	var host = _host.get_ref()
	var modal = host._modal("새 게임 만들기", Vector2i(560, 310), "clone")
	var column = modal.column
	column.add_child(host._label("선택한 콘텐츠를 새 ID로 복제합니다.", 19))
	var template = OptionButton.new()
	for pack in host.packs: template.add_item(pack.title)
	template.select(host.selected)
	column.add_child(template)
	var title = LineEdit.new()
	title.placeholder_text = "내 게임 제목"
	title.max_length = 100
	column.add_child(title)
	var message = host._label("공통 코드·그래픽은 그대로 재사용합니다.", 14, "91a6c1")
	message.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	column.add_child(message)
	var buttons = HBoxContainer.new()
	column.add_child(buttons)
	host._button("만들기", func():
		var created = host.library.clone_project(host.packs[template.selected], title.text)
		if not created.errors.is_empty():
			message.text = "\n".join(created.errors)
			return
		host._close_modal(modal.window, "clone")
		host._add_project(created.data)
		host._message("새 게임을 저장했습니다. 콘텐츠 편집에서 캐릭터·시나리오를 바꿔 보세요."), buttons)
	host._button("취소", func(): host._close_modal(modal.window, "clone"), buttons)
	modal.window.popup_centered()
	title.grab_focus()

func open_import() -> void:
	var host = _host.get_ref()
	var modal = host._modal("JSON 콘텐츠 가져오기", Vector2i(700, 610), "import")
	var column = modal.column
	column.add_child(host._label("JSON을 붙여넣거나 파일을 고르세요. 최대 1MiB.", 18))
	column.add_child(host._label("기존 ID는 덮어쓰지 않습니다. 복제하려면 ‘새 게임 만들기’를 쓰세요.", 14, "91a6c1"))
	var text = TextEdit.new()
	text.size_flags_vertical = Control.SIZE_EXPAND_FILL
	text.placeholder_text = "{ ... }"
	column.add_child(text)
	var message = host._label("검사 후 프로젝트 목록에 추가할 수 있습니다.", 14, "91a6c1")
	message.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	column.add_child(message)
	var buttons = HBoxContainer.new()
	column.add_child(buttons)
	host._button("파일 선택", func(): _choose_file(modal.window, text, message), buttons)
	host._button("검사", func():
		var inspected = host.library.inspect_text(text.text)
		message.text = "검사 통과 · " + inspected.data.title if inspected.errors.is_empty() else "\n".join(inspected.errors).left(1200), buttons)
	host._button("목록에 추가", func():
		var imported = host.library.import_text(text.text)
		if not imported.errors.is_empty():
			message.text = "\n".join(imported.errors).left(1200)
			return
		host._close_modal(modal.window, "import")
		host._add_project(imported.data)
		host._message("콘텐츠를 검사하고 저장했습니다."), buttons)
	host._button("닫기", func(): host._close_modal(modal.window, "import"), buttons)
	modal.window.popup_centered()

func _choose_file(window: Window, text: TextEdit, message: Label) -> void:
	if OS.has_feature("web"):
		# Native browser picker. Only the selected local text enters the app.
		_web_callback = JavaScriptBridge.create_callback(func(args):
			if not is_instance_valid(text): return
			if str(args[0]) == "error": message.text = str(args[1])
			else:
				text.text = str(args[1])
				message.text = "파일을 읽었습니다. 검사를 눌러 주세요.")
		JavaScriptBridge.get_interface("window").gfImportContent = _web_callback
		JavaScriptBridge.eval("""(() => {
const input = document.createElement('input');
input.type = 'file'; input.accept = '.json,application/json';
const receive = window.gfImportContent;
input.onchange = () => {
  const file = input.files[0]; if (!file) return;
  if (file.size > 1048576) { receive('error', '가져오기는 최대 1MiB입니다.'); return; }
  const reader = new FileReader();
  reader.onload = () => receive('ok', reader.result);
  reader.onerror = () => receive('error', '파일을 읽지 못했습니다.');
  reader.readAsText(file);
}; input.click();
})()""", true)
	else:
		var picker = FileDialog.new()
		picker.file_mode = FileDialog.FILE_MODE_OPEN_FILE
		picker.access = FileDialog.ACCESS_FILESYSTEM
		picker.filters = PackedStringArray(["*.json ; JSON 콘텐츠"])
		picker.size = Vector2i(680, 430)
		window.add_child(picker)
		picker.file_selected.connect(func(path):
			var file = FileAccess.open(path, FileAccess.READ)
			if file == null or file.get_length() > GFProjectLibrary.MAX_IMPORT:
				message.text = "파일을 읽을 수 없거나 1MiB를 초과합니다."
				return
			text.text = file.get_as_text()
			message.text = "파일을 읽었습니다. 검사를 눌러 주세요.")
		picker.popup_centered()

func open_settings() -> void:
	var host = _host.get_ref()
	var modal = host._modal("플레이 설정", Vector2i(590, 740), "settings")
	var column = modal.column
	column.add_theme_constant_override("separation", 5)
	var draft = host.preferences.values.duplicate(true)
	var pending = {"action": ""}
	column.add_child(host._label("플레이 설정", 23))
	for entry in [["sound", "효과음"], ["shake", "카메라 흔들림"], ["autopause", "다른 창으로 이동하면 일시정지"], ["autosave", "플레이 중 정지할 때 자동 저장"]]:
		var key: String = entry[0]
		var checkbox = CheckButton.new()
		checkbox.text = entry[1]
		checkbox.button_pressed = draft[key]
		checkbox.toggled.connect(func(value): draft[key] = value)
		column.add_child(checkbox)
	var volume_row = HBoxContainer.new()
	column.add_child(volume_row)
	volume_row.add_child(host._label("효과음 음량", 16))
	var volume = HSlider.new()
	volume.min_value = 0
	volume.max_value = 100
	volume.value = draft.volume * 100
	volume.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	volume_row.add_child(volume)
	var percent = host._label("%s%%" % int(volume.value), 16)
	volume_row.add_child(percent)
	volume.value_changed.connect(func(value): draft.volume = value / 100.0; percent.text = "%s%%" % int(value))
	column.add_child(host._label("키 변경 · 방향키도 이동에 사용할 수 있습니다", 16, "75d8c0"))
	var key_buttons: Dictionary = {}
	var message = host._label("변경할 키를 누른 뒤 새 키를 입력하세요.", 14, "91a6c1")
	for action in GFControls.DEFAULTS:
		var row = HBoxContainer.new()
		column.add_child(row)
		var label = host._label(GFControls.LABELS[action], 16)
		label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		row.add_child(label)
		key_buttons[action] = host._button(GFControls.key_label(action, draft.bindings), func():
			pending.action = action
			message.text = "새 키를 입력하세요. Esc는 입력 취소입니다.", row)
		key_buttons[action].custom_minimum_size = Vector2(170, 34)
	modal.window.window_input.connect(func(event):
		if pending.action == "" or not event is InputEventKey or not event.pressed or event.echo: return
		modal.window.set_input_as_handled()
		if event.physical_keycode == KEY_ESCAPE:
			pending.action = ""
			message.text = "키 변경을 취소했습니다."
			return
		var bindings = draft.bindings.duplicate()
		bindings[pending.action] = int(event.physical_keycode)
		var error = GFControls.validate(bindings)
		if error != "":
			message.text = error
			return
		draft.bindings = bindings
		key_buttons[pending.action].text = GFControls.key_label(pending.action, bindings)
		pending.action = ""
		message.text = "저장하면 적용됩니다.")
	message.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	column.add_child(message)
	var buttons = HBoxContainer.new()
	column.add_child(buttons)
	host._button("키 기본값", func():
		draft.bindings = GFControls.DEFAULTS.duplicate()
		pending.action = ""
		for action in key_buttons: key_buttons[action].text = GFControls.key_label(action, draft.bindings)
		message.text = "기본 키로 되돌렸습니다. 저장하면 적용됩니다.", buttons)
	host._button("저장", func():
		var error = host.preferences.commit(draft)
		if error != "":
			message.text = error
			return
		host._apply_preferences()
		host._close_modal(modal.window, "settings")
		host._message("설정을 저장했습니다."), buttons)
	host._button("취소", func(): host._close_modal(modal.window, "settings"), buttons)
	modal.window.popup_centered()
