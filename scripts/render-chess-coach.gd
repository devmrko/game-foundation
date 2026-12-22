extends SceneTree
## Render the actual workbench with a fixture exported by the authoritative JS model.
## First: node tests/chess-render-fixture.mjs
func _initialize() -> void: run.call_deferred()
func run() -> void:
 var fixture = JSON.parse_string(FileAccess.get_file_as_string("res://build/chess-3d-state.json"))
 var host := GFChessCoachWorkbench.new(); root.add_child(host)
 for dimensions in [Vector2i(390,844),Vector2i(1200,800)]:
  root.size = dimensions; root.content_scale_size = dimensions
  for i in range(5): await process_frame
  host.fit(); host.state = fixture.state; host.refresh(); host.board.selected = "e2"
  host.display_piece_info(fixture.info); host.board.queue_redraw()
  for i in range(12): await process_frame
  await RenderingServer.frame_post_draw
  var path := "res://build/chess-3d-"+str(dimensions.x)+".png"
  root.get_texture().get_image().save_png(path)
  print("CHESS RENDER SAVED ",path)
 quit()
