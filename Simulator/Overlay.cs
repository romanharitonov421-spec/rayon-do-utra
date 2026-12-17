using System.Runtime.InteropServices;
using Rayon;

sealed partial class Overlay : IDisposable
{
    const string Cairo="libcairo.so.2";
    [DllImport(Cairo)] static extern IntPtr cairo_image_surface_create_for_data(IntPtr data,int format,int width,int height,int stride);
    [DllImport(Cairo)] static extern IntPtr cairo_create(IntPtr surface);
    [DllImport(Cairo)] static extern void cairo_set_source_rgba(IntPtr c,double r,double g,double b,double a);
    [DllImport(Cairo)] static extern void cairo_rectangle(IntPtr c,double x,double y,double w,double h);
    [DllImport(Cairo)] static extern void cairo_fill(IntPtr c);
    [DllImport(Cairo)] static extern void cairo_select_font_face(IntPtr c,string face,int slant,int weight);
    [DllImport(Cairo)] static extern void cairo_set_font_size(IntPtr c,double size);
    [DllImport(Cairo)] static extern void cairo_move_to(IntPtr c,double x,double y);
    [DllImport(Cairo)] static extern void cairo_show_text(IntPtr c,string text);
    [DllImport(Cairo)] static extern void cairo_scale(IntPtr c,double x,double y);
    [DllImport(Cairo)] static extern int cairo_surface_write_to_png(IntPtr s,string name);
    [DllImport(Cairo)] static extern void cairo_surface_flush(IntPtr s);
    [DllImport(Cairo)] static extern void cairo_surface_mark_dirty(IntPtr s);
    [DllImport(Cairo)] static extern void cairo_surface_destroy(IntPtr s);
    [DllImport(Cairo)] static extern void cairo_destroy(IntPtr c);
    readonly IntPtr surface,ctx;
    readonly GCHandle pin;
    readonly Viewport view;
    public IntPtr Pixels=>pin.AddrOfPinnedObject();
    public Overlay(Viewport v)
    {
        view=v;
        pin=GCHandle.Alloc(v.Image,GCHandleType.Pinned);
        surface=cairo_image_surface_create_for_data(Pixels,1,v.Width,v.Height,4*v.Width);
        ctx=cairo_create(surface);
        cairo_scale(ctx,v.Width/1024.0,v.Height/576.0);
    }
    public void Save(string file)
    {
        if(cairo_surface_write_to_png(surface,file)!=0)throw new IOException(file);
    }
    const int Dark=0x091423,Light=0xf1f6ff,Teal=0x61f5df,Gray=0xb3c6de,
        Orange=0xffbd62,Red=0xff6a69,Blue=0x6bbcff;
    void Ink(int c,double opacity=1)=>cairo_set_source_rgba(ctx,(c>>16)/255d,(c>>8&255)/255d,(c&255)/255d,opacity);
    void Rect(double x,double y,double w,double h,int c,double alpha=1)
    {
        Ink(c,alpha);
        cairo_rectangle(ctx,x,y,w,h);
        cairo_fill(ctx);
    }
    void Text(double x,double y,string msg,int c=Light,double size=14,bool bold=false)
    {
        cairo_select_font_face(ctx,"DejaVu Sans",0,bold?1:0);
        cairo_set_font_size(ctx,size);
        cairo_move_to(ctx,x,y);
        Ink(c);
        cairo_show_text(ctx,msg);
    }
    void Bar(int x,int y,int w,int value,int max,int color)
    {
        Rect(x,y,w,5,0x364963);
        Rect(x,y,w*Math.Clamp((double)value/max,0,1),5,color);
    }
    public void Fitting(Soldier s,int group)
    {
        cairo_surface_mark_dirty(surface);
        var o=s.Look;
        int accent=Convert.ToInt32(Outfit.Colors[o.Paint].Substring(1),16);
        Rect(0,0,490,576,Dark,.98);
        Rect(36,36,36,4,accent);
        Text(36,68,"88-Й КОРПУС    /    ФЕНИКС",accent,14,true);
        Text(36,113,"Примерочная",Light,32,true);
        Text(36,143,s.Tag()+"     /     "+Armory.Rigs[s.Rig].Name,Gray,14);
        for(int i=0;i<5;i++)
        {
            int y=176+i*53;
            Rect(36,y,416,46,group==i?0x244562:0x12263a);
            if(group==i)Rect(36,y,4,46,accent);
            Text(52,y+29,Outfit.Groups[i],Gray,15);
            Text(210,y+29,Outfit.Parts[i][o.Value(i)],Light,16,true);
            if(group==i)Text(410,y+29,"‹  ›",accent,19,true);
        }
        for(int i=0;i<5;i++)
        {
            int x=39+i*34;
            if(i==o.Paint)Rect(x-3,448,30,17,Light);
            Rect(x,451,24,11,Convert.ToInt32(Outfit.Colors[i].Substring(1),16));
        }
        Text(36,505,"↑ ↓   Раздел      ← →   Деталь      A / D   Поворот",Gray,14);
        Text(36,540,"C    /    Вернуться в тир",accent,15,true);
        Text(844,54,"МОДЕЛЬ   0"+(o.Model+1),Light,13,true);
        cairo_surface_flush(surface);
    }
    public void Paint(Player p,Defense b,CombatFrame frame,Scanner map,bool help,bool mods,string message,bool hit,bool hurt)
    {
        cairo_surface_mark_dirty(surface);
        var f=p.Body;
        var rig=Armory.Rigs[p.Record.Rig];
        if(hurt)
        {
            Rect(0,0,1024,576,Red,.09);
            Rect(0,0,1024,5,Red);
        }
        Span<(double x,double y)> plates=stackalloc (double,double)[20];
        int used=0;
        foreach(var drone in frame.Drones)
        {
            var top=new Point3(drone.At.Flat(),drone.At.Z+Raider.Types[(int)drone.Type].Radius+14);
            if(!view.Screen(top,out var pt)||!Deck.Sight(new(p.Pos,f.Eye),drone.At))continue;
            double x=pt.X*1024/view.Width,y=pt.Y*576/view.Height;
            for(int n=0;n<used;n++)
                if(Math.Abs(plates[n].x-x)<76 && Math.Abs(plates[n].y-y)<29)
                {y=plates[n].y-31;n=-1;}
            if(y<115||x<40||x>984||x>815&&y<265||used==plates.Length)continue;
            plates[used++]=(x,y);
            int color=drone.Stunned?Teal:drone.Charge>0?Red:Orange;
            Rect(x-37,y-19,74,19,Dark,.9);
            Text(x-32,y-5,Raider.Types[(int)drone.Type].Name,color,11,true);
            Bar((int)x-37,(int)y,74,drone.Life,100,color);
            if(drone.Shield>0)Rect(x-37,y-21,74,2,Blue);
        }
        Rect(22,20,277,76,Dark,.94);
        Rect(22,20,4,76,Teal);
        Text(40,42,"88    /    НУЛЕВОЙ ШЛЮЗ",Teal,12,true);
        Text(40,66,b.Stage==Phase.Assault?$"Волна  {b.Wave} / 3     •     целей  {b.Enemies.Count}":b.Status,Light,17,true);
        Bar(40,78,155,b.Core,b.Capacity,b.Core>125?Teal:Red);
        Text(205,85,$"{b.Core} / {b.Capacity}",Gray,12);
        Rect(781,20,221,56,Dark,.94);
        Text(796,41,"ЛОКАЛЬНЫЙ ТИР   /   0.9.1",Orange,11,true);
        Text(796,62,$"Целей {f.Kills}   •   Урон {f.Damage}",Light,14,true);
        if(!help && !mods)
        {
            Rect(859,89,143,156,Dark,.9);
            Rect(932,96,1,119,0x325266);
            Rect(873,155,119,1,0x325266);
            Rect(903,125,60,60,0x22344A,.66);
            Text(927,160,"▲",Light,11);
            foreach(var dot in map.Blips)
                Rect(930+dot.X*59,153+dot.Y*59,5,dot.Elevated?8:5,dot.Friendly?Teal:Orange);
            Text(876,231,map.Bearing,Teal,12,true);
        }
        if(frame.Stage!=Phase.Practice)
        {
            Rect(470,22,84,32,Dark,.9);
            Text(485,44,$"{frame.Seconds/60:00}:{frame.Seconds%60:00}",Light,17,true);
        }
        Rect(22,466,249,88,Dark,.94);
        Text(38,489,rig.Name+"    /    "+(f.Recovery?"+1 возврат":"без резерва"),Teal,12,true);
        Text(38,512,$"ОЗ {f.Health}    Броня {f.Plates}    Щит {(int)f.Shield}",Light,13,true);
        Bar(38,521,214,f.Health,100,Teal);
        Bar(38,530,214,f.Plates,f.MaxPlates,Light);
        Bar(38,539,214,(int)f.Shield,rig.Shield,Blue);
        Rect(771,466,231,88,Dark,.94);
        var heat=f.Mounted?b.Craft.Heat:f.Heat;
        Text(787,489,f.Mounted?"Вихрь    /    Корпус":f.Gun.Name+"    /    "+(f.PulseAt<=b.Clock?"ЭМИ готов":$"ЭМИ {f.PulseAt-b.Clock:0} с"),Orange,13,true);
        Text(787,521,f.Mounted?$"{b.Craft.Hull} / {Skiff.MaxHull}":f.Weapon==Armory.Blade?(f.Focus?"Блок":"Удар"):$"{f.Ammo:00}  /  "+(f.Weapon==Armory.Pistol?"∞":f.Reserve),Light,24,true);
        Text(932,520,$"{heat:0}%",Orange,14);
        Bar(787,534,199,(int)heat,100,Orange);
        if(b.Stage==Phase.Practice&&!help&&!mods)
        {
            Rect(318,20,395,34,Dark,.94);
            Text(333,42,"Искра   /   "+Terminal.Course(p.Record.Iskra),Teal,12,true);
        }
        var injury=f.Injury.Summary();
        if(injury.Length>0 && !help)
        {
            Rect(22,411,313,49,Dark,.9);
            Text(38,431,injury,Red,12,true);
            Text(38,450,"Z   /   Медпакеты   "+f.Kits,Light,12,true);
        }
        int cross=hit?Orange:Light;
        for(int i=-1;i<=1;i+=2)
        {
            Rect(511,287+10*i-3,2,8,cross);Rect(511+10*i-3,287,8,2,cross);
        }
        Rect(511,287,2,2,cross);
        string hint=message;
        if(hint.Length==0)hint=b.Stage==Phase.Practice?"Enter   Оборона     G   Оружие     V   Броня":"1–3   Оружие     Q   ЭМИ     H   Помощь";
        if(f.ReloadUntil>b.Clock)hint="Зарядка батареи";
        if(f.LockedUntil>b.Clock&&f.Weapon!=Armory.Blade)hint="Перегрев • охлаждение";
        if(b.SupportTarget(p)!=0)hint="Удерживай E   /   "+(b.SupportTarget(p)==-1?
            f.SupplyAt<=b.Clock?"Пополнение":$"Пауза {f.SupplyAt-b.Clock:0} с":"Ремонт реактора");
        if(f.Mounted)hint=b.Craft.LockedUntil>b.Clock?"Перегрев пушек":"ЛКМ   Огонь     Shift   Форсаж     F   Выход";
        else if(b.Craft.Hull>0&&b.Craft.Near(p.Pos)&&hint.Length>0&&message.Length==0&&f.ReloadUntil==0&&b.SupportTarget(p)==0)
            hint=b.Stage==Phase.Practice?"F   Вихрь     N   Дроид     C   Модель     H   Клавиши":"F   Вихрь     Q   ЭМИ     H   Клавиши";
        if(hint.Length>60)hint=hint.Substring(0,59)+"…";
        if(!f.Alive)hint="Ранение   /   ждите возвращения";
        if(b.Finished)hint=b.Status+"    /    Enter в тир";
        Rect(288,514,469,40,Dark,.93);Text(302,539,hint,Light,hint.Length>56?11:13,true);
        if(f.Progress>0)Bar(314,509,396,(int)(100*f.Progress),100,Teal);
        if(mods)
        {
            Rect(22,109,410,336,Dark,.98);
            Text(42,142,"ШКВАЛ    /    ОСНАЩЕНИЕ",Teal,17,true);
            for(int i=0;i<4;i++)
            {
                bool on=((int)p.Record.Attachments&(1<<i))!=0;
                int y=180+i*57;
                Text(43,y,(i+1)+"    "+Armory.Modules[i],Light,15,true);
                Text(351,y,on?"ВКЛ":"ВЫКЛ",on?Teal:Orange,13,true);
                Text(73,y+21,Armory.Tradeoffs[i],Gray,13);
            }
            Text(42,420,"1–4   Сменить модуль     M   Вернуться",Orange,14,true);
        }
        if(help)
        {
            Rect(277,103,470,380,Dark,.97);
            Text(302,142,"ПАМЯТКА   /   БОЙ НА ПАЛУБЕ",Teal,17,true);
            string[] lines=[
                "WASD    Ход     Shift    Бег     Ctrl    Присесть",
                "ЛКМ    Огонь или удар     ПКМ    Прицел или блок",
                "1    Основное     2    Бластер     3    Клинок",
                "R   Перезарядка    Q   ЭМИ    Z   Медпакет",
                "E    Держи у реактора или бирюзовой станции",
                "В тире    G    Оружие     V    Броня     Enter    Бой",
                "C   Примерочная     M   Модули «Шквала»",
                "N   Дроид     F   Занять или покинуть «Вихрь»",
                "U   Камера      X / Shift + X   Дальность радара",
                "F1   Штаб и допуски     Пробел   Рывок JET",
                "H    Закрыть памятку      Esc    Выход"];
            for(int i=0;i<lines.Length;i++)Text(302,175+i*29,lines[i],i>=8?Orange:Light,14);
        }
        cairo_surface_flush(surface);
    }
    public void Dispose(){cairo_destroy(ctx);cairo_surface_destroy(surface);pin.Free();}
}
