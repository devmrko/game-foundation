extends SceneTree
var failures := 0
func check(ok: bool, message: String) -> void:
 print("INSPECTION UI ","OK " if ok else "FAIL ",message)
 if not ok: failures += 1
func lum(c: Color) -> float:
 var linear := c.srgb_to_linear(); return .2126*linear.r+.7152*linear.g+.0722*linear.b
func contrast(a: Color,b: Color) -> float:
 return (maxf(lum(a),lum(b))+.05)/(minf(lum(a),lum(b))+.05)
func click(point: Vector2) -> void:
 var motion := InputEventMouseMotion.new(); motion.position = point; root.push_input(motion,true)
 for down in [true,false]:
  var event := InputEventMouseButton.new(); event.position = point; event.button_index = MOUSE_BUTTON_LEFT; event.pressed = down
  root.push_input(event,true); await process_frame
func _initialize() -> void: run.call_deferred()
func run() -> void:
 var page := Control.new(); root.add_child(page); page.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT); page.theme = GFMobileTheme.create()
 var target := Button.new(); target.text = "보병 · 관찰"; target.position = Vector2(24,24); target.size = Vector2(240,100); page.add_child(target)
 var clicks := [0]; target.pressed.connect(func(): clicks[0] += 1)
 var column := VBoxContainer.new(); page.add_child(column); column.position = Vector2(16,170); column.add_theme_constant_override("separation",12)
 var detail := GFDetailSection.new(); detail.configure("현재 상태 · 보병","체력이 낮습니다. 방어하거나 안전한 칸으로 이동할 수 있습니다.","warning"); column.add_child(detail)
 var rules := GFDetailSection.new(); rules.configure("장비 · 방패의 사용과 제한","방어할 때 피해를 줄입니다. 이동 속도에는 영향을 주지 않습니다.","info",true); column.add_child(rules)
 var overlay := GFSelectionOverlay.new(); page.add_child(overlay); overlay.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
 overlay.present(PackedVector2Array([Vector2(24,24),Vector2(264,24),Vector2(264,124),Vector2(24,124)]),Vector2(140,24),"선택됨 · 보병")
 for dimensions in [Vector2i(390,844),Vector2i(1200,800)]:
  root.size = dimensions; root.content_scale_size = dimensions; column.size.x = minf(520,dimensions.x-32)
  for i in range(5): await process_frame
  check(detail.size.x <= dimensions.x-32 and detail.body_label.size.x < detail.size.x,"wrapped details fit "+str(dimensions))
  var before: int = clicks[0]; await click(target.get_global_rect().get_center())
  check(clicks[0] == before+1,"selection decoration passes actual input through at "+str(dimensions))
  check(not rules.content.visible,"rules initially collapsed")
  await click(rules.toggle.get_global_rect().get_center())
  check(rules.content.visible and rules.toggle.text.contains("접기"),"pointer reveals rules without another game action")
  if "--render" in OS.get_cmdline_user_args():
   for i in range(5): await process_frame
   await RenderingServer.frame_post_draw
   root.get_texture().get_image().save_png("res://build/inspection-ui-"+str(dimensions.x)+".png")
  await click(rules.toggle.get_global_rect().get_center())
  check(not rules.content.visible,"pointer collapses details again")
  overlay.present(overlay.polygon,Vector2(-20,-20),"선택됨 · 아주 긴 인물 이름과 현재 역할을 설명하는 이름표")
  for i in range(4): await process_frame
  check(Rect2(Vector2.ZERO,Vector2(dimensions)).encloses(overlay.badge.get_rect()),"long selection badge stays inside the viewport")
  overlay.present(overlay.polygon,Vector2(140,24),"선택됨 · 보병")
 for tone in GFDetailSection.TONES:
  detail.configure("상태 제목","긴 설명 본문",tone)
  var fill: Color = detail.get_theme_stylebox("panel").bg_color
  check(contrast(fill,detail.heading.get_theme_color("font_color")) >= 4.5 and contrast(fill,detail.body_label.get_theme_color("font_color")) >= 4.5,"title and body contrast in "+tone)
 var passage := Label.new(); page.add_child(passage); passage.text = "설명이 길면 글자를 조금 줄여서 한눈에 보이게 합니다. ".repeat(6)
 var room := Vector2(300,200); var chosen := GFTextFit.fit(passage,room,24)
 var tall := func(points: int) -> float: return passage.get_theme_font("font").get_multiline_string_size(passage.text,HORIZONTAL_ALIGNMENT_LEFT,room.x-2,points).y
 check(chosen > 13 and chosen < 24 and tall.call(chosen) <= room.y+1 and passage.get_theme_font_size("font_size") == chosen,"a long text takes the largest letters that fit: "+str(chosen))
 passage.text = "짧은 글"; check(GFTextFit.fit(passage,room,24) == 24,"a short text returns to the wanted size")
 passage.text = "아주 긴 설명입니다. ".repeat(200); check(GFTextFit.fit(passage,room,24) == 13,"letters never get smaller than the readable size")
 overlay.clear(); check(not overlay.visible and overlay.polygon.is_empty(),"clear removes a stale selection")
 print("INSPECTION UI FAILURES: ",failures); quit(1 if failures else 0)
