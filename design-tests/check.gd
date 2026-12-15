extends SceneTree

func _init():
    var failed := false
    for filename in OS.get_cmdline_user_args():
        var loader := GLTFDocument.new()
        var state := GLTFState.new()
        var error := loader.append_from_file(filename, state)
        if error != OK or state.get_meshes().is_empty():
            push_error(filename)
            failed = true
            continue
        var scene := loader.generate_scene(state)
        if scene == null or scene.get_child_count() == 0:
            failed = true
            continue
        print(filename, " / meshes ", state.get_meshes().size(), " / groups ", scene.get_child_count())
        scene.free()
    quit(1 if failed or OS.get_cmdline_user_args().is_empty() else 0)
