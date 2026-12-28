extends Node2D
## Editable native scene template; drawing and collision remain separate.
@export var theme: GFArtTheme
func _ready() -> void:
	if theme != null: GFTerrain.build(self, theme)
