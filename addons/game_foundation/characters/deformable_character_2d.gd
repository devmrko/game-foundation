class_name GFDeformableCharacter2D
extends Node2D
## Reusable SpriteFrames playback and foot-anchored 2D mesh deformation.
var frames: SpriteFrames
var sheet: Texture2D
var visual: MeshInstance2D
var appearance := {"scale":1.0,"legs":1.0,"arms":1.0,"belly":1.0}
var target: Dictionary = appearance.duplicate()
var travel := 0.0
var speed := 0.0
var body_height := 140.0
var split := 0.49
var last_frame := -1
var last_shape := Vector4.ZERO
var current_frame := 0
var facing := 1.0
var direction := "right"
var outcome := ""
var outcome_crouch := 0.0
var outcome_pivot: Node2D
var outcome_tween: Tween

func _ready() -> void:
	outcome_pivot = Node2D.new()
	add_child(outcome_pivot)
	visual = MeshInstance2D.new()
	outcome_pivot.add_child(visual)

func configure(profile: Dictionary, view_direction: String = "right") -> Array:
	var errors := GFCharacterRules.validate(profile)
	if not errors.is_empty(): return errors
	if profile.get("presentation",{}).get("type") != "sprite2d": return ["2D 스프라이트 외형이 필요합니다."]
	var presentation: Dictionary = profile.presentation.duplicate(true)
	direction = view_direction
	presentation.texture = presentation.get("directions",{}).get(direction,presentation.texture)
	if not ResourceLoader.exists(presentation.texture,"Texture2D"): return ["외형 텍스처가 없습니다."]
	sheet = load(presentation.texture)
	if sheet.get_width() < presentation.frames: return ["프레임 수가 그림 폭보다 큽니다."]
	body_height = float(presentation.get("height",140))
	split = float(presentation.get("body_split",0.49))
	frames = SpriteFrames.new()
	frames.add_animation("run")
	frames.set_animation_speed("run",8)
	for i in range(int(presentation.frames)):
		var texture := AtlasTexture.new()
		texture.atlas = sheet
		texture.region = Rect2(i*sheet.get_width()/float(presentation.frames),0,sheet.get_width()/float(presentation.frames),sheet.get_height())
		frames.add_frame("run",texture)
	visual.texture = sheet
	last_frame = -1
	return []

func update_state(value: Dictionary, delta: float, animate: bool = true) -> void:
	if frames == null: return
	speed = float(value.get("vx",0)) if animate and outcome == "" else 0.0
	if absf(speed) > 4:
		facing = signf(speed) if direction == "right" else 1.0
		travel += absf(speed)*delta
	current_frame = int(travel/19.0) % frames.get_frame_count("run") if absf(speed) > 4 else mini(1,frames.get_frame_count("run")-1)
	target = value.get("appearance",target).duplicate(true)
	if outcome != "":
		target = {"scale":1.0,"legs":lerpf(1.0,0.32,outcome_crouch),"arms":1.0,"belly":1.0}
	for key in appearance: appearance[key] = move_toward(appearance[key],float(target.get(key,1)),delta*3.5)
	var shape := Vector4(appearance.scale,appearance.legs,appearance.arms,appearance.belly)
	if current_frame == last_frame and shape.is_equal_approx(last_shape) and signf(visual.scale.x) == facing: return
	last_frame = current_frame; last_shape = shape
	visual.scale = Vector2(facing,1)*appearance.scale
	var vertices := PackedVector3Array()
	var uvs := PackedVector2Array()
	var indices := PackedInt32Array()
	var frame: AtlasTexture = frames.get_frame_texture("run",current_frame)
	var width := body_height*frame.region.size.x/frame.region.size.y
	const COLS = 10
	const ROWS = 16
	for row in range(ROWS+1):
		var v := row/float(ROWS)
		for col in range(COLS+1):
			var u := col/float(COLS)
			var x := (u-0.5)*width
			var y := (v-0.94)*body_height
			# Preserve the feet; leg extension raises the hip and torso.
			y -= clampf(0.94-v,0,0.94-split)*body_height*(appearance.legs-1)
			# Abdomen grows locally; head and boots keep their proportions.
			var belly_weight := exp(-pow((v-0.52)/0.19,2))
			x *= 1+(appearance.belly-1)*belly_weight
			var arm_weight := smoothstep(0.18,0.38,absf(u-0.5))*exp(-pow((v-0.38)/0.2,2))
			x *= 1+(appearance.arms-1)*arm_weight
			vertices.append(Vector3(x,y,0))
			uvs.append((frame.region.position+Vector2(u,v)*frame.region.size)/Vector2(sheet.get_size()))
	for row in range(ROWS):
		for col in range(COLS):
			var a := row*(COLS+1)+col
			indices.append_array(PackedInt32Array([a,a+1,a+COLS+1,a+1,a+COLS+2,a+COLS+1]))
	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = vertices
	arrays[Mesh.ARRAY_TEX_UV] = uvs
	arrays[Mesh.ARRAY_INDEX] = indices
	var mesh := ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays)
	visual.mesh = mesh

func play_outcome(value: String) -> void:
	if value == outcome or value not in ["win","lose","draw",""]: return
	if outcome_tween != null: outcome_tween.kill()
	outcome = value; outcome_crouch = 0.0
	if outcome_pivot == null: return
	outcome_pivot.position = Vector2.ZERO; outcome_pivot.rotation = 0
	if value == "win":
		outcome_tween = create_tween().set_loops(3)
		outcome_tween.tween_property(outcome_pivot,"position:y",-42.0,0.25).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		outcome_tween.tween_property(outcome_pivot,"position:y",0.0,0.30).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_IN)
		outcome_tween.tween_interval(0.12)
	elif value == "lose":
		outcome_tween = create_tween().set_parallel(true)
		outcome_tween.tween_property(self,"outcome_crouch",1.0,0.45).set_trans(Tween.TRANS_SINE)
		outcome_tween.tween_property(outcome_pivot,"rotation",0.10,0.45)
