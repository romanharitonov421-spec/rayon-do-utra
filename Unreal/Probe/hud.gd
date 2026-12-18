extends Control

const BG = Color("071420ef")
const PANEL = Color("0d202fee")
const TILE = Color("193a4c")
const TEXT = Color("edf7ff")
const SUB = Color("a8c4d5")
const MINT = Color("71ecdc")
const GOLD = Color("ffbc67")
const RED = Color("fc7566")

var client
var world
var message=""
var minimal=false
var help=false
var chart=false
var level=1
var offset_idx=0
var zoom=1.
var panel:PanelContainer
var input:LineEdit
var hit_boxes=[]
var f:Font

func _ready() -> void:
    f=ThemeDB.fallback_font
    mouse_filter=Control.MOUSE_FILTER_PASS
    resized.connect(relayout)

func relayout() -> void:
    if is_instance_valid(panel):
        panel.position=Vector2(size.x-528,36)
        panel.size=Vector2(490,size.y-72)

func dismiss() -> void:
    if is_instance_valid(panel):panel.queue_free()
    panel=null
    input=null

func style(color:Color,margin:int=0) -> StyleBoxFlat:
    var box=StyleBoxFlat.new()
    box.bg_color=color
    box.content_margin_left=margin
    box.content_margin_right=margin
    box.content_margin_top=margin
    box.content_margin_bottom=margin
    return box

func line(parent:Control,value:String,px:int,color:Color) -> void:
    var label=Label.new()
    label.text=value
    label.add_theme_font_size_override("font_size",px)
    label.add_theme_color_override("font_color",color)
    label.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
    label.size_flags_horizontal=Control.SIZE_EXPAND_FILL
    parent.add_child(label)

func button(parent:Control,value:String,index:int,token:int) -> void:
    var item=Button.new()
    item.text=value
    item.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
    item.alignment=HORIZONTAL_ALIGNMENT_LEFT if index>=0 else HORIZONTAL_ALIGNMENT_CENTER
    item.custom_minimum_size.y=45
    item.add_theme_font_size_override("font_size",17)
    item.add_theme_stylebox_override("normal",style(Color("245967") if index==0 else TILE,10))
    item.add_theme_stylebox_override("hover",style(Color("286a78"),10))
    item.add_theme_stylebox_override("pressed",style(Color("2e5166"),10))
    item.pressed.connect(func():
        if index==-1:client.order("close")
        else:client.order("click",index,input.text.strip_edges() if input else "",token))
    parent.add_child(item)

func show_page(menu:Dictionary) -> void:
    dismiss()
    if menu.is_empty():return
    panel=PanelContainer.new()
    panel.add_theme_stylebox_override("panel",style(BG,26))
    add_child(panel)
    relayout()
    panel.minimum_size_changed.connect(relayout, CONNECT_DEFERRED)
    var stack=VBoxContainer.new()
    stack.add_theme_constant_override("separation",13)
    panel.add_child(stack)
    line(stack,"ФЕНИКС     /     88-Й КОРПУС",15,MINT)
    line(stack,menu.title,26,TEXT)
    var scroll=ScrollContainer.new()
    scroll.vertical_scroll_mode=ScrollContainer.SCROLL_MODE_AUTO
    scroll.horizontal_scroll_mode=ScrollContainer.SCROLL_MODE_DISABLED
    scroll.size_flags_vertical=Control.SIZE_EXPAND_FILL
    stack.add_child(scroll)
    var inner=VBoxContainer.new()
    inner.size_flags_horizontal=Control.SIZE_EXPAND_FILL
    inner.add_theme_constant_override("separation",9)
    scroll.add_child(inner)
    if menu.get("info","")!="":line(inner,menu.info.strip_edges(),17,SUB)
    if menu.get("input","")!="":
        line(inner,menu.input,15,GOLD)
        input=LineEdit.new()
        input.placeholder_text=menu.input
        input.max_length=80
        input.custom_minimum_size.y=44
        input.add_theme_font_size_override("font_size",19)
        inner.add_child(input)
    for i in menu.actions.size():
        button(inner,menu.actions[i],i,int(menu.token))
    if client.frame.id>0:button(stack,"ЗАКРЫТЬ    /    TAB",-1,int(menu.token))
    relayout()

func rect(x:float,y:float,w:float,h:float,color:Color=PANEL) -> void:
    draw_rect(Rect2(x,y,w,h),color)

