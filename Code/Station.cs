using System;
using System.Collections.Generic;
using System.Linq;

namespace Rayon;

public readonly record struct P(float X,float Y)
{
    public static P operator +(P a,P b)=>new(a.X+b.X,a.Y+b.Y);
    public static P operator -(P a,P b)=>new(a.X-b.X,a.Y-b.Y);
    public static P operator *(P a,float n)=>new(a.X*n,a.Y*n);
    public float Length()=>MathF.Sqrt(X*X+Y*Y);
    public float Distance(P b)=>(this-b).Length();
    public P Unit()=>this*(1/Math.Max(1,Length()));
    public P Towards(P b,float step)=>this+(b-this).Unit()*Math.Min(step,Distance(b));
    public static P Heading(float degrees)=>new(MathF.Cos(degrees*MathF.PI/180),MathF.Sin(degrees*MathF.PI/180));
}

public sealed record Part(P At,float Z,float W,float D,float H,string Color,bool Solid=false);
public sealed record Port(string Key,P At,string Name,int Id=0,string Shape="console");
public static class Station
{
    public static readonly string[] Rooms=["Галерея","Ангар","Академия","Медблок","Инженерный отсек","Склад","Командный центр","Казармы","Полигон","Каюта 01","Каюта 02","Каюта 03","Каюта 04","Нулевой шлюз"];
    public static readonly string[] Functions=["","Транспорт · Shift к штабу","Профессии и экзамены","Подготовить медкомплект","Резервное питание","Выдача по заявке","Приоритет","Точка появления · Shift взводы","Калибровка"];
    public static readonly List<Part> Blocks=new();
    public static readonly List<Port> Ports=new();
    public static float X(int i)=>i<9?1390+380*((i-1)/2):2815+190*((i-9)/2);
    public static int Side(int i)=>i%2==1?1:-1;
    public static bool Inside(P p)=>p.X>=1200 && p.X<3100 && Math.Abs(p.Y)<=475;

