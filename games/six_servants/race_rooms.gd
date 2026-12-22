class_name GFServantsRooms
extends GFRoomService
const FIXED_ROOM_CODE := "oci"
## Real-time policy over the shared two-seat room/token/chat lifecycle.
func _init(content_path: String = GFServantsKit.CONFIG_PATH) -> void:
	super(func(): return GFGameSession.new(GFServantsKit.new(content_path)))

func receive(peer: int, value) -> void:
	if value is Dictionary and value.get("type") in ["create", "join"]:
		if members.has(peer):
			_error(peer,"이미 방에 참가했습니다."); return
		if value.type == "join":
			var requested = value.get("code","")
			if not requested is String or requested.strip_edges().to_lower() != FIXED_ROOM_CODE:
				_error(peer,"방 코드는 oci입니다."); return
		if not rooms.has(FIXED_ROOM_CODE): _create_room(FIXED_ROOM_CODE)
		var fixed: Dictionary = rooms[FIXED_ROOM_CODE]
		var seat := "black" if not fixed.players.has("black") else "white" if not fixed.players.has("white") else ""
		if seat == "": _error(peer,"방이 가득 찼습니다.")
		else: _join(peer,FIXED_ROOM_CODE,seat)
		return
	if value is Dictionary and value.get("type") == "resume" and value.get("code") is String:
		var normalized: Dictionary = value.duplicate()
		normalized.code = value.code.strip_edges().to_lower()
		super.receive(peer,normalized); return
	if value is Dictionary and value.get("type") in ["setup", "input"]:
		if not members.has(peer):
			_error(peer,"먼저 방에 참가해 주세요.")
			return
		var member: Dictionary = members[peer]
		var room: Dictionary = rooms[member.code]
		if not value.get("command") is Dictionary:
			_error(peer,"경기 요청을 확인해 주세요.")
			return
		if value.type == "setup":
			if room.phase not in ["lobby", "finished", "abandoned"] or value.command.get("type") != "select":
				_error(peer,"대기실에서 캐릭터를 선택해 주세요.")
				return
			if not value.command.get("kind") is String or not GFServantsKit.new().config.characters.has(value.command.kind):
				_error(peer,"캐릭터를 확인해 주세요.")
				return
			room.players[member.seat]["kind"] = value.command.kind
			room.players[member.seat].ready = false
		else:
			if value.get("round") != room.round or room.phase != "playing" or not _connected(room) or value.command.get("type") != "input": return
			var result: Dictionary = room.game.dispatch(member.seat,value.command)
			if result.error != "": return
			room.touched = Time.get_unix_time_from_system()
			return
		room.touched = Time.get_unix_time_from_system()
		_broadcast(member.code)
		return
	if value is Dictionary and value.get("type") == "command":
		_error(peer,"실시간 입력을 사용해 주세요.")
		return
	super.receive(peer,value)

func _start_game(room: Dictionary) -> void:
	super._start_game(room)
	for seat in room.players:
		room.game.dispatch(seat,{"type":"select","kind":room.players[seat].get("kind","stretch" if seat == "black" else "stout")})
	room.game.dispatch("authority",{"type":"start"})

func disconnected(peer: int) -> void:
	if members.has(peer): rooms[members[peer].code].game.dispatch("authority",{"type":"halt"})
	super.disconnected(peer)

func advance(seconds: float) -> void:
	for code in rooms.keys():
		var room: Dictionary = rooms[code]
		if room.phase != "playing" or not _connected(room): continue
		room.game.advance(seconds)
		var state: Dictionary = room.game.view("").state
		if state.finished:
			room.phase = "finished"
			if room.score.has(state.winner): room.score[state.winner] += 1
		_broadcast(code)

func _broadcast(code: String) -> void:
	# Same per-viewer redaction and tokens as base; add public lobby character choices.
	var room: Dictionary = rooms[code]
	if room.phase != "playing":
		for seat in room.players:
			if room.phase == "lobby": room.game.dispatch(seat,{"type":"select","kind":room.players[seat].get("kind","stretch" if seat == "black" else "stout")})
	super._broadcast(code)
