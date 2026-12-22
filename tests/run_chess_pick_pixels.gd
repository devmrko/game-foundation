extends SceneTree
## Compare picking to actual rendered object-ID pixels, not projected square centers.
var failures := 0
var legacy_misses := 0
func legacy_pick(renderer: GFChessBoard3D, at: Vector2) -> String:
 var origin := renderer.camera.project_ray_origin(at); var direction := renderer.camera.project_ray_normal(at)
 var best := INF; var found := ""
 for square in renderer.pieces:
  var node: Node3D = renderer.pieces[square]
  var box: AABB = node.get_meta("bounds"); box.position += node.position
  var hit = box.intersects_ray(origin,direction)
  if hit is Vector3 and origin.distance_to(hit) < best: best = origin.distance_to(hit); found = square
 return found
func _initialize() -> void: run.call_deferred()
func run() -> void:
 var board := GFChessCoachBoard.new(); root.add_child(board)
 var men: Array = []
 for i in range(8):
  men.append({"square":"abcdefgh"[i]+"1","type":"rnbqkbnr"[i],"color":"w"})
  men.append({"square":"abcdefgh"[i]+"2","type":"p","color":"w"})
  men.append({"square":"abcdefgh"[i]+"7","type":"p","color":"b"})
  men.append({"square":"abcdefgh"[i]+"8","type":"rnbqkbnr"[i],"color":"b"})
 await process_frame; await process_frame
 board.configure({"fen":"pixel-fixture","board":men,"legal":[],"turn":"w"})
 var renderer := board.view_3d
 renderer.viewport.msaa_3d = Viewport.MSAA_DISABLED
 var colors: Dictionary = {}; var index := 0
 for square in renderer.pieces:
  var tint := Color.from_hsv(float(index)/32,.85,.9); colors[square] = tint; index += 1
  var surface := StandardMaterial3D.new(); surface.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED; surface.albedo_color = tint
  renderer.pieces[square].get_child(0).material_override = surface
 for dimensions in [Vector2i(390,390),Vector2i(710,480)]:
  root.size = dimensions; root.content_scale_size = dimensions; board.size = Vector2(dimensions)
  for overhead in [false,true]:
   renderer.overhead = overhead; renderer.fit_camera()
   for i in range(8): await process_frame
   await RenderingServer.frame_post_draw
   var pixels := renderer.viewport.get_texture().get_image()
   var checked := 0; var sample_failures := 0
   for square in renderer.pieces:
    var matches: Array[Vector2] = []
    var node: Node3D = renderer.pieces[square]; var bounds: AABB = node.get_meta("bounds")
    var area := Rect2(renderer.camera.unproject_position(node.position),Vector2.ZERO)
    for corner in range(8): area = area.expand(renderer.camera.unproject_position(node.position+bounds.get_endpoint(corner)))
    for y in range(maxi(0,ceili(area.position.y)),mini(pixels.get_height(),floori(area.end.y))):
     for x in range(maxi(0,ceili(area.position.x)),mini(pixels.get_width(),floori(area.end.x))):
      var tint: Color = pixels.get_pixel(x,y); var expected: Color = colors[square]
      if absf(tint.r-expected.r)+absf(tint.g-expected.g)+absf(tint.b-expected.b) < .025:
       var interior := true
       for delta in [Vector2i(-1,0),Vector2i(1,0),Vector2i(0,-1),Vector2i(0,1)]:
        var q: Vector2i = Vector2i(x,y)+delta
        if q.x < 0 or q.y < 0 or q.x >= pixels.get_width() or q.y >= pixels.get_height(): interior = false; break
        var neighbor := pixels.get_pixelv(q)
        if absf(neighbor.r-expected.r)+absf(neighbor.g-expected.g)+absf(neighbor.b-expected.b) >= .025: interior = false; break
       if interior: matches.append(Vector2(x+.5,y+.5))
    # Rows span visible head, body and base; choose actual visible pixels in each third.
    if matches.size() < 9: continue
    for fraction in [.1,.5,.9]:
     var pixel: Vector2 = matches[int((matches.size()-1)*fraction)]
     var at := pixel*renderer.size/Vector2(renderer.viewport.size)
     checked += 1
     if renderer.square_at(at) != square:
      sample_failures += 1
      print("PICK PIXEL FAIL ",dimensions," overhead=",overhead," expected ",square," got ",renderer.square_at(at)," at ",at)
     if legacy_pick(renderer,pixel) != square: legacy_misses += 1
   if checked < 60 or sample_failures: failures += 1
   print("PICK PIXEL samples=",checked," misses=",sample_failures," size=",dimensions," overhead=",overhead)
 print("PICK PIXEL previous AABB misses=",legacy_misses)
 print("PICK PIXEL FAILURES: ",failures); quit(1 if failures else 0)
