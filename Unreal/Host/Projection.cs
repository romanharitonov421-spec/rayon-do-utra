namespace Rayon;

public sealed record ObjectView(string Key,string Model,Point3 At,float Yaw=0,string Caption="",float Pitch=0,float Scale=1);
public sealed record PersonView(int Id,string Name,Point3 At,float Yaw,int Anim,float Speed,Style Kit,bool Crouch,bool Down,int Weapon);
public sealed record HintView(string Text,string Place,string Status,string Task,string Alert,string Job);
public sealed record BattleView(string Stage,int Wave,int Seconds,int Core,int MaxCore,int Health,int Shield,int Armor,
    string Gun,int Weapon,int Ammo,int Reserve,int Heat,float Reload,float Lock,float Pulse,string Injury,int Kits,float Progress,
    int Kills,int Hits,bool Driving,int Hull,float Fov,float Recover,string Feedback,int Fx,int Mods);

public static class Projection
{
    static Point3 WarPoint(Point3 local)=>ShipLayout.Cells[Deck.Room].World(local.Flat())+new Point3(0,0,local.Z+1);
    public static Point3 At(Player p)=>p.Body==null?p.Feet:WarPoint(new Point3(p.Pos,0));
    public static float Yaw(Player p)=>p.Yaw+(p.Body==null?0:90);
    public static bool Closed(Rules g,Player p,Cabin cell)=>!Passage.Allowed(g,p,cell);
    static string Hint(Rules g,Player p,Cabin here)
    {
        if(p.Id==0)return "Позывной · 3–18 знаков";
        if(p.Pod!=null)return $"Экспресс · {Math.Ceiling(27-p.Pod.Time)} с";
        if(p.Body is Fighter f)
            return !f.Alive?"Ожидайте помощи":f.Mounted?"F · выйти из машины":
                g.Battle.SupportTarget(p)!=0?"Удерживайте E · помощь / обслуживание":
                "ЛКМ · огонь    ПКМ · прицел    R · батарея    B · выход";
        int car=g.TravelDeck.Passenger(p.Feet);
        if(car>=0)return g.TravelDeck.Cars[car].Moving?"В пути · "+Passage.Titles[g.TravelDeck.Cars[car].Stop]:
            "Лифт "+(car+1)+"   E · вверх     Shift + E · вниз";
        if(here==null)return "Ожидайте остановки";
        if(here.Shuttle>=0 && p.Feet.Flat().Distance(here.Center)<=70)return "E · "+here.Title;
        if(here.Kind=="flagship" && p.Feet.Flat().Distance(Passage.Desk(here))<=88)
            return g.Officer(p)?"E · Командование    Shift + E · Сводка":"E · Сводка гарнизона";
        var gate=Transit.Facing(p);
        if(gate!=null)
        {
            var next=Passage.Cells[gate.Other(here.Id)];
            if(next.Room>0 && !g.Access(p,next.Room))return "Закрыто · "+next.Title;
            if(g.TravelDeck.Open[gate.Id]>.96f)return "Вход · "+next.Title;
            return "E · "+(next.Lift>=0?"Вызвать ":"")+next.Title;
        }
        if(p.Room>0)
        {
            int room=p.Room;
            if(p.Feet.Flat().Distance(Passage.Desk(here))>88)return "Подойдите к терминалу";
            if(p.Record.ShipRound<3 && new[]{2,3,1}[p.Record.ShipRound]==room)return "E · Отметить обход";
            if(room==1)return "Рейсы и задания · док на корме";
            if(room==6)return "E · Приоритет · "+Rules.Names[Passage.Channel(here,p.Feet.Flat())];
            if(room==8)return "E · Узел "+(Passage.Channel(here,p.Feet.Flat())+1)+"     Shift + E · Арсенал";
            if(room>=9)return "E · Свет    Shift + E · Гардероб";
            return "E · "+Station.Functions[room];
        }
        if(Passage.BattleEntry(p.Feet))return "B · Тир и оборона реактора";
        if(here==Passage.DockCell)
        {
            var t=Rules.Nearest(p.Pos,p.Yaw-90,0,Routes.DockPorts.Concat(g.Outdoor()));
            if(p.Tool==5)return "WASD · Ведите шаттл к площадке    E · выйти";
            if(t!=null)return "E · "+t.Name+"    Shift + E · доп. действие";
            if(g.Carrying(p) || p.Tool!=0)return "R · Освободить руки";
        }
        return "M · Карта    U · Камера    F2 · Дело    F3 · Задачи";
    }
    static string Assignment(Rules g,Player p)
    {
        if(p.Id==0)return "";
        if(p.Body!=null)return g.Battle.Status;
        if(p.Tool==5 && g.Field!=null)
            return $"Шаттл · D {320-g.Field.Ship.X:0}   W {2200-g.Field.Ship.Y:0}";
        if(Passage.Dock(p.Feet) && g.Field!=null && p.Job!=0)
        {
            var field=g.Field;
            int progress=field.Posts.Count(t=>t.Ready);
            return $"Рейс 17 · {progress}/6 · {Math.Max(0,(int)(field.End-g.Now))} с   "+Rules.Tools[p.Job];
        }
        if(Passage.Dock(p.Feet) && g.Flight!=null)
            return $"Вылет · {(g.Flight.Route==0?"подайте питание":g.Flight.Route==1?"платформа":"коридор")} · {(int)(g.Flight.End-g.Now)} с";
        return p.Record.ShipRound<3?g.RoundInfo(p):g.Data.Log.FirstOrDefault()??"Дежурная смена";
    }
    static string Duty(Rules g)
    {
        var d=g.Duty;
        return d==null?$"Дежурство через {Math.Max(0,(int)(g.NextJob-g.Now))} с":
            $"{Rules.Titles[d.Key]}   {d.Count()}/{d.Sites.Length}   •   {(int)Math.Max(0,d.End-g.Now)} с";
    }
    static BattleView Battle(Rules g, Player p)
    {
        var f=p.Body;
        if(f==null)return null;
        var b=g.Battle;
        float Remaining(double until)=>(float)Math.Max(0,until-b.Clock);
        var gun=f.Mounted?Armory.Weapons[Armory.Cannon]:f.Gun;
        var ev=b.Events.LastOrDefault(x=>x.Owner==p.Id && b.Clock-x.Time<.22);
        return new(b.Status,b.Wave,(int)Remaining(b.Hostile?b.Deadline:b.Until),b.Core,b.Capacity,
            f.Health,(int)f.Shield,f.Plates,gun.Name,f.Mounted?Armory.Cannon:f.Weapon,
            f.Ammo,f.Reserve,(int)(f.Mounted?b.Craft.Heat:f.Heat),Remaining(f.ReloadUntil),
            Remaining(f.Mounted?b.Craft.LockedUntil:f.LockedUntil),Remaining(f.PulseAt),f.Injury.Summary(),
            f.Kits,f.Progress,f.Kills,f.Damage,f.Mounted,b.Craft.Hull,f.Focus?Armory.AimFov(f.Weapon,f.Installed):86,
            !f.Alive && f.Recovery?Remaining(f.DownAt+8):0,ev?.Kind.ToString()??"",ev?.Id??0,(int)f.Installed);
    }

