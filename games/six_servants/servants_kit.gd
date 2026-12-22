class_name GFServantsKit
extends GFGameKit
## Authority simulation; view() removes secret inventory and trap locations.
const CONFIG_PATH = "res://games/six_servants/content/game.json"
const SEATS = ["black", "white"]
var config: Dictionary
var racers: Dictionary = {}
var traps: Array = []
var pickups: Array = []
var water_sources: Array = []
var time := 0.0
var countdown := 3.0
var started := false
var finished := false
var winner := ""
var finish_reason := ""
var finish_gap := 0.0
var next_trap := 1
var random := RandomNumberGenerator.new()
var body_shape := CircleShape2D.new()
var item_shape := RectangleShape2D.new()
var trap_shape := RectangleShape2D.new()

func _init(content_path: String = CONFIG_PATH) -> void:
	random.randomize()
	kit_id = "six-servants-race"
	body_shape.radius = 16
	item_shape.size = Vector2(220,76)
	trap_shape.size = Vector2(44,24)
	config = JSON.parse_string(FileAccess.get_file_as_string(content_path))
	if not config.get("box_items") is Array or config.box_items.is_empty(): initialization_error = "상자 아이템 목록이 비어 있습니다."; return
	for id in config.box_items:
		if not id is String or not config.items.has(id): initialization_error = "상자 아이템 참조가 올바르지 않습니다."; return
	var throwing: Dictionary = config.get("item_throw",{"range":900.0,"lead":220.0,"arming_seconds":0.7})
	for key in ["range","lead","arming_seconds"]:
		if not GFCharacterRules._number(throwing.get(key)) or throwing[key] <= 0: initialization_error = "아이템 투척 설정을 확인해 주세요."; return
	if throwing.lead > throwing.range or throwing.arming_seconds > 5: initialization_error = "아이템 투척 사거리/경고 시간을 확인해 주세요."; return
	for profile in config.characters.values():
		var errors := GFCharacterRules.validate(profile)
		if not errors.is_empty(): initialization_error = str(errors); return
	for i in range(2):
		racers[SEATS[i]] = _racer("stretch" if i == 0 else "stout", -45.0 if i == 0 else 45.0)
	var pickup_x := 650.0
	var pickup_index := 0
	while pickup_x < float(config.length)-600:
		pickups.append({"x":pickup_x,"y":[-65.0,0.0,65.0][pickup_index%3],"ready":0.0,"loot":_draw_box_item()})
		pickup_x += 720.0
		pickup_index += 1
	var water_config: Dictionary = config.get("resources",{}).get("water",{})
	if not water_config.is_empty():
		if not GFCharacterRules._number(water_config.get("start")) or not GFCharacterRules._number(water_config.get("spacing")) or water_config.start < 0 or water_config.spacing < 100 or not GFCharacterRules._number(water_config.get("intake_seconds",0.8)) or water_config.get("intake_seconds",0.8) < 0 or water_config.get("intake_seconds",0.8) > 10:
			initialization_error = "물 자원의 시작/간격을 확인해 주세요."; return
		var water_x: float = water_config.start
		while water_x < float(config.length)-600:
			water_sources.append({"x":water_x,"y":0.0,"taken":[]})
			water_x += float(water_config.spacing)

func _racer(kind: String, y: float) -> Dictionary:
	return {"kind": kind, "x": 140.0, "y": y, "vx": 0.0, "axis": [0.0, 0.0], "input_age": 0.0,
		"effects": [], "item": "", "opening": 0.0, "pending_item": "", "status": "", "status_time": 0.0, "cooldown": 0.0, "active": 0.0,
		"water": false, "seq": -1, "notice": "", "last_trap": -1}

func _draw_box_item() -> String:
	return str(config.box_items[random.randi_range(0,config.box_items.size()-1)])

func season(x: float) -> Dictionary:
	return season_at(config,x)

static func season_at(content: Dictionary, x: float) -> Dictionary:
	for entry in content.seasons:
		if x >= entry.from and x < entry.to: return entry
	return content.seasons[-1]

func dispatch(player: String, command: Dictionary) -> GFGameResult:
	if player == "authority" and command == {"type":"halt"}:
		clear_inputs()
		return accepted()
	if player == "authority" and command == {"type": "start"} and not started:
		started = true
		return accepted()
	if player not in SEATS: return rejected("플레이어 자리가 올바르지 않습니다.")
	var r: Dictionary = racers[player]
	if command.get("type") == "select":
		if started or not command.get("kind") is String or not config.characters.has(command.kind): return rejected("대기실에서 캐릭터를 골라 주세요.")
		r.kind = command.kind
		return accepted()
	if finished or not started: return rejected("진행 중인 경기에서 조작해 주세요.")
	if command.get("type") != "input" or command.size() != 6: return rejected("조작 요청이 올바르지 않습니다.")
	if not GFContent.integer_valid(command.get("seq"), 0, 2147483647) or command.seq <= r.seq: return rejected("이미 처리한 입력입니다.")
	for axis in ["x", "y"]:
		if not GFContent.is_number(command.get(axis)) or not is_finite(float(command[axis])) or absf(float(command[axis])) > 1: return rejected("이동 방향이 올바르지 않습니다.")
	if not command.get("skill") is bool or not command.get("item") is bool: return rejected("능력 요청이 올바르지 않습니다.")
	r.seq = int(command.seq)
	r.axis = [float(command.x), float(command.y)]
	r.input_age = 0.0
	if countdown <= 0:
		if command.skill: _skill(player)
		if command.item: _place(player)
	return accepted()

