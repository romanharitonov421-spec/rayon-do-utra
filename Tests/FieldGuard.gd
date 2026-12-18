extends SceneTree
var game
var checks:=0

func _init():
    call_deferred("test")

func check(ok:bool,what:String):
    if not ok:
        push_error(what)
        quit(1)
        assert(false,what)
    checks+=1

func press(key):
    var ev=InputEventKey.new()
    ev.physical_keycode=key
    ev.pressed=true
    game._unhandled_input(ev)

func test():
    game=load("res://studio.tscn").instantiate()
    root.add_child(game)
    await process_frame
    check(game.anim!=null,"Missing player")
    var skeleton=game.soldier.find_children("*","Skeleton3D",true,false)[0]
    check(skeleton.get_bone_count()==16,"Rig count")
    for action in ["Stand","Walk","Scan"]:
        game.play_clip(action,0)
        var a:Animation=game.anim.get_animation(action)
        check(a.length>=1.15 and a.get_track_count()>=14,"Missing tracks "+action)
        var start_pose=[]
        var max_turn=0.
        for frame_num in range(25):
            game.anim.seek(a.length*frame_num/24.,true)
            for i in skeleton.get_bone_count():
                var t=skeleton.get_bone_global_pose(i)
                check(t.is_finite() and abs(t.basis.determinant()-1.)<.003,"Joint "+str(i))
                if frame_num==0:start_pose.append(t)
                var turn=t.basis.get_rotation_quaternion().angle_to(start_pose[i].basis.get_rotation_quaternion())
                max_turn=max(max_turn,turn)
                if frame_num==24:check(turn<.002,"Loop seam")
        check(max_turn>.08,action+" is still")
        print(action," • ",a.length," s • ",a.get_track_count()," tracks • ",rad_to_deg(max_turn))
    press(KEY_3)
    check(game.portrait==2 and game.range_m<1.1,"Keyboard closeup")
    game.design.buttons["3"].pressed.emit()
    check(game.portrait==3,"Rear view button")
    var first=game.low
    press(KEY_F8)
    check(game.low!=first,"Quality")
    press(KEY_F8)
    press(KEY_TAB)
    var bay=game.bay
    check(game.deck and not game.floor_mesh.visible and bay.visible,"Bay entry")
    check(not bay.interact() and bay.route==0,"Out of range")
    for j in range(3):
        var target=bay.STOPS[j]
        for i in 600:
            var dir=(target-game.soldier.position).normalized()
            var motion=bay.move_player(1./60.,Vector2(dir.x,dir.z))
            check(motion=="Walk","Movement "+str(j))
            if bay.distance()<.81:break
        check(bay.distance()<=1.3,"Arrival "+str(j))
        press(KEY_E)
        check(bay.route==j+1,"Advance "+str(j))
        check(bay.move_player(.04,Vector2.ZERO)=="Scan","Use terminal")
    check("доставлена" in bay.goal(),"Delivery")
    press(KEY_R)
    check(bay.route==0 and game.soldier.visible,"Reset")
    for d in [Vector2(1,1),Vector2(-1,1),Vector2(-1,-1),Vector2(1,-1)]:
        for i in 220:bay.move_player(.1,d)
        var p=game.soldier.position
        check(abs(p.x)<=3.131 and abs(p.z)<=7.881,"Outer hull")
        for j in range(16):
            bay.yaw=j*TAU/16
            bay.aim()
            var c=game.camera.position
            check(c.is_finite() and abs(c.x)<=3.47 and abs(c.z)<=8.3,"Wall camera")
    press(KEY_ESCAPE)
    check(game.soldier.visible and not game.deck and game.floor_mesh.visible,"Showroom return")
    print("PASS • ",checks," checks • all stations and 3 actions")
    game.queue_free()
    quit()
