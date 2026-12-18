extends Node

var clips={}
var muted=false
var menu_token=-1
var position=Vector2.ZERO
var last_fx=0
var travelling=false
var openings=[]

func load_bank(home:String) -> void:
    for key in ["switch","fire","step","lift","impact","blade","cell","hatch"]:
        var audio=AudioStreamWAV.new()
        audio.mix_rate=24000
        audio.stereo=false
        audio.format=AudioStreamWAV.FORMAT_16_BITS
        audio.data=FileAccess.get_file_as_bytes(home.path_join("Content/FlightDeck/Effects/"+key+".pcm"))
        if audio.data.size()>0:clips[key]=audio

func one_shot(key:String,strength:float) -> void:
    if muted or not clips.has(key) or get_child_count()>10:return
    var voice=AudioStreamPlayer.new()
    voice.stream=clips[key]
    voice.volume_db=linear_to_db(strength)
    add_child(voice)
    voice.finished.connect(voice.queue_free)
    voice.play()

func observe(s:Dictionary,plan:Dictionary) -> void:
    var token=s.get("menu",{}).get("token",0)
    var xy=Vector2(s.feet.x,s.feet.y)
    var ride=s.pod or s.car>=0 and absf(s.feet.z-plan.stops[int(s.level)]-1)>.25
    var battle=s.get("battle",{})
    if menu_token>=0 and menu_token!=token:one_shot("switch",.29)
    if ride!=travelling:one_shot("lift",.42)
    if not s.moving or ride or menu_token<0 or battle.get("driving",false):position=xy
    if position.distance_to(xy)>49.6:
        position=xy
        one_shot("step",.29)
    if battle.get("fx",0)>0 and battle.fx!=last_fx:
        match battle.feedback:
            "Fire":one_shot("blade" if battle.weapon==4 else "fire",.51)
            "Reload":one_shot("cell",.40)
            "Hurt","Hit","Critical","Kill":one_shot("impact",.40)
    for i in openings.size():
        if openings[i] in [0.0,100.0] and openings[i]!=s.openings[i]:
            var gate=plan.gates[i]
            if plan.cells[int(gate.a)].level==s.level and xy.distance_to(Vector2(gate.x,gate.y))<294:
                one_shot("hatch",.44)
                break
    last_fx=battle.get("fx",0)
    menu_token=token
    travelling=ride
    openings=s.openings
