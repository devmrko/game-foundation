class_name GFGameInput
extends Node
## Gameplay owns its mapped keys before focused GUI controls can consume them.
## Add after the host UI so this input callback runs before viewport containers.

signal action_pressed(action: String)
var flow: GFPlayFlow
var actions: Array = GFControls.DEFAULTS.keys()

func _input(event: InputEvent) -> void:
	if flow == null or not flow.holds.is_empty(): return
	if flow.phase not in [GFPlayFlow.Phase.PLAYING, GFPlayFlow.Phase.PAUSED]: return
	if event is InputEventKey and (event.ctrl_pressed or event.meta_pressed or event.alt_pressed): return
	if event is InputEventKey and event.physical_keycode == KEY_SPACE:
		get_viewport().set_input_as_handled()
		return
	for action in actions:
		if not event.is_action(action): continue
		# Consume release and repeat too; neither may activate a focused selector.
		get_viewport().set_input_as_handled()
		if event.is_pressed() and not event.is_echo():
			action_pressed.emit(action)
		return
