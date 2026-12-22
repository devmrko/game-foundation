class_name GFChessPiece3D
extends RefCounted
## Riley Queen / Poly Haven CC0 model adapter. Geometry and PBR maps are unmodified.
const MODEL_PATH := "res://games/chess_coach/art/polyhaven_chess/chess_set_1k.gltf"
const UNIT := 1.0 / 0.057888079434633256
const TYPES := {"p":"pawn","n":"knight","b":"bishop","r":"rook","q":"queen","k":"king"}
static var side_materials: Dictionary = {}
static var source_meshes: Dictionary = {}
static var pick_meshes: Dictionary = {}

static func _load_meshes() -> void:
	if not source_meshes.is_empty(): return
	var scene: PackedScene = load(MODEL_PATH)
	var source := scene.instantiate()
	for node in source.find_children("*","MeshInstance3D",true,false): source_meshes[str(node.name)] = node.mesh
	source.free()

static func material(color: Color, metallic := 0.0) -> StandardMaterial3D:
	var value := StandardMaterial3D.new(); value.albedo_color = color; value.roughness = .48; value.metallic = metallic; return value

static func part(parent: Node3D, mesh: Mesh, at: Vector3, surface: Material) -> MeshInstance3D:
	var node := MeshInstance3D.new(); node.mesh = mesh; node.position = at; node.material_override = surface; parent.add_child(node); return node

static func box(parent: Node3D, at: Vector3, dimensions: Vector3, surface: Material) -> MeshInstance3D:
	var mesh := BoxMesh.new(); mesh.size = dimensions; return part(parent,mesh,at,surface)

static func create(kind: String, color: String, story_theme := false) -> Node3D:
	_load_meshes()
	var root := Node3D.new()
	var name := "piece_"+str(TYPES[kind])+"_"+("white" if color == "w" else "black")
	if kind not in ["q","k"]: name += "_01"
	var mesh: Mesh = source_meshes[name]
	var bounds := mesh.get_aabb()
	var node := MeshInstance3D.new(); node.mesh = mesh; node.scale = Vector3.ONE*UNIT
	if color == "b":
		var skin := kind+("-red" if story_theme else "-slate")
		if not side_materials.has(skin):
			var red: StandardMaterial3D = mesh.surface_get_material(0).duplicate()
			var white_name := "piece_"+str(TYPES[kind])+"_white"+("_01" if kind not in ["q","k"] else "")
			red.albedo_texture = source_meshes[white_name].surface_get_material(0).albedo_texture
			red.albedo_color = Color("ae5651") if story_theme else Color("6b8996"); side_materials[skin] = red
		node.material_override = side_materials[skin]
	node.position.y = .035-bounds.position.y*UNIT; node.rotation.y = PI; root.add_child(node)
	var fitted: AABB = node.transform*bounds
	root.set_meta("height",fitted.end.y); root.set_meta("bounds",fitted)
	return root

static func pick_surface(model: MeshInstance3D) -> TriangleMesh:
	var key := model.mesh.get_instance_id()
	if not pick_meshes.has(key):
		# Source geometry is centimetre-sized. Build in board units to avoid
		# tiny triangles falling below ray/triangle intersection tolerances.
		var surface := TriangleMesh.new()
		surface.create_from_faces(model.transform*model.mesh.get_faces())
		pick_meshes[key] = surface
	return pick_meshes[key]

static func create_board() -> MeshInstance3D:
	_load_meshes()
	var node := MeshInstance3D.new(); node.mesh = source_meshes["board"]; node.scale = Vector3.ONE*UNIT
	node.position.y = .03-node.mesh.get_aabb().end.y*UNIT; node.rotation.y = PI/2
	return node
