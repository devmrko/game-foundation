class_name GFArena3D
extends Node3D
## Scene construction shared by all consumers of the 3D sample.
var config: Dictionary
var actor: GFActor3D
var guide: GFActor3D
var sports: GFSports3D
var camera: Camera3D
var close_view = false

func _ready() -> void:
	var environment = WorldEnvironment.new()
	var settings = Environment.new()
	settings.background_mode = Environment.BG_COLOR
	settings.background_color = Color("a9cdd2")
	settings.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	settings.ambient_light_color = Color("d6e3e0")
	settings.ambient_light_energy = 0.35
	settings.tonemap_mode = Environment.TONE_MAPPER_LINEAR
	environment.environment = settings
	add_child(environment)
	var sun = DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-48, -28, 0)
	sun.light_color = Color("ffe5b6")
	sun.light_energy = 0.8
	sun.shadow_enabled = true
	sun.directional_shadow_max_distance = 60
	add_child(sun)
	_box(Vector3(0, -0.4, 0), Vector3(25, 0.8, 19), Color("d1b389"), true)
	_box(Vector3(0, 0.005, 0), Vector3(18, 0.025, 12), Color("4f9168"))
	for index in range(9):
		_box(Vector3(-8 + index * 2, 0.023, 0), Vector3(1, 0.012, 11.9), Color("559b70"))
	for z in [-6.0, 6.0]:
		_box(Vector3(0, 0.05, z), Vector3(18, 0.015, 0.06), Color("e0edd5"))
		_box(Vector3(0, 0.22, z + signf(z) * 0.4), Vector3(20, 0.44, 0.25), Color("7a8c89"), true)
	for x in [-9.0, 9.0]:
		_box(Vector3(x, 0.05, 0), Vector3(0.06, 0.015, 12), Color("e0edd5"))
		for z in [-4.3, 4.3]: _box(Vector3(x + signf(x) * 0.5, 0.3, z), Vector3(0.25, 0.6, 4.6), Color("7a8c89"), true)
	_box(Vector3(0, 0.05, 0), Vector3(0.06, 0.015, 12), Color("e0edd5"))
	var center_circle = MeshInstance3D.new()
	var ring = TorusMesh.new()
	ring.inner_radius = 1.57
	ring.outer_radius = 1.63
	ring.rings = 64
	ring.ring_segments = 8
	center_circle.mesh = ring
	center_circle.position.y = 0.045
	center_circle.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	var line_material = StandardMaterial3D.new()
	line_material.albedo_color = Color("e0edd5")
	center_circle.material_override = line_material
	add_child(center_circle)
	for z in [-2.0, 2.0]: _box(Vector3(8.65, 1.25, z), Vector3(0.13, 2.5, 0.13), Color("fff4d9"), true)
	_box(Vector3(8.65, 2.5, 0), Vector3(0.13, 0.13, 4.1), Color("fff4d9"), true)
	for z in range(-4, 5): _box(Vector3(9.45, 1.2, z * 0.5), Vector3(0.025, 2.4, 0.025), Color("e4d9b9"))
	for y in range(1, 6): _box(Vector3(9.45, y * 0.4, 0), Vector3(0.025, 0.025, 4), Color("e4d9b9"))
	for x in [-10.8, -6, 0, 6, 10.8]:
		_tree(Vector3(x, 0, -8))
	for x in [-11, 11]: _tree(Vector3(x, 0, 6.8))
	_box(Vector3(-5.4, 0.35, -6.9), Vector3(2.4, 0.7, 0.55), Color("9d6a47"))
	camera = Camera3D.new()
	camera.projection = Camera3D.PROJECTION_ORTHOGONAL
	camera.size = 15.5
	camera.far = 100
	camera.position = Vector3(9, 15, 18)
	add_child(camera)
	camera.look_at(Vector3(0, 0, 0))
	camera.current = true
	actor = GFActor3D.new()
	actor.profile = load("res://addons/game_foundation/three_d/" + config.model + ".tres")
	actor.controllable = true
	actor.camera = camera
	actor.speed = config.player_speed
	actor.display_name = config.player_name
	actor.position = Vector3(-5, 0.02, 1.2)
	add_child(actor)
	guide = GFActor3D.new()
	guide.profile = load("res://addons/game_foundation/three_d/mage.tres")
	guide.display_name = config.guide_name
	guide.position = Vector3(-6, 0.02, -4.3)
	add_child(guide)
	sports = GFSports3D.new()
	sports.config = config
	sports.actor = actor
	add_child(sports)

func _box(point: Vector3, size: Vector3, tint: Color, collision: bool = false) -> void:
	GFSceneBuilder3D.box(self, point, size, tint, collision)

func _tree(point: Vector3) -> void:
	GFSceneBuilder3D.tree(self, point)

func set_close_view(enabled: bool) -> void:
	close_view = enabled
	if enabled:
		camera.projection = Camera3D.PROJECTION_PERSPECTIVE
		camera.fov = 46
		camera.position = actor.position + Vector3(5, 4.5, 7)
		camera.look_at(actor.position + Vector3.UP)
	else:
		camera.projection = Camera3D.PROJECTION_ORTHOGONAL
		camera.position = Vector3(9, 15, 18)
		camera.look_at(Vector3.ZERO)

func _process(delta: float) -> void:
	if close_view:
		var target = actor.position + Vector3.UP
		camera.position = camera.position.lerp(actor.position + Vector3(5, 4.5, 7), minf(1, delta * 8))
		camera.look_at(target)
