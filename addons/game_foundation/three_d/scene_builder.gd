class_name GFSceneBuilder3D
extends RefCounted
## Shared native geometry for the arena and editable creation stage.

static func box(parent: Node3D, point: Vector3, size: Vector3, tint: Color, collision: bool = false) -> void:
	var node = MeshInstance3D.new()
	if size.y < 0.05:
		var plane = PlaneMesh.new()
		plane.size = Vector2(size.x, size.z)
		node.mesh = plane
		point.y += size.y / 2
		node.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	else:
		var mesh = BoxMesh.new()
		mesh.size = size
		node.mesh = mesh
	var material = StandardMaterial3D.new()
	material.albedo_color = tint
	material.roughness = 0.95
	node.material_override = material
	node.position = point
	parent.add_child(node)
	if collision:
		var body = StaticBody3D.new()
		body.position = point
		var collider = CollisionShape3D.new()
		var shape = BoxShape3D.new()
		shape.size = size
		collider.shape = shape
		body.add_child(collider)
		parent.add_child(body)

static func tree(parent: Node3D, point: Vector3) -> void:
	box(parent, point + Vector3(0, 0.7, 0), Vector3(0.24, 1.4, 0.24), Color("79533f"))
	for index in range(3):
		var node = MeshInstance3D.new()
		var mesh = CylinderMesh.new()
		mesh.top_radius = 0
		mesh.bottom_radius = 1.0 - index * 0.16
		mesh.height = 1.6
		mesh.radial_segments = 7
		node.mesh = mesh
		node.position = point + Vector3(0, 1.4 + index * 0.7, 0)
		var material = StandardMaterial3D.new()
		material.albedo_color = Color("39705b").lightened(index * 0.04)
		node.material_override = material
		parent.add_child(node)
