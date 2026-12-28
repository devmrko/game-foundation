class_name GFGameSymbols
extends RefCounted
## Original vector glyphs, cached at runtime. Games may supply their own textures.
static var cache: Dictionary = {}
const SHAPES = {
	"gaze": '<path d="M5 31Q32 6 59 31Q32 56 5 31Z" fill="#eddaa4"/><circle cx="32" cy="31" r="9" fill="#ad7cbd"/><path d="m35 14-7 15 9 2-8 18" fill="none" stroke="#fff7df" stroke-width="4"/>',
	"far_sight": '<path d="m9 31 34-16 10 22-36 12Z" fill="#e5c98b"/><path d="m41 14 9-4 12 26-9 4Z" fill="#9cddd0"/><path d="m25 46-9 14m9-14 11 14" fill="none"/>',
	"solo": '<circle cx="32" cy="20" r="11" fill="#fff2c7"/><path d="M12 58V47q0-17 20-17t20 17v11Z" fill="#fff2c7"/>',
	"party": '<circle cx="23" cy="21" r="10" fill="#fff2c7"/><circle cx="46" cy="24" r="8" fill="#9cddd0"/><path d="M5 58V45q0-15 18-15t18 15v13Z" fill="#fff2c7"/><path d="M42 37q16-4 17 10v11H42Z" fill="#9cddd0"/>',
	"settings": '<path d="m26 5 12 0 2 8 7 4 8-2 6 10-6 6v8l6 6-6 10-8-2-7 4-2 8H26l-2-8-7-4-8 2-6-10 6-6v-8l-6-6 6-10 8 2 7-4Z" fill="#e5c98b"/><circle cx="32" cy="35" r="10" fill="#fff7df"/>',
	"boost": '<path d="M35 4 10 36h19l-3 24 28-36H35Z" fill="#ffdb6e"/>',
	"shield": '<path d="m32 5 23 9v19q0 17-23 27Q9 50 9 33V14Z" fill="#7de2ca"/><path d="m21 31 8 8 16-18" stroke="#f0ffef" stroke-width="6" fill="none"/>',
	"box": '<path d="M8 26h48v30H8Z" fill="#bf7838"/><path d="M8 26V15q24-17 48 0v11Z" fill="#f1bc62"/><path d="M18 8v48M46 8v48M8 27h48" stroke="#ffe6a0" stroke-width="5" fill="none"/><path d="M27 23h10v15H27Z" fill="#fff1b1"/><circle cx="32" cy="29" r="2"/>',
	"sleep": '<path d="M43 11a23 23 0 1 0 10 37A24 24 0 0 1 43 11Z" fill="#ffe28c"/><path d="m49 8 2 5 5 2-5 2-2 5-2-5-5-2 5-2Z" fill="#fff9df"/>',
	"shrink": '<path d="M24 7h16v8l-3 3v9l15 23q3 7-5 8H17q-8-1-5-8l15-23v-9l-3-3Z" fill="#c6a3ff"/><path d="m20 41-6 12h36l-8-12Z" fill="#8a52d2"/><path d="M22 8h20M26 19h12" stroke="#ffe4b0" stroke-width="6"/><circle cx="28" cy="42" r="3" fill="#fff"/><path d="m7 24 8 8m-8 0h8v-8m42 0-8 8m0-8v8h8" fill="none"/>',
	"water": '<path d="M32 5C26 18 12 30 12 41a20 20 0 0 0 40 0C52 30 38 18 32 5Z" fill="#66d8f5"/><path d="M21 38q-3 12 8 15" stroke="#edffff" stroke-width="5" fill="none"/>',
	"boot": '<path d="M20 7h20v27l14 9q7 5 3 13H10V43l10-8Z" fill="#ffe0a0"/><path d="M12 55h44M25 20h14M25 28h14" fill="none"/>',
	"ear": '<path d="M20 40c-18-24 24-49 32-19 5 20-15 16-16 29-2 14-18 11-18 0" fill="#ffd9aa"/><path d="M24 29c-6-16 24-19 20 0-2 8-14 4-13 14" fill="none"/>',
	"snow": '<path d="M32 5v54M9 18l46 28M9 46l46-28M24 10l8 8 8-8M24 54l8-8 8 8M10 28l11-3-2-11M45 50l-2-11 11-3M10 36l11 3-2 11M45 14l-2 11 11 3" stroke="#c3f2ff" stroke-width="5" fill="none"/>',
	"bag": '<path d="M24 9h16l-3 12q22 13 17 29-3 10-22 10T10 50Q5 34 27 21Z" fill="#c6b694"/><path d="M24 21h16" fill="none"/>'
}
static func texture(id: String) -> Texture2D:
	if not SHAPES.has(id): id = "bag"
	if not cache.has(id):
		var image := Image.new()
		var svg: String = '<svg xmlns="http://www.w3.org/2000/svg" width="96" height="96" viewBox="0 0 64 64"><g stroke="#263741" stroke-width="3" stroke-linejoin="round" stroke-linecap="round">'+SHAPES[id]+'</g></svg>'
		if image.load_svg_from_string(svg) != OK: return null
		cache[id] = ImageTexture.create_from_image(image)
	return cache[id]