    static IEnumerable<ObjectView> Things(Rules g, Player p, Cabin here,Port[] active,Course route,bool guide,HashSet<int> visible)
    {
        if(p.Id==0 || p.Pod!=null || here==null)yield break;
        if(guide && Sightlines.Guide(p,route,g.Now) is ObjectView drone)yield return drone;
        if(p.Body!=null)
        {
            var b=g.Battle;
            foreach(var d in b.Enemies)
            {
                if(d.Trainee!=0 && d.Trainee!=p.Id)continue;
                string status=d.Stunned>b.Clock?" · ЭМИ":"";
                string title=$"{d.Spec.Name}   {Math.Max(0,d.Health)}{status}";
                yield return new("d"+d.Id,"bot"+(int)d.Type,WarPoint(d.Center),d.Yaw+90,title);
                if(d.FireAt>b.Clock && d.Aim!=default)
                    yield return new("warn"+d.Id,"warning",WarPoint(d.Aim));
            }
            foreach(var shot in b.Shots)
            {
                if(shot.Trainee!=0 && shot.Trainee!=p.Id)continue;
                float angle=MathF.Atan2(shot.Velocity.Y,shot.Velocity.X)*180/MathF.PI;
                float pitch=MathF.Atan2(-shot.Velocity.Z,shot.Velocity.Flat().Length())*180/MathF.PI;
                yield return new("b"+shot.Id,shot.Owner==0?"boltRed":"boltBlue",WarPoint(shot.At),angle+90,"",pitch);
            }
            foreach(var effect in b.Events)
            {
                float age=(float)(b.Clock-effect.Time);
                if(age>.18f || effect.Kind is Effect.Reload or Effect.Lock or Effect.Fire)continue;
                bool pulse=effect.Kind==Effect.Pulse;
                yield return new("fx"+effect.Id,pulse?"ring":"spark",WarPoint(effect.At),age*350,"",0,
                    pulse?1+age*18:effect.Kind==Effect.Kill?2:1);
            }
            yield return new("vehicle","skiff",WarPoint(new(b.Craft.At,0)),b.Craft.Yaw+90,
                b.Craft.Pilot==0?"F · Вихрь":"Вихрь");
            yield break;
        }
        if(here.Level==5)
        {
            var bridge=Passage.Cells.Single(x=>x.Kind=="flagship");
            if(visible.Contains(bridge.Id))
            {
                var screen=Passage.Floor(bridge,bridge.Center)+new Point3(0,119,78);
                yield return new("plot","planet",screen,(float)(g.Now*11)%360);
                for(int i=0;i<3;i++)
                    yield return new("line"+i,g.Data.Lines[i]<0?"fault":"lamp",screen+new Point3((i-1)*16,-32,-31));
            }
        }
        if(visible.Contains(Passage.Rooms[5].Id))
        {
            var store=Passage.Rooms[5];
            for(int i=0;i<2;i++)
            for(int j=0;j<g.Data.Stock[i];j++)
                yield return new($"stock{i}-{j}",i==0?"cell":"box",
                    new(store.X+(i==0?-132:132),store.Y+67+(j%3)*32,1+(j/3)*40),90);
        }
        if(visible.Contains(Passage.DockCell.Id))
        {
            int k=0;
            foreach(var t in Routes.DockPorts.Concat(active))
            {
                if(t.Key=="round")continue;
                if(Routes.DockPorts.Contains(t) && Passage.DockTerminal(t) is Fixture device)
                {
                    yield return new("desk"+t.Key,"lamp",new(device.X,device.Y,device.Height+3),0,t.Name);
                    continue;
                }
                var point=ShipLayout.Cells[0].World(t.At);
                string model=t.Shape switch {
                    "drone" or "helper"=>"guide", "human"=>"casualty", "crate" or "held"=>"box",
                    "cart"=>"cart", "ship"=>"shuttle", "pad"=>"pad", "beacon"=>"relay",
                    "armory"=>"locker", "wardrobe"=>"locker", _=>"panel"
                };
                if(model=="panel")point+=new Point3(0,t.At.X>0?48:-48,0);
                float z=model=="guide"?55:model=="shuttle"?65:t.Shape=="held"?74:1;
                yield return new("job"+k++,model,point+new Point3(0,0,z),t.At.X>0?-90:90,t.Name,0,
                    model=="panel"?.76f:1);
            }
            if(g.Flight?.Route==2)
                yield return new("gate","pad",ShipLayout.Cells[0].World(new(0,296)),0,"Проверка груза");
        }
        if(here.Room is 6 or 8)
            for(int i=0;i<3;i++)
                yield return new("control"+i,"lamp",Passage.Floor(here,Passage.Desk(here,i))+new Point3(0,0,62),0,
                    here.Room==6?Rules.Names[i]:"Узел "+(i+1));
    }

