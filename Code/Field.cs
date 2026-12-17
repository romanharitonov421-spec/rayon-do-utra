using System;
using System.Collections.Generic;
using System.Linq;

namespace Rayon;

public sealed class Post
{
    public int Job, User;
    public P Place, Bot;
    public float Absent, Work;
    public bool Ready, Drone;
}

public sealed class Flight17
{
    public double End;
    public int Dial=1, Required, Site, Resource=-1;
    public P Ship=new(-530,1820);
    public float Empty;
    public Dictionary<int,int> Team=new();
    public List<Post> Posts=new();
}

public sealed partial class Rules
{
    public Flight17 Field;
    public double NextField;
    public static readonly P[] Posts=[new(),new(-440,1710),new(660,2190),new(0,2320),new(-760,2120),new(430,1650),new(0,1470)];
    public static readonly P[] Signals=[new(-640,2410),Posts[3],new(560,2550)];
    public static readonly P Clinic=new(740,1710), Bay=new(-240,2150), Pad=new(320,2200);
    public static readonly string[] Tools=["Выберите профессию","E регулятор • Shift+E подтвердить","Удерживайте E, затем ведите NPC в медпункт","Сканер • E у источника","E тележка • идите рядом • E разгрузить","E за пульт • WASD к площадке • E выход","E ячейки • Shift+E детали"];
    public static bool InSector(Player p)=>p.Pos.Distance(new(0,2020))<1150 && p.Job>0;
    string FieldAction(Player p,Port port,bool alt)
    {
        if(p.Job==0||Carrying(p))return "Выберите профессию и освободите руки";
        if(Field==null)
        {
            if(Now<NextField)return $"Следующий рейс через {Math.Ceiling(NextField-Now)} с";
            var m=Field=new(){End=Now+180,Required=Dice.Next(2,6),Site=Dice.Next(3)};
            for(int i=1;i<=6;i++)m.Posts.Add(new(){Job=i,Place=i==3?Signals[m.Site]:Posts[i],Bot=Posts[6]+new P((i-3)*70,70)});
            Announce("Рейс 17 • шесть постов • 180 секунд");
            return Tools[p.Job];
        }
        var f=Field;
        int id=port.Key=="desk"?6:port.Key=="antenna"?3:port.Id;
        if(p.Tool!=0 && p.Tool!=id)return "Сначала отпустите инструмент";
        if(!p.Trained(id))return "Ваш пост • "+Jobs[p.Job];
        var t=f.Posts[id-1];
        if(t.Ready||t.User!=0&&t.User!=p.Id)return "Пост занят или завершён";
        t.Drone=false;t.Absent=0;
        switch(id)
        {
            case 1:
                if(!alt){f.Dial=f.Dial%5+1;return $"Ток {f.Dial}/{f.Required}";}
                if(f.Dial!=f.Required)return "Настройте регулятор";
                break;
            case 3:if(port.Id!=f.Site)return "Фоновый шум";break;
            case 4:
                if(t.User==p.Id && t.Place.Distance(Bay)<30)break;
                goto case 2;
            case 2:case 5:
                if(t.User==0)t.Work=0;
                t.User=p.Id;p.Tool=id;return Tools[id];
            case 6:f.Resource=alt?1:0;break;
        }
        Done(t,p);return "Готово";
    }
    void Release(Post t)
    {
        var p=Find(t.User);
        if(p!=null)p.Tool=0;
        t.User=0;t.Work=0;t.Drone=false;t.Absent=0;
    }
    void Done(Post t,Player p)
    {
        if(t.Ready)return;
        if(p!=null)Field.Team.TryAdd(p.Id,t.Job);
        t.Ready=true; Release(t);
        Announce(Jobs[t.Job]+" · "+(p?.Tag??"дрон")+" · готово");
    }
    void FieldTick(float dt)
    {
        var f=Field;if(f==null)return;
        var team=Crew.Where(InSector).ToArray();
        f.Empty=team.Length==0?f.Empty+dt:0;
        if(Now>=f.End || f.Empty>=10)
        {
            foreach(var t in f.Posts)Release(t);
            Field=null; NextField=Now+5;Announce("Рейс 17 остановлен");return;
        }
        if(team.Length==0)return;
        foreach(var t in f.Posts)
        {
            if(t.Ready)continue;
            var p=Find(t.User);
            if(p!=null && (!p.Trained(t.Job) || p.Pos.Distance(t.Place)>(t.Job==2?350:155))){Release(t);p=null;}
            if(p!=null)
            {
                if(t.Job==2)
                {
                    float need=p.Prepared?1.5f:3;
                    if(t.Work<need)
                    {
                        if(!p.Held||p.Pos.Distance(t.Place)>150){Release(t);continue;}
                        t.Work+=dt;
                        if(t.Work>=need){p.Prepared=false;t.Work=4;p.Tell("Ведите пострадавшего к медпункту");}
                    }
                    else
                    {
                        t.Place=t.Place.Towards(p.Pos,165*dt);
                        if(t.Place.Distance(Clinic)<90)Done(t,p);
                    }
                }
                if(t.Job==4)t.Place=t.Place.Towards(Bay,90*dt);
                if(t.Job==5)
                {
                    var q=f.Ship+new P(p.Strafe,p.Forward).Unit()*(145*dt);
                    f.Ship=new(Math.Clamp(q.X,-660,660),Math.Clamp(q.Y,1610,2530));
                    if(f.Ship.Distance(Pad)<=65){f.Ship=Pad;Done(t,p);}
                }
                continue;
            }
            if(team.Any(q=>q.Job==t.Job))
            {
                if(t.Drone)Release(t);
                t.Absent=0;continue;
            }
            t.Absent+=dt;
            if(t.Absent<(team.Length<6?12:30))continue;
            t.Drone=true;
            t.Bot=t.Bot.Towards(t.Place,180*dt);
            if(t.Bot.Distance(t.Place)>5)continue;
            if((t.Work+=dt)<4)continue;
            if(t.Job==2){t.Place=t.Place.Towards(Clinic,110*dt);if(t.Place.Distance(Clinic)>2)continue;}
            if(t.Job==4){t.Place=t.Place.Towards(Bay,90*dt);if(t.Place.Distance(Bay)>2)continue;}
            if(t.Job==5){f.Ship=f.Ship.Towards(Pad,110*dt);if(f.Ship.Distance(Pad)>2)continue;}
            Done(t,null);
        }
        if(!f.Posts.All(t=>t.Ready))return;
        if(f.Team.Keys.Any(id=>Find(id)!=null))
        {
            Stock(f.Resource>=0?f.Resource:Data.Stock[0]<=Data.Stock[1]?0:1,1);
            Reward(f.Team,"Рейс 17"); Announce("Рейс 17 • эвакуация завершена");
        }
        Field=null; NextField=Now+90;
    }
    IEnumerable<Port> FieldPorts()
    {
        if(Field==null)yield break;
        yield return new("clinic",Clinic,"Медпункт",0,"pad");
        yield return new("bay",Bay,"Приём груза",0,"pad");
        yield return new("ship",Field.Ship,"Шаттл 17",0,"ship");
        foreach(var t in Field.Posts)
        {
            if(t.Drone)yield return new("helper",t.Bot,"Дрон • "+Jobs[t.Job],t.Job,"drone");
            if(t.Job==6||t.Ready) continue;
            if(t.Job==3)
            {
                for(int i=0;i<3;i++)yield return new("antenna",Signals[i],"Антенна "+(i+1),i,"beacon");
                continue;
            }
            yield return new("post",t.Place,t.Job switch{1=>$"Щит {Field.Dial}/{Field.Required}",2=>"Пострадавший",4=>"Тележка",_=>"Пульт шаттла"},t.Job,
                t.Job switch{2=>"human",4=>"cart",_=>"console"});
        }
    }
}