    static Station()
    {
        void Box(float x,float y,float z,float w,float d,float h,string tint,bool solid=false)
            =>Blocks.Add(new Part(new P(x,y),z,w,d,h,tint,solid));
        const string dark="182838",wall="304355",steel="647B89",ice="64E9F4",amber="FFAE50";
        Box(800,400,-12,8300,7000,24,"243744");
        for(int i=-6;i<=10;i++)
        {
            Box(i*380,300,0.2f,2,5800,0.25f,"435963");
            Box(800,i*380,0.2f,7500,2,0.25f,"435963");
        }
        // Each entrance is a sealed personal airlock, not a shared trigger.
        foreach(int s in new[]{1,-1})
        {
            foreach(float y in new[]{95f,475f}) Box(2150,s*y,94,1900,6,188,wall,true);
            foreach(float x in new[]{1200,1580,1960,2340,2720,2910,3100})
                Box(x,s*285,94,6,380,188,wall,true);
            Box(2150,s*74,1,1900,3,1,ice);
            Box(1195,s*285,110,6,342,35,dark);
            Box(1192,s*285,132,4,342,4,ice);
            Box(1180,s*100,98,30,20,196,steel,true);
            Box(1170,s*99,98,12,21,185,ice);
        }
        Box(3100,0,94,6,190,188,wall,true);
        Box(2150,0,192,1910,960,8,dark);
        Box(2150,0,1,1890,28,1,"435A67");
        for(int i=1;i<=12;i++)
        {
            int s=Side(i); float x=X(i),w=i<9?380:190;
            void Prop(float dx,float y,float z,float a,float b,float h,string color,bool solid=true)
                =>Box(x+dx,s*y,z,a,b,h,color,solid);
            Prop(0,95,61,93,10,122,dark);
            Prop(0,95,122,99,14,5,ice,false);
            Prop(0,468,77,w-42,8,109,dark);
            Prop(0,463,130,w-48,4,4,ice,false);
            Prop(0,285,185,w-70,10,3,"A3EDFF",false);
            foreach(int sign in new[]{-1,1})
            {
                Prop(sign*50,95,60,4,14,120,steel,false);
                Prop(sign*(w/2-6),275,82,5,338,4,steel,false);
            }
            Ports.Add(new("door",new(x,s*91),$"{i:00} · {Rooms[i]}",i,"door"));
            Ports.Add(new("exit",new(x,s*104),"Выход в галерею",i,"door"));
            if(i is 6 or 8)
                for(int n=0;n<3;n++) Ports.Add(new("panel",new(x+(n-1)*109,s*459),i==6?Rules.Names[n]:"Узел "+(n+1),n,"panel"));
            else Ports.Add(new("panel",new(x,s*459),i>8?"Свет · Shift гардероб":Functions[i],0,"panel"));
            if(i is 3 or 7 || i>=9)
            {
                foreach(int sign in (i>=9?new[]{-1}:new[]{-1,1}))
                {
                    float dx=sign*(w/2-41);
                    foreach(int y in (i>=9?new[]{225}:new[]{190,305}))
                    {
                        Prop(dx,y,11,48,92,22,steel);
                        Prop(dx,y,26,44,86,8,i==3?"E4ECEB":"49738D",false);
                        Prop(dx,y+28,32,35,20,7,"D3F4EB",false);
                    }
                }
                Prop(w/2-28,360,44,36,46,88,steel);
                if(i==3){Prop(0,457,95,42,2,11,"50E7B9",false);Prop(0,457,95,11,2,42,"50E7B9",false);}
            }
            if(i==4)
                foreach(int dx in new[]{-130,130}) for(int row=0;row<3;row++)
                {
                    Prop(dx,176+row*88,51,68,58,102,steel);
                    for(int n=0;n<4;n++) Prop(dx,176+row*88,20+n*18,70,60,4,amber,false);
                }
            if(i is 2 or 6)
                foreach(int dx in new[]{-105,105})
                {
                    Prop(dx,246,18,94,45,36,steel);
                    Prop(dx,256,55,70,5,38,dark);
                    Prop(dx,252,56,64,2,28,ice,false);
                    Prop(dx,188,12,76,24,24,wall);
                }
            if(i==1)
            {
                Prop(-104,274,30,68,156,56,steel);
                Prop(-104,296,63,52,65,24,dark);
                foreach(int dx in new[]{-155,-53}) Prop(dx,253,30,32,96,20,amber);
            }
            if(i==5)foreach(int dx in new[]{-122,122})Prop(dx,274,9,105,210,16,steel);
            if(i==8)foreach(int dx in new[]{-108,0,108}) Prop(dx,311,1,69,198,1,amber,false);
        }
        foreach(int s in new[]{-1,1})
        {
            Box(0,296+s*50,2,970,5,3,ice);
            for(int n=-2;n<=2;n++) Box(n*220,296+s*52,35,9,9,70,ice);
            Box(0,-124+s*58,1,1040,7,1,amber);
        }
        for(int i=0;i<3;i++)
        {
            Box(-1270-i*360,-300+i*550,170,270,370,340,"233547",true);
            Box(-1270-i*360,-300+i*550,328,274,374,9,ice);
        }
        Box(0,1960,0.6f,1900,1180,0.4f,"334756");
        Box(320,2200,1,160,160,1,"42958A");
        Ports.AddRange(new Port[]{
            new("wardrobe",new(707,288),"Примерочная • 88-й корпус",0,"wardrobe"),
            new("cadet",new(714,-180),"Терминал курса «Искра»",0,"cadet"),
            new("armory",new(529,236),"Арсенал • B",0,"armory"),
            new("launch",new(540,154),"Последний вылет"),new("power",new(470,24),"Щиток · Shift подать питание"),
            new("radio",new(-490,105),"Радио Миро"),new("dock",new(620,0),"Док • сдача груза",0,"pad"),
            new("load",new(-480,-124),"Погрузка",0,"pad"),new("go",new(-450,-254),"Пуск платформы"),
            new("store",new(-856,0),"Снабжение • F4"),new("desk",new(0,1470),"Рейс 17 · Штаб"),
            new("base",new(1070,170),"88-Й КОРПУС • вход прямо →",0,"sign")
        });
    }
    public static bool Blocked(P p) => Math.Abs(p.X-600)>3250 || Math.Abs(p.Y-300)>2800 ||
        Blocks.Any(b=>b.Solid && Math.Abs(p.X-b.At.X)<b.W/2+14 && Math.Abs(p.Y-b.At.Y)<b.D/2+14);
}

