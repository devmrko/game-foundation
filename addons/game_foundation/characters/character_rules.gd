class_name GFCharacterRules
extends RefCounted
## JSON-friendly character traits and temporary effects, independent of game genre.
static func validate(profile: Dictionary) -> Array:
	var errors: Array = []
	if profile.get("schema_version") != 1 or not profile.get("id") is String or profile.id.is_empty(): errors.append("캐릭터 schema_version/id를 확인해 주세요.")
	if not profile.get("stats") is Dictionary or profile.get("stats",{}).is_empty(): return errors + ["기본 능력치가 없습니다."]
	for key in profile.stats:
		if not _number(profile.stats[key]) or float(profile.stats[key]) < 0: errors.append("유효하지 않은 능력치: "+str(key))
	for field in ["traits","ability","environment","states","presentation"]:
		if not profile.get(field,{}) is Dictionary: return errors+["캐릭터 설정이 객체가 아닙니다: "+field]
	if profile.get("traits",{}).has("debuff_immune") and not profile.traits.debuff_immune is bool:
		errors.append("디버프 면역은 참/거짓이어야 합니다.")
	var durations = profile.get("traits",{}).get("effect_durations",{})
	if not durations is Dictionary: errors.append("효과 지속 시간 설정은 객체여야 합니다.")
	else:
		for effect_id in durations:
			if not effect_id is String or effect_id.is_empty() or not _number(durations[effect_id]) or durations[effect_id] < 0.1 or durations[effect_id] > 3: errors.append("효과 지속 시간 배율은0.1~3이어야 합니다.")
	for field in ["environment","states"]:
		for key in profile.get(field,{}):
			var entry = profile[field][key]
			if not entry is Dictionary: errors.append("상태 정의를 확인해 주세요."); continue
			errors.append_array(_check_modifiers(entry))
	var ability: Dictionary = profile.get("ability",{})
	for key in ["cooldown","duration","charge_seconds"]:
		if ability.has(key) and (not _number(ability[key]) or ability[key] < 0): errors.append("능력 시간은 유효한 0 이상의 수여야 합니다.")
	var presentation: Dictionary = profile.get("presentation",{})
	if presentation.get("type", "none") == "sprite2d":
		if not presentation.get("texture") is String or not str(presentation.get("texture", "")).begins_with("res://") or ".." in str(presentation.get("texture", "")): errors.append("외형 텍스처 경로를 확인해 주세요.")
		var count = presentation.get("frames")
		if not _number(count) or count < 1 or count > 64 or count != floor(count): errors.append("프레임 수는 1~64 정수여야 합니다.")
		if not _number(presentation.get("height")) or presentation.height <= 0 or presentation.height > 2048: errors.append("캐릭터 높이를 확인해 주세요.")
		var split = presentation.get("body_split",0.5)
		if not _number(split) or split <= 0 or split >= 0.94: errors.append("몸통 기준점은 0~0.94 사이여야 합니다.")
	return errors

static func _check_modifiers(entry: Dictionary) -> Array:
	var errors: Array = []
	for field in ["modifiers","appearance"]:
		if not entry.get(field,{}) is Dictionary: errors.append("효과 배율이 객체가 아닙니다."); continue
		for value in entry.get(field,{}).values():
			if not _number(value) or value < 0 or value > 100: errors.append("배율은 유한한 0~100의 수여야 합니다.")
	return errors

static func _number(value) -> bool:
	return (value is float or value is int) and is_finite(float(value))

static func stats(profile: Dictionary, environment: String, flags: Dictionary, effects: Array) -> Dictionary:
	var result: Dictionary = profile.stats.duplicate(true)
	_apply(result,profile.get("environment",{}).get(environment,{}).get("modifiers",{}))
	for flag in flags:
		if flags[flag]: _apply(result,profile.get("states",{}).get(flag,{}).get("modifiers",{}))
	var resistance := clampf(float(result.get("resistance",0)),0,1)
	for effect in effects:
		if is_effect_immune(profile,effect): continue
		for key in effect.get("modifiers",{}):
			var factor: float = effect.modifiers[key]
			if factor < 1 and key in ["speed","accel","steer"]: factor = lerpf(factor,1,resistance)
			result[key] = result.get(key,1.0)*factor
	return result

static func appearance(profile: Dictionary, flags: Dictionary, effects: Array) -> Dictionary:
	var result := {"scale":1.0,"legs":1.0,"arms":1.0,"belly":1.0}
	for flag in flags:
		if flags[flag]: _apply(result,profile.get("states",{}).get(flag,{}).get("appearance",{}))
	for effect in effects:
		if not is_effect_immune(profile,effect): _apply(result,effect.get("appearance",{}))
	return result

static func _apply(result: Dictionary, modifiers: Dictionary) -> void:
	for key in modifiers: result[key] = result.get(key,1.0)*modifiers[key]

static func is_effect_immune(profile: Dictionary, definition: Dictionary) -> bool:
	return profile.get("traits",{}).get("debuff_immune",false) and definition.get("polarity","debuff") == "debuff"

static func add_effect(state: Dictionary, definition: Dictionary, profile: Dictionary = {}) -> String:
	if not definition.get("id") is String or not _number(definition.get("seconds")) or definition.seconds <= 0 or definition.seconds > 3600: return "효과 ID와 지속 시간을 확인해 주세요."
	for field in ["modifiers","appearance"]:
		if not definition.get(field,{}) is Dictionary: return "효과 배율을 확인해 주세요."
		for value in definition.get(field,{}).values():
			if not _number(value) or value < 0: return "효과 배율을 확인해 주세요."
	if is_effect_immune(profile,definition): return "면역인 효과입니다."
	var duration_rules = profile.get("traits",{}).get("effect_durations",{})
	if not duration_rules is Dictionary: return "효과 지속 시간 설정은 객체여야 합니다."
	var duration_scale = duration_rules.get(definition.id,1.0)
	if not _number(duration_scale) or duration_scale < 0.1 or duration_scale > 3 or definition.seconds*duration_scale > 3600: return "효과 지속 시간 배율을 확인해 주세요."
	definition = definition.duplicate(true)
	definition.seconds *= duration_scale
	if not state.get("effects",[]) is Array: return "효과 상태를 확인해 주세요."
	var effects: Array = state.get("effects",[])
	for entry in effects:
		if not entry is Dictionary or not entry.get("id") is String or not _number(entry.get("remaining")): return "효과 상태를 확인해 주세요."
	for entry in effects:
		if entry.id == definition.id:
			var replacement := definition.duplicate(true)
			replacement.remaining = maxf(entry.remaining,definition.seconds)
			effects[effects.find(entry)] = replacement
			state.effects = effects
			return ""
	if effects.size() >= 16: return "동시에 적용할 수 있는 효과는 16개입니다."
	var effect := definition.duplicate(true)
	effect.remaining = float(effect.seconds)
	effects.append(effect); state.effects = effects
	return ""

static func tick_effects(state: Dictionary, seconds: float) -> void:
	if not is_finite(seconds) or seconds < 0: return
	var effects: Array = state.get("effects",[])
	for effect in effects: effect.remaining = maxf(0,effect.remaining-seconds)
	state.effects = effects.filter(func(e): return e.remaining > 0)
