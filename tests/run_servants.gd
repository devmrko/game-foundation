extends SceneTree
var failures := 0
var checks := 0
var packets: Dictionary = {}
func check(ok: bool, title: String) -> void:
	checks += 1
	if not ok: failures += 1; printerr("RACE FAIL ",title)
	else: print("RACE OK ",title)
func input(seq: int, x := 1.0, y := 0.0, skill := false, item := false) -> Dictionary:
	return {"type":"input","seq":seq,"x":x,"y":y,"skill":skill,"item":item}
func start(kit: GFServantsKit) -> void:
	kit.dispatch("authority",{"type":"start"})
	for i in range(4): kit.advance(1.0)
func _initialize() -> void: run.call_deferred()
func run() -> void:
	var defs: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(GFServantsKit.CONFIG_PATH))
	var profile: Dictionary = defs.characters.stout
	var original := profile.duplicate(true)
	check(GFCharacterRules.validate(profile).is_empty(),"common profile accepts real character")
	var immune: Dictionary = defs.characters.listener
	var immune_state := {"effects":[]}
	for id in ["sleep","shrink","water"]:
		check(GFCharacterRules.add_effect(immune_state,defs.items[id],immune) != "" and immune_state.effects.is_empty(),"listener rejects debuff atomically: "+id)
	check(GFCharacterRules.add_effect(immune_state,defs.items.boost,immune) == "","immune profile still receives buffs")
	check(GFCharacterRules.appearance(immune,{},[defs.items.shrink]).scale == 1 and GFCharacterRules.stats(immune,"winter",{},[defs.items.sleep]).speed == immune.stats.speed,"immunity covers appearance and stats without seasonal slow")
	check(is_equal_approx(immune_state.effects[0].remaining,defs.items.boost.seconds*0.75),"immune character trades full protection for shorter boost")
	GFCharacterRules.tick_effects(immune_state,0.5)
	GFCharacterRules.add_effect(immune_state,defs.items.boost,immune)
	check(is_equal_approx(immune_state.effects[0].remaining,defs.items.boost.seconds*0.75) and defs.items.boost.seconds == 2.6,"duration refresh uses profile once and preserves shared item definition")
	for bad in [0.0,4.0,NAN]:
		var bad_profile := immune.duplicate(true); bad_profile.traits.effect_durations.boost = bad
		var before := immune_state.duplicate(true)
		check(not GFCharacterRules.validate(bad_profile).is_empty() and GFCharacterRules.add_effect(immune_state,defs.items.boost,bad_profile) != "" and immune_state == before,"invalid duration response rejected atomically")
	var invalid_immunity := immune.duplicate(true); invalid_immunity.traits.debuff_immune = "yes"
	check(not GFCharacterRules.validate(invalid_immunity).is_empty(),"malformed common immunity trait rejected")
	var invalid := profile.duplicate(true); invalid.environment = "bad"
	check(not GFCharacterRules.validate(invalid).is_empty(),"malformed environment rejected without runtime error")
	invalid = profile.duplicate(true); invalid.presentation.frames = 0
	check(not GFCharacterRules.validate(invalid).is_empty(),"zero sprite frames rejected")
	var effect_state := {"effects":[]}
	var definition: Dictionary = defs.items.shrink.duplicate(true)
	check(GFCharacterRules.add_effect(effect_state,definition) == "","common timed effect applies")
	GFCharacterRules.tick_effects(effect_state,1)
	GFCharacterRules.add_effect(effect_state,definition)
	check(effect_state.effects.size() == 1 and effect_state.effects[0].remaining == definition.seconds,"same effect refreshes instead of stacking duration")
	var stats := GFCharacterRules.stats(profile,"spring",{"loaded":true},effect_state.effects)
	check(stats.speed < profile.stats.speed and profile == original,"composed state/effect modifiers preserve source profile")
	check(GFCharacterRules.appearance(profile,{"loaded":true},effect_state.effects).belly > 1,"loaded state produces local belly deformation")
	var effect_before := effect_state.duplicate(true)
	check(GFCharacterRules.add_effect(effect_state,{"id":"bad","seconds":NAN}) != "" and effect_state == effect_before,"invalid effect rejected atomically")
	GFCharacterRules.tick_effects(effect_state,10)
	check(effect_state.effects.is_empty(),"effects expire and remove their modifiers")
	var dramatic: Dictionary = defs.characters.stretch
	var normal_speed: float = dramatic.stats.speed
	check(GFCharacterRules.stats(dramatic,"spring",{},[defs.items.boost]).speed >= normal_speed*1.8,"dramatic boost produces a large speed difference")
	check(GFCharacterRules.stats(dramatic,"spring",{},[defs.items.sleep]).speed > 0 and GFCharacterRules.stats(dramatic,"spring",{},[defs.items.sleep]).speed < normal_speed*0.25 and defs.items.sleep.seconds < 2,"sleep is a brief severe slow rather than a complete input lock")
	check(GFCharacterRules.appearance(dramatic,{},[defs.items.shrink]).scale < 0.5,"shrink visibly reduces body below half size")
	check(GFCharacterRules.stats(dramatic,"spring",{},[defs.items.water]).steer < dramatic.stats.steer,"water changes steering as well as forward speed")
	var layout := GFTrackLayout2D.new()
	layout.configure(Vector2(1200,600),Vector2(724,2172),5000,2100)
	check(is_equal_approx(layout.background_source.size.x/layout.background_source.size.y,2.0),"scenery crop preserves original aspect ratio")
	check(layout.project(2200,0).y < layout.project(2100,0).y and layout.project(2100,50).x > layout.project(2100,0).x,"vertical projection moves forward up and lateral right")
	for viewport in [Vector2(320,640),Vector2(390,844),Vector2(1200,600)]:
		layout.configure(viewport,Vector2(724,2172),defs.length,defs.length)
		check(layout.project(defs.length,0).y >= 180 and layout.project(defs.length,0).y < viewport.y-80,"long-course finish and character stay inside scenery: "+str(viewport))
		for before in [10200.0,12000.0]:
			layout.configure(viewport,Vector2(724,2172),defs.length,before)
			check(layout.project(defs.length,0).y < 0,"finish line is not visible before winter is nearly completed")
			check(is_equal_approx(layout.project(before,0).y,viewport.y*0.7),"racer remains at stable screen anchor through winter")
	var mixed := {"effects":[]}
	GFCharacterRules.add_effect(mixed,defs.items.sleep)
	GFCharacterRules.add_effect(mixed,defs.items.shrink)
	var mixed_reverse := {"effects":[]}
	GFCharacterRules.add_effect(mixed_reverse,defs.items.shrink)
	GFCharacterRules.add_effect(mixed_reverse,defs.items.sleep)
	check(is_equal_approx(GFCharacterRules.stats(profile,"spring",{},mixed.effects).hit_radius,GFCharacterRules.stats(profile,"spring",{},mixed_reverse.effects).hit_radius),"overlapping shrink collision radius is independent of effect order")
	for character in defs.characters.values():
		var texture: Texture2D = load(character.presentation.directions.up)
		check(texture.get_image().get_pixel(0,0).a < 0.1,"upward run sheet has actual alpha: "+character.id)
	var k := GFServantsKit.new()
	check(not k.view("black").racers.white.has("item"),"ordinary viewer never receives opponent inventory")
	check(k.dispatch("black",{"type":"select","kind":"listener"}).error == "","select listener before race")
	check(k.view("black").racers.white.item == "","listener receives nearby rival inventory")
	k.racers.white.x = 1000
	check(not k.view("black").racers.white.has("item"),"listener cannot see far inventory")
	k.racers.white.x = 140
	k.racers.white.item = "sleep" # Explicit trap fixture; races start with an empty slot.
	start(k)
	check(k.dispatch("white",input(1,1,0,false,true)).error == "","rival installs real inventory")
	check(k.racers.white.item == "" and k.traps.size() == 1,"item is spent exactly once")
	check(k.view("black").traps.size() == 1,"nearby listener receives trap location")
	k.racers.black.kind = "stretch"
	check(k.view("black").traps.is_empty(),"ordinary viewer receives no hidden enemy traps")
	k.racers.black.kind = "listener"
	k.advance(0.8)
	k.dispatch("black",input(1,0,0,true))
	check(k.traps[0].owner == "black" and k.racers.black.cooldown > 0,"listener takes ownership and repositions nearby trap")
	check(k.dispatch("black",input(1,0,0,true)).error != "","replayed input cannot trigger ability twice")
	var before: Dictionary = k.snapshot()
	check(k.dispatch("black",input(2,NAN)).error != "" and k.snapshot() == before,"nonfinite input rejected atomically")
	check(k.dispatch("authority",{"type":"start"}).error != "","cannot restart active race by duplicate start")
	check(k.dispatch("black",{"type":"select","kind":"stout"}).error != "","cannot switch class during match")
	var frost := GFServantsKit.new(); start(frost)
	frost.racers.black.kind = "frost"
	var summer_start: float = defs.seasons[1].from+150
	var winter_start: float = defs.seasons[3].from+150
	frost.racers.black.x = summer_start; frost.racers.black.vx = 0
	for i in range(30): frost.dispatch("black",input(i)); frost.advance(0.05)
	var summer: float = frost.racers.black.x-summer_start
	frost.racers.black.x = winter_start; frost.racers.black.vx = 0
	for i in range(30,60): frost.dispatch("black",input(i)); frost.advance(0.05)
	check(frost.racers.black.x-winter_start > summer*1.1,"same short input produces faster frost racer in winter than summer")
	check(GFCharacterRules.stats(frost.config.characters.frost,"winter",{},[]).speed > GFCharacterRules.stats(frost.config.characters.frost,"summer",{},[]).speed*1.2,"winter retains a distinct steady-speed advantage after balance adjustment")
	var stout := GFServantsKit.new(); start(stout)
	stout.dispatch("white",input(1,0,0,true))
	check(not stout.racers.white.water and stout.racers.white.active == 0,"ability cannot create stored water without drinking")
	stout.racers.white.x = stout.water_sources[0].x-40; stout.racers.white.y = 0; stout.racers.white.vx = 190
	stout.dispatch("white",input(2)); stout.advance(0.1)
	check(stout.racers.white.water and "white" in stout.water_sources[0].taken,"crossing actual water source fills storage and grows belly")
	check(not stout.view("white").water_sources[0].available and stout.view("black").water_sources[0].available,"water intake is tracked per racer without consuming rival opportunity")
	stout.advance(1); stout.advance(1); stout.advance(1); stout.advance(0.1)
	stout.dispatch("white",input(3,0,0,true))
	check(not stout.racers.white.water and stout.traps[-1].item == "water","release converts stored water into public hazard")
	check(stout.racers.white.active > 0 and stout.racers.white.cooldown > 0,"water release also starts a timed jet and recovery period")
	var jet_start: float = stout.racers.white.x
	stout.dispatch("white",input(4,0,0)); stout.advance(0.25)
	check(stout.racers.white.x > jet_start+10,"water jet propels racer even after movement input is released")
	var hit := GFServantsKit.new(); start(hit)
	hit.racers.black.x = 40
	hit.racers.white.item = "sleep"
	hit.racers.white.x = 160; hit.racers.white.y = -45
	hit.dispatch("white",input(1,0,0,false,true))
	for i in range(30): hit.dispatch("black",input(i)); hit.advance(0.05)
	check(hit.racers.black.status == "sleep","moving racer triggers armed enemy sleep trap")
	var dodge := GFServantsKit.new(); dodge.racers.black.kind = "listener"; start(dodge)
	GFCharacterRules.add_effect(dodge.racers.black,defs.items.shield,immune)
	for id in ["sleep","shrink","water"]:
		dodge.traps.append({"id":900,"owner":"white","x":dodge.racers.black.x,"y":dodge.racers.black.y,"item":id,"life":10.0,"armed":0.0})
		dodge.advance(0.02)
		check(dodge.racers.black.effects.size() == 1 and dodge.racers.black.effects[0].id == "shield" and dodge.racers.black.notice == "청각 회피 · 디버프 무효","authority collision honors immunity before consuming shield: "+id)
	var elapsed: float = hit.time
	hit.clear_inputs(); hit.advance(1)
	check(hit.racers.black.vx == 0 and hit.time > elapsed,"stale input expires and racer stops")
	var fixed_probe := GFServantsRooms.new()
	var fixed_messages: Dictionary = {}
	fixed_probe.send_to.connect(func(peer: int, data: Dictionary):
		if not fixed_messages.has(peer): fixed_messages[peer] = []
		fixed_messages[peer].append(data.duplicate(true)))
	fixed_probe.receive(501,{"type":"join","code":"bad"})
	check(fixed_probe.rooms.is_empty() and not fixed_probe.members.has(501),"wrong code cannot create or join a room")
	fixed_probe.receive(501,{"type":"join","code":" OCI "})
	fixed_probe.receive(502,{"type":"create"})
	check(fixed_probe.rooms.size() == 1 and fixed_probe.members[501].code == "oci" and fixed_probe.members[502].seat == "white","join creates fixed room and a second create joins the same room")
	var fixed_token: String = fixed_probe.rooms.oci.players.white.token
	var fixed_before: Dictionary = fixed_probe.rooms.oci.duplicate(true)
	fixed_probe.receive(503,{"type":"create"})
	check(fixed_messages[503][-1].type == "error" and not fixed_probe.members.has(503) and fixed_probe.rooms.oci == fixed_before,"third create cannot overwrite the fixed room")
	fixed_probe.disconnected(502)
	fixed_probe.receive(503,{"type":"join","code":"oci"})
	check(not fixed_probe.members.has(503),"disconnected seat remains reserved for its token")
	fixed_probe.receive(503,{"type":"resume","code":"OCI","token":"wrong"})
	check(not fixed_probe.members.has(503),"fixed code cannot bypass reconnect token validation")
	fixed_probe.receive(503,{"type":"resume","code":"OCI","token":fixed_token})
	check(fixed_probe.members[503].seat == "white" and fixed_probe.members[503].code == "oci","valid token resumes the fixed lowercase room")
	fixed_probe.receive(501,{"type":"leave"}); fixed_probe.receive(503,{"type":"leave"})
	check(fixed_probe.rooms.is_empty(),"last explicit leave removes the fixed room")
	fixed_probe.receive(504,{"type":"create"})
	check(fixed_probe.members[504].code == "oci" and fixed_probe.rooms.oci.round == 0,"next entry recreates the same code with a fresh round")
	var service := GFServantsRooms.new()
	service.send_to.connect(func(peer,value): packets[peer] = value.duplicate(true))
	service.receive(1,{"type":"create"})
	var code: String = service.members[1].code
	check(code == "oci","race authority creates the fixed oci room")
	service.receive(2,{"type":"join","code":code})
	var reconnect_token: String = service.rooms[code].players.white.token
	service.receive(1,{"type":"setup","command":{"type":"select","kind":"listener"}})
	service.receive(1,{"type":"ready"}); service.receive(2,{"type":"ready"})
	var room: Dictionary = service.rooms[code]
	check(room.phase == "playing" and room.game.view("black").state.racers.black.kind == "listener","shared room preserves selections on authority start")
	for i in range(70): service.advance(0.05)
	service.receive(1,{"type":"input","round":1,"command":input(1)})
	var position: float = room.game.view("black").state.racers.black.x
	service.advance(0.1)
	check(room.game.view("black").state.racers.black.x > position,"room ticks authoritative movement")
	var revision: int = room.game.revision
	service.receive(1,{"type":"input","round":0,"command":input(2)})
	check(room.game.revision == revision,"previous round input rejected")
	service.disconnected(2)
	var frozen: Dictionary = room.game.snapshot()
	service.advance(0.5)
	check(room.game.snapshot() == frozen,"disconnection freezes both clock and movement")
	service.receive(3,{"type":"resume","code":code,"token":reconnect_token})
	check(service.members[3].seat == "white" and not JSON.stringify(packets[1]).contains(reconnect_token),"reconnect restores seat without leaking token")
	service.receive(1,{"type":"leave"})
	check(room.phase == "abandoned" and packets[1].type == "left","leave ACK ends active race")
	var finish := GFServantsKit.new(); start(finish)
	var visited: Dictionary = {}
	for i in range(int(defs.duration/0.05)+1):
		visited[finish.season(finish.racers.black.x).id] = true
		finish.dispatch("black",input(i)); finish.advance(0.05)
		if finish.finished: break
	check(finish.finished and finish.winner == "black","real inputs complete race with correct winner")
	check(visited.size() == 5 and visited.has("winter") and visited.has("finish") and defs.seasons[3].to < defs.length,"race traverses all four seasons before the final approach")
	check(finish.pickups[-1].x > defs.seasons[3].from and finish.pickups[-1].x < defs.length-600,"item boxes continue into winter and leave a clear final stretch")
	check(defs.seasons[-1].climate == "spring" and defs.seasons[-1].scenery_return_to_start,"after winter the finish returns to spring scenery and climate")
	var collect := GFServantsKit.new(); start(collect)
	collect.racers.black.x = collect.pickups[0].x-180
	collect.racers.black.y = collect.pickups[0].y+45
	for i in range(25): collect.dispatch("black",input(i)); collect.advance(0.05)
	check(collect.racers.black.item != "" or collect.racers.black.opening > 0,"passing near a visible box collects automatically without item button")
	var miss := GFServantsKit.new(); start(miss)
	miss.racers.black.x = miss.pickups[0].x-180
	miss.racers.black.y = 90
	for i in range(25): miss.dispatch("black",input(i)); miss.advance(0.05)
	check(miss.racers.black.item == "" and miss.racers.black.opening <= 0,"far opposite lane does not collect the box")
	for leading in ["black","white"]:
		var photo := GFServantsKit.new(); start(photo)
		for seat in GFServantsKit.SEATS:
			photo.racers[seat].kind = "listener"
			photo.racers[seat].x = defs.length-(0.1 if seat == leading else 0.9)
			photo.racers[seat].vx = 205
			photo.racers[seat].axis = [1.0,0.0]
		photo.advance(0.05)
		check(photo.winner == leading and photo.finish_reason == "finish" and photo.finish_gap > 0.7,"same-tick crossing chooses earlier arrival without seat bias: "+leading)
		check(photo.racers["white" if leading == "black" else "black"].x < defs.length,"loser freezes before finish rather than appearing tied")
	var tie := GFServantsKit.new(); start(tie)
	for racer in tie.racers.values():
		racer.kind = "listener"; racer.x = defs.length-1; racer.vx = 205; racer.axis = [1.0,0.0]
	tie.advance(0.05)
	check(tie.finished and tie.winner == "" and tie.finish_reason == "finish","identical crossing times remain a real draw")
	var timeout := GFServantsKit.new(); start(timeout)
	timeout.time = defs.duration-0.01; timeout.racers.white.x = 1000
	timeout.advance(0.05)
	check(timeout.finished and timeout.winner == "white" and timeout.finish_reason == "timeout" and is_equal_approx(timeout.time,defs.duration),"timeout cuts exactly at limit and compares distance")
	var loot := GFServantsKit.new(); start(loot); loot.random.seed = 101
	check(loot.racers.black.item == "", "race starts with empty inventory")
	var results: Dictionary = {}
	loot.racers.white.x = 4900
	for i in range(40):
		loot.racers.black.item = ""; loot.racers.black.x = loot.pickups[0].x; loot.racers.black.y = loot.pickups[0].y
		loot.pickups[0].ready = 0.001 # Natural respawn rerolls authority-owned content.
		loot.advance(0.02)
		if i == 0:
			check(loot.racers.black.item == "" and loot.racers.black.opening > 0 and not loot.view("black").racers.black.has("pending_item") and not loot.view("black").pickups[0].has("item"),"box hides pending draw until server reveal")
			loot.dispatch("black",input(1,0,0,false,true))
			check(loot.traps.is_empty(),"opening box cannot be used early")
		loot.advance(0.7)
		results[loot.racers.black.item] = true
	check(results.has("sleep") and results.has("shrink") and results.has("boost") and results.has("shield") and results.size() == 4,"seeded draws include each configured item")
	var held: String = loot.racers.black.item
	loot.pickups[0].ready = 0; loot.advance(0.1)
	check(loot.racers.black.item == held and loot.pickups[0].ready == 0,"full inventory preserves item and leaves box for opponent")
	var hearing := GFServantsKit.new(); start(hearing)
	hearing.racers.black.kind = "listener"
	hearing.racers.black.x = hearing.pickups[0].x-200
	hearing.racers.black.y = hearing.pickups[0].y
	for item_id in ["boost","sleep"]:
		hearing.pickups[0].loot = item_id
		var sensed: Dictionary = hearing.view("black").pickups[0]
		check(sensed.preview_polarity == hearing.config.items[item_id].polarity and not sensed.has("loot"),"listener hears actual box effect without exposing private item: "+item_id)
	hearing.racers.black.kind = "stretch"
	check(not hearing.view("black").pickups[0].has("preview_polarity") and not hearing.view("black").pickups[0].has("loot"),"ordinary racer cannot inspect box content or polarity")
	hearing.racers.black.kind = "listener"; hearing.racers.black.x = 0
	check(not hearing.view("black").pickups[0].has("preview_polarity"),"box hearing respects character sensing range")
	hearing.racers.black.x = hearing.pickups[0].x; hearing.pickups[0].loot = "boost"
	hearing.advance(0.02); hearing.advance(0.7)
	check(hearing.racers.black.item == "boost" and not hearing.view("black").pickups[0].has("preview_polarity"),"pickup matches sensed content and consumed box hides preview")
	var buffs := GFServantsKit.new(); start(buffs)
	buffs.racers.black.item = "boost"
	buffs.dispatch("black",input(1,0,0,false,true))
	check(buffs.racers.black.item == "" and buffs.racers.black.effects[0].id == "boost" and buffs.traps.is_empty(),"buff item applies to self without planting a trap")
	check(GFCharacterRules.stats(buffs.config.characters.stretch,"spring",{},buffs.racers.black.effects).speed > buffs.config.characters.stretch.stats.speed,"boost uses common timed stat modifiers")
	buffs.racers.black.item = "shield"; buffs.dispatch("black",input(2,0,0,false,true))
	buffs.racers.black.kind = "frost"; buffs.dispatch("black",input(3,0,0,true))
	check(buffs.racers.black.effects.size() == 2,"frost cleansing preserves positive item effects")
	buffs.traps.append({"id":999,"owner":"white","x":buffs.racers.black.x,"y":buffs.racers.black.y,"item":"sleep","life":10.0,"armed":0.0})
	buffs.advance(0.02)
	check(buffs.racers.black.effects.size() == 1 and buffs.racers.black.effects[0].id == "boost" and buffs.racers.black.notice == "보호막으로 함정 방어","shield consumes one charge and prevents debuff")
	buffs.traps.append({"id":1000,"owner":"white","x":buffs.racers.black.x,"y":buffs.racers.black.y,"item":"sleep","life":10.0,"armed":0.0})
	buffs.advance(0.02)
	check(buffs.racers.black.effects.any(func(effect): return effect.id == "sleep"),"second trap applies normally after shield is consumed")
	var sprite := (load("res://games/six_servants/art/servants-v1.png") as Texture2D).get_image()
	check(sprite != null and sprite.get_pixel(0,0).a < 0.1,"character asset has actual transparent corner")
	for leader in ["black","white"]:
		var fair := GFServantsKit.new(); fair.started = true; fair.countdown = 0
		var box: Dictionary = fair.pickups[1]
		for seat in fair.SEATS:
			fair.racers[seat].kind = "stretch"; fair.racers[seat].y = 0; fair.racers[seat].vx = 195
			fair.racers[seat].x = box.x-126-(1 if seat == leader else 2)
			fair.dispatch(seat,input(0))
		fair.advance(1.0/60.0)
		check(fair.racers[leader].opening > 0 and fair.racers["white" if leader == "black" else "black"].opening == 0,"earliest same-tick box contact wins regardless of seat: "+leader)
	var simultaneous := GFServantsKit.new(); simultaneous.started = true; simultaneous.countdown = 0
	for seat in simultaneous.SEATS:
		simultaneous.racers[seat].x = simultaneous.pickups[1].x
		simultaneous.racers[seat].y = 0
	simultaneous.advance(0.02)
	check(simultaneous.racers.black.opening > 0 and simultaneous.racers.white.opening > 0 and simultaneous.racers.black.pending_item == simultaneous.racers.white.pending_item,"exact simultaneous contact awards identical box content to both")
	for id in ["sleep","shrink","water"]:
		for defense in ["none","dodge","shield","stretch","listener"]:
			var duel := GFServantsKit.new(); duel.started = true; duel.countdown = 0; duel.pickups.clear()
			duel.racers.black.x = 5000; duel.racers.white.x = 5300
			for seat in duel.SEATS: duel.racers[seat].kind = "stretch"; duel.racers[seat].y = 0; duel.racers[seat].vx = 195
			if defense == "listener": duel.racers.white.kind = "listener"
			if defense == "shield": GFCharacterRules.add_effect(duel.racers.white,duel.config.items.shield,duel.config.characters.stretch)
			if defense == "stretch": duel.dispatch("white",input(0,1,0,true))
			duel.racers.black.item = id
			duel.dispatch("black",input(0,1,0,false,true))
			check(duel.traps.size() == 1 and duel.traps[0].get("landing",false) and duel.view("white").traps.size() == 1,"forward throw warning is public: "+id+"/"+defense)
			var landed_at := Vector2(duel.traps[0].x,duel.traps[0].y)
			var struck := false
			for tick in range(1,26):
				duel.dispatch("black",input(tick))
				duel.dispatch("white",input(tick,1,-1 if defense == "dodge" else 0))
				duel.advance(0.05)
				var harmful: bool = duel.racers.white.effects.any(func(e): return e.get("polarity","") == "debuff")
				if tick <= 10: check(not harmful,"throw cannot hit before warning ends")
				struck = struck or harmful
			check(struck == (defense == "none"),"forward throw can hit and has actual counterplay: "+id+"/"+defense)
			check(Vector2(duel.traps[0].x,duel.traps[0].y) == landed_at if not duel.traps.is_empty() else true,"throw never follows target lane")
	var far := GFServantsKit.new(); far.started = true; far.countdown = 0; far.racers.black.item = "sleep"
	far.racers.white.x = far.racers.black.x+1000
	far.dispatch("black",input(0,1,0,false,true))
	check(far.traps.is_empty() and far.racers.black.item == "sleep","out-of-range throw preserves inventory")
	far.racers.white.x = far.config.length-100; far.racers.black.x = far.config.length-400
	far.dispatch("black",input(1,1,0,false,true))
	check(far.traps.is_empty() and far.racers.black.item == "sleep","finish boundary rejects throw without consuming item")
	print("RACE CHECKS: ",checks," FAILURES: ",failures)
	quit(1 if failures else 0)
