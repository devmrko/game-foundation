extends SceneTree
var failures := 0
func check(ok: bool, message: String) -> void:
 print("CHESS VIEW ","OK " if ok else "FAIL ",message)
 if not ok: failures += 1
func _initialize() -> void: run.call_deferred()
func view(pieces: Array, history: Array = [], last = null) -> Dictionary:
 return {"fen":JSON.stringify(pieces),"board":pieces,"history":history,"lastMove":last,"legal":[],"turn":"w"}
func man(square: String, type: String, color := "w") -> Dictionary:
 return {"square":square,"type":type,"color":color}
func run() -> void:
 var board := GFChessCoachBoard.new(); root.add_child(board); board.size = Vector2(390,390)
 await process_frame; await process_frame
 var renderer := board.view_3d
 for dimensions in [Vector2(320,320),Vector2(560,350),Vector2(350,560)]:
  board.size = dimensions
  await process_frame; await process_frame
  renderer.configure(view([]),"",{},false)
  var correct := true
  for file in "abcdefgh":
   for rank in range(1,9):
    var square: String = file+str(rank)
    if renderer.square_at(renderer.screen_point(square)) != square: correct = false
  check(correct,"camera rays select all 64 empty square centers at "+str(dimensions))
  var in_frame := true
  for x in [-4.8,4.8]:
   for z in [-4.8,4.8]:
    var pixel := renderer.camera.unproject_position(Vector3(x,0,z))
    if not Rect2(Vector2.ZERO,dimensions).has_point(pixel): in_frame = false
  check(in_frame,"slanted board frame stays inside the viewport at "+str(dimensions))
  renderer.toggle_angle()
  check(renderer.square_at(renderer.screen_point("h8")) == "h8","overhead camera selects back corner")
  renderer.toggle_angle()
 var assets_ok := true
 for kind in ["p","n","b","r","q","k"]:
  for color in ["w","b"]:
   var model := GFChessPiece3D.create(kind,color)
   var mesh: MeshInstance3D = model.get_child(0)
   var surface: StandardMaterial3D = mesh.mesh.surface_get_material(0)
   if surface == null or surface.albedo_texture == null or float(model.get_meta("height",0)) <= 0: assets_ok = false
   model.free()
 check(assets_ok,"all twelve authored models load original textured materials and measured bounds")
 var initial := view([man("e2","p"),man("e1","k"),man("h1","r"),man("d5","p","b")])
 board.configure(initial)
 check(renderer.pieces.size() == 4,"3D creates the authoritative position")
 var moved := view([man("e4","p"),man("e1","k"),man("h1","r"),man("d5","p","b")],["e4"],{"from":"e2","to":"e4"})
 board.configure(moved); check(renderer.animating,"forward move animates")
 board.set_dimension(false); check(not renderer.visible and not renderer.animating,"2D switch cancels animation")
 check(board.state == moved,"view switch preserves the exact game state")
 board.set_dimension(true)
 check(renderer.pieces.e4.position == renderer.world_point("e4"),"3D switch settles the move at its true destination")
 var castled := view([man("e4","p"),man("g1","k"),man("f1","r"),man("d5","p","b")],["e4","castle"],{"from":"e1","to":"g1"})
 board.configure(castled)
 check(renderer.pieces.has("g1") and renderer.pieces.has("f1") and not renderer.pieces.has("h1"),"castling moves king and rook")
 board.configure(initial)
 check(not renderer.animating and renderer.pieces.has("e2") and renderer.pieces.has("h1"),"undo reconstructs the previous position without stale animations")
 var capture := view([man("d5","p"),man("e1","k"),man("h1","r")],["exd5"],{"from":"e2","to":"d5"})
 board.configure(capture)
 check(renderer.pieces.size() == 3 and renderer.pieces.d5.get_meta("identity") == "wp","capture keeps only the capturing piece in the authoritative map")
 board.configure(view([man("a7","p"),man("e1","k")]))
 board.configure(view([man("a8","n"),man("e1","k")],["a8=N"],{"from":"a7","to":"a8"}))
 check(renderer.pieces.a8.get_meta("identity") == "wn","promotion replaces the pawn model")
 for tween in renderer.tweens:
  if tween.is_valid(): tween.custom_step(1.0)
 check(not renderer.animating and renderer.pieces.a8.position == renderer.world_point("a8"),"promotion animation completes and unlocks the next selection")
 board.configure(view([man("e5","p"),man("d5","p","b"),man("e1","k")]))
 board.configure(view([man("d6","p"),man("e1","k")],["exd6"],{"from":"e5","to":"d6"}))
 check(not renderer.pieces.has("d5") and renderer.pieces.has("d6"),"en passant removes the pawn on the adjacent square")
 renderer.stop_animations()
 var inspected: Array = []; var requested: Array = []
 board.square_selected.connect(func(square): inspected.append(square))
 board.move_requested.connect(func(from,to): requested.append([from,to]))
 board.configure(view([man("e2","p"),man("e7","p","b")]))
 board.activate_at(renderer.camera.unproject_position(renderer.world_point("e7")+Vector3(0,.5,0)))
 check(inspected == ["e7"] and requested.is_empty() and board.inspected == "e7","opponent piece keeps a visible inspection selection without moving")
 board.state.legal = [{"from":"e2","to":"e4"}]
 board.activate_at(renderer.camera.unproject_position(renderer.world_point("e2")+Vector3(0,.5,0)))
 board.activate_at(renderer.screen_point("e4"))
 check(requested == [["e2","e4"]],"3D selection forwards one legal move through the shared board interface")
 board.set_dimension(false)
 await process_frame; await process_frame
 inspected.clear(); requested.clear(); board.selected = ""
 board.activate_at(board.point("e7"))
 check(inspected == ["e7"] and requested.is_empty(),"2D opponent inspection uses the same interface")
 inspected.clear(); board.selected = ""
 var press := InputEventScreenTouch.new(); press.position = board.point("e2"); press.pressed = true
 board._gui_input(press)
 var drag := InputEventScreenDrag.new(); drag.position = press.position+Vector2(0,-40); board._gui_input(drag)
 var release := InputEventScreenTouch.new(); release.position = drag.position; release.pressed = false; board._gui_input(release)
 check(inspected.is_empty() and requested.is_empty(),"touch drag does not inspect or move a piece")
 board._gui_input(press); release.position = press.position; board._gui_input(release)
 check(inspected == ["e2"],"touch tap inspects exactly once on release")
 board.set_dimension(true); board.selected = ""; inspected.clear()
 await process_frame; await process_frame
 var point := renderer.camera.unproject_position(renderer.world_point("e2")+Vector3(0,.5,0))
 var motion := InputEventMouseMotion.new(); motion.position = point; root.push_input(motion,true)
 for down in [true,false]:
  var mouse := InputEventMouseButton.new(); mouse.position = point; mouse.button_index = MOUSE_BUTTON_LEFT; mouse.pressed = down
  root.push_input(mouse,true); await process_frame
 check(inspected == ["e2"],"viewport routes a real mouse press/release through 3D to shared inspection")
 print("CHESS VIEW FAILURES: ",failures)
 quit(1 if failures else 0)
