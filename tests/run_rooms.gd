extends SceneTree
var checks := 0
var failures := 0
var received: Dictionary = {}

func check(value: bool, label: String) -> void:
	checks += 1
	if not value:
		failures += 1
		printerr("FAIL: ", label)

func _initialize() -> void:
	var service := GFRoomService.new(func(): return GFGameSession.new(GFGomokuKit.new({"size": 3, "win_length": 3})))
	service.send_to.connect(func(peer: int, data: Dictionary):
		if not received.has(peer): received[peer] = []
		received[peer].append(data.duplicate(true)))
	service.receive(1, {"type": "create"})
	var welcome: Dictionary = received[1][0]
	var code: String = welcome.code
	check(welcome.seat == "black", "creator receives black")
	service.receive(2, {"type": "join", "code": code})
	var token: String = received[2][0].token
	service.receive(3, {"type": "join", "code": code})
	check(received[3][-1].type == "error", "third player rejected")
	var room: Dictionary = service.rooms[code]
	service.receive(1, {"type": "ready"})
	check(room.phase == "lobby", "one ready cannot start")
	service.receive(2, {"type": "ready"})
	check(room.phase == "playing" and room.round == 1, "both ready start exactly one round")
	service.receive(2, {"type": "command", "round": 1, "revision": 0, "command": {"type": "place", "x": 0, "y": 0}})
	check(room.game.revision == 0, "white cannot impersonate first player")
	for step in [[1,0,0,0], [2,1,0,1], [1,2,1,0], [2,3,1,1], [1,4,2,0]]:
		service.receive(step[0], {"type": "command", "round": 1, "revision": step[1], "command": {"type": "place", "x": step[2], "y": step[3]}})
	check(room.phase == "finished" and room.score.black == 1, "shared kit produces synchronized result")
	check(received[1][-1].game == received[2][-1].game, "both peers receive same public game")
	check(not JSON.stringify(received[1][-1]).contains(token), "public state never contains reconnect token")
	service.receive(1, {"type": "ready"})
	service.receive(2, {"type": "ready"})
	check(room.round == 2 and room.game.revision == 0, "rematch starts fresh and keeps score")
	service.receive(1, {"type": "command", "round": 1, "revision": 0, "command": {"type": "place", "x": 0, "y": 0}})
	check(room.game.revision == 0, "previous round command rejected")
	service.disconnected(2)
	service.receive(1, {"type": "command", "round": 2, "revision": 0, "command": {"type": "place", "x": 0, "y": 0}})
	check(room.game.revision == 0, "disconnected opponent blocks play")
	service.receive(4, {"type": "resume", "code": code, "token": token})
	check(service.members[4].seat == "white" and room.players.white.peer == 4, "token resumes original seat")
	service.receive(1, {"type": "command", "round": 2, "revision": 0, "command": {"type": "place", "x": 0, "y": 0}})
	service.receive(4, {"type": "command", "round": 2, "revision": 0, "command": {"type": "place", "x": 1, "y": 1}})
	check(room.game.revision == 1, "stale duplicate command cannot change board")
	service.receive(4, {"type": "chat", "text": "함께 해요"})
	check(room.chat[-1].seat == "white", "chat identity comes from server membership")
	service.receive(4, {"type": "chat", "text": "x".repeat(201)})
	check(room.chat.size() == 1, "oversized chat rejected")
	service.receive(1, {"type": "leave"})
	check(room.phase == "abandoned" and not service.members.has(1), "explicit leave ends active match")
	service.receive(4, {"type": "leave"})
	check(service.rooms.is_empty(), "empty rooms immediately release admission capacity")
	print("ROOM CHECKS: ", checks, " FAILURES: ", failures)
	quit(1 if failures else 0)
