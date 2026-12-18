extends Node3D
const UNIT = 0.025
var camera := Camera3D.new()
var structural := Node3D.new()
var library := {}
var stage: Dictionary
var plan: Dictionary
var layer := -100
var gates := []
var mesh_pool := {}
var needed := {}
var lights := []
var light_defs := []
var fill := OmniLight3D.new()
var avatar: Node3D
var figures := {}
var clips := {}
var skeletons := {}
var active_kit := {}
var sky := Environment.new()
var feet := Vector3.ZERO
var lean := 0.0
var third := false
var focus := false
var smoothing := 0.0
var yaw := 90.0
var pitch := 0.0
var kick := 0.0
var last_fx := 0
var rev := -1
var problem := ""
var lite := false
var economy := false
var prepared := false
var studio := false
var view_live := false
var previous_light := Vector3.INF
var was_dark := false
var visible_sections := []
var warm := -1

func load_library(path: String) -> Node3D:
    var doc=GLTFDocument.new()
    var state=GLTFState.new()
    if doc.append_from_file(path,state)!=OK:
        problem="Ошибка загрузки "+path.get_file()
        return null
    return doc.generate_scene(state)

func prepare(root: String, saver: bool) -> void:
    lite=saver
    economy="--eco" in OS.get_cmdline_user_args()
    if economy:
        lite=true
        get_viewport().scaling_3d_scale=.48
        Engine.max_fps=24
    var folder=root.path_join("Content/FlightDeck")
    plan=JSON.parse_string(FileAccess.get_file_as_string(folder.path_join("ship.json")))
    stage=JSON.parse_string(FileAccess.get_file_as_string(folder.path_join("stage.json")))
    if plan.get("version",0)!=1 or plan.get("gates",[]).size()!=117:
        problem="Нет плана палуб"
        return
    var catalogue=load_library(folder.path_join("Phoenix.glb"))
    if not catalogue:return
    var indexed=catalogue.find_children("*","MeshInstance3D",true,false)
    for key in stage.meshes:
        var it=indexed[int(stage.meshes[key])]
        if it.name!=key:
            problem="Повреждён индекс "+key
            catalogue.free()
            return
        library[key]=it.mesh
    catalogue.free()
    avatar=load_library(folder.path_join("Guard88.glb"))
    if not avatar:return
    if not avatar.find_children("*","AnimationPlayer",true,false)[0].has_animation("Walk"):
        problem="Не найден цикл ходьбы"
        return
    var environment=WorldEnvironment.new()
    sky.background_mode=Environment.BG_COLOR
    sky.background_color=Color("0c1a28")
    sky.ambient_light_source=Environment.AMBIENT_SOURCE_COLOR
    sky.ambient_light_color=Color("b1c6de")
    sky.ambient_light_energy=.39
    sky.tonemap_mode=Environment.TONE_MAPPER_FILMIC
    sky.tonemap_exposure=1.09
    sky.tonemap_white=4.0
    environment.environment=sky
    add_child(environment)
    camera.near=.035
    camera.far=220
    camera.keep_aspect=Camera3D.KEEP_WIDTH
    camera.fov=86
    camera.current=true
    add_child(camera)
    add_child(structural)
    add_child(fill)
    for index in (2 if economy else (6 if lite else 14)):
        var light=OmniLight3D.new()
        light.light_energy=0
        light.shadow_enabled=index<2 and not lite
        light.shadow_bias=.046
        light.omni_attenuation=1.22
        light.light_size=.31
        add_child(light)
        lights.append(light)
    get_viewport().msaa_3d=Viewport.MSAA_DISABLED if lite else Viewport.MSAA_2X
    switch_layer(-1,[-1.0])
    prepared=true
    print("PROBE content ",library.size()," models / ",plan.cells.size()," cells")

func at(v:Dictionary) -> Vector3:
    return Vector3(-v.y,v.get("z",0),-v.x)*UNIT