func clear_inputs() -> void:
	for r in racers.values(): r.axis = [0.0, 0.0]; r.vx = 0.0

func _skill(seat: String) -> void:
	var r: Dictionary = racers[seat]
	if r.cooldown > 0: return
	match config.characters[r.kind].ability.id:
		"stretch":
			r.active = config.characters[r.kind].ability.duration
			r.cooldown = config.characters[r.kind].ability.cooldown
			r.notice = "큰 보폭 · 잠시 함정 넘기"
		"stout":
			if r.water:
				traps.append({"id":next_trap,"owner":seat,"x":maxf(0,r.x-55),"y":r.y,"item":"water","life":14.0,"armed":0.5})
				next_trap += 1
				r.water = false
				r.active = config.characters[r.kind].ability.duration
				r.cooldown = config.characters[r.kind].ability.cooldown
				r.notice = "물 분사 가속 · 뒤에 물웅덩이"
			else:
				r.notice = "앞의 파란 물을 마신 뒤 분사하세요."
		"listener":
			var found: Dictionary = {}
			var distance: float = config.characters[r.kind].traits.sense.reset_range
			for trap in traps:
				if trap.armed > 0: continue
				var d := Vector2(trap.x-r.x,trap.y-r.y).length()
				if trap.owner != seat and d < distance: found = trap; distance = d
			if found.is_empty():
				r.notice = "주변 145 안에 재설정할 적 함정이 없습니다."
				return
			found.owner = seat
			found.x = maxf(0, r.x-45)
			found.y = r.y
			found.armed = 0.7
			for key in ["landing","throw_seconds","launch_x","launch_y"]: found.erase(key)
			r.cooldown = config.characters[r.kind].ability.cooldown
			r.notice = "적 함정을 내 뒤로 재설정했습니다."
		"frost":
			r.status = ""
			r.status_time = 0.0
			r.effects = r.effects.filter(func(effect): return effect.get("polarity","debuff") == "buff")
			r.active = config.characters[r.kind].ability.duration
			r.cooldown = config.characters[r.kind].ability.cooldown
			r.notice = "온도 반응 강화 · 둔화 해제"

func _place(seat: String) -> void:
	var r: Dictionary = racers[seat]
	if r.item == "":
		r.notice = "아이템이 없습니다. 길의 상자를 획득하세요."
		return
	if config.items[r.item].get("target","trap") == "self":
		if GFCharacterRules.add_effect(r,config.items[r.item],config.characters[r.kind]) == "":
			r.notice = config.items[r.item].name+" 사용"; r.item = ""
		return
	var rival: Dictionary = racers["white" if seat == "black" else "black"]
	var trap := {"id":next_trap,"owner":seat,"x":maxf(0,r.x-50),"y":r.y,"item":r.item,"life":16.0,"armed":0.7}
	if rival.x > r.x+0.01:
		var throwing: Dictionary = config.get("item_throw",{"range":900.0,"lead":220.0,"arming_seconds":0.7})
		if rival.x-r.x > float(throwing.range): r.notice = "상대가 사거리 밖입니다. 더 가까이 가세요."; return
		if rival.x+float(throwing.lead) >= float(config.length): r.notice = "결승선 앞에는 안전하게 던질 공간이 없습니다."; return
		trap.x = rival.x+float(throwing.lead); trap.y = rival.y
		trap.armed = float(throwing.arming_seconds)
		trap.merge({"landing":true,"throw_seconds":trap.armed,"launch_x":r.x,"launch_y":r.y})
	traps.append(trap)
	next_trap += 1
	r.notice = config.items[r.item].name + (" 전방 투척" if trap.get("landing",false) else " 뒤에 설치")
	r.item = ""

func advance(seconds: float) -> Array:
	if not started or finished or not is_finite(seconds) or seconds <= 0 or seconds > 1: return []
	var rest := seconds
	while rest > 0.00001 and not finished:
		var dt := minf(rest, 1.0/60.0)
		if countdown <= 0: dt = minf(dt,float(config.duration)-time)
		_step(dt)
		rest -= dt
	return []

