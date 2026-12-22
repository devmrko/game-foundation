extends SceneTree
var listener := TCPServer.new()
var sockets: Dictionary = {}
var authority := GFRoomService.new()
var serial := 0
var elapsed := 0.0
var port := 8890

func _initialize() -> void:
	var error := listener.listen(port, "127.0.0.1")
	if error != OK:
		printerr("Room listener failed: ", error)
		quit(1)
		return
	authority.send_to.connect(func(peer: int, value: Dictionary):
		if sockets.has(peer) and sockets[peer].get_ready_state() == WebSocketPeer.STATE_OPEN:
			sockets[peer].send_text(JSON.stringify(value)))
	print("ROOM_SERVER_READY 127.0.0.1:", port)

func _process(delta: float) -> bool:
	if listener.is_connection_available():
		var stream := listener.take_connection()
		if sockets.size() < 64:
			var socket := WebSocketPeer.new()
			socket.inbound_buffer_size = 8192
			socket.max_queued_packets = 32
			socket.heartbeat_interval = 20
			if socket.accept_stream(stream) == OK:
				serial += 1
				sockets[serial] = socket
		else: stream.disconnect_from_host()
	for peer in sockets.keys():
		var socket: WebSocketPeer = sockets[peer]
		socket.poll()
		if socket.get_ready_state() == WebSocketPeer.STATE_CLOSED:
			authority.disconnected(peer)
			sockets.erase(peer)
		elif socket.get_ready_state() == WebSocketPeer.STATE_OPEN:
			var handled := 0
			while socket.get_available_packet_count() > 0 and handled < 8:
				var bytes := socket.get_packet()
				if bytes.size() > 4096: socket.close(1009, "message too large")
				else: authority.receive(peer, JSON.parse_string(bytes.get_string_from_utf8()))
				handled += 1
	elapsed += delta
	_tick(delta)
	if elapsed > 60:
		elapsed = 0
		authority.expire()
	return false

func _tick(_delta: float) -> void:
	pass
