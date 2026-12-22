extends SceneTree
## Native GPU regression: full workbench hierarchy, not an isolated track.
func _initialize() -> void: run.call_deferred()
func colored_samples(image: Image) -> int:
	var count := 0
	for y in range(int(image.get_height()*0.2),image.get_height()-10,6):
		for x in range(10,image.get_width()-10,6):
			var c := image.get_pixel(x,y)
			if minf(c.r,minf(c.g,c.b)) < 0.85: count += 1
	return count
func run() -> void:
	var host := GFServantsWorkbench.new(); root.add_child(host)
	await process_frame
	host._practice(); host.set_process(false)
	for i in range(6): await process_frame
	await RenderingServer.frame_post_draw
	var fixed := root.get_texture().get_image()
	fixed.save_png("res://build/full-workbench-scenery.png")
	for layer in host.track.scenery_layers: layer.z_index = -1; layer.show_behind_parent = false
	for i in range(3): await process_frame
	await RenderingServer.frame_post_draw
	var broken := root.get_texture().get_image()
	broken.save_png("res://build/full-workbench-negative-z.png")
	var visible := colored_samples(fixed)
	var hidden := colored_samples(broken)
	print("FULL WORKBENCH BACKGROUND samples fixed=",visible," hidden=",hidden)
	host.queue_free()
	for i in range(3): await process_frame
	await create_timer(0.2).timeout
	quit(0 if visible > hidden*1.6 else 1)
