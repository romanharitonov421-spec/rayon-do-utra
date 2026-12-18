extends Node3D
const Hud=preload("res://hud.gd")
const Patrol=preload("res://patrol.gd")
const PLAYER=preload("res://guard.glb")
var soldier:Node3D
var camera:=Camera3D.new()
var anim:AnimationPlayer
var floor_mesh=MeshInstance3D.new()
var lights:Array[DirectionalLight3D]=[]
var design=Hud.new()
var bay:Patrol
var e=Environment.new()
var sky=Sky.new()
var orbit:=0.39
var tilt:=.065
var range_m:=4.76
var center:=.94
var portrait:=0
var clip:="Stand"
var shot_mode:=false
var low:=false
var deck:=false
var message:=""
var message_life:=0.
var previous_goal:=""

func light(pos:Vector3,colour:Color,strength:float):
    var l=DirectionalLight3D.new()
    add_child(l)
    l.look_at(-pos.normalized(),Vector3.UP)
    l.light_color=colour
    l.light_energy=strength
    l.light_specular=.42
    l.shadow_bias=.015
    l.shadow_normal_bias=.39
    l.directional_shadow_max_distance=7.8
    l.directional_shadow_mode=DirectionalLight3D.SHADOW_ORTHOGONAL
    l.shadow_opacity=.74
    lights.append(l)

func studio():
    var world=WorldEnvironment.new()
    var m=ShaderMaterial.new()
    m.shader=preload("res://light.gdshader")
    sky.sky_material=m
    sky.radiance_size=Sky.RADIANCE_SIZE_128
    e.background_color=Color("#2b3945")
    e.ambient_light_sky_contribution=.32
    e.ambient_light_source=Environment.AMBIENT_SOURCE_COLOR
    e.ambient_light_color=Color("#b7c8d6")
    e.ambient_light_energy=.25
    e.tonemap_mode=Environment.TONE_MAPPER_FILMIC
    world.environment=e
    add_child(world)
    light(Vector3(-.84,1.22,1),Color("#fff1de"),1.02)
    light(Vector3(1,.23,1),Color("#c1ddfc"),.19)
    light(Vector3(.8,.63,-.9),Color("#abdfff"),1.08)
    var ground=PlaneMesh.new()
    ground.size=Vector2(24,24)
    var finish=ShaderMaterial.new()
    finish.shader=preload("res://floor.gdshader")
    ground.material=finish
    floor_mesh.mesh=ground
    floor_mesh.position.y=-.003
    floor_mesh.cast_shadow=GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
    add_child(floor_mesh)

func quality(saver:bool):
    low=saver
    lights[0].light_energy=(1.44 if deck else 1.63) if low else (.66 if deck else 1.02)
    lights[1].light_energy=.56 if low else .19
    lights[2].light_energy=(1.17 if deck else 1.53) if low else (.52 if deck else 1.08)
    e.ambient_light_energy=.81 if low else .25
    lights[0].shadow_enabled=not low
    get_viewport().msaa_3d=Viewport.MSAA_DISABLED if low else Viewport.MSAA_2X
    get_viewport().scaling_3d_scale=.85 if low else 1.
    get_viewport().mesh_lod_threshold=1. if low else .05
    e.sky=null if low else sky
    e.background_mode=Environment.BG_COLOR if low else Environment.BG_SKY
    e.reflected_light_source=Environment.REFLECTION_SOURCE_BG if low else Environment.REFLECTION_SOURCE_SKY
    if bay:
        for l in bay.fixtures:l.visible=not low
    refresh_ui()

func play_clip(label:String,blend=.23):
    if anim.current_animation!=label or not anim.is_playing():
        clip=label
        anim.play(label,blend)

func _ready():
    Engine.max_fps=60
    soldier=PLAYER.instantiate()
    add_child(soldier)
    var players=soldier.find_children("*","AnimationPlayer",true,false)
    if players.is_empty():
        push_error("Armature animations were not imported")
        return
    anim=players[0]
    for label in ["Stand","Scan","Walk"]:
        if not anim.has_animation(label):
            push_error("Missing clip "+label)
            return
        anim.get_animation(label).loop_mode=Animation.LOOP_LINEAR
    print("88 / ",anim.get_animation_list()," / ",RenderingServer.get_video_adapter_name())
    play_clip("Stand",0.)
    studio()
    add_child(camera)
    camera.current=true
    camera.fov=27.
    camera.near=.04
    camera.far=54.0
    add_child(design)
    design.selected.connect(command)
    var args=OS.get_cmdline_user_args()
    var software="llvmpipe" in RenderingServer.get_video_adapter_name().to_lower()
    quality(("lite" in args or software) and "high" not in args)
    update_camera()
    if "deck" in args:command("deck")
    if "capture" in args and OS.has_feature("editor"):
        shot_mode=true
        await capture(args)
        get_tree().quit()

func refresh_ui():
    previous_goal=bay.goal() if deck else ""
    design.refresh(deck,portrait,clip,previous_goal,low)
    if message_life>0:design.status.text=message

func frame(which:int):
    portrait=which
    range_m=[4.76,2.1,1.01,4.76][which]
    center=[.94,1.45,1.69,.94][which]
    tilt=[.065,.044,.048,.095][which]
    orbit=[.39,-.42,.51,3.54][which]

