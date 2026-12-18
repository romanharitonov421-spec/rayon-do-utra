extends Node

const Link=preload("res://link.gd")
const Deck=preload("res://deck.gd")
const Interface=preload("res://hud.gd")
const ProbeRun=preload("res://check.gd")

var client=Link.new()
var world=Deck.new()
var sound=preload("res://sounds.gd").new()
var ui=Interface.new()
var qa
var ready_at=0
var invert=false
var next_move=0
var reported=false
var last_page=-1
var holding=false
var has_focus=true

func _ready() -> void:
    var args=OS.get_cmdline_user_args()
    var root=OS.get_executable_path().get_base_dir() if OS.has_feature("template") else ProjectSettings.globalize_path("res://").get_base_dir().path_join("..").simplify_path()
    get_window().title="Феникс  /  Проверка палуб  •  Godot 4"
    add_child(world)
    ui.client=client
    ui.world=world
    var overlay=CanvasLayer.new()
    add_child(overlay)
    overlay.add_child(ui)
    ui.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
    ui.message="Загружаю 88-й корпус…"
    await get_tree().process_frame
    await get_tree().process_frame
    world.prepare(root,"--lite" in args)
    if world.problem!="":return
    if "--qa" in args:
        qa=ProbeRun.new()
        qa.init(self)
    add_child(sound)
    sound.load_bank(root)
    client.start(root,args)
    ui.message="Подключаюсь к гарнизону…"
    ready_at=Time.get_ticks_msec()

func _exit_tree() -> void:
    client.stop()

func pressed(key:Key) -> int:
    return int(Input.is_physical_key_pressed(key))

func move(now:int) -> void:
    var keys=int(Input.is_mouse_button_pressed(MOUSE_BUTTON_LEFT))
    keys|=int(Input.is_mouse_button_pressed(MOUSE_BUTTON_RIGHT))<<1
    keys|=pressed(KEY_CTRL)<<2|pressed(KEY_SHIFT)<<3|pressed(KEY_E)<<4
    world.focus=client.frame.has("battle") and (keys&2)!=0
    client.move(pressed(KEY_W)-pressed(KEY_S),pressed(KEY_D)-pressed(KEY_A),world.yaw,world.pitch,keys)
    next_move=now+32

func _process(delta:float) -> void:
    var now=Time.get_ticks_msec()
    var updated=client.poll()
    if client.problem!="" or world.problem!="":
        ui.message=client.problem+world.problem
        if not reported:
            print("PROBE ERROR ",ui.message)
            Input.mouse_mode=Input.MOUSE_MODE_VISIBLE
            ui.dismiss()
            reported=true
        ui.queue_redraw()
        if qa!=null:get_tree().quit(4)
        return
    if client.frame.is_empty():
        ui.queue_redraw()
        if qa!=null and now-ready_at>30000:get_tree().quit(5)
        return
    ui.message=""
    var s=client.frame
    if updated:
        sound.observe(s,world.plan)
        var token=int(s.get("menu",{}).get("token",0))
        var lock=token>0 or s.map
        if token!=last_page:
            ui.show_page(s.get("menu",{}))
            last_page=token
        if holding!=lock or last_page>=0 and Input.mouse_mode!=Input.MOUSE_MODE_CAPTURED and not lock:
            holding=lock
            Input.mouse_mode=Input.MOUSE_MODE_VISIBLE if lock or qa!=null else Input.MOUSE_MODE_CAPTURED
            world.focus=false
        if s.map and not ui.chart:
            ui.level=int(s.level)
            ui.offset_idx=0
            ui.zoom=1.0
        ui.chart=s.map
    if qa!=null:
        qa.step(s,now)
    elif has_focus and not holding and now>=next_move:move(now)
    world.sync(s,delta)
    ui.queue_redraw()

func _notification(what:int) -> void:
    if what==NOTIFICATION_APPLICATION_FOCUS_IN:has_focus=true
    if what==NOTIFICATION_APPLICATION_FOCUS_OUT and not client.frame.is_empty():
        has_focus=false
        client.move(0,0,world.yaw,world.pitch,0)

func _input(event:InputEvent) -> void:
    if qa!=null:return
    var s=client.frame
    if event is InputEventKey and event.pressed and not event.echo:
        var code=event.physical_keycode
        if code==KEY_ESCAPE and (reported or s.is_empty() or not holding):
            get_tree().quit()
            return
        if code==KEY_F9:
            var dir=OS.get_executable_path().get_base_dir() if OS.has_feature("template") else ProjectSettings.globalize_path("user://")
            DirAccess.make_dir_recursive_absolute(dir.path_join("Saved/Screenshots"))
            get_viewport().get_texture().get_image().save_png(dir.path_join("Saved/Screenshots/Phoenix-%d.png"%int(Time.get_unix_time_from_system())))
            return
        if s.is_empty() or reported:return
        if code in [KEY_ESCAPE,KEY_TAB] and holding:
            client.order("close")
            return
        if s.has("menu"):return
        if code==KEY_M:
            client.order("map")
            return
        if code==KEY_G:client.order("cycle",-1 if event.shift_pressed else 1)
        if s.map:
            ui.chart_key(code)
            return
        match code:
            KEY_H:ui.help=not ui.help
            KEY_F8:ui.minimal=not ui.minimal
            KEY_U:world.third=not world.third
            KEY_I:invert=not invert
            KEY_V:sound.muted=not sound.muted
            KEY_F1:client.order("unit")
            KEY_F2:client.order("profile")
            KEY_F3:client.order("tasks")
            KEY_F4:client.order("supply")
            KEY_F6:client.order("guide")
            KEY_B:client.order("armory")
            KEY_Y:client.order("radio")
            KEY_E:
                move(Time.get_ticks_msec())
                if not s.has("battle"):client.order("use",int(event.shift_pressed))
            KEY_R:client.order("reload" if s.has("battle") else "drop")
            KEY_1,KEY_2,KEY_3:client.order("slot",code-KEY_1+1)
            KEY_F:client.order("board")
            KEY_N:client.order("spar")
            KEY_Q:client.order("pulse")
            KEY_Z:client.order("treat")
            KEY_SPACE:client.order("jet")
    if holding or reported or s.is_empty():return
    if event is InputEventMouseMotion:
        var sens=.072 if world.focus else .145
        world.yaw=wrapf(world.yaw-event.relative.x*sens,-180,180)
        world.pitch=clampf(world.pitch+event.relative.y*sens*(-1 if invert else 1),-78,78)
    if event is InputEventMouseButton and event.button_index in [MOUSE_BUTTON_LEFT,MOUSE_BUTTON_RIGHT]:
        move(Time.get_ticks_msec())
