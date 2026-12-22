extends SceneTree
var failures := 0
var host: GFServantsWorkbench
class JoinProbe extends GFServantsWorkbench:
	var connect_calls: Array[String] = []
	func _connect(action: String) -> void: connect_calls.append(action)
func check(ok: bool, text: String) -> void:
	print("RACE UI ","OK " if ok else "FAIL ",text)
	if not ok: failures += 1
func key(code: Key, pressed: bool) -> void:
	var event := InputEventKey.new(); event.physical_keycode = code; event.keycode = code; event.pressed = pressed; Input.parse_input_event(event)
func click(node: Node, text: String) -> void:
	if node is Button and node.text == text and node.is_visible_in_tree():
		for i in range(3): await process_frame
		var point: Vector2 = node.get_global_rect().get_center()
		var motion := InputEventMouseMotion.new(); motion.position = point; root.push_input(motion,true)
		for down in [true,false]:
			var event := InputEventMouseButton.new(); event.position = point; event.button_index = MOUSE_BUTTON_LEFT; event.pressed = down; root.push_input(event,true); await process_frame
		return
	for child in node.get_children(): await click(child,text)
func _initialize() -> void: run.call_deferred()
func run() -> void:
	host = GFServantsWorkbench.new(); root.add_child(host)
	await process_frame
	check(host.track != null,"race UI loads")
	check(host.track.warning_overlay.z_index > 0 and host.track.warning_overlay.mouse_filter == Control.MOUSE_FILTER_IGNORE,"landing warnings render above character art without consuming input")
	check(not host.music.unlocked and not host.music.playing and host.music.stream is AudioStreamOggVorbis and host.music.stream.loop,"BGM loads a loop but waits for user interaction")
	check(host.screens.title_screen.figures.size() == 2 and not host.screens.content.visible,"home uses an illustrated game stage instead of the app form")
	check(host.screens.header.get_theme_font("font") is FontVariation and host.screens.header.get_theme_font("font").variation_opentype.get(TextServerManager.get_primary_interface().name_to_tag("wght"),0) >= 600,"headings explicitly override thin variable font default")
	var heading_font: Font = host.screens.header.get_theme_font("font")
	heading_font.get_string_size("여섯 하인",HORIZONTAL_ALIGNMENT_LEFT,-1,22)
	var text_server := TextServerManager.get_primary_interface()
	var coordinates := text_server.font_get_variation_coordinates(heading_font.get_rids()[0])
	check(float(coordinates.get(text_server.name_to_tag("wght"),0)) >= 600,"text renderer actually receives heading weight rather than default 100")
	check(host.screens.route == "home" and not host.play_column.visible,"alpha opens on home instead of development controls")
	await click(host,"이야기·인물")
	check(host.music.unlocked and host.music.playing,"menu interaction unlocks native BGM playback")
	check(host.screens.route == "story" and host.screens.story_overview.visible,"home opens illustrated story overview")
	check(host.screens.story.chapters.size() == 12 and "돼지치기" in host.screens.story.chapters[10].body and "혼인 잔치" in host.screens.story.chapters[11].body,"full story preserves departure, all trials, pursuit and ending")
	await click(host,"여섯 인물")
	check(host.screens.story_people.visible and host.screens.story.characters.size() == 6,"storybook introduces all six servants")
	await click(host,"바위를 부수는 하인")
	check(host.screens.story_selected == "gaze" and "아직 경주에 등장하지" in host.screens.story_info.detail.text,"unimplemented servant is distinguished from playable roster")
	check(host.screens.story_picture.texture.resource_path.ends_with("gaze-portrait-v1.png") and "붕대" in host.screens.story_appearance.text,"gaze servant uses the blindfold portrait")
	await click(host,"멀리 보는 하인")
	check(host.screens.story_picture.texture.resource_path.ends_with("far-sight-portrait-v1.png") and "게임용 각색" in host.screens.story_appearance.text,"far sight portrait distinguishes telescope adaptation from original tale")
	await click(host,"귀 밝은 하인")
	check(host.screens.story_selected == "listener" and host.screens.story_info.summary.text.begins_with("원작 · ") and host.screens.story_picture.texture is AtlasTexture,"playable portrait connects original tale and race ability")
	for entry in host.screens.story.characters:
		host.screens._select_story_person(entry.id)
		for frame in range(3): await process_frame
		var portrait := host.screens.story_picture
		var bounds := portrait.portrait_rect()
		check(is_equal_approx(portrait.size.y,224) and is_equal_approx(bounds.size.y,208) and is_equal_approx(bounds.end.y,216),entry.id+" uses the same visible portrait height and foot baseline")
	await click(host,"‹ 뒤로")
	check(host.screens.route == "home","storybook returns to title")
	await click(host,"?")
	check(host.screens.route == "help","home opens focused how-to screen")
	await click(host,"‹ 뒤로")
	await click(host,"혼자 연습")
	check(host.screens.route == "characters" and host.game == null,"practice first opens character selection")
	check(host.screens.character_info.heading.text == host.config.characters.stretch.name and host.screens.character_info.detail.text.begins_with("능력 · "),"selected character details show a named summary and ability section")
	await click(host,"연습 시작")
	check(host.game != null and host.flow.phase == GFPlayFlow.Phase.PLAYING,"pointer starts practice")
	if host.game == null: quit(1); return
	for i in range(190): await physics_frame
	var origin: float = host.game.view("black").state.racers.black.x
	key(KEY_UP,true)
	for i in range(50): await physics_frame
	key(KEY_UP,false)
	check(host.game.view("black").state.racers.black.x > origin+50,"physical Up input moves player")
	key(KEY_ESCAPE,true); key(KEY_ESCAPE,false); await process_frame; await physics_frame; await process_frame
	var frozen: Dictionary = host.game.snapshot()
	for i in range(8): await physics_frame
	check(host.flow.phase == GFPlayFlow.Phase.PAUSED and host.game.snapshot() == frozen,"Esc freezes simulation")
	check(not host.screens.menu_chat.get_meta("input_row").visible,"practice menu hides friend chat")
	key(KEY_ESCAPE,true); key(KEY_ESCAPE,false)
	key(KEY_J,true); key(KEY_J,false)
	for i in range(7): await physics_frame
	check(host.game.view("black").state.racers.black.cooldown > 0,"physical J activates selected ability")
	check(host.track.actors["black"].frames.get_frame_count("run") == 4,"native SpriteFrames contains four distinct run poses")
	check(host.track.layout.scenery_curve != null and host.track.layout.scenery_curve.sample(float(host.config.seasons[3].from)/host.config.length) > 0.85,"winter gameplay maps to the snowy part of the existing painting")
	for screen in [Vector2(390,700),Vector2(1200,600)]:
		var snow: Array = host.config.seasons[3].scenery_region
		var image_size := Vector2(host.track.backdrop.get_size())
		var crop := GFTrackLayout2D.fit_source_region(screen,image_size,Rect2(snow[0],snow[1],snow[2],snow[3]))
		check(crop.end.y <= image_size.y*0.171,"entire winter viewport stays inside actual snow artwork on "+str(screen))
		check(is_equal_approx(crop.size.x/crop.size.y,screen.x/screen.y),"winter crop preserves source aspect ratio")
	var scenery_state: Dictionary = host.track.state.duplicate(true)
	for season in host.config.seasons:
		host.track.state.racers.black.x = float(season.from)+1000
		host.track._update_scenery()
		var layer: GFScrollingScenery2D = host.track.scenery_layers[host.config.seasons.find(season)]
		check(layer.z_index == 0 and layer.show_behind_parent,"background stays above workbench white surface and behind track foreground: "+str(season.id))
		var before_scroll := layer.scroll_pixels
		check(layer.size == host.track.size and layer.expand_mode == TextureRect.EXPAND_IGNORE_SIZE,"background texture does not impose native image minimum size: "+str(season.id))
		var region_size := Vector2(host.track.backdrop.get_size())*layer.source_region.size
		check(is_equal_approx(layer.tile_size.x/layer.tile_size.y,region_size.x/region_size.y),"scrolling region preserves artwork aspect ratio: "+str(season.id))
		host.track.state.racers.black.x += 150
		host.track._update_scenery()
		check(layer.scroll_pixels > before_scroll+20,"actual background layer scrolls within season "+str(season.id))
		var stopped_scroll := layer.scroll_pixels
		host.track._update_scenery()
		check(layer.scroll_pixels == stopped_scroll,"background does not auto-scroll while stopped: "+str(season.id))
	host.track.state = scenery_state
	host.track._update_scenery()
	var idle_race := GFServantsKit.new()
	idle_race.started = true; idle_race.countdown = 0
	var idle_x: float = idle_race.racers.black.x
	for tick in range(2400):
		host.bot_seq = tick
		idle_race.dispatch("white",host._practice_bot_input(idle_race.racers.white))
		idle_race.advance(0.05)
		if idle_race.finished: break
	check(idle_race.finished and idle_race.winner == "white" and idle_race.racers.black.x == idle_x,"practice opponent independently finishes while player never moves")
	for kind in host.config.characters:
		var rehearsal := GFServantsKit.new()
		rehearsal.racers.black.kind = kind
		rehearsal.racers.black.kind = kind
		rehearsal.started = true; rehearsal.countdown = 0
		for tick in range(3600):
			var bot: Dictionary = rehearsal.racers.white
			host.bot_seq = tick
			rehearsal.dispatch("white",host._practice_bot_input(bot))
			rehearsal.dispatch("black",{"type":"input","seq":tick,"x":0.0 if tick < 100 else 1.0,"y":0.0,"skill":false,"item":false})
			rehearsal.advance(0.05)
			if rehearsal.finished: break
		check(rehearsal.finished and rehearsal.winner != "" and rehearsal.racers[rehearsal.winner].x >= rehearsal.config.length,"practice "+kind+" resolves at winner's finish without waiting for delayed player")
	var ranked := host.track.state.duplicate(true)
	ranked.racers.white.x = 1000; ranked.racers.black.x = 700
	host.track.state = ranked
	check(host.track.standings()[0].seat == "white" and host.track.standings()[0].rank == 1,"compact standings sort by actual progress rather than viewer seat")
	ranked.racers.black.x = 1000
	check(host.track.standings()[0].tied and host.track.standings()[1].rank == 1,"equal progress is shown as shared rank")
	check(host.track.actors["black"].appearance.legs > 1,"active skill deforms legs in live renderer")
	var actions: Array = []
	for child in host.get_children():
		if child is GFGameInput: child.action_pressed.connect(func(action): actions.append(action))
	key(KEY_A,true); key(KEY_S,true); await process_frame; await physics_frame; await process_frame
	check("race_skill" in actions and "race_item" in actions and Input.get_vector("race_left","race_right","race_up","race_down") == Vector2.ZERO,"A/S trigger actions without moving player")
	key(KEY_A,false); key(KEY_S,false)
	host.set_process(false); host.play_column.show(); host.chat_row.show(); host.chat_entry.grab_focus(); await process_frame
	actions.clear(); key(KEY_A,true); key(KEY_S,true); await process_frame
	check(actions.is_empty() and not host.gamepad.enabled,"chat focus blocks keyboard and touch gameplay")
	key(KEY_A,false); key(KEY_S,false); host.chat_entry.release_focus(); host.set_process(true); await process_frame
	var visual := GFDeformableCharacter2D.new(); root.add_child(visual)
	check(visual.configure(host.config.characters.stout).is_empty(),"shared visual accepts profile")
	visual.update_state({"vx":0,"appearance":{"scale":1,"legs":1,"arms":1,"belly":1}},0.1)
	var initial_bounds := visual.visual.mesh.get_aabb()
	visual.update_state({"vx":0,"appearance":{"scale":1,"legs":1.6,"arms":1,"belly":1}},1)
	var extended_bounds := visual.visual.mesh.get_aabb()
	check(extended_bounds.position.y < initial_bounds.position.y and is_equal_approx(extended_bounds.end.y,initial_bounds.end.y),"leg mesh grows upward while foot baseline remains fixed")
	visual.play_outcome("win")
	visual.outcome_tween.custom_step(0.2)
	check(visual.outcome_pivot.position.y < -20,"winner outcome visibly lifts character off the ground")
	visual.play_outcome("lose")
	visual.outcome_tween.custom_step(0.5)
	visual.update_state({"vx":200},1)
	check(visual.outcome_crouch > 0.99 and visual.appearance.legs < 0.4 and visual.speed == 0,"loser sits with bent legs and running stopped")
	visual.play_outcome("")
	check(visual.outcome_pivot.position == Vector2.ZERO and visual.outcome_crouch == 0,"new round resets outcome pose")
	var single: Dictionary = host.config.characters.stout.duplicate(true)
	single.presentation.frames = 1
	check(visual.configure(single).is_empty(),"one-frame common profile remains valid")
	visual.update_state({"vx":0},0.1)
	check(visual.current_frame == 0,"one-frame idle stays in bounds")
	var finished: Dictionary = host.game.view("black").state
	finished.finished = true; finished.winner = "black"; finished.time = 30.0
	# Keep real race distances in the finish shot; do not line up both players.
	var finish_view := host.track
	finish_view.state = finished.duplicate(true)
	finish_view.state.racers.black.x = finished.length
	finish_view.state.racers.white.x = finished.length-2200
	finish_view.layout.configure(finish_view.size,Vector2(finish_view.backdrop.get_size()),float(finished.length),finish_view._camera_progress())
	check(finish_view._visual_position("white").y > finish_view._visual_position("black").y+400,"distant loser remains behind instead of teleporting beside winner")
	finish_view.state.racers.white.x = finished.length-12
	check(finish_view._visual_position("white").y > finish_view._visual_position("black").y,"close finish preserves the actual small distance")
	finish_view.state.finish_reason = "timeout"; finish_view.state.racers.black.x = 7000
	check(is_equal_approx(finish_view._camera_progress(),7000),"timeout camera follows actual leader rather than the unvisited finish")
	finish_view.state.winner = ""; finish_view.viewer = "white"
	check(is_equal_approx(finish_view._camera_progress(),finish_view.state.racers.white.x),"draw keeps viewer position")
	var finished_white: Dictionary = host.game.view("white").state
	finished_white.finished = true; finished_white.winner = "black"; finished_white.time = 30.0
	host.game = null; host.online = true; host.dismissed_round = 1; host.pending_action = "create"
	host._receive({"type":"welcome","code":"new-room","seat":"black","token":"test-only"})
	host.room = {"round":1,"phase":"finished","players":{}}
	host.view_state = finished; host._refresh()
	check(not host.screens.visible and not host.gamepad.visible and host.outro_tween != null,"finish first keeps race scene visible with gameplay disabled")
	var same_outro := host.outro_tween
	host._refresh()
	check(host.outro_tween == same_outro,"repeated finished snapshot does not restart outro")
	host.outro_tween.custom_step(host.OUTRO_SECONDS+0.1)
	check(host.screens.visible and host.screens.route == "result" and host.screens.result_label.text.contains("승리"),"new room shows result even after previous room round was dismissed")
	host.seat = "white"; host.view_state = finished_white; host._refresh()
	check(host.screens.result_label.text.contains("패배") and host.screens.result_detail.text.contains("내 남은 거리") and not host.screens.result_detail.text.contains("100%"),"result is relative to viewer seat and avoids rounded loser completion")
	host.seat = "black"
	host.dismissed_round = 1; host.pending_action = "resume"
	host._receive({"type":"welcome","code":"new-room","seat":"black","token":"test-only"})
	check(host.dismissed_round == 1,"same-room resume preserves dismissed result")
	await click(host,"다시 경기")
	check(host.screens.route == "room" and host.dismissed_round == 1,"online rematch returns to ready room without reopening old result")
	# Restore a disconnected local navigation fixture to inspect narrow screen layouts.
	host.online = false; host.game = null; host.view_state = {}; host.room = {}; host.flow.prepare()
	for dimensions in [Vector2i(390,844),Vector2i(320,640),Vector2i(844,390)]:
		root.content_scale_size = dimensions; root.size = dimensions
		host._show_screen("characters")
		for i in range(6): await process_frame
		var action_rect := host.screens.primary_button.get_global_rect()
		check(action_rect.size.y >= 48 and action_rect.position.x >= 0 and action_rect.end.x <= dimensions.x+1 and action_rect.end.y <= dimensions.y+1,"fixed primary action fits "+str(dimensions))
		check(host.screens.character_grid.get_global_rect().end.x <= dimensions.x+1,"character cards avoid horizontal overflow "+str(dimensions))
		host._show_screen("home")
		for i in range(4): await process_frame
		var stage := host.screens.title_screen
		check(Rect2(Vector2.ZERO,Vector2(dimensions)).encloses(stage.primary_button.get_global_rect()) and stage.primary_button.size.y >= 48,"game title primary fits "+str(dimensions))
		var figures_fit := true
		for i in range(stage.figure_rects.size()):
			var rect: Rect2 = stage.figure_rects[i]
			figures_fit = figures_fit and Rect2(Vector2.ZERO,Vector2(dimensions)).encloses(rect) and is_equal_approx(rect.size.x/rect.size.y,float(stage.figures[i].get_width())/stage.figures[i].get_height())
		check(figures_fit,"title characters stay uncropped and proportional "+str(dimensions))
		host._show_screen("story"); host.screens._story_tab("people")
		for i in range(6): await process_frame
		check(host.screens.story_grid.get_global_rect().end.x <= dimensions.x+1 and host.screens.story_info.get_global_rect().end.x <= dimensions.x+1,"story selector and details avoid horizontal overflow "+str(dimensions))
	Input.emulate_touch_from_mouse = true
	host._show_screen("story"); host.screens._story_tab("overview")
	for i in range(6): await process_frame
	var touch_start := host.screens.scroll.get_global_rect().get_center()
	var touch := InputEventMouseButton.new(); touch.position = touch_start; touch.button_index = MOUSE_BUTTON_LEFT; touch.pressed = true; root.push_input(touch,true)
	for i in range(1,7):
		var drag := InputEventMouseMotion.new(); drag.position = touch_start-Vector2(0,i*20); drag.relative = Vector2(0,-20); drag.button_mask = MOUSE_BUTTON_MASK_LEFT; root.push_input(drag,true); await process_frame
	touch.position = touch_start-Vector2(0,120); touch.pressed = false; root.push_input(touch,true); await process_frame
	check(host.screens.scroll.scroll_vertical > 30 and host.screens.route == "story","real story screen scrolls by touch drag without navigating away")
	host.audio_preferences.path = "user://test-servants-audio.cfg"
	var original_effects: float = host.track.feedback.effects_volume
	host.screens.music_volume.value = 25
	check(is_equal_approx(host.music.level,0.25) and is_equal_approx(host.track.feedback.effects_volume,original_effects),"BGM slider changes music independently of effects")
	host._screen_intent("music","")
	check(not host.music.enabled and host.music.stream_paused,"music toggle pauses playback without restarting the track")
	var reread_audio := GFPreferences.new(); reread_audio.path = host.audio_preferences.path
	check(reread_audio.load_settings() == "" and not reread_audio.values.music and is_equal_approx(reread_audio.values.music_volume,0.25),"audio choices persist through shared preferences")
	DirAccess.remove_absolute(host.audio_preferences.path)
	var prior_stream := host.music.stream
	host.music.stream = null; host._refresh_audio_labels()
	check(host.screens.music_button.disabled and not host.screens.music_volume.editable and host.screens.music_button.text.contains("없음"),"consumer without licensed BGM clearly disables absent music")
	host.music.stream = prior_stream; host._refresh_audio_labels()
	var probe := JoinProbe.new(); root.add_child(probe); await process_frame
	probe._screen_intent("join","bad-code")
	check(probe.connect_calls.is_empty() and not probe.screens.notice.text.is_empty(),"invalid room code is explained before connecting")
	check(probe.screens.code_input.text == "oci" and not probe.screens.code_input.editable,"fixed room code is visible and not editable")
	probe._screen_intent("join"," OCI ")
	check(probe.connect_calls == ["join"] and probe.code_entry.text == "oci","fixed room code is accepted and normalized for server")
	probe.queue_free()
	visual.queue_free()
	host.queue_free(); await process_frame; await process_frame
	# Let the audio mixer release the last synthesized effect before SceneTree exits.
	await create_timer(0.2).timeout
	print("RACE UI FAILURES: ",failures)
	quit(1 if failures else 0)