func update_camera():
    if deck:
        bay.aim()
        return
    var focus=Vector3(0,center,0)
    var angle=maxf(tilt,asin(clampf((.058-center)/range_m,-.99,.99)))
    camera.position=focus+Vector3(sin(orbit)*cos(angle),sin(angle),cos(orbit)*cos(angle))*range_m
    camera.look_at(focus)

func change_scene():
    deck=not deck
    if not bay:
        bay=Patrol.new()
        bay.actor=soldier
        bay.lens=camera
        add_child(bay)
    floor_mesh.visible=not deck
    bay.visible=deck
    camera.fov=58. if deck else 27.
    lights[0].directional_shadow_max_distance=10.4 if deck else 7.8
    if deck:
        bay.reset()
    else:
        soldier.transform=Transform3D.IDENTITY
        soldier.visible=true
        frame(0)
    play_clip("Stand")
    quality(low)

func command(action:String):
    message_life=0.
    if action=="deck":
        change_scene()
    elif action=="quality":
        quality(not low)
    elif deck:
        if action=="use":
            if bay.interact():
                if bay.checking>0:play_clip("Scan")
            else:
                message="Подойдите ближе    ·    "+bay.goal() if bay.distance()>1.3 else "Идёт проверка"
                message_life=1.6
        if action=="reset":bay.reset()
    elif action=="motion":
        play_clip("Walk" if clip=="Stand" else "Scan" if clip=="Walk" else "Stand")
    elif action.is_valid_int() and int(action) in range(4):frame(int(action))
    elif action=="reset":frame(0)
    update_camera()
    refresh_ui()

func _process(dt):
    if shot_mode or not anim:return
    if message_life>0:
        message_life=maxf(0.,message_life-dt)
        if message_life<=0:refresh_ui()
    if not deck:return
    var input=Vector2(float(Input.is_physical_key_pressed(KEY_D))-float(Input.is_physical_key_pressed(KEY_A)),
        float(Input.is_physical_key_pressed(KEY_S))-float(Input.is_physical_key_pressed(KEY_W)))
    var next=bay.move_player(minf(dt,.15),input)
    if next!=clip:play_clip(next)
    if previous_goal!=bay.goal():refresh_ui()

func _unhandled_input(event):
    if event is InputEventMouseMotion:
        if event.button_mask&MOUSE_BUTTON_MASK_LEFT:
            if deck:
                bay.yaw-=event.relative.x*.006
                bay.pitch=clampf(bay.pitch+event.relative.y*.005,-.19,.67)
            else:
                orbit-=event.relative.x*.008
                tilt=clampf(tilt+event.relative.y*.008,-.46,1.23)
            update_camera()
        if event.button_mask&MOUSE_BUTTON_MASK_RIGHT and not deck:
            center=clampf(center+event.relative.y*range_m*.0008,.05,1.9)
            update_camera()
    if event is InputEventMouseButton and event.pressed:
        var k=1.
        if event.button_index==MOUSE_BUTTON_WHEEL_UP:k=.89
        if event.button_index==MOUSE_BUTTON_WHEEL_DOWN:k=1.12
        if deck:bay.zoom=clampf(bay.zoom*k,1.17,3.4)
        else:range_m=clampf(range_m*k,.72,6.)
        update_camera()
    if event is InputEventKey and event.pressed and not event.echo:
        match event.physical_keycode:
            KEY_1,KEY_2,KEY_3,KEY_4:command(str(event.physical_keycode-KEY_1))
            KEY_SPACE:command("motion")
            KEY_R:command("reset")
            KEY_H:design.visible=not design.visible
            KEY_TAB:command("deck")
            KEY_E:command("use")
            KEY_F8:command("quality")
            KEY_F11:
                get_window().mode=Window.MODE_WINDOWED if get_window().mode==Window.MODE_FULLSCREEN else Window.MODE_FULLSCREEN
            KEY_F12:
                var file="user://Phoenix-"+str(Time.get_unix_time_from_system()).replace(".","-")+".png"
                var err=get_viewport().get_texture().get_image().save_png(file)
                message="Снимок    "+ProjectSettings.globalize_path(file) if err==OK else "Ошибка записи снимка"
                message_life=5
                refresh_ui()
            KEY_ESCAPE:
                if deck:command("deck")
                else:get_tree().quit()

func capture(args):
    design.visible="hud" in args
    for param in args:
        if param.ends_with(".png"):
            for i in 2:await RenderingServer.frame_post_draw
            print("Frame ",param.get_file()," ",get_viewport().get_texture().get_image().save_png(param)," ",Time.get_ticks_msec())
        elif param.begins_with("angle="):
            orbit=deg_to_rad(float(param.get_slice("=",1)))
            if deck:bay.yaw=orbit
        elif param.begins_with("pose="):play_clip(param.get_slice("=",1),0)
        elif param.begins_with("time="):
            anim.play(clip,0)
            anim.seek(float(param.get_slice("=",1)),true)
            anim.pause()
        elif param.is_valid_int():frame(int(param))
        elif param=="swap":change_scene()
        elif param=="hide":design.visible=false
        elif param=="show":design.visible=true
        update_camera()
        refresh_ui()