func caption(s:String,x:float,y:float,px:int=17,c:Color=TEXT,limit:float=0,center:bool=false) -> void:
    if s=="":return
    var width=f.get_string_size(s,HORIZONTAL_ALIGNMENT_LEFT,-1,px).x
    if limit>1 and width>limit:
        px=maxi(10,int(px*limit/width))
        width=minf(limit,f.get_string_size(s,HORIZONTAL_ALIGNMENT_LEFT,-1,px).x)
    draw_string(f,Vector2(x-(width*.5 if center else 0),y+px),s,HORIZONTAL_ALIGNMENT_LEFT,limit if limit else -1,px,c)

func meter(x:float,y:float,w:float,portion:float,color:Color) ->void:
    rect(x,y,w,5,TILE)
    rect(x,y,w*clampf(portion,0,1),5,color)

func _draw() -> void:
    var w=size.x
    var h=size.y
    if message!="" or client.frame.is_empty():
        rect(0,0,w,h,BG)
        caption("ФЕНИКС   /   88-Й КОРПУС",w*.5,h*.5-70,30,MINT,600,true)
        caption(message,w*.5,h*.5,20,TEXT,w-80,true)
        return
    var s=client.frame
    var info=s.status
    var route=s.get("course",{})
    if chart:
        navigation(s)
    elif not panel and not minimal:
        var width=(w-948)*.5
        rect(w*.5-2,h*.5-2,4,4,TEXT)
        render_labels(s)
        if s.has("battle"):
            combat(s.battle)
        else:
            rect(25,25,382,95)
            rect(25,25,4,95,MINT)
            caption("88  /  ВЕНАТОР       •       ПАЛУБА  %02d"%(s.level+1),44,34,14,MINT)
            caption(info.place,44,54,24,TEXT,350)
            caption(info.status,44,88,15,SUB,350)
            rect(w-409,25,384,100)
            caption("МАРШРУТ    /    M",w-391,34,14,GOLD)
            caption(route.get("title",""),w-391,56,22,TEXT,350)
            caption(route.get("hint",""),w-391,88,17,RED if route.get("blocked",false) else MINT,350)
            var steps=route.get("path",[])
            if steps and steps[0].level==s.level:
                var d=Vector2(steps[0].at.x-s.feet.x,steps[0].at.y-s.feet.y)
                var v=Vector2.UP.rotated(deg_to_rad(world.yaw)-d.angle())
                var mid=Vector2(w*.5,58)
                rect(mid.x-53,25,106,82)
                for side in [-1,1]:
                    draw_line(mid+v*15,mid-v*10+v.orthogonal()*side*11,MINT,3,true)
                caption("%.1f м"%(d.length()*.025),mid.x,77,16,TEXT,90,true)
            if s.signal>=0:
                rect(25,132,235,49)
                caption("Сигнал  %d%%"%s.signal,42,138,16,MINT)
                meter(42,169,200,s.signal/100.,MINT)
            rect(25,h-130,425,99)
            caption(s.rank+"   /   "+info.job,42,h-118,17,TEXT,381)
            caption("%s       %d XP       %d кр."%[s.get("serviceNumber",str(int(s.id))),s.xp,s.credits],42,h-89,16,GOLD)
            caption(info.alert,42,h-62,15,SUB,380)
            rect(w-408,h-108,383,77)
            caption("F2  Дело      F3  Задания     F4  Снабжение",w-390,h-96,16,TEXT,347)
            caption("U  Камера       M  Карта       H  Помощь",w-390,h-66,16,SUB,344)
        rect(w*.5-width,h-98,width*2,67)
        caption(info.text,w*.5,h-90,18,MINT,width*2-18,true)
        caption(info.task,w*.5,h-59,15,TEXT,width*2-18,true)
        if help:controls()
    if s.notice!="" and not minimal and not chart:
        var x=w*.29 if panel else w*.5
        var y=h-100 if panel else 141
        rect(x-310,y,620,47)
        caption(s.notice,x,y+11,18,GOLD,580,true)
    rect(25,h-25,356,23,BG)
    caption("ПРОВЕРКА ПАЛУБ    •    GODOT 4    /    СЕРВЕР PHX",36,h-23,12,SUB,331)

func render_labels(s:Dictionary) -> void:
    if s.cell<0:return
    var c=world.plan.cells[int(s.cell)]
    for item in s.things+s.people:
        var title=item.get("caption",item.get("name",""))
        if title=="" or item.get("id",-100)==s.id:continue
        if absf(item.at.x-c.x)>c.width/2 or absf(item.at.y-c.y)>c.depth/2:continue
        var is_bot=item.get("model","").begins_with("bot")
        var pos=world.at(item.at)+Vector3.UP*(2.08 if item.has("name") else (1.01 if is_bot else .3 if item.get("model","")=="lamp" else 1.37))
        if world.camera.is_position_behind(pos) or world.camera.position.distance_to(pos)>15:continue
        var screen=world.camera.unproject_position(pos)
        if screen.y<120 or screen.y>size.y-135:continue
        var width=clampf(title.length()*9+24,80,265)
        rect(screen.x-width*.5,screen.y-4,width,27)
        caption(title,screen.x,screen.y,15,RED if is_bot else MINT,width-12,true)

