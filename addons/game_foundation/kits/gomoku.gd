class_name GFGomokuKit
extends GFGameKit
## Freestyle connection game. State is rebuilt from legal moves when restored.
var _size = 15
var _length = 5
var _board: Array = []
var _moves: Array = []
var _turn = 0
var _winner = ""
var _finished = false
var _line: Array = []
const PLAYERS = ["black", "white"]

func _init(options: Dictionary = {}) -> void:
	kit_id = "gomoku"
	for key in options:
		if key not in ["size", "win_length"]:
			initialization_error = "오목에 없는 설정입니다: " + str(key)
			return
	var size = options.get("size", 15)
	var length = options.get("win_length", 5)
	if not GFContent.integer_valid(size, 3, 19) or not GFContent.integer_valid(length, 3, int(size)):
		initialization_error = "보드 크기(3~19)와 연결 수(3~보드 크기)를 확인해 주세요."
		return
	_size = int(size)
	_length = int(length)
	_board.resize(_size * _size)
	_board.fill(0)

func dispatch(player: String, command: Dictionary) -> GFGameResult:
	if initialization_error != "": return rejected(initialization_error)
	if _finished: return rejected("이미 끝난 대국입니다.")
	if player != PLAYERS[_turn]: return rejected("현재 차례가 아닙니다.")
	if command.keys().size() != 3 or command.get("type") != "place" or not GFContent.integer_valid(command.get("x"), 0, _size - 1) or not GFContent.integer_valid(command.get("y"), 0, _size - 1):
		return rejected("착수 위치가 올바르지 않습니다.")
	var x = int(command.x)
	var y = int(command.y)
	if _board[y * _size + x] != 0: return rejected("이미 돌이 놓인 자리입니다.")
	_board[y * _size + x] = _turn + 1
	_moves.append([player, x, y])
	var events: Array = [{"type": "stone_placed", "player": player, "x": x, "y": y}]
	for direction in [Vector2i(1, 0), Vector2i(0, 1), Vector2i(1, 1), Vector2i(1, -1)]:
		var start = Vector2i(x, y)
		var end = start
		while _at(start - direction) == _turn + 1: start -= direction
		while _at(end + direction) == _turn + 1: end += direction
		if maxi(absi(end.x - start.x), absi(end.y - start.y)) + 1 >= _length:
			_winner = player
			_finished = true
			_line = [[start.x, start.y], [end.x, end.y]]
			break
	if _moves.size() == _size * _size: _finished = true
	if _finished: events.append({"type": "match_finished", "winner": _winner})
	else: _turn = 1 - _turn
	return accepted(events)

func view(_viewer: String) -> Dictionary:
	return {"size": _size, "win_length": _length, "board": _board.duplicate(), "turn": PLAYERS[_turn], "winner": _winner, "finished": _finished, "line": _line.duplicate(true), "moves": _moves.duplicate(true)}

func snapshot() -> Dictionary:
	return {"options": {"size": _size, "win_length": _length}, "moves": _moves.duplicate(true)}

func restore(data: Dictionary) -> String:
	if data.keys().size() != 2 or not data.get("options") is Dictionary or not data.get("moves") is Array:
		return "오목 저장 객체가 올바르지 않습니다."
	if data.options.get("size") != _size or data.options.get("win_length") != _length or data.options.size() != 2:
		return "보드 규칙이 다른 저장입니다."
	if data.moves.size() > _size * _size: return "착수 수가 보드보다 많습니다."
	var candidate = GFGomokuKit.new(data.options)
	for move in data.moves:
		if not move is Array or move.size() != 3 or not move[0] is String: return "기보가 올바르지 않습니다."
		var result = candidate.dispatch(move[0], {"type": "place", "x": move[1], "y": move[2]})
		if result.error != "": return result.error
	_board = candidate._board
	_moves = candidate._moves
	_turn = candidate._turn
	_winner = candidate._winner
	_finished = candidate._finished
	_line = candidate._line
	return ""

func _at(point: Vector2i) -> int:
	if point.x < 0 or point.y < 0 or point.x >= _size or point.y >= _size: return -1
	return int(_board[point.y * _size + point.x])