func _step(dt: float) -> void:
	if countdown > 0:
		countdown = maxf(0,countdown-dt)
		return
	time += dt
	for pickup in pickups:
		var was_waiting: bool = pickup.ready > 0
		pickup.ready = maxf(0,pickup.ready-dt)
		if was_waiting and pickup.ready <= 0: pickup.loot = _draw_box_item()
	for trap in traps: trap.life -= dt; trap.armed = maxf(0,trap.armed-dt)
	traps = traps.filter(func(t): return t.life > 0)
	var finishers: Array = []
	var previous_positions := {}
	var hit_radii := {}
	for seat in SEATS:
		var r: Dictionary = racers[seat]
		if r.opening > 0:
			r.opening = maxf(0,r.opening-dt)
			if r.opening <= 0:
				r.item = r.pending_item; r.pending_item = ""
				r.notice = config.items[r.item].name + " 획득 · B/S로 사용"
		r.cooldown = maxf(0,r.cooldown-dt)
		r.active = maxf(0,r.active-dt)
		GFCharacterRules.tick_effects(r,dt)
		r.status = "" if r.effects.is_empty() else r.effects[0].id
		r.status_time = 0.0 if r.effects.is_empty() else r.effects[0].remaining
		r.input_age += dt
		if r.input_age > 0.6: r.axis = [0.0,0.0]
		var region := season(r.x)
		var climate: String = region.get("climate",region.id)
		var stats := GFCharacterRules.stats(config.characters[r.kind],climate,{"active":r.active>0,"loaded":r.water},r.effects)
		var old_position := Vector2(r.x,r.y)
		previous_positions[seat] = old_position
		hit_radii[seat] = stats.get("hit_radius",16.0)
		var forward: float = 1.0 if r.kind == "stout" and r.active > 0 else float(r.axis[0])
		r.vx = move_toward(r.vx,forward*stats.speed,stats.accel*dt)
		r.x = clampf(r.x+r.vx*dt,0,config.length)
		r.y = clampf(r.y+float(r.axis[1])*stats.steer*dt,-92,92)
		if config.characters[r.kind].get("traits",{}).get("intake",{}).get("resource","") == "water" and not r.water and r.active <= 0:
			for source in water_sources:
				if seat in source.taken: continue
				if not _touches(old_position,Vector2(r.x,r.y),Vector2(source.x,source.y),item_shape,stats.get("hit_radius",16.0)): continue
				r.water = true; source.taken.append(seat)
				r.cooldown = maxf(r.cooldown,float(config.resources.water.get("intake_seconds",0.8)))
				r.notice = "물 마심 · A/J로 분사 가속"
				break
		for trap in traps:
			if trap.owner == seat or trap.armed > 0 or trap.life <= 0: continue
			if not _touches(old_position,Vector2(r.x,r.y),Vector2(trap.x,trap.y),trap_shape,stats.get("hit_radius",16.0)): continue
			if r.kind == "stretch" and r.active > 0: continue
			if GFCharacterRules.is_effect_immune(config.characters[r.kind],config.items[trap.item]):
				trap.life = 0.0
				r.notice = "청각 회피 · 디버프 무효"
				continue
			var shield_index := -1
			for i in range(r.effects.size()):
				if r.effects[i].id == "shield": shield_index = i; break
			if shield_index >= 0:
				r.effects.remove_at(shield_index); trap.life = 0.0; r.notice = "보호막으로 함정 방어"; continue
			if GFCharacterRules.add_effect(r,config.items[trap.item],config.characters[r.kind]) != "": continue
			r.status = trap.item
			r.status_time = config.items[trap.item].seconds
			r.notice = config.items[trap.item].name + "에 걸렸습니다."
			trap.life = 0.0
		if r.x >= config.length:
			var travel: float = r.vx*dt
			var crossing := clampf((float(config.length)-old_position.x)/travel,0,1) if travel > 0 else 0.0
			finishers.append({"seat":seat,"fraction":crossing})
	_collect_pickups(previous_positions,hit_radii)
	if not finishers.is_empty():
		finishers.sort_custom(func(a,b): return a.fraction < b.fraction)
		var first: Dictionary = finishers[0]
		var tied: bool = finishers.size() > 1 and absf(finishers[1].fraction-first.fraction)*dt <= 0.00001
		for seat in SEATS:
			var r: Dictionary = racers[seat]
			var old: Vector2 = previous_positions[seat]
			r.x = clampf(old.x+r.vx*dt*first.fraction,0,config.length)
			r.y = lerpf(old.y,r.y,first.fraction)
		time -= dt*(1.0-first.fraction)
		finished = true
		winner = "" if tied else first.seat
		finish_reason = "finish"
	elif time >= config.duration:
		finished = true
		winner = "" if is_equal_approx(racers.black.x,racers.white.x) else "black" if racers.black.x > racers.white.x else "white"
		finish_reason = "timeout"
	if finished: finish_gap = absf(racers.black.x-racers.white.x)