func combat(b:Dictionary) -> void:
    var h=size.y
    var w=size.x
    rect(25,25,380,97)
    caption("ШЛЮЗ  06   /   ВОЛНА %d     %d с"%[b.wave,b.seconds],43,35,17,MINT)
    caption(b.stage,43,65,21,TEXT,330)
    meter(43,103,335,b.core/maxf(1,b.maxCore),MINT)
    rect(25,h-143,380,112)
    caption("HP  %d      ЩИТ  %d      БРОНЯ  %d"%[b.health,b.shield,b.armor],42,h-132,20,TEXT,346)
    meter(42,h-99,335,b.health/100.,MINT)
    caption(b.injury,42,h-89,16,SUB,330)
    caption("Z  Аптечки   %d       Q  ЭМИ   %.0f с"%[b.kits,b.pulse],42,h-60,16,GOLD)
    rect(w-405,h-143,380,112)
    caption(b.gun,w-386,h-133,21,MINT)
    var stats="Корпус %d"%b.hull if b.driving else "%d    /    %d"%[b.ammo,b.reserve]
    if b.reload>0:stats="Батарея   %.1f"%b.reload
    if b.lock>0:stats="Перегрев   %.1f"%b.lock
    caption(stats,w-386,h-103,25,TEXT)
    meter(w-386,h-68,337,b.heat*.01,GOLD)
    caption("Цели   %d      Урон   %d"%[b.kills,b.hits],w-386,h-58,15,SUB)
    if b.progress>0:meter(w*.5-115,h*.5+30,230,b.progress,MINT)
    if b.feedback in ["Hit","Critical","Kill"]:
        for i in [-1,1]:
            for j in [-1,1]:draw_line(size*.5+Vector2(i,j)*7,size*.5+Vector2(i,j)*15,RED,2)

func controls() -> void:
    var start=size*.5-Vector2(314,208)
    rect(start.x,start.y,628,416,BG)
    var lines=["ПАМЯТКА СМЕНЫ   /   H","WASD   Ходьба        Мышь   Обзор        Shift   Бег",
    "E   Дверь, терминал, лифт вверх        Shift + E   Вниз","M   Карта       G   Цели       F6   Проводник",
    "U   Камера       I   Инверсия       F8   Интерфейс","F1   Взвод       F2   Дело       F3   Задачи      F4   Склад",
    "Y   Рация       R   Освободить руки       Tab   Закрыть","B   Арсенал       N   Дроид       F   Техника       1–3   Оружие",
    "ЛКМ   Атака       ПКМ   Прицел       R   Батарея       Ctrl   Ниже","Q   ЭМИ       Z   Аптечка       Пробел   Рывок JET",
    "V   Звук       F9   Снимок экрана       Esc   Выход"]
    for i in lines.size():caption(lines[i],start.x+30,start.y+21+i*34,18,MINT if i==0 else TEXT,562)

func chart_key(key:Key) -> void:
    match key:
        KEY_UP:offset_idx=maxi(offset_idx-1,0)
        KEY_DOWN:offset_idx=mini(offset_idx+1,maxi(0,client.frame.goals.size()-12))
        KEY_PAGEUP,KEY_RIGHT:level=mini(5,level+1)
        KEY_PAGEDOWN,KEY_LEFT:level=maxi(0,level-1)
        KEY_HOME:
            level=int(client.frame.level)
            zoom=1.
        KEY_EQUAL,KEY_KP_ADD:zoom=minf(3.3,zoom*1.35)
        KEY_MINUS,KEY_KP_SUBTRACT:zoom=maxf(1,zoom/1.35)

func _gui_input(event:InputEvent) -> void:
    if not chart or not event is InputEventMouseButton or not event.pressed:return
    if event.button_index==MOUSE_BUTTON_WHEEL_UP:chart_key(KEY_UP)
    if event.button_index==MOUSE_BUTTON_WHEEL_DOWN:chart_key(KEY_DOWN)
    if event.button_index!=MOUSE_BUTTON_LEFT:return
    for target in hit_boxes:
        if target.box.has_point(event.position):
            level=target.level
            zoom=1.
            if target.key!="":client.order("goal",0,target.key)
            return

