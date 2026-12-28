class_name GFRoomService
extends RefCounted
## Guest-room authority. Rules remain in GFGameKit; sockets never select their player seat.
signal send_to(peer: int, message: Dictionary)
var rooms: Dictionary = {}
var members: Dictionary = {}
var create_game: Callable

func _init(factory: Callable = Callable()) -> void:
	create_game = factory if factory.is_valid() else func(): return GFGameSession.new(GFGomokuKit.new())

func receive(peer: int, value) -> void:
	if not value is Dictionary or not value.get("type") is String:
		_error(peer, "요청 형식을 확인해 주세요.")
		return
	var type: String = value.type
	if type == "create":
		if members.has(peer) or rooms.size() >= 24:
			_error(peer, "기존 방에서 나가거나 잠시 후 다시 시도해 주세요.")
			return
		var code := _token(4).to_upper()
		while rooms.has(code): code = _token(4).to_upper()
		_create_room(code)
		_join(peer, code, "black")
		return
	if type == "join":
		var code = value.get("code", "")
		if not code is String or not rooms.has(code.to_upper()) or members.has(peer):
			_error(peer, "방을 찾을 수 없거나 이미 방에 참가했습니다.")
			return
		var room: Dictionary = rooms[code.to_upper()]
		var seat := "black" if not room.players.has("black") else "white" if not room.players.has("white") else ""
		if seat == "": _error(peer, "방이 가득 찼습니다.")
		else: _join(peer, code.to_upper(), seat)
		return
	if type == "resume":
		var code = value.get("code", "")
		var token = value.get("token", "")
		if not code is String or not token is String or not rooms.has(code) or members.has(peer):
			_error(peer, "다시 참가할 방을 찾지 못했습니다.")
			return
		for seat in rooms[code].players:
			var player: Dictionary = rooms[code].players[seat]
			if player.token == token and player.peer == -1:
				player.peer = peer
				members[peer] = {"code": code, "seat": seat}
				_welcome(peer, code, seat, token)
				_broadcast(code)
				return
		_error(peer, "재접속 정보가 유효하지 않거나 이미 연결돼 있습니다.")
		return
	if not members.has(peer):
		_error(peer, "먼저 방에 참가해 주세요.")
		return
	var member: Dictionary = members[peer]
	var code: String = member.code
	var seat: String = member.seat
	var room: Dictionary = rooms[code]
	room.touched = Time.get_unix_time_from_system()
	match type:
		"leave":
			members.erase(peer)
			room.players.erase(seat)
			if room.phase == "playing": room.phase = "abandoned"
			send_to.emit(peer, {"type": "left"})
			if room.players.is_empty(): rooms.erase(code)
			else: _broadcast(code)
		"ready":
			if room.phase == "playing":
				_error(peer, "진행 중인 대국을 먼저 마쳐 주세요.")
				return
			room.players[seat].ready = not room.players[seat].ready
			if _connected(room) and room.players.black.ready and room.players.white.ready:
				_start_game(room)
				room.phase = "playing"
				room.round += 1
				for player in room.players.values(): player.ready = false
			_broadcast(code)
		"command":
			if value.get("round") != room.round:
				_error(peer, "다른 대국의 요청입니다. 현재 상태를 확인해 주세요.")
				return
			if room.phase != "playing" or not _connected(room):
				_error(peer, "두 사람이 연결된 진행 중 대국에서 착수할 수 있습니다.")
				return
			if not value.get("command") is Dictionary or not GFContent.integer_valid(value.get("revision"), 0, 1000000):
				_error(peer, "착수 요청과 상태 번호를 확인해 주세요.")
				return
			var result: Dictionary = room.game.dispatch(seat, value.command, int(value.revision))
			if result.error != "":
				_error(peer, result.error)
				_broadcast(code)
				return
			var state: Dictionary = room.game.view(seat).state
			if state.finished:
				room.phase = "finished"
				if room.score.has(state.winner): room.score[state.winner] += 1
			_broadcast(code)
		"chat":
			var text = value.get("text")
			if not text is String or text.strip_edges().is_empty() or text.length() > 200:
				_error(peer, "채팅은 1~200자로 입력해 주세요.")
				return
			room.chat.append({"seat": seat, "text": text.strip_edges()})
			if room.chat.size() > 30: room.chat.pop_front()
			_broadcast(code)
		"sync": _broadcast(code)
		_: _error(peer, "지원하지 않는 방 동작입니다.")

func disconnected(peer: int) -> void:
	if not members.has(peer): return
	var member: Dictionary = members[peer]
	members.erase(peer)
	rooms[member.code].players[member.seat].peer = -1
	rooms[member.code].touched = Time.get_unix_time_from_system()
	_broadcast(member.code)

func _start_game(room: Dictionary) -> void:
	room.game = create_game.call()

func _create_room(code: String) -> void:
	rooms[code] = {"game": create_game.call(), "players": {}, "phase": "lobby", "chat": [], "sequence": 0, "round": 0, "score": {"black": 0, "white": 0}, "touched": Time.get_unix_time_from_system()}

func expire() -> void:
	var now := Time.get_unix_time_from_system()
	for code in rooms.keys():
		var room: Dictionary = rooms[code]
		var online := false
		for player in room.players.values(): online = online or player.peer != -1
		if not online and now - room.touched > 3600: rooms.erase(code)

func _join(peer: int, code: String, seat: String) -> void:
	var token := _token(24)
	rooms[code].players[seat] = {"peer": peer, "token": token, "ready": false}
	members[peer] = {"code": code, "seat": seat}
	_welcome(peer, code, seat, token)
	_broadcast(code)

func _welcome(peer: int, code: String, seat: String, token: String) -> void:
	send_to.emit(peer, {"type": "welcome", "code": code, "seat": seat, "token": token})

func _connected(room: Dictionary) -> bool:
	return room.players.has_all(["black", "white"]) and room.players.black.peer != -1 and room.players.white.peer != -1

func _broadcast(code: String) -> void:
	var room: Dictionary = rooms[code]
	room.sequence += 1
	var players := {}
	for seat in room.players:
		players[seat] = {"connected": room.players[seat].peer != -1, "ready": room.players[seat].ready}
		if room.players[seat].has("kind"): players[seat]["character"] = room.players[seat].kind
	for seat in room.players:
		var peer: int = room.players[seat].peer
		if peer == -1: continue
		send_to.emit(peer, {"type": "state", "code": code, "you": seat, "phase": room.phase, "sequence": room.sequence,
			"round": room.round, "score": room.score.duplicate(), "players": players.duplicate(true), "game": room.game.view(seat), "chat": room.chat.duplicate(true)})

func _error(peer: int, text: String) -> void:
	send_to.emit(peer, {"type": "error", "message": text})

func _token(count: int) -> String:
	return Crypto.new().generate_random_bytes(count).hex_encode()
