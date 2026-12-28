class_name GFVisualFeedback
extends Node2D
## Small engine-native presentation effects, independent of genre rules.

var sound_enabled = false
var effects_volume = 0.6
var gain_db := -12.0
var shake_enabled = true
var color = Color("f6d58d")
var emitted_count = 0
var camera: Camera2D
var _sounds: Dictionary = {}

func play(kind: String, point: Vector2, caption: String = "", options: Dictionary = {}) -> void:
	emitted_count += 1
	var intensity := clampf(float(options.get("intensity",1.0)),0.5,2.0)
	var tint = Color("ed8594") if kind == "hurt" else color
	tint = options.get("color", tint)
	var particles = CPUParticles2D.new()
	particles.position = point if kind == "kick" else point - Vector2(0, 12)
	particles.one_shot = true
	particles.explosiveness = 1
	particles.amount = int((6 if kind == "kick" else 16 if kind in ["goal", "reward"] else 9)*intensity)
	particles.lifetime = 0.18 if kind == "kick" else 0.45
	particles.direction = options.get("direction", Vector2.UP)
	particles.spread = options.get("spread", 150)
	particles.gravity = Vector2(0, 160)
	particles.initial_velocity_min = options.get("speed", 35)
	particles.initial_velocity_max = options.get("speed", 110)
	particles.scale_amount_min = 2
	particles.scale_amount_max = 4*intensity
	particles.color = tint
	particles.finished.connect(particles.queue_free)
	add_child(particles)
	particles.emitting = true
	var label = Label.new()
	label.add_theme_font_override("font",GFMobileTheme.font(650))
	label.position = point + Vector2(-28, -64)
	label.text = {"collect": "+점수", "hit": "적중", "hurt": "피해", "plant": "심기", "water": "물 주기", "harvest": "+수확", "goal": "GOAL!", "reward": "LEVEL UP!", "kick": ""}.get(kind, "")
	if caption != "": label.text = caption
	label.add_theme_color_override("font_color", tint)
	label.add_theme_color_override("font_shadow_color", Color("172033"))
	label.add_theme_constant_override("shadow_offset_x", 1)
	label.add_theme_constant_override("shadow_offset_y", 2)
	label.add_theme_font_size_override("font_size",clampi(int(options.get("font_size",18)),14,28))
	add_child(label)
	var tween = create_tween().set_parallel()
	tween.tween_property(label, "position:y", label.position.y - 28, 0.55)
	tween.tween_property(label, "modulate:a", 0, 0.55)
	tween.chain().tween_callback(label.queue_free)
	if shake_enabled and kind in ["hit", "hurt", "goal"] and camera != null:
		var shake = create_tween()
		camera.offset = Vector2(4, -3)
		shake.tween_property(camera, "offset", Vector2.ZERO, 0.16)
	if sound_enabled and effects_volume > 0:
		_play_sound(kind)

func play_sound(kind: String) -> void:
	if sound_enabled and effects_volume > 0: _play_sound(kind)

func _play_sound(kind: String) -> void:
	if not _sounds.has(kind):
		var stream = AudioStreamWAV.new()
		stream.format = AudioStreamWAV.FORMAT_16_BITS
		stream.mix_rate = 22050
		var data = PackedByteArray()
		var frequency = 240.0 if kind == "hurt" else (880.0 if kind in ["collect", "goal", "reward"] else 440.0)
		for index in range(2646):
			var envelope = pow(1.0 - index / 2646.0, 2)
			var sample = int(sin(index * TAU * frequency / 22050) * envelope * 6500)
			data.append(sample & 255)
			data.append((sample >> 8) & 255)
		stream.data = data
		_sounds[kind] = stream
	var player = AudioStreamPlayer.new()
	player.stream = _sounds[kind]
	player.volume_db = gain_db + linear_to_db(maxf(0.001, effects_volume)) - (8.0 if kind == "step" else 0.0)
	player.finished.connect(player.queue_free)
	add_child(player)
	player.play()

