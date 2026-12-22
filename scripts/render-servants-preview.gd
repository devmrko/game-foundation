extends SceneTree
func _initialize():
 run.call_deferred()
func run():
 for dimensions in [Vector2i(390,700),Vector2i(1200,600)]:
  var stage=SubViewport.new()
  stage.size=dimensions
  stage.render_target_update_mode=SubViewport.UPDATE_ALWAYS
  root.add_child(stage)
  var view=GFServantsRaceView.new()
  view.size=Vector2(dimensions)
  stage.add_child(view)
  var kit=GFServantsKit.new()
  kit.racers.black.kind="listener"
  kit.countdown=0; kit.started=true
  var winter: Dictionary = kit.config.seasons[3]
  var spring: Dictionary = kit.config.seasons[-1]
  for entry in [["winter-entry",float(winter.from)+600],["winter",(float(winter.from)+float(winter.to))/2],["winter-motion",(float(winter.from)+float(winter.to))/2+180],["winter-end",float(winter.to)-1],["spring",float(spring.from)+1000],["spring-motion",float(spring.from)+1180],["finish",float(kit.config.length)],["outro",float(kit.config.length)]]:
   kit.racers.black.x=entry[1]; kit.racers.white.x=entry[1]-350
   kit.finished=entry[0]=="outro"; kit.winner="black" if kit.finished else ""
   view.state=kit.view("black")
   await process_frame; await process_frame
   if kit.finished:
    for seat in view.actors:
     view.actors[seat].outcome_tween.custom_step(0.2 if seat=="black" else 0.5)
     view.actors[seat].update_state(view.state.racers[seat],1,false)
   await RenderingServer.frame_post_draw
   stage.get_texture().get_image().save_png("res://build/course-"+entry[0]+"-"+str(dimensions.x)+".png")
  stage.queue_free(); await process_frame
 quit()