func switch_layer(next:int, sections:Array) -> void:
    if layer==next and sections==visible_sections:return
    visible_sections=sections
    layer=next
    for part in structural.get_children():
        structural.remove_child(part)
        part.queue_free()
    gates.clear()
    light_defs.clear()
    previous_light=Vector3.INF
    for item in stage.objects:
        if item.level!=layer or not item.section in sections:continue
        var piece=MeshInstance3D.new()
        piece.mesh=library[item.model]
        piece.position=at(item)
        piece.rotation.y=deg_to_rad(item.yaw)
        piece.scale=Vector3(item.sy,item.sz,item.sx)
        if lite:
            piece.cast_shadow=GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
            if (piece.mesh.get_aabb().size*piece.scale).length()<5 and item.model not in ["cargo","engine","turbine"]:piece.visibility_range_end=21
        structural.add_child(piece)
    for gate in plan.gates:
        if gate.a in sections or gate.b in sections:gates.append(gate)
    for light in stage.lights:
        if light.level==layer and light.section in sections:light_defs.append(light)
    print("PROBE layer ",layer,"    static ",structural.get_child_count(),"    doors ",gates.size())

func present(key:String,model:String,position_at:Vector3,angle:float=0.0,sz:Vector3=Vector3.ONE,tip:float=0) -> MeshInstance3D:
    if not library.has(model):
        problem="Не найден объект "+model
        return null
    needed[key]=true
    if not mesh_pool.has(key):
        var part=MeshInstance3D.new()
        add_child(part)
        mesh_pool[key]=part
    var part:MeshInstance3D=mesh_pool[key]
    if part.mesh!=library[model]:part.mesh=library[model]
    if (model=="guide" or model.begins_with("bot")) and (part.position-position_at).length()<3:
        position_at=part.position.lerp(position_at,smoothing)
    part.transform=Transform3D(Basis.from_euler(Vector3(-deg_to_rad(tip),deg_to_rad(angle),0))*Basis.from_scale(sz),position_at)
    return part

func hatches(s:Dictionary) -> void:
    for gate in gates:
        var open=s.openings[int(gate.id)]*.01
        var point=structural.position+at(gate)
        var k="door"+str(int(gate.id))
        var ang=0.0 if gate.acrossX else 90.0
        if open<.998:
            present(k,"hatch",point+Vector3.UP*(114*open*UNIT),ang,Vector3(gate.width/116,1-open,1))
        var c=plan.cells[int(gate.b)]
        var locked=c.room>0 and (int(s.access)&(1<<int(c.room)))==0
        var waiting=c.lift>=0 and absf(s.lifts[int(c.lift)]-plan.stops[layer])>1
        var signal_type="denied" if locked else ("wait" if waiting else "ok")
        point.y+=116*UNIT
        var normal=Vector3.FORWARD.rotated(Vector3.UP,deg_to_rad(ang))*.275
        present(k+"a",signal_type,point+normal,ang)
        present(k+"b",signal_type,point-normal,ang)

func illumination(s:Dictionary) -> void:
    var dark=s.dark and not studio
    var local=feet-structural.position
    fill.position=feet+Vector3.UP*2.08+(camera.basis.z*1.6 if studio else -camera.basis.z*.22)
    fill.light_color=Color("eef8ff" if studio else "adcee6")
    fill.omni_range=6.9 if studio else 4.85
    fill.light_energy=2.8 if studio else (.72 if dark else .73)
    var mode=s.lamp if s.cell>=0 and plan.cells[int(s.cell)].room>=9 and not studio else 0
    if mode==warm and was_dark==dark and layer!=-1 and local.distance_to(previous_light)<.93:return
    warm=mode
    was_dark=dark
    previous_light=local
    sky.ambient_light_energy=.245 if dark else .39
    light_defs.sort_custom(func(a,b):return at(a).distance_squared_to(local)<at(b).distance_squared_to(local))
    for i in lights.size():
        var node=lights[i]
        if i>=light_defs.size():
            node.visible=false
            continue
        var def=light_defs[i]
        node.position=at(def)+structural.position
        node.light_color=Color("ff4933" if dark else (def.color if not mode else ("ffba78" if mode==1 else "c396ff")))
        node.light_energy=def.energy*(.78 if dark else 1.43)
        node.omni_range=def.radius*UNIT
        node.visible=node.position.distance_to(feet)<node.omni_range+10

