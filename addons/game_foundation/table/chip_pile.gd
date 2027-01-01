class_name GFChipPile
extends Control
## Draws an amount as stacks of 25, 10, 5 and 1 chips, centred. `step` is the width of one chip.
const COLORS := {25: Color("2f9e63"), 10: Color("3a78d0"), 5: Color("d8453c"), 1: Color("e9e2d0")}
const MOST := 8
var amount := 0
var step := 30.0


func _init() -> void:
	mouse_filter = MOUSE_FILTER_IGNORE


func show_amount(value: int, wide := step) -> void:
	amount = value
	step = wide
	queue_redraw()


static func stacks(value: int) -> Array:
	var out := []
	for kind in COLORS:
		if value >= kind:
			out.append([kind, value / kind])
			value %= kind
	return out


func width() -> float:
	return stacks(amount).size() * step * 1.06


func _draw() -> void:
	var x := (size.x - width()) / 2 + step * .53
	for pile in stacks(amount):
		for i in range(mini(pile[1], MOST)):
			chip(Vector2(x, size.y - step * .36 - i * step * .15), COLORS[pile[0]])
		x += step * 1.06


## Seen from the side: a dark edge, the face, light marks on the rim.
func chip(at: Vector2, color: Color) -> void:
	var r := step / 2
	var flat := Vector2(1, .6)
	draw_set_transform(at + Vector2(0, step * .1), 0, flat)
	draw_circle(Vector2.ZERO, r, color.darkened(.45), true, -1, true)
	draw_set_transform(at, 0, flat)
	draw_circle(Vector2.ZERO, r, color, true, -1, true)
	var mark := Color("fffdf6") if color != COLORS[1] else Color("8d8672")
	for i in range(6):
		draw_arc(Vector2.ZERO, r * .84, i * TAU / 6, i * TAU / 6 + .42, 5, mark, r * .26)
	draw_arc(Vector2.ZERO, r * .6, 0, TAU, 24, color.darkened(.25), maxf(1, r * .07), true)
	draw_set_transform(Vector2.ZERO)


## Slides these chips to a place, then removes them.
func fly(to: Vector2) -> void:
	z_index = 5
	var move := create_tween()
	move.tween_property(self, "position", to, .35).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	move.tween_callback(queue_free)
