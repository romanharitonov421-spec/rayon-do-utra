using System;
using System.Linq;
using System.Collections.Generic;

namespace Rayon;

public sealed class Crate
{
    public P At;
    public int Holder;
    public bool Checked,Loaded,Delivered,Intercepted;
}

public sealed class Sortie
{
    public double End,Launch,NextAttack;
    public int Route,Selected=1,Duration,Solo;
    public bool Loader;
    public P Miro, Drone=new(100,-400);
    public Crate[] Boxes=[new(){At=new(-670,-55)},new(){At=new(-670,55)}];
    public Dictionary<int,int> Team=new();
}

public sealed partial class Rules
{
    public Sortie Flight;
    static readonly P Dock=new(620,0), Lift=new(-480,-124), Gate=new(0,296);
    public Crate Cargo(Player p)=>Flight?.Boxes.FirstOrDefault(b=>b.Holder==p.Id && p.Id>0);
    public bool Carrying(Player p)=>Cargo(p)!=null || p.Id>0 && Duty!=null && Duty.Carrier.Contains(p.Id);
    public void Drop(Player p)
    {
        var box=Cargo(p);
        if(box!=null){box.Holder=0;box.At=p.Pos;box.Checked=false;}
        if(Duty!=null) for(int i=0;i<Duty.Carrier.Length;i++) if(Duty.Carrier[i]==p.Id)Duty.Carrier[i]=0;
        if(Field!=null)foreach(var post in Field.Posts)if(post.User==p.Id)Release(post);
    }

    public P Platform()
    {
        var f=Flight;
        if(f==null||f.Launch==0)return Lift;
        return Lift+new P(1014,0)*(float)Math.Clamp((Now-f.Launch)/f.Duration,0,1);
    }

    void EndFlight(bool win)
    {
        var f=Flight; Flight=null;
        if(win)
        {
            int k=f.Route-1;
            Stock(k,3); int line=k==0?0:2;
            if(Data.Lines[line]==0)Line(line,1);
            Reward(f.Team,k==0?"Платформа":"Коридор",f.Route);
        }
        else if(Data.Lines[0]==1) Line(0,-1);
        Announce(win?"Шаттл принял груз":"Окно вылета закрылось");
    }

    string UseFlight(Player p,Port port,bool alt)
    {
        var f=Flight;
        if(port.Key=="launch")
        {
            if(f!=null)return "Вылет уже идёт";
            var solo=OnBase.Count()==1;
            Flight=new(){End=Now+600, Solo=solo?p.Id:0,Loader=solo&&alt, NextAttack=Now+8,
                Miro=alt?new(-610,85):new(510,-50)};
            Announce("Последний вылет · 10 минут");
            return solo?(alt?"Миро грузит. Подайте питание у щитка":"Миро у щитка. Управляйте через радио на складе"):"Работайте вместе или раздельно";
        }
        if(f==null)return "Сначала запустите вылет у дока";
        var box=Cargo(p);
        switch(port.Key)
        {
            case "radio":
            case "power":
                if(port.Key=="radio" && (f.Solo!=p.Id||f.Loader))return "Радио грузчика доступно в одиночку";
                if(f.Route!=0)return "Линия зафиксирована";
                if(!alt){f.Selected=3-f.Selected;return f.Selected==1?"Платформа":"Коридор";}
                f.Route=f.Selected;
                if(f.Route==2)foreach(var b in f.Boxes)if(b.Loaded){b.At=Lift;b.Loaded=false;}
                break;
            case "crate":
                if(Carrying(p)||p.Tool!=0)return "Освободите руки";
                f.Boxes[port.Id].Holder=p.Id;return "R — положить ящик";
            case "load":
                if(f.Route==2||box==null)return "Нужен ящик для платформы";
                box.Loaded=true;box.Holder=0;break;
            case "go":
                if(f.Launch!=0||f.Route!=1||!f.Boxes.All(c=>c.Loaded))return "Нужны питание и два ящика";
                f.Launch=Now;f.Duration=Travel;break;
            case "dock":
                if(f.Route!=2||box==null||!box.Checked)return "Пройдите через коридор с ящиком";
                box.Holder=0;box.Delivered=true;break;
            case "patrol":
                if(Now<f.NextAttack)return "Дрон уже занят";
                f.NextAttack=Now+Distract;f.Drone=new(100,-400);break;
            default:return "";
        }
        f.Team.TryAdd(p.Id,p.Job);
        if(f.Boxes.All(b=>b.Delivered))EndFlight(true);
        return "Принято";
    }

    void FlightTick(float dt)
    {
        var f=Flight;if(f==null)return;
        if(Now>=f.End){EndFlight(false);return;}
        if(f.Launch>0){if(Now>=f.Launch+f.Duration)EndFlight(true);return;}
        if(f.Solo!=0 && Find(f.Solo)==null)
        {
            f.Solo=0; f.Loader=false;
            foreach(var c in f.Boxes)if(c.Holder<0){c.Holder=0;c.At=f.Miro;c.Checked=false;}
        }
        if(f.Loader && f.Route>0)
        {
            var box=f.Boxes.FirstOrDefault(b=>!b.Delivered&&!b.Loaded&&b.Holder<=0);
            if(box==null)
            {
                if(f.Boxes.All(b=>b.Loaded)){f.Launch=Now;f.Duration=Travel;}
                if(f.Boxes.All(b=>b.Delivered))EndFlight(true);
                return;
            }
            P dest=box.Holder==0?box.At:f.Route==1?Lift:box.Checked?Dock:Gate;
            f.Miro=f.Miro.Towards(dest,dt*175);
            if(f.Miro.Distance(dest)>3)return;
            if(box.Holder==0)box.Holder=-1;
            else if(f.Route==1){box.Loaded=true;box.Holder=0;}
            else if(!box.Checked)box.Checked=true;
            else {box.Delivered=true;box.Holder=0;}
        }
        if(f.Solo==0 && Now>=f.NextAttack)
        {
            var b=f.Boxes.FirstOrDefault(c=>c.Holder==0&&!c.Loaded&&!c.Intercepted&&!c.Delivered);
            if(b==null)return;
            f.Drone=f.Drone.Towards(b.At,dt*115);
            if(f.Drone.Distance(b.At)<5)
            {
                b.At=new(-750,b==f.Boxes[0]?-145:145); b.Checked=false;b.Intercepted=true;
                f.Drone=new(100,-400); f.NextAttack=Now+20;
            }
        }
    }

    IEnumerable<Port> FlightPorts()
    {
        var f=Flight;if(f==null)yield break;
        if(f.Solo>0)yield return new("miro",f.Miro,"Миро",0,"helper");
        else yield return new("patrol",f.Drone,"Перехватчик • E",0,"drone");
        for(int i=0;i<2;i++)
        {
            var box=f.Boxes[i];
            if(box.Delivered)continue;
            if(box.Holder==0&&!box.Loaded)yield return new("crate",box.At,"Ящик "+(i+1),i,"crate");
            else
            {
                var pos=box.Loaded?Platform()+new P(0,i==0?-26:26):box.Holder<0?f.Miro:Find(box.Holder)?.Pos??box.At;
                yield return new("freight",pos,"",i,box.Loaded?"crate":"held");
            }
        }
    }
}