func tint(figure:Node3D,kit:Dictionary) -> void:
    var mesh=figure.find_children("*","MeshInstance3D",true,false)[0]
    for i in mesh.mesh.get_surface_count():
        var old=mesh.mesh.surface_get_material(i)
        if not old.resource_name in ["Porcelain","Marine"]:continue
        var paint=old.duplicate()
        if old.resource_name=="Marine":
            if kit.is_empty():
                mesh.set_surface_override_material(i,null)
                continue
            paint.albedo_color=Color(kit.tint)
            paint.albedo_texture=null
            paint.metallic=.63
            paint.roughness=.38
        else:paint.albedo_color=Color(kit.get("suit","ffffff"))
        mesh.set_surface_override_material(i,paint)

func soldier(id:int,info:Dictionary,kit:Dictionary,here:Vector3,angle:float,fit:bool) -> void:
    needed[id]=true
    if not figures.has(id):
        var duplicate=avatar.duplicate()
        add_child(duplicate)
        figures[id]=duplicate
        duplicate.position=here
        skeletons[id]=duplicate.find_children("*","Skeleton3D",true,false)[0]
        clips[id]=duplicate.find_children("*","AnimationPlayer",true,false)[0]
    var body=figures[id]
    var anim=clips[id]
    var look=kit.get("suit","")+kit.get("tint","")
    if active_kit.get(id,"/")!=look:
        tint(body,kit)
        active_kit[id]=look
    var crouch=not fit and info.crouch
    var down=not fit and info.down
    var action=0 if fit or down else int(info.anim)
    var clip=["Stand","Walk","Scan"][action]
    var weapon=int(info.get("weapon",-1))
    if not fit and not down and weapon in [0,1,2,3,4]:
        clip=("Kneel" if crouch else "")+("Blade" if weapon==4 else "Pistol" if weapon==3 else "Rifle")+("Walk" if action==1 else "")
    if anim.current_animation!=clip:
        anim.get_animation(clip).loop_mode=Animation.LOOP_LINEAR
        anim.play(clip,.17)
        anim.advance(0)
    anim.speed_scale=info.speed if action==1 else 1
    var base=here+Vector3.UP*(.33 if down else 0.)
    var rot=Basis.from_euler(Vector3(deg_to_rad(86) if down else 0,deg_to_rad(angle),0))
    var size3=Vector3.ONE
    body.transform=Transform3D(rot*Basis(Vector3.UP,PI)*Basis.from_scale(size3),base)
    var tag="gear%d/"%id
    for part in kit.get("gear",[]):
        var piece=present(tag+part,part,base,angle,size3)
        if piece:
            piece.basis=rot
            var sk=skeletons[id]
            var head=part.begins_with("helmet") or part.begins_with("optic") or part.begins_with("finish") or part in ["trim2","job3"]
            var belt=part.begins_with("rig") or part.begins_with("job") or part=="dress2"
            var slot="Head" if head else ("Forearm.L" if part=="job6" else "Hips" if belt else "Chest")
            var bone=sk.find_bone(slot)
            if bone>=0:
                var relative=sk.get_bone_global_pose(bone)*sk.get_bone_global_rest(bone).affine_inverse()
                piece.global_transform=body.global_transform*relative*Transform3D(Basis(Vector3.UP,PI),Vector3.ZERO)
    if not fit and not down and int(info.weapon) in [0,1,2,3,4]:
        present(tag+"weapon","held%d"%info.weapon,base+Vector3.UP*(.85 if crouch else 1.525),angle)

