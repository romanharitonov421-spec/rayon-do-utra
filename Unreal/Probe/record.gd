extends SceneTree

# Developer screenshot harness. Only consumes frames from Tests --tour.
# It never talks to a live account, changes a save or uploads media.
func _init() -> void:
    call_deferred("_render")

func _render() -> void:
    var input=OS.get_environment("PHOENIX_FRAMES")
    var output=OS.get_environment("PHOENIX_SHOTS")
    if input.is_empty() or output.is_empty() or not DirAccess.dir_exists_absolute(input):
        quit(3)
        return
    DirAccess.make_dir_recursive_absolute(output)
    var world=preload("res://deck.gd").new()
    root.add_child(world)
    var args=OS.get_cmdline_user_args()
    var home=ProjectSettings.globalize_path("res://").get_base_dir().path_join("..").simplify_path()
    world.prepare(home,"--lite" in args)
    var client=preload("res://link.gd").new()
    var ui=preload("res://hud.gd").new()
    ui.client=client
    ui.world=world
    var overlay=CanvasLayer.new()
    root.add_child(overlay)
    overlay.add_child(ui)
    ui.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
    ui.minimal="--clean" in args
    var index=0
    var wanted=OS.get_environment("PHOENIX_WANTED").split(",",false)
    for file in DirAccess.get_files_at(input):
        if not file.ends_with(".json"):continue
        var name=file.get_basename()
        if wanted.size()>0 and name not in wanted:continue
        var snapshot=JSON.parse_string(FileAccess.get_file_as_string(input.path_join(file)))
        client.frame=snapshot.shot
        world.third=snapshot.third
        world.rev=-1
        world.sync(snapshot.shot,.5)
        # A recorded frame has no lead-in for blending from the previous test.
        for clip in world.clips.values():clip.advance(.27)
        if "--pose" in args and world.view_live:
            var front=Vector3.FORWARD.rotated(Vector3.UP,deg_to_rad(world.yaw))
            world.camera.position=world.feet+front*2.5+front.cross(Vector3.UP)*1.07+Vector3.UP*1.52
            world.camera.look_at(world.feet+Vector3.UP*(.88 if name=="crouch" else 1.24))
            world.camera.fov=52
        ui.queue_redraw()
        if world.problem!="":
            print(world.problem)
            quit(8)
            return
        await RenderingServer.frame_post_draw
        var image=root.get_texture().get_image()
        if image.save_png(output.path_join(name+".png"))!=OK:
            quit(9)
            return
        print("FRAME ",name," / ",snapshot.shot.status.place)
        index+=1
    print("PROBE frames ",index)
    quit(0 if index>0 else 6)
