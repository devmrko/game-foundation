extends SceneTree
## Writes the licence text and third-party notices that this exact Godot version carries.
func _initialize() -> void:
	var file := FileAccess.open(OS.get_cmdline_user_args()[0],FileAccess.WRITE)
	file.store_string("Godot Engine "+str(Engine.get_version_info().string)+"\nhttps://godotengine.org/license\n\n"+Engine.get_license_text()+"\n\n=== Third-party components ===\n")
	for component in Engine.get_copyright_info():
		file.store_string("\n"+str(component.name)+"\n")
		for part in component.parts:
			for owner in part.copyright: file.store_string("  Copyright (c) "+str(owner)+"\n")
			file.store_string("  License: "+str(part.license)+"\n")
	var licenses := Engine.get_license_info()
	for name in licenses: file.store_string("\n=== "+str(name)+" ===\n"+str(licenses[name])+"\n")
	file.close(); quit()
