class_name GFCharacterModel3D
extends Resource
## Replaceable engine-native model and animation contract.
@export var scene: PackedScene
@export var idle: StringName = &"Idle"
@export var run: StringName = &"Running_A"
@export var kick: StringName = &"Unarmed_Melee_Attack_Kick"
@export var kick_contact = 0.35
@export var animation_speed = 1.4
@export var model_scale = 1.0
