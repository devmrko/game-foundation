extends SceneTree
## Rebuild retained legacy LPC layers; never overwrite the current character skins.

const SOURCE = "res://addons/game_foundation/art/lpc/"
const OUTPUT = "res://addons/game_foundation/presentation/resources/"

func _initialize() -> void:
	for part in ["body", "head", "pants", "boots", "blue", "green", "hair"]:
		var frames = SpriteFrames.new()
		frames.remove_animation("default")
		for state in ["idle", "run", "hit"]:
			for direction in ["down", "left", "up", "right", ""]:
				var animation = state + ("_" + direction if direction != "" else "")
				frames.add_animation(animation)
				frames.set_animation_speed(animation, 6 if state == "idle" else 12)
				frames.set_animation_loop(animation, state != "hit")
				var row = {"down": 0, "left": 1, "up": 2, "right": 3, "": 0}[direction]
				for index in range(8 if state == "run" else (1 if state == "hit" else 3)):
					var texture = AtlasTexture.new()
					texture.atlas = load(SOURCE + part + ("_run.png" if state == "run" else "_idle.png"))
					texture.region = Rect2(index * 64, row * 64, 64, 64)
					frames.add_frame(animation, texture)
		ResourceSaver.save(frames, OUTPUT + "lpc_" + part + "_frames.tres")
	print("HUMAN ART: 7 retained legacy layered animation resources")
	quit()
