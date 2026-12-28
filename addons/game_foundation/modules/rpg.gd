extends GFModule

func defaults() -> Dictionary:
	return {"quest_xp": 120, "level_xp": 100}

func config_limits() -> Dictionary:
	return {"quest_xp": [1, 10000], "level_xp": [1, 10000]}

func initial_state() -> Dictionary:
	return {"xp": 0, "level": 1, "quest_rewarded": false, "finished": false}

func tick(_delta: float, _world: Node2D) -> void:
	if game().flags.get("complete", false) and not state.quest_rewarded:
		state.quest_rewarded = true
		state.xp += config.quest_xp
		state.level = 1 + floori(state.xp / config.level_xp)
		state.finished = true
		feedback.emit("reward", _world.actor.position)

func action_label() -> String: return "대화는 E로 진행"

func primary_action(_world: Node2D) -> String:
	return "안내 캐릭터 가까이에서 E를 눌러 퀘스트를 진행하세요."

func status() -> String:
	return "RPG · 레벨 %s · 경험치 %s · 퀘스트 %s" % [int(state.level), int(state.xp), "완료" if state.finished else "진행 중"]

func validate_state(value) -> String:
	var error = super.validate_state(value)
	if error != "": return error
	if value.xp > config.quest_xp or value.level != 1 + floori(value.xp / config.level_xp):
		return "RPG의 경험치·레벨이 올바르지 않습니다."
	return ""

