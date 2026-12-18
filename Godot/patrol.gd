extends Node3D
# A short, self-contained lighting and locomotion test. No server save or currency.
const STOPS=[Vector3(-3.48,0,2.2),Vector3(3.48,0,-2.2),Vector3(0,0,-8.33)]
const CAPTIONS=["Академия", "Медблок", "Шлюз ангара"]
const ACTIONS=["Принять поручение", "Взять аптечку", "Передать аптечку"]
const SPEED=1.2
const LIMITS=Vector3(3.13,0,7.88)
var model:Node3D
var actor:Node3D
var lens:Camera3D
var route:=0
var yaw:=.0
var pitch:=.137
var zoom:=2.56
var checking:=0.
var marker:Label3D
var fixtures:Array[OmniLight3D]=[]
var last_facing:=PI

func _ready():
    model=preload("res://bay.glb").instantiate()
    add_child(model)
    for part in model.find_children("*","MeshInstance3D",true,false):
        part.cast_shadow=GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
    for i in [-1,1]:
        lamp(Vector3(i*2.7,2.28,-2.19*i),Color("#8df3ef") if i>0 else Color("#ffb366"),1.34,3.8)
        lamp(Vector3(0,2.89,i*7.52),Color("#c1dfff"),1.8,5.7)
        sign_on_bulkhead("08", Vector3(-i*1.14,1.98,i*8.52),PI if i>0 else 0,.008,Color("#ebe9dc"))
        sign_on_bulkhead("Ф Е Н И К С", Vector3(i*1.13,2.03,i*8.52),PI if i>0 else 0,.002,Color("#c4d5d9"))
    marker=Label3D.new()
    marker.font_size=42
    marker.pixel_size=.003
    marker.billboard=BaseMaterial3D.BILLBOARD_ENABLED
    marker.fixed_size=false
    marker.no_depth_test=false
    marker.outline_size=9
    marker.modulate=Color("#bafff7")
    add_child(marker)
    update_marker()

func lamp(p:Vector3,c:Color,power:float,radius:float):
    var spot=OmniLight3D.new()
    spot.position=p
    spot.light_color=c
    spot.light_energy=power
    spot.omni_range=radius
    spot.omni_attenuation=1.33
    spot.light_specular=.46
    add_child(spot)
    fixtures.append(spot)

func sign_on_bulkhead(text:String,at:Vector3,angle:float,size:float,c:Color):
    var st=Label3D.new()
    st.text=text
    st.font_size=96
    st.outline_size=0
    st.pixel_size=size
    st.position=at
    st.rotation.y=angle
    st.modulate=c
    st.shaded=true
    add_child(st)

func reset():
    actor.position=Vector3(0,0,5.18)
    last_facing=PI
    actor.rotation.y=PI
    route=0
    yaw=0
    pitch=.137
    zoom=2.56
    checking=0
    update_marker()
    aim()

func update_marker():
    marker.visible=route<STOPS.size()
    if not marker.visible:return
    marker.text=CAPTIONS[route].to_upper()
    marker.position=STOPS[route]+Vector3.UP*(2.08 if route!=2 else 3.04)
    marker.position.x*=.91

func distance()->float:
    return actor.position.distance_to(STOPS[route]) if route<STOPS.size() else 0.

func interact()->bool:
    if route==STOPS.size():
        reset()
        return true
    if distance()>1.3 or checking>0:return false
    var to=STOPS[route]-actor.position
    last_facing=atan2(to.x,to.z)
    checking=3.48
    route+=1
    update_marker()
    return true

func goal()->String:
    if route==STOPS.size():return "Аптечка доставлена    ·    E   повторить обход"
    var d=distance()
    if d<=1.3:return "E    "+ACTIONS[route]
    var v=(STOPS[route]-actor.position).rotated(Vector3.UP,-yaw)
    var direction="Впереди"
    if absf(v.x)>absf(v.z)*.65:direction="Справа" if v.x>0 else "Слева"
    elif v.z>0:direction="Сзади"
    return "%s    ·    %s    ·    %.1f м" % [direction,CAPTIONS[route],d]

func move_player(dt:float,dir:Vector2)->String:
    var v=Vector3(dir.x,0,dir.y).rotated(Vector3.UP,yaw).limit_length()
    var start=actor.position
    actor.position=(actor.position+v*dt*SPEED).clamp(-LIMITS,LIMITS)
    var delta_p=actor.position-start
    if delta_p.length_squared()>.0000001:
        last_facing=atan2(delta_p.x,delta_p.z)
        checking=0.
    actor.rotation.y=lerp_angle(actor.rotation.y,last_facing,1.-exp(-dt*13))
    aim()
    checking=maxf(0.,checking-dt)
    return "Scan" if checking>0 else "Walk" if delta_p.length_squared()>.0000001 else "Stand"

func aim():
    var focus=actor.position+Vector3.UP*1.18
    var boom=Vector3(.32,zoom*sin(pitch),zoom*cos(pitch)).rotated(Vector3.UP,yaw)
    # Keep the camera inside the pressure doors and in front of the projecting ribs.
    var fraction=1.
    for axis in [0,2]:
        if absf(boom[axis])<.001:continue
        var span=3.46 if axis==0 else 8.29
        fraction=minf(fraction,(span-signf(boom[axis])*focus[axis])/absf(boom[axis]))
    if fraction*zoom<.69:
        focus.y=1.65
        actor.visible=false
        lens.position=focus
        lens.look_at(focus-boom)
    else:
        actor.visible=true
        lens.position=focus+boom*fraction
        lens.look_at(focus+Vector3(.36,0,0).rotated(Vector3.UP,yaw))
    if route<STOPS.size():
        var size=get_viewport().get_visible_rect().size
        var px=lens.unproject_position(marker.position)
        var margin=maxf(52.,size.y*.4/maxf(.25,lens.position.distance_to(marker.position)))
        marker.visible=not lens.is_position_behind(marker.position) and px.x>margin and px.x<size.x-margin and px.y>30. and px.y<size.y-30.
