class_name GFSelectionOverlay
extends Control
## Passive screen-space outline; the game projects world coordinates and owns selection.
var polygon := PackedVector2Array()
var anchor := Vector2.ZERO
var caption := ""
var badge: PanelContainer
var label: Label

func _ready() -> void:
 mouse_filter = Control.MOUSE_FILTER_IGNORE
 badge = PanelContainer.new(); badge.mouse_filter = Control.MOUSE_FILTER_IGNORE
 badge.add_theme_stylebox_override("panel",GFMobileTheme.panel(Color("173e55"),Color("65d5f4"),6,8)); add_child(badge)
 label = Label.new(); label.mouse_filter = Control.MOUSE_FILTER_IGNORE
 label.add_theme_font_override("font",GFMobileTheme.font(650)); label.add_theme_font_size_override("font_size",14)
 label.add_theme_color_override("font_color",Color.WHITE); label.clip_text = true
 label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS; badge.add_child(label)
 resized.connect(_place_badge); _place_badge()

func present(points: PackedVector2Array, label_anchor: Vector2, name_text: String) -> void:
 polygon = points.duplicate(); anchor = label_anchor; caption = name_text
 visible = polygon.size() >= 3
 if is_node_ready(): _place_badge()
 queue_redraw()

func clear() -> void:
 polygon.clear(); caption = ""; hide(); queue_redraw()

func _place_badge() -> void:
 if badge == null: return
 badge.visible = polygon.size() >= 3 and not caption.is_empty() and size.x >= 32 and size.y >= 40
 label.text = caption
 var width := minf(maxf(24,size.x-8),minf(280,label.get_theme_font("font").get_string_size(caption,HORIZONTAL_ALIGNMENT_LEFT,-1,14).x+20))
 badge.size = Vector2(width,36)
 badge.position = Vector2(clampf(anchor.x-width/2,4,maxf(4,size.x-width-4)),clampf(anchor.y-36,4,maxf(4,size.y-40)))

func _draw() -> void:
 if polygon.size() < 3: return
 var outline := polygon.duplicate(); outline.append(outline[0])
 draw_polyline(outline,Color("12394f"),8,true)
 draw_polyline(outline,Color("65d5f4"),4,true)
