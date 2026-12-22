extends SceneTree
## Fixture: run node tests/chess-engine-match.mjs and node tests/chess-story-fixture.mjs first.
func _initialize() -> void: run.call_deferred()
func run() -> void:
 var fixture = JSON.parse_string(FileAccess.get_file_as_string("res://build/chess-story-states.json"))
 var host := GFChessCoachWorkbench.new(); root.add_child(host)
 for dimensions in [Vector2i(390,844),Vector2i(1200,800)]:
  root.size = dimensions; root.content_scale_size = dimensions
  for i in range(5): await process_frame
  host.fit()
  for page in ["intro","play","ending"]:
   host.state = fixture.home if page == "intro" else fixture.initial if page == "play" else fixture.ended
   host.refresh()
   if page == "intro": host.show_page("story_intro")
   if page == "play": host.board.selected = "d2"; host.board.queue_redraw()
   for i in range(10): await process_frame
   await RenderingServer.frame_post_draw
   var path: String = "res://build/chess-story-"+page+"-"+str(dimensions.x)+".png"
   root.get_texture().get_image().save_png(path); print("STORY RENDER SAVED ",path)
 quit()
