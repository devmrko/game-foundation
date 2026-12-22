extends Node3D
## Curated starting composition; replace modules/positions in a consuming project.
@export var trees: Array[Vector3] = [Vector3(-8, 0, -5), Vector3(8, 0, -5), Vector3(-8, 0, 5), Vector3(8, 0, 5), Vector3(0, 0, -7)]
func _ready() -> void:
	GFSceneBuilder3D.box(self, Vector3(0, 0.025, 0), Vector3(19, 0.02, 2.2), Color("bda27a"))
	for point in trees: GFSceneBuilder3D.tree(self, point)
	GFSceneBuilder3D.box(self, Vector3(-4, 0.4, -3.3), Vector3(2.6, 0.8, 0.65), Color("936645"), true)
	GFSceneBuilder3D.box(self, Vector3(4.5, 1, -4.5), Vector3(3, 2, 2.6), Color("cab795"), true)
	GFSceneBuilder3D.box(self, Vector3(4.5, 2.15, -4.5), Vector3(3.5, 0.35, 3.1), Color("496b70"))
	GFSceneBuilder3D.box(self, Vector3(4.5, 0.7, -3.17), Vector3(0.75, 1.4, 0.06), Color("78523a"))
	for z in [-1.4, 1.4]: GFSceneBuilder3D.box(self, Vector3(8, 1.2, z), Vector3(0.22, 2.4, 0.22), Color("d7c5a0"), true)
	GFSceneBuilder3D.box(self, Vector3(8, 2.4, 0), Vector3(0.35, 0.25, 3.2), Color("496b70"))
