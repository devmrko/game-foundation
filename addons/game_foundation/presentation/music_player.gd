class_name GFMusicPlayer
extends AudioStreamPlayer
## Shared music transport; callers unlock playback from an explicit user action.
var unlocked := false
var enabled := true
var level := 0.3
var suspended := false

func configure(path: String, initial_level := 0.3) -> String:
	if path.is_empty(): return ""
	var resource = load(path)
	if not resource is AudioStream: return "음악 파일을 읽지 못했습니다."
	stream = resource.duplicate()
	if stream is AudioStreamOggVorbis or stream is AudioStreamMP3: stream.loop = true
	set_level(initial_level)
	return ""

func _ready() -> void:
	get_window().focus_exited.connect(func(): suspended = true; _sync())
	get_window().focus_entered.connect(func(): suspended = false; _sync())

func unlock() -> void:
	unlocked = true; _sync()

func set_enabled(value: bool) -> void:
	enabled = value; _sync()

func set_level(value: float) -> void:
	if not is_finite(value): return
	level = clampf(value,0,1)
	volume_db = linear_to_db(maxf(0.0001,level))
	_sync()

func _sync() -> void:
	var audible := unlocked and enabled and level > 0 and not suspended
	if audible and stream != null and not playing: play()
	stream_paused = not audible