public sealed partial class Rules
{
    public bool Access(Player p,int room)
    {
        if(room<1||room>12||p.Id==0) return false;
        if(room>=9)return !Crew.Any(o=>o!=p&&o.Room==room);
        if(Officer(p)) return true;
        var s=p.Record;
        return room switch {
            4=>s.Rank()>=3 || p.Trained(1),
            5=>s.Rank()>=4 || p.Quartermaster || p.Trained(4) && s.Skill[4]>0,
            6=>s.Rank()>=6 || p.Trained(6) && s.Skill[6]>0,
            _=>true
        };
    }
    void Enter(Player p,int id)
    {
        if(id<1||id>12)return;
        p.Room=id; p.Yaw=Station.Side(id)*90;
        p.Pos=new(Station.X(id),Station.Side(id)*157);
        p.Forward=p.Strafe=0;
    }
    void Exit(Player p)
    {
        p.Pos=new(Station.X(p.Room),0); p.Room=0; p.Yaw=180;
        p.Trip=0;p.Hits=p.Target=0;
    }
    public bool OnShip { get; init; }
    bool CanWalk(Player p,P target)=> (!OnShip || ShipLayout.Contains(p.Room,target) &&
        (p.Room!=0 || !Station.Inside(target) || !Carrying(p) && p.Tool==0)) && !Station.Blocked(target);
    void Walk(Player p,float dt)
    {
        if(p.Body!=null)return;
        if(TravelDeck!=null){TravelDeck.Walk(this,p,dt);return;}
        if(p.Room!=0 && !Access(p,p.Room)) { Exit(p); p.Tell("Допуск отозван"); }
        if(p.Trip>0 && Now>=p.Trip)
        {
            Exit(p); p.Pos=p.ToField?new(0,1360):new(420,170); p.Yaw=p.ToField?90:0;
        }
        if(p.Tool==5 || Now-p.InputAt>0.45 || p.Forward==0&&p.Strafe==0) return;
        var f=P.Heading(p.Yaw);
        var direction=(f*p.Forward+new P(f.Y,-f.X)*p.Strafe).Unit();
        var speed=p.Sprint?(p.Profile==1?246:p.Profile==2?214:226):156;
        var delta=direction*(dt*speed*(Carrying(p)?p.Profile==2?1f:p.Profile==1?.8f:.9f:1f));
        var x=p.Pos+new P(delta.X,0); if(CanWalk(p,x))p.Pos=x;
        var y=p.Pos+new P(0,delta.Y); if(CanWalk(p,y))p.Pos=y;
        if(Cargo(p)!=null && p.Pos.Distance(new(0,296))<78 && Flight.Route==2) Cargo(p).Checked=true;
    }
    string PanelUse(Player p,int pad,bool alt)
    {
        int id=p.Room; var s=p.Record;
        if(!Access(p,id)) return "Доступ закрыт";
        switch(id)
        {
            case 1:
                if(p.Trip==0){p.Trip=Now+Travel;p.ToField=alt;}
                return "Отправление через "+Math.Ceiling(p.Trip-Now)+" с";
            case 2: return "@academy";
            case 3:
                if(!p.Trained(2))return "Комплект для медика";
                p.Prepared=true; return "Следующая стабилизация — 1,5 с";
            case 4:
                if(!Blackout||Data.Stock[1]<=Reserved(1))return "Питание в норме или нет деталей";
                Data.Stock[1]--;Aux=Now+120;Announce("Резервное питание на 120 с");return "Генератор запущен";
            case 5:return Issue(p);
            case 6:
                if(Data.Lines[1]<0||Order>=0)return "Нет связи или приказ уже принят";
                Order=pad;Announce("Штаб • "+Names[Order]);return "Приказ принят";
            case 7:
                if(alt)return "@unit";
                s.Bunk=!s.Bunk;Dirty=true;return s.Bunk?"Появление в казарме":"Появление у дока";
            case 8:
                if(alt)return "@armory";
                if(p.Job==0||p.Test!=null||Now<p.RangeNext)return "Нужна профессия без активного теста и паузы";
                if(p.Target==0||p.RangeUntil<=Now){p.Hits=0;p.RangeUntil=Now+25+5*Data.Lines[2];}
                else if(p.Target!=pad+1)return "Нужен узел "+p.Target;
                else if(++p.Hits==4){p.Target=0;p.RangeNext=Now+60;Earn(p,p.Job,1);return "Полигон пройден";}
                p.Target=1+(pad+Dice.Next(1,3))%3;return "Узел "+p.Target;
            default:
                if(alt)return "@shop";
                s.Light=(s.Light+1)%3;Dirty=true;return "Цвет каюты сохранён";
        }
    }
}
