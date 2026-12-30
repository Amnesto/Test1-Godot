extends SceneTree

func _initialize():
    var pack := PCKPacker.new()
    var dest := OS.get_cmdline_user_args()[0]
    var license_file := FileAccess.open(dest.get_base_dir().path_join("GODOT-LICENSE.txt"), FileAccess.WRITE)
    license_file.store_string(Engine.get_license_text())
    license_file.store_string("\n\nThird-party components\n" + JSON.stringify(Engine.get_copyright_info(), "  "))
    license_file.store_string("\n\n" + JSON.stringify(Engine.get_license_info(), "  "))
    license_file.close()
    var rc := pack.pck_start(dest)
    if rc != OK:
        quit(rc)
        return
    var settings := FileAccess.get_file_as_string("res://project.godot")
    var cfg := FileAccess.open("res://export.txt", FileAccess.WRITE)
    cfg.store_string(settings.replace("config_version=5", "config_version=5\n_custom_features=\"dotnet\""))
    cfg.close()
    var files := ["project.godot", "scenes/main.tscn", "src/Main.cs", ".godot/global_script_class_cache.cfg"]
    for file in DirAccess.get_files_at("res://shaders"):
        if file.get_extension() in ["gdshader", "gdshaderinc", "prc"]:
            files.append("shaders/" + file)
    DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://.godot"))
    var cache := FileAccess.open("res://.godot/global_script_class_cache.cfg", FileAccess.WRITE)
    cache.store_string("list=[]\n")
    cache.close()
    for file in files:
        var path := "res://" + str(file)
        var source := "res://empty.txt" if file == "src/Main.cs" else path
        if file == "project.godot":
            source = "res://export.txt"
        rc = pack.add_file(path, ProjectSettings.globalize_path(source))
        if rc != OK:
            push_error(path)
            quit(rc)
            return
    print("PCK files ", files.size())
    quit(pack.flush())
