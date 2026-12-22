class_name GFPlayFlow
extends RefCounted
## Host lifecycle. Modal holds never erase the underlying play phase.

signal changed
enum Phase { READY, PLAYING, PAUSED, FINISHED }
var phase = Phase.READY
var holds: Dictionary = {}

func blocked() -> bool:
	return phase != Phase.PLAYING or not holds.is_empty()

func prepare() -> void:
	phase = Phase.READY
	changed.emit()

func start() -> void:
	phase = Phase.PLAYING
	changed.emit()

func pause() -> void:
	if phase == Phase.PLAYING:
		phase = Phase.PAUSED
		changed.emit()

func finish() -> void:
	phase = Phase.FINISHED
	changed.emit()

func hold(reason: String) -> void:
	holds[reason] = true
	changed.emit()

func release(reason: String) -> void:
	holds.erase(reason)
	changed.emit()
