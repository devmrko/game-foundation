class_name GFTableGround
extends ColorRect
## A room with one lamp and, inside `box`, a felt table with a wooden rail.
const CODE := """shader_type canvas_item;
uniform vec2 page = vec2(1.0);
uniform vec4 table = vec4(0.0);
uniform float corner = 40.0;
uniform float rail = 12.0;
uniform vec3 dark : source_color = vec3(0.03, 0.17, 0.125);
uniform vec3 lit_felt : source_color = vec3(0.09, 0.40, 0.29);
varying vec2 at;
float hash(vec2 p) { return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }
void vertex() { at = UV * page; }
void fragment() {
	vec3 col = mix(vec3(0.105, 0.085, 0.075), vec3(0.035, 0.03, 0.035), smoothstep(0.1, 0.9, length(UV - vec2(0.5, 0.35))));
	if (table.z > 0.0) {
		vec2 half_size = table.zw * 0.5; vec2 p = at - table.xy - half_size;
		vec2 q = abs(p) - half_size + corner; float d = length(max(q, vec2(0.0))) + min(max(q.x, q.y), 0.0) - corner;
		col *= 1.0 - 0.55 * (1.0 - smoothstep(0.0, 22.0, d));
		float lit = 1.0 - smoothstep(0.0, 1.15, length(p / half_size));
		vec3 felt = mix(dark, lit_felt, lit) * (0.965 + 0.07 * hash(floor(at)));
		felt *= 1.0 - 0.45 * smoothstep(-rail - 14.0, -rail, d);
		float line = 1.0 - smoothstep(0.5, 1.5, abs(d + rail + 4.0)); felt = mix(felt, vec3(0.80, 0.70, 0.42), line * 0.45);
		float across = clamp((d + rail) / rail, 0.0, 1.0);
		vec3 wood = mix(vec3(0.25, 0.12, 0.06), vec3(0.56, 0.32, 0.17), sin(across * 3.1416)) * (0.94 + 0.10 * sin(at.x * 0.11 + sin(at.y * 0.05) * 2.0)) * (1.1 - 0.35 * at.y / page.y);
		vec3 top = mix(felt, wood, smoothstep(-rail - 0.7, -rail + 0.7, d));
		col = mix(top, col, smoothstep(-0.7, 0.7, d));
	}
	COLOR = vec4(col, 1.0);
}"""


func _init() -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	# The code has to be there before the material gets the shader; otherwise the rectangle stays white.
	var shader := Shader.new()
	shader.code = CODE
	material = ShaderMaterial.new()
	material.shader = shader


func dye(dark: Color, lit: Color) -> void:
	material.set_shader_parameter("dark", dark)
	material.set_shader_parameter("lit_felt", lit)


func lay(page: Vector2, box: Rect2, rail: float) -> void:
	for item in [
		["page", page],
		["table", Vector4(box.position.x, box.position.y, box.size.x, box.size.y)],
		["rail", rail],
		["corner", minf(rail * 3.6, box.size.y * .3)]
	]:
		material.set_shader_parameter(item[0], item[1])