func _touches(origin: Vector2, destination: Vector2, point: Vector2, shape: Shape2D, radius: float) -> bool:
	body_shape.radius = radius
	return body_shape.collide_with_motion(Transform2D(0,origin),destination-origin,shape,Transform2D(0,point),Vector2.ZERO)

func _contact_fraction(origin: Vector2, destination: Vector2, point: Vector2, radius: float) -> float:
	if not _touches(origin,destination,point,item_shape,radius): return -1.0
	if _touches(origin,origin,point,item_shape,radius): return 0.0
	var low := 0.0; var high := 1.0
	for i in range(14):
		var mid := (low+high)*0.5
		if _touches(origin,origin.lerp(destination,mid),point,item_shape,radius): high = mid
		else: low = mid
	return high

func _collect_pickups(previous_positions: Dictionary, hit_radii: Dictionary) -> void:
	for pickup in pickups:
		if pickup.ready > 0: continue
		var candidates: Array = []
		for seat in SEATS:
			var r: Dictionary = racers[seat]
			var origin: Vector2 = previous_positions[seat]
			var contact := _contact_fraction(origin,Vector2(r.x,r.y),Vector2(pickup.x,pickup.y),float(hit_radii[seat]))
			if contact < 0: continue
			if r.item != "" and origin.x < pickup.x and r.x >= pickup.x:
				r.notice = "아이템 보관 중 · B/S로 사용하면 다음 상자 획득"
			if r.item == "" and r.opening <= 0: candidates.append({"seat":seat,"fraction":contact})
		if candidates.is_empty(): continue
		candidates.sort_custom(func(a,b): return a.fraction < b.fraction)
		var first: float = candidates[0].fraction
		for candidate in candidates:
			if absf(candidate.fraction-first) > 0.0001: continue
			var r: Dictionary = racers[candidate.seat]
			r.pending_item = pickup.loot; r.opening = float(config.box_open_seconds); r.notice = "상자 개봉 중…"
		pickup.ready = float(config.box_respawn_seconds)

func view(viewer: String) -> Dictionary:
	var public := racers.duplicate(true)
	var seen: Array = []
	var sense: Dictionary = config.characters[racers[viewer].kind].traits.get("sense",{}) if racers.has(viewer) else {}
	var ear: bool = not sense.is_empty()
	for seat in SEATS:
		public[seat]["appearance"] = GFCharacterRules.appearance(config.characters[racers[seat].kind],{"active":racers[seat].active>0,"loaded":racers[seat].water},racers[seat].effects)
		for key in ["axis","input_age","seq","last_trap","pending_item"]: public[seat].erase(key)
		if seat == viewer: public[seat]["last_seq"] = racers[seat].seq
		if seat != viewer:
			public[seat].erase("notice")
			if not ear or absf(racers[seat].x-racers[viewer].x) > float(sense.get("range",0)): public[seat].erase("item")
	for trap in traps:
		if trap.life <= 0: continue
		if trap.owner == viewer or trap.get("landing",false) or trap.item == "water" or (ear and Vector2(trap.x-racers[viewer].x,trap.y-racers[viewer].y).length() < float(sense.get("range",0))): seen.append(trap.duplicate(true))
	var public_water: Array = []
	for source in water_sources: public_water.append({"x":source.x,"y":source.y,"available":viewer not in source.taken})
	var public_pickups: Array = []
	for pickup in pickups:
		var box: Dictionary = pickup.duplicate(true)
		box.erase("loot")
		if ear and sense.get("pickups",false) and pickup.ready <= 0 and Vector2(pickup.x-racers[viewer].x,pickup.y-racers[viewer].y).length() <= float(sense.get("range",0)):
			box.preview_polarity = config.items[pickup.loot].get("polarity","debuff")
		public_pickups.append(box)
	return {"water_sources":public_water,"racers":public,"traps":seen,"pickups":public_pickups,"time":time,"countdown":countdown,"started":started,"finished":finished,"winner":winner,"finish_reason":finish_reason,"finish_gap":finish_gap,"length":config.length,"duration":config.duration}

func snapshot() -> Dictionary:
	return {"water_sources":water_sources.duplicate(true),"racers":racers.duplicate(true),"traps":traps.duplicate(true),"pickups":pickups.duplicate(true),"time":time,"countdown":countdown,"started":started,"finished":finished,"winner":winner,"finish_reason":finish_reason,"finish_gap":finish_gap,"next_trap":next_trap}

func restore(_data: Dictionary) -> String:
	return "경주 저장 복원은 아직 지원하지 않습니다. 방 재접속은 서버에서 진행 중인 경기로 복귀합니다."