    public static object Snapshot(Rules g,Connection link,long number)
    {
        link.Observe();
        var p=link.User;
        Point3 feet=At(p);
        int level=Passage.NearestLevel(feet.Z);
        Cabin here=Passage.Find(feet);
        var visible=Sightlines.Visible(g.TravelDeck,here);
        var active=g.Outdoor().ToArray();
        var status=new HintView(Hint(g,p,here),p.Pod!=null?"Экспресс":here?.Title??"Лифт",
            Rules.Shifts[g.Shift]+"   /   "+g.Alert,Assignment(g,p),Duty(g),p.Id==0?"":Rules.Jobs[p.Job]);
        List<Goal> goals=p.Id==0 || p.Body!=null ? [] : Routes.Targets(g,p,active).ToList();
        Course course=goals.Count==0?null:Routes.Plan(g,p,link.Select(goals));
        IEnumerable<PersonView> People()
        {
            foreach(var q in g.Crew)
            {
                if(q!=p && (p.Pod!=null || q.Pod!=null || (p.Body!=null)!=(q.Body!=null) ||
                    Math.Abs(At(q).Z-feet.Z)>168 || !visible.Contains(Passage.Find(At(q))?.Id??-1)))continue;
                bool walking=q.Forward!=0 || q.Strafe!=0;
                var outfit=Style.From(g.UniformFor(q.Record));
                yield return new(q.Id,q.Tag,At(q),Yaw(q),walking?1:q.ScanUntil>g.Now?2:0,
                    q.Sprint?1.8f:1.26f,outfit,q.Body?.Crouch==true,q.Body is {Alive:false},q.Body?.Weapon??-1);
            }
        }
        int car=g.TravelDeck.Passenger(p.Feet);
        return new {
            number, id=p.Id, serviceNumber=p.Record?.Number()??"", rev=link.Revision, level, cell=here?.Id??-1, feet, yaw=Yaw(p),
            pitch=link.Pitch, eye=p.Body?.Eye??62, moving=p.Forward!=0||p.Strafe!=0,
            visible=visible.Order().ToArray(), car, pod=p.Pod!=null, guide=link.Guide, dark=g.Blackout, clock=Math.Round(g.Now,3),
            openings=g.TravelDeck.Open.Select(x=>(int)MathF.Round(x*100)).ToArray(),
            lifts=g.TravelDeck.Cars.Select(c=>c.Z).ToArray(),
            access=Enumerable.Range(1,12).Aggregate(0,(mask,i)=>g.Access(p,i)?mask|(1<<i):mask),
            status, notice=link.Toast, menu=link.Menu.Page, fitting=Style.From(link.Menu.Page?.Preview), map=link.Map, course, goals=link.Map?goals:null,
            people=People().ToArray(), boom=Sightlines.Boom(g,p,link.Pitch), things=Things(g,p,here,active,course,link.Guide,visible).ToArray(), battle=Battle(g,p),
            credits=p.Record?.Balance??0, xp=p.Record?.Xp()??0, rank=p.Id==0?"":Rules.Ranks[p.Record.Rank()],
            officer=g.Officer(p), stock=g.Data.Stock, lamp=p.Record?.Light??0, tool=p.Tool,
            signal=g.Field!=null && p.Trained(3)?Math.Clamp(100-(int)(p.Pos.Distance(Rules.Signals[g.Field.Site])/12),0,100):-1
        };
    }
}