func navigation(s:Dictionary) -> void:
    hit_boxes.clear()
    var plan=world.plan
    var w=size.x
    var h=size.y
    var area=Rect2(37,143,w-449,h-260)
    var bar=w-385
    var cell_list=plan.cells.filter(func(c):return c.level==level)
    rect(0,0,w,h,BG)
    caption("ВЕНАТОР     /     НАВИГАЦИЯ",38,24,24)
    caption("M  закрыть    PgUp / PgDn   палубы     + / –   масштаб     Home   ко мне",w-686,34,16,SUB,652)
    var slot=(w-76)/6
    for i in 6:
        var x=38+i*slot
        rect(x,75,slot-4,46,TILE if level==i else PANEL)
        if i==s.level:rect(x,75,slot-4,3,MINT)
        caption(plan.levels[i],x+12,87,18,TEXT if i==level else SUB,slot-24)
        hit_boxes.append({"box":Rect2(x,75,slot-4,46),"level":i,"key":""})
    var extent=Rect2()
    for c in cell_list:
        var r=Rect2(c.x-c.width*.5,-c.y-c.depth*.5,c.width,c.depth)
        extent=extent.merge(r)
    var k=minf((area.size.x-30)/extent.size.x,(area.size.y-18)/extent.size.y)*zoom
    var center=extent.get_center()
    if zoom>1 and s.level==level:center=Vector2(s.feet.x,-s.feet.y)
    var plot=func(v):return (Vector2(v.x,-v.y)-center)*k+area.get_center()
    draw_rect(area,PANEL)
    for x in range(int(area.position.x),int(area.end.x),33):
        draw_line(Vector2(x,area.position.y),Vector2(x,area.end.y),Color("183344"))
    for y in range(int(area.position.y),int(area.end.y),33):
        draw_line(Vector2(area.position.x,y),Vector2(area.end.x,y),Color("183344"))
    for cell in cell_list:
        var span=Vector2(cell.width,cell.depth)*k
        var piece=Rect2(plot.call(cell)-span*.5,span).intersection(area).grow(-2)
        if not piece.has_area():continue
        var locked=(cell.room>0 and (int(s.access)&(1<<int(cell.room)))==0) or (level>=4 and (int(s.access)&64)==0)
        var lift=cell.lift>=0 or cell.shuttle>=0
        var base=Color("4e2631") if locked else (Color("634324") if lift else (Color("15505b") if cell.room>0 else TILE))
        draw_rect(piece,base)
        if piece.size.x>28 and piece.size.y>17:
            caption(cell.title,piece.get_center().x,piece.get_center().y-12,16,RED if locked else (GOLD if lift else TEXT),piece.size.x-8,true)
        for goal in s.goals:
            if goal.cell==cell.id:
                hit_boxes.append({"box":piece,"level":level,"key":goal.key})
                break
    for gate in plan.gates:
        if plan.cells[int(gate.a)].level!=level:continue
        var v=plot.call(gate)
        if area.has_point(v):rect(v.x-3,v.y-3,6,6,MINT if s.openings[int(gate.id)]>96 else SUB)
    var path=s.course.path
    var last=plot.call(s.feet) if s.level==level else Vector2.ZERO
    for step in path:
        if step.level!=level:
            last=Vector2.ZERO
            continue
        var spot=plot.call(step.at)
        if area.has_point(spot):
            if area.has_point(last):draw_line(last,spot,MINT,2.4,true)
            rect(spot.x-4,spot.y-4,8,8,GOLD)
        last=spot
    if level==s.level:
        var v=plot.call(s.feet)
        rect(v.x-6,v.y-6,12,12,TEXT)
        draw_line(v,v+Vector2.RIGHT.rotated(-deg_to_rad(world.yaw))*18,GOLD,4,true)
    rect(bar,143,347,h-260)
    caption("ЦЕЛЬ    /    КОЛЕСО ИЛИ ↑ ↓",bar+15,153,16,MINT)
    offset_idx=clampi(offset_idx,0,maxi(0,s.goals.size()-12))
    var step_h=(h-316)/12
    for i in mini(12,s.goals.size()-offset_idx):
        var point=s.goals[offset_idx+i]
        var y=187+i*step_h
        var dest=int(plan.cells[int(point.cell)].level)
        if point.key==s.course.key:rect(bar+8,y,329,step_h-3,TILE)
        caption("%02d"%(dest+1),bar+15,y+6,16,SUB)
        caption(point.name,bar+50,y+5,16,RED if not point.access else (GOLD if point.job else TEXT),276)
        hit_boxes.append({"box":Rect2(bar+8,y,329,step_h-3),"level":dest,"key":point.key})
    caption(s.course.title+"   /   "+s.course.hint,38,h-98,21,RED if s.course.blocked else MINT,w-80)
    caption("Белый маркер — вы       Бирюза — путь       Оранжевый — лифт или цель       Красный — нет допуска",38,h-62,16,SUB,w-78)
