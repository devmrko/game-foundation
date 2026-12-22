extends SceneTree
var failures := 0
var host: GFChessCoachWorkbench
class StoryFixtureKit extends GFGameKit:
 var fixture: Dictionary
 var current: Dictionary
 var commands: Array = []
 func _init(data: Dictionary) -> void:
  kit_id = "chess-story-ui-fixture"; fixture = data; current = fixture.home
 func view(_viewer: String) -> Dictionary: return current
 func snapshot() -> Dictionary: return current.duplicate(true)
 func restore(data: Dictionary) -> String: current = data.duplicate(true); return ""
 func dispatch(_player: String, command: Dictionary) -> GFGameResult:
  commands.append(command)
  if command.type == "start": current = fixture.initial
  elif command.type == "undo": current = fixture.undone
  elif command.type == "home": current = fixture.home
  return GFGameResult.new("",[])
func check(ok: bool, message: String) -> void:
 print("CHESS STORY UI ","OK " if ok else "FAIL ",message)
 if not ok: failures += 1
func find_button(node: Node, label: String) -> Button:
 if node is Button and node.text == label and node.is_visible_in_tree(): return node
 for child in node.get_children():
  var found := find_button(child,label)
  if found != null: return found
 return null
func click(label: String) -> void:
 for i in range(4): await process_frame
 var node := find_button(host,label)
 if node == null: check(false,"button exists: "+label); return
 var ancestor: Node = node.get_parent()
 while ancestor != null:
  if ancestor is ScrollContainer:
   ancestor.ensure_control_visible(node)
   for i in range(2): await process_frame
  ancestor = ancestor.get_parent()
 var rect := node.get_global_rect()
 host.scroll.scroll_vertical += maxi(0,int(rect.end.y)-root.size.y+24)
 for i in range(3): await process_frame
 var point := node.get_global_rect().get_center()
 var motion := InputEventMouseMotion.new(); motion.position = point; root.push_input(motion,true)
 for down in [true,false]:
  var event := InputEventMouseButton.new(); event.position = point; event.button_index = MOUSE_BUTTON_LEFT; event.pressed = down; root.push_input(event,true); await process_frame
func _initialize() -> void: run.call_deferred()
func run() -> void:
 root.size = Vector2i(390,844); root.content_scale_size = Vector2i(390,844)
 var data = JSON.parse_string(FileAccess.get_file_as_string("res://build/chess-story-states.json"))
 var kit := StoryFixtureKit.new(data)
 host = GFChessCoachWorkbench.new(); root.add_child(host)
 for i in range(3): await process_frame
 host.session = GFGameSession.new(kit); host.state = kit.current; host.refresh()
 await click("거울 나라의 대국")
 check(host.story_intro.visible and host.story_intro_text.text.contains("모든 말"),"home opens the whole-match prologue")
 check(not host.story_start.disabled,"ready engine enables match start")
 await click("흰 편으로 시작")
 check(host.play.visible and host.state.board.size() == 32 and host.state.story.characters.size() == 32,"pointer starts the full named army")
 check(host.board.view_3d.pieces.size() == 32,"whole army reaches the 3D presenter")
 host.display_piece_info(data.info)
 check(host.piece_title.text.contains("앨리스") and host.piece_body.text.contains("백합"),"character explanation connects original identity and real rules")
 for i in range(4): await process_frame
 check(host.sidebar_scroll.get_child(0).size.x >= host.sidebar_scroll.size.x-2,"mobile explanation fills the available width")
 var prior_commands := kit.commands.size()
 var choice: Dictionary = data.info.advice.options[0]
 await click(str(choice.title)+"  ·  보기")
 check(kit.commands.size() == prior_commands and host.board.candidate.to == choice.to,"guidance previews the actual legal path without playing a move")
 await click("이동 규칙 · 가능 / 제한  ▾")
 check(host.inspection.rules.visible and host.inspection.can_body.text.contains("앞") and host.inspection.cannot_body.text.contains("뒤"),"movement permissions and restrictions expand as separate sections")
 root.size = Vector2i(1200,800); root.content_scale_size = Vector2i(1200,800)
 for i in range(4): await process_frame
 host.fit(); host.scroll.scroll_vertical = 0; host.sidebar_scroll.scroll_vertical = 0
 for i in range(4): await process_frame
 var board_rect := host.board.get_global_rect()
 var wheel_point := host.sidebar_scroll.get_global_rect().get_center()
 var wheel_motion := InputEventMouseMotion.new(); wheel_motion.position = wheel_point; root.push_input(wheel_motion,true)
 for i in range(4):
  var wheel := InputEventMouseButton.new(); wheel.button_index = MOUSE_BUTTON_WHEEL_DOWN; wheel.pressed = true; wheel.position = wheel_point; root.push_input(wheel,true); await process_frame
  wheel.pressed = false; root.push_input(wheel,true); await process_frame
 check(host.sidebar_scroll.scroll_vertical > 0 and host.board.get_global_rect() == board_rect,"desktop explanation scrolls without moving the board")
 root.size = Vector2i(390,844); root.content_scale_size = Vector2i(390,844)
 for i in range(4): await process_frame
 host.fit()
 await click("국면 설명으로")
 await click("이야기")
 check(host.story_card.get_parent().visible and not host.inspection.visible,"story tab drills down without changing the position")
 await click("이야기 일지")
 check(host.story_log.visible,"pointer opens the story journal")
 await click("대국으로")
 check(host.play.visible,"journal returns to the same match")
 await click("기록")
 check(host.records.visible and not host.story_card.get_parent().visible,"record tab hides the story panel")
 await click("도움")
 check(host.coach.visible,"help tab restores coaching")
 kit.current = data.ended; host.state = kit.current; host.refresh()
 check(host.story_result.visible and host.story_result_title.text == data.ended.story.outcome.title,"real engine ending data reaches the outcome page")
 await click("한 차례 되돌려 다른 선택")
 check(host.play.visible and not host.state.over and host.state.story.outcome == null,"undo leaves the ending and restores a playable story position")
 kit.current = data.ended; host.state = kit.current; host.refresh()
 await click("새 대국")
 check(host.state.board.size() == 32 and host.state.history.is_empty(),"new match restores every character and clears the prior ending")
 host.state.engineStatus = "실패"; host.state.mode = "home"; host.show_page("story_intro"); host.refresh()
 check(host.story_start.disabled and host.story_intro_text.text.contains("새로고침"),"engine failure blocks story start and offers recovery")
 print("CHESS STORY UI FAILURES: ",failures)
 quit(1 if failures else 0)
