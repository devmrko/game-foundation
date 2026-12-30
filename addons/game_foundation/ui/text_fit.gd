class_name GFTextFit
extends RefCounted
## Picks the largest letter size at which a whole wrapped text is in view, so an explanation is not cut on a small phone.

## `room` is the visible place, for example the size of the ScrollContainer around the label.
## Below `smallest` letters are hard to read: the text then stays longer than the room and the rest is reached by scrolling.
static func fit(label: Label, room: Vector2, wanted: int, smallest := 13) -> int:
	if room.x <= 0 or room.y <= 0: return label.get_theme_font_size("font_size")
	var font := label.get_theme_font("font"); var gap := label.get_theme_constant("line_spacing"); var chosen := wanted
	for points in range(wanted,smallest-1,-1):
		chosen = points
		var tall := font.get_multiline_string_size(label.text,HORIZONTAL_ALIGNMENT_LEFT,room.x-2,points).y
		if tall+gap*roundf(tall/font.get_height(points)) <= room.y+1: break
	if label.get_theme_font_size("font_size") != chosen: label.add_theme_font_size_override("font_size",chosen)
	return chosen
