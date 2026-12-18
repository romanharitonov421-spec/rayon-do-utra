extends CanvasLayer
signal selected(action:String)
var title:Label
var status:Label
var instruction:Label
var bar:VBoxContainer
var buttons:Dictionary={}
var deck:=false

func text_at(font_size:int,tint:Color):
    var label=Label.new()
    label.add_theme_font_size_override("font_size",font_size)
    label.add_theme_color_override("font_color",tint)
    label.add_theme_color_override("font_shadow_color",Color(0,0,0,.68))
    label.add_theme_constant_override("shadow_offset_x",0)
    label.add_theme_constant_override("shadow_offset_y",2)
    label.add_theme_constant_override("shadow_outline_size",4)
    add_child(label)
    return label

func button_style(bg:Color,line:Color):
    var panel=StyleBoxFlat.new()
    panel.bg_color=bg
    panel.border_width_bottom=2
    panel.border_color=line
    panel.content_margin_left=15
    panel.content_margin_right=15
    panel.content_margin_top=10
    panel.content_margin_bottom=10
    return panel

func button(action:String,caption:String):
    var b=Button.new()
    b.text=caption
    b.focus_mode=Control.FOCUS_NONE
    b.alignment=HORIZONTAL_ALIGNMENT_LEFT
    b.mouse_default_cursor_shape=Control.CURSOR_POINTING_HAND
    b.add_theme_stylebox_override("normal",button_style(Color("#12222bd9"),Color("#7fa8b350")))
    b.add_theme_stylebox_override("hover",button_style(Color("#294852"),Color("#e4b66e")))
    b.add_theme_stylebox_override("pressed",button_style(Color("#225059"),Color("#6fecd8")))
    b.add_theme_font_size_override("font_size",16)
    b.add_theme_color_override("font_color",Color("#e4edef"))
    b.add_theme_color_override("font_hover_color",Color.WHITE)
    b.add_theme_color_override("font_pressed_color",Color.WHITE)
    b.toggle_mode=true
    b.pressed.connect(func():selected.emit(action))
    bar.add_child(b)
    buttons[action]=b

func _ready():
    title=text_at(22,Color("#f5fbfb"))
    status=text_at(19,Color("#93eee4"))
    instruction=text_at(15,Color("#d3e2e8"))
    bar=VBoxContainer.new()
    add_child(bar)
    bar.add_theme_constant_override("separation",4)
    button("0","1   В полный рост")
    button("1","2   Броня")
    button("2","3   Шлем")
    button("3","4   Со спины")
    button("motion","Пробел   Движение")
    button("deck","Tab    На палубу")
    button("use","E   Взаимодействие")
    button("reset","R   Сначала")
    get_viewport().size_changed.connect(relayout)
    relayout()

func relayout():
    var size=get_viewport().get_visible_rect().size
    var x=clampf(size.x*.037,24,80)
    title.position=Vector2(x,26)
    status.position=Vector2(x,60)
    instruction.position=Vector2(x,size.y-45)
    bar.position=Vector2(x,size.y-220 if deck else clampf(size.y*.25,116,260))
    for b in buttons.values():
        b.add_theme_font_size_override("font_size",14 if size.x<1180 else 16)

func refresh(on_deck:bool,view:int,clip:String,detail:String,low:bool):
    deck=on_deck
    title.text="Ф Е Н И К С     /     88"
    var anim_title={"Stand":"Стойка","Walk":"Ходьба","Scan":"Проверка терминала"}
    status.text=detail if deck else "Полевая броня    ·    "+anim_title.get(clip,"")
    var gesture="WASD    Ходьба     /     ЛКМ    Камера" if deck else "ЛКМ    Поворот     /     ПКМ    Высота"
    instruction.text=gesture+"     /     Колесо    Масштаб     /     H    Интерфейс     /     F8    "+("Качество" if low else "Экономный режим")+"     /     Esc    "+("В студию" if deck else "Выход")
    if deck:bar.position.y=get_viewport().get_visible_rect().size.y-220
    else:bar.position.y=clampf(get_viewport().get_visible_rect().size.y*.25,116,260)
    for action in buttons:
        var b:Button=buttons[action]
        b.visible=action=="deck" or deck==(action=="use" or action=="reset")
        b.set_pressed_no_signal(action==str(view) and not deck)
    buttons["deck"].text="Tab    В студию" if deck else "Tab    На палубу"
    buttons["motion"].text="Пробел    "+("Ходьба" if clip=="Stand" else "Терминал" if clip=="Walk" else "Стойка")
