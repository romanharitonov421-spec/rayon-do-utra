extends RefCounted

var app
var next=0
var phase=0
var output=""
var deadline=0
var old_token=0

func init(node:Node) -> void:
    app=node
    output=OS.get_environment("PHOENIX_SHOTS")
    if output.is_empty():output=ProjectSettings.globalize_path("user://Probe")
    DirAccess.make_dir_recursive_absolute(output)
    deadline=Time.get_ticks_msec()+185000
    print("PROBE run ",output)

func take(label:String) -> void:
    await RenderingServer.frame_post_draw
    var image=app.get_viewport().get_texture().get_image()
    var result=image.save_png(output.path_join(label+".png"))
    if result!=OK:app.get_tree().quit(4)
    print("PROBE shot ",label," ",image.get_size(),"   panel ", app.ui.panel.get_rect() if app.ui.panel else "-", "   frame ",app.ui.size)

func step(s:Dictionary,now:int) -> void:
    if now>deadline:
        print("PROBE stuck at ",phase," ",s.feet," ",s.status)
        app.get_tree().quit(2)
        return
    if now<next:return
    var c=app.client
    var world=app.world
    next=now+120
    match phase:
        0:
            next=now+650
        1:
            take("01-arrival")
            next=now+350
        2:
            app.ui.input.text="Пилот"
            var first=app.ui.panel.find_children("*","Button",true,false)[0]
            first.emit_signal("pressed")
        3:
            if s.id==0:return
            c.order("close")
            next=now+450
        4:
            if s.has("menu"):return
            take("02-spawn")
        5:
            c.order("map")
        6:
            if not s.map:return
            take("03-map")
        7:
            c.order("close")
        8:
            if s.map:return
            c.move(0,0,90,0,0)
            c.order("use")
            next=now+800
        9:
            if s.feet.y<280:
                c.move(1,0,90,0,8)
                if s.feet.y<110 and s.status.text.begins_with("E · "):c.order("use")
                next=now+53
                return
            c.move(0,0,90,0,0)
            next=now+300
        10:
            take("04-academy")
            c.order("use")
        11:
            if not "2/3" in s.status.task:
                if s.feet.y<300:c.move(1,0,90,0,0)
                else:
                    c.move(0,0,90,0,0)
                    c.order("use")
                return
            world.third=true
            next=now+1000
        12:
            take("05-soldier")
        13:
            c.order("profile")
        14:
            if not s.has("menu"):return
            take("06-profile")
        15:
            if app.ui.panel.size.y>app.ui.size.y:
                print("PROBE failure / terminal height")
                app.get_tree().quit(4)
                return
            old_token=s.menu.token
            c.order("click",s.menu.actions.find("Модель и бодигруппы"),"",old_token)
        16:
            if s.get("menu",{}).get("token",0)==old_token:return
            if not s.has("fitting"):
                print("PROBE failure / fitting")
                app.get_tree().quit(5)
                return
            old_token=s.menu.token
            var i=s.menu.actions.find_custom(func(a):return a.begins_with("Раскраска"))
            if i<0:
                app.get_tree().quit(6)
                return
            c.order("click",i,"",old_token)
            next=now+470
        17:
            if s.get("menu",{}).get("token",0)==old_token:return
            if s.fitting.tint!="55dbcf":
                print("PROBE failure / tint ",s.fitting.tint)
                app.get_tree().quit(7)
                return
            take("07-uniform")
        18:
            print("PROBE PASS first assignment, map, door, movement, profile, fitting")
            app.get_tree().quit()
    phase+=1