func view_item(battle:Dictionary) -> void:
    if battle.is_empty() or battle.health<=0 or battle.driving or view_live:return
    var gun=int(battle.weapon)
    if gun<0 or gun>4:return
    var model="gun%d"%gun
    if gun==0 and (int(battle.mods)&1)!=0:model="scope"
    if gun==4 and focus:model="guard"
    var reload=sin(PI*clampf(battle.reload/1.65,0,1))
    var offset=Vector3(0,0,kick*3)
    if focus and gun!=4:offset+=Vector3(-7.6,2.7,0)
    offset.y-=reload*3
    var part=present("weapon",model,camera.position+camera.basis*(offset*UNIT))
    part.basis=camera.basis*Basis.from_euler(Vector3(deg_to_rad(kick*4-reload*16),deg_to_rad(-5.0 if focus else 0.0),deg_to_rad(-reload*30)))
    part.cast_shadow=GeometryInstance3D.SHADOW_CASTING_SETTING_OFF

func sync(s:Dictionary,delta:float) -> void:
    if not prepared:return
    var battle=s.get("battle",{})
    var target=at(s.feet)
    var transit=s.pod or s.car>=0
    var deck_y=plan.stops[int(s.level)]*UNIT
    var elevator=s.pod or (transit and absf(target.y-UNIT-deck_y)>.002)
    if rev!=s.rev:
        rev=s.rev
        yaw=s.yaw
        pitch=s.pitch
        feet=target
    smoothing=1-exp(-delta*27)
    feet=target if transit or feet.distance_to(target)>3.4 else feet.lerp(target,smoothing)
    if battle.get("fx",0)!=last_fx:
        if battle.get("feedback","")=="Fire":kick=1
        last_fx=battle.get("fx",0)
    kick=maxf(0,kick-delta*8)
    lean=minf(lean+delta*5.5,s.get("boom",0) if third and not focus else 0)
    view_live=lean>.26
    studio=s.id==0 or s.has("fitting")
    switch_layer(-1 if elevator or studio else int(s.level),[-1.0] if elevator or studio else s.visible)
    structural.position=Vector3.UP*deck_y
    if elevator:
        structural.position=Vector3(-8,feet.y-UNIT,signf(feet.z)*(30 if s.pod else 10))
    if studio:structural.position=feet-Vector3.UP*UNIT
    var bob=sin(s.clock*12)*.64 if s.moving and not transit else 0.
    camera.rotation=Vector3(deg_to_rad(-pitch+kick*.8),deg_to_rad(yaw),0)
    camera.position=feet+Vector3.UP*((s.eye+bob)*UNIT)
    if view_live:camera.position+=(camera.basis.z*132+Vector3.UP*27)*lean*UNIT
    if studio:
        camera.position=feet+Vector3(0,49,-130)*UNIT
        camera.look_at(feet+Vector3(-29,38,0)*UNIT)
    camera.fov=lerpf(camera.fov,68.0 if studio else float(battle.get("fov",86)),smoothing)
    illumination(s)
    needed.clear()
    if studio:
        soldier(int(s.id),{},s.get("fitting",{}),feet,(-17 if s.id==0 else -s.menu.angle),true)
    else:
        hatches(s)
        for q in s.people:
            var me=q.id==s.id
            if me and (not view_live or battle.get("driving",false)):continue
            soldier(int(q.id),q,q.kit,feet if me else at(q.at),yaw if me else q.yaw,false)
        for item in s.things:
            if item.key=="vehicle" and battle.get("driving",false) and not view_live:continue
            present(item.key,item.model,at(item.at),item.yaw,Vector3.ONE*item.scale,item.pitch)
        view_item(battle)
    for key in mesh_pool.keys():
        if needed.has(key):continue
        mesh_pool[key].queue_free()
        mesh_pool.erase(key)
    for id in figures.keys():
        if needed.has(id):continue
        figures[id].queue_free()
        figures.erase(id)
        active_kit.erase(id)
        clips.erase(id)
        skeletons.erase(id)

func _exit_tree() -> void:
    if is_instance_valid(avatar):avatar.free()
