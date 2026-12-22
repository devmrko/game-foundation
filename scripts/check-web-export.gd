extends SceneTree
## Run from an empty --path with --main-pack build/web/index.pck.
## Checks packed runtime data, without loose addon files as a fallback.

func _initialize() -> void:
	var required = [
		"res://addons/game_foundation/CREATION_GUIDE.md",
		"res://addons/game_foundation/REFERENCE_TEMPLATE.md",
		"res://addons/game_foundation/art/hero/README.md",
		"res://addons/game_foundation/art/guide/README.md",
		"res://addons/game_foundation/art/guide/sources.json",
		"res://addons/game_foundation/art/guide/layout.json",
		"res://addons/game_foundation/art/hero/sources.json",
		"res://addons/game_foundation/art/hero/layout.json",
		"res://addons/game_foundation/art/lpc/CREDITS.txt",
		"res://addons/game_foundation/art/lpc/OGA-BY-3.0.txt",
		"res://addons/game_foundation/fonts/OFL.txt"
	]
	for path in required:
		if not FileAccess.file_exists(path) or FileAccess.get_file_as_string(path).length() < 50:
			printerr("Missing packed runtime data: ", path)
			quit(1)
			return
	for skin in ["human_explorer", "human_guide"]:
		var look = load("res://addons/game_foundation/presentation/resources/" + skin + "_look.tres")
		if look == null or look.frames.get_frame_count("run_up") != 4:
			printerr("Packed character presentation is incomplete")
			quit(1)
			return
	var hero = load("res://addons/game_foundation/presentation/resources/human_explorer_look.tres")
	assert(hero.frames.get_frame_count("kick_right") == 3, "Packed kick poses are missing")
	print("WEB EXPORT: ", required.size(), " data files and hero and guide profiles loaded from PCK")
	quit()
