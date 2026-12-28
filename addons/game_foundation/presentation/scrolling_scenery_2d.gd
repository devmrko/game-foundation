class_name GFScrollingScenery2D
extends TextureRect
## Distance-driven, aspect-preserving atlas strip with blended repeat boundaries.
const OVERLAP := 0.14
var scroll_pixels := 0.0
var tile_size := Vector2.ONE
var source_region := Rect2(0,0,1,1)

func _init() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	stretch_mode = TextureRect.STRETCH_SCALE
	var shader := Shader.new()
	shader.code = """shader_type canvas_item;
uniform vec4 source_region = vec4(0.0,0.0,1.0,1.0);
uniform vec2 viewport_size = vec2(1.0);
uniform vec2 tile_size = vec2(1.0);
uniform float scroll_pixels = 0.0;
uniform float overlap = 0.14;
varying vec4 tint;
void vertex() { tint = COLOR; }
void fragment() {
	float period = tile_size.y * (1.0-overlap);
	float phase = mod(UV.y*viewport_size.y-scroll_pixels, period);
	float horizontal = (UV.x*viewport_size.x+(tile_size.x-viewport_size.x)*0.5)/tile_size.x;
	vec2 a = vec2(horizontal, phase/tile_size.y);
	vec2 b = vec2(horizontal, (phase+period)/tile_size.y);
	vec2 inset = TEXTURE_PIXEL_SIZE*0.5;
	vec2 lo = source_region.xy+inset;
	vec2 hi = source_region.xy+source_region.zw-inset;
	vec4 start = texture(TEXTURE,clamp(source_region.xy+a*source_region.zw,lo,hi));
	vec4 end = texture(TEXTURE,clamp(source_region.xy+b*source_region.zw,lo,hi));
	float blend = smoothstep(0.0,tile_size.y*overlap,phase);
	COLOR = tint * mix(end,start,blend);
}"""
	material = ShaderMaterial.new()
	material.shader = shader

func configure(image: Texture2D, region: Rect2, viewport_size: Vector2, distance: float, pixels_per_unit: float) -> void:
	if image == null or viewport_size.x <= 0 or viewport_size.y <= 0 or region.size.x <= 0 or region.size.y <= 0: return
	if region.position.x < 0 or region.position.y < 0 or region.end.x > 1 or region.end.y > 1: return
	if not is_finite(distance) or not is_finite(pixels_per_unit): return
	texture = image
	size = viewport_size
	source_region = region
	var image_region := Vector2(image.get_size())*region.size
	var cover := maxf(viewport_size.x/image_region.x,viewport_size.y/(image_region.y*(1.0-OVERLAP)))
	tile_size = image_region*cover
	scroll_pixels = distance*pixels_per_unit
	material.set_shader_parameter("source_region",Vector4(region.position.x,region.position.y,region.size.x,region.size.y))
	material.set_shader_parameter("viewport_size",viewport_size)
	material.set_shader_parameter("tile_size",tile_size)
	material.set_shader_parameter("scroll_pixels",scroll_pixels)
	material.set_shader_parameter("overlap",OVERLAP)
