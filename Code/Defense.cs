using System;
using System.Collections.Generic;
using System.Linq;

namespace Rayon;

public enum Phase { Practice,Countdown,Assault,Respite,Victory,Defeat }

public sealed partial class Defense
{
    public const int Limit=6;
    public const string Title="Нулевой шлюз";
    public readonly List<Player> Team=new();
    public readonly List<Raider> Enemies=new();
    public readonly List<Bolt> Shots=new();
    public readonly List<Flash> Events=new();
    public readonly HashSet<int> Deployed=new();
    public Phase Stage;
    public int Wave,Core,Capacity;
    public double Until,Deadline;
    public bool Reinforced;
    public bool Finished=>Stage is Phase.Victory or Phase.Defeat;
    public bool Running=>Stage!=Phase.Practice&&!Finished;
    public string Status=>Stage switch {
        Phase.Practice=>"Тир  /  без наград",
        Phase.Countdown=>"Высадка",
        Phase.Assault=>"Атака",
        Phase.Respite=>"Передышка",
        Phase.Victory=>"Реактор защищён",
        _=>"Оборона прорвана"
    };
    public bool Hostile=>Stage==Phase.Assault;
    readonly Raider movingTarget;
    public Defense()
    {
        Core=Capacity=400;

        Spawn(Drone.Target,new(5830,0));
        Spawn(Drone.Target,new(6060,247));
        Spawn(Drone.Target,new(6060,-247));
        movingTarget=Spawn(Drone.Target,new(6920,240));
        movingTarget.Z=186;
    }
    public void Add(Player p)
    {
        int pad=0;
        while(pad<Limit-1 && Team.Any(q=>q.Pos.Distance(Deck.Starts[pad])<40))pad++;
        var start=p.Server?.TravelDeck!=null?Passage.Arena(p.Feet):Deck.Starts[pad];
        p.Body=new Fighter(p.Record){Home=p.Pos,HomeRoom=p.Room,Spawn=start,ImmuneUntil=Clock+3};
        p.Pos=start; p.Room=Deck.Room;
        float heading=p.Yaw;
        ResetMotion(p);
        if(p.Server?.TravelDeck!=null)p.Yaw=heading-90;
        Team.Add(p);
        if(Running)Deployed.Add(p.Id);
    }
    static void ResetMotion(Player p)
    {
        p.Forward=p.Strafe=p.Yaw=0;
        p.Sprint=p.Held=false;
        p.Hits=p.Target=0;
    }
    public void Remove(Player p)
    {
        if(p.Body.Mounted)Disembark(p);
        Enemies.RemoveAll(e=>e.Trainee==p.Id);
        var here=p.Pos;
        float heading=p.Yaw;
        p.Pos=p.Body.Home;
        p.Room=p.Body.HomeRoom;
        p.Body=null;
        ResetMotion(p);
        if(p.Server?.TravelDeck!=null)
        {
            p.Feet=ShipLayout.Cells[Deck.Room].World(here)+new Point3(0,0,1);
            Transit.Locate(p);
            p.Yaw=heading+90;
        }
        Team.Remove(p);
        Shots.RemoveAll(b=>b.Owner==p.Id || b.Trainee==p.Id);
    }
    public void Begin(bool blackout,int line)
    {
        Stage=Phase.Countdown;
        Until=Clock+7;
        Deadline=Clock+217;
        Capacity=Core=blackout?340:400+Math.Max(0,line)*70;
        Enemies.Clear(); Shots.Clear(); Events.Clear();
        Craft=new Skiff();
        for(int i=0;i<Team.Count;i++)
        {
            var p=Team[i];
            if(p.Server?.TravelDeck==null)p.Pos=Deck.Starts[i];
            p.Body=new Fighter(p.Record){Home=p.Body.Home,HomeRoom=p.Body.HomeRoom,Spawn=p.Pos};
            Deployed.Add(p.Id);
            ResetMotion(p);
            p.Tell("Оборона через 7 с • защитите реактор");
        }
    }
    void StartWave()
    {
        Wave++;
        Stage=Phase.Assault;
        int extra=Team.Count-1;
        if(Wave==1)
        {
            Spawn(Drone.Wasp,new(6750,0));
            Spawn(Drone.Wasp,new(7030,385));
            Spawn(Drone.Lancer,new(7150,-405));
        }
        else if(Wave==2)
        {
            Spawn(Drone.Bulwark,new(6910,0));
            Spawn(Drone.Sentry,new(6650,-66));
            foreach(int side in new[]{1,-1})
            {
                Spawn(Drone.Lancer,new(7190,side*610));
                if(side>0)Spawn(Drone.Wasp,new(7040,side*220));
            }
        }
        else
        {
            Spawn(Drone.Warden,new(7050,0));
            Spawn(Drone.Bulwark,new(7250,340));
            Spawn(Drone.Wasp,new(6910,-225));
        }
        for(int i=0;i<extra;i++)
        {
            Spawn(i%2==0?Drone.Wasp:Drone.Bulwark,new(7290,(i-2)*213+70));
            if(Wave>1)Spawn(i%2==0?Drone.Lancer:Drone.Wasp,new(6720,(i-2)*214+24));
        }
        foreach(var p in Team)p.Tell(Wave==3?"Страж у шлюза • цельтесь в ядро":"Атака • волна "+Wave);
    }
    public double Clock {get; private set;}
    public void Tick(float dt)
    {
        // Substeps also keep quick lateral movement and fire rates stable on slow hosts.
        int n=Math.Max(1,(int)Math.Ceiling(dt/.03334f));
        for(int i=0;i<n;i++)Step(dt/n);
    }
    void Step(float dt)
    {
        Clock+=dt;
        Events.RemoveAll(ev=>Clock-ev.Time>.26);
        if(Finished)return;
        if(Stage is Phase.Countdown or Phase.Respite && Clock>=Until)StartWave();
        foreach(var p in Team)
        {
            var f=p.Body;
            if(!f.Alive)
            {
                if(f.Recovery && Clock-f.DownAt>=8)
                {
                    f.Recovery=false;
                    p.Pos=f.Spawn;
                    f.Fill(p.Record);
                    f.ImmuneUntil=Clock+3;
                    p.Tell("Резерв использован • держитесь рядом с отрядом");
                }
                continue;
            }
            bool loading=f.ReloadUntil>0;
            f.Service(dt,Clock,Armory.Rigs[p.Record.Rig]);
            if(loading && f.ReloadUntil==0)Credit(p,2);
            if(f.Mounted)
            {
                DriveCraft(p,dt);
                continue;
            }
            MoveFighter(p,dt);
            bool busy=UseSupport(p,dt);
            if(!busy && (f.Tap || (f.Buttons&Controls.Fire)!=0))Shoot(p);
            f.Tap=false;
        }
        if(Stage==Phase.Practice && movingTarget.Stunned<=Clock)
            movingTarget.At=new(6920,240+93*MathF.Sin((float)Clock*1.35f));
        if(Hostile)Think(dt);
        if(Stage==Phase.Practice)TrainingTick(dt);
        SimulateShots(dt);
        Enemies.RemoveAll(e=>e.Health<=0);
        if(!Running)return;
        if(Core<=0 || Clock>=Deadline || !Team.Any(q=>q.Body.Alive||q.Body.Recovery))
        {
            Complete(false);
            return;
        }
        if(!Hostile || Enemies.Count>0)return;
        Shots.Clear();
        if(Wave==3){Complete(true);return;}
        Stage=Phase.Respite; Until=Clock+9;
        foreach(var q in Team)
        {
            if(q.Body.Alive)
            {
                var w=q.Body.Primary;
                q.Body.Reserve=Math.Min(q.Body.MaxReserve,q.Body.Reserve+w.Capacity);
            }
            q.Tell("Передышка • пополните броню у бирюзовых станций");
        }
    }
    void Complete(bool won)
    {
        Stage=won?Phase.Victory:Phase.Defeat;
        Until=Clock+14;
        Shots.Clear();
        Enemies.Clear();
        foreach(var p in Team)p.Body.CancelInput();
    }
    void MoveFighter(Player p,float dt)
    {
        var f=p.Body;
        var front=P.Heading(p.Yaw);
        var dir=(front*p.Forward+new P(front.Y,-front.X)*p.Strafe).Unit();
        float speed=Armory.Rigs[p.Record.Rig].Speed*(f.Crouch?114:f.Focus?148:p.Sprint?335:227);
        if(f.Injury.Limp)speed*=.72f;
        var step=Clock<f.BurstUntil?f.BurstDirection*(710*dt):dir*(speed*dt);
        var next=Deck.Move(p.Pos,step,16);
        // Keep boots outside the hovercraft, but let a player move out of an overlap.
        if(next.Distance(Craft.At)>=Skiff.Radius+16 || next.Distance(Craft.At)>=p.Pos.Distance(Craft.At))p.Pos=next;
    }

    Player Fallen(Player helper)
    {
        foreach(var q in Team)
            if(!q.Body.Alive && q!=helper && helper.Pos.Distance(q.Pos)<=97 &&
               Deck.Sight(new(helper.Pos,helper.Body.Eye),new(q.Pos,22)))return q;
        return null;
    }
    // A positive number denotes a teammate. Negative numbers are stations and the core.
    public int SupportTarget(Player p)
    {
        if(!p.Body.Alive||p.Body.Mounted||Finished)return 0;
        var friend=Fallen(p)??Patient(p);
        if(friend!=null)return friend.Id;
        if(p.Body.Patch && Core<Capacity && p.Pos.Distance(Deck.Reactor.Flat())<138)return -2;
        foreach(var pad in Deck.Stations)if(p.Pos.Distance(pad)<100)return -1;
        return 0;
    }
    bool UseSupport(Player p,float dt)
    {
        var f=p.Body;
        int target=p.Held?SupportTarget(p):0;
        if(f.WorkingOn!=target){f.WorkingOn=target;f.Progress=0;}
        if(target==0 || target==-1 && Clock<f.SupplyAt)return false;
        float duration=target>0?(p.Trained(2)?1.2f:2.6f):target==-2?(p.Trained(1)?1.35f:2.8f):1.35f;
        f.Progress+=dt/duration;
        if(f.Progress<1)return true;
        f.Progress=0;f.WorkingOn=0;
        if(target>0)
        {
            var q=Fallen(p)??Patient(p);
            if(q==null||q.Id!=target)return true;
            if(q.Body.Alive)
            {
                f.Kits--;
                f.Assists++;
                int points=q.Body.Treat(55);
                FlashAt(Effect.Rescue,new(q.Pos,44),p.Id);
                q.Tell("Лечение • +"+points+" ОЗ • "+p.Tag);
                p.Tell("Помощь оказана • "+q.Tag);
                return true;
            }
            q.Body.Injury.Clear();
            q.Body.Health=p.Trained(2)?100:64;
            q.Body.ImmuneUntil=Clock+2;
            FlashAt(Effect.Rescue,new(q.Pos,44),p.Id);
            q.Tell("Вас подняли • "+p.Tag);
            f.Revives++; p.Tell("Боец снова в строю");
        }
        else if(target==-2)
        {
            Core=Math.Min(Capacity,Core+(p.Trained(1)?145:90));
            f.Patch=false; f.Repairs++; p.Tell("Реактор восстановлен");
        }
        else
        {
            f.Fill(p.Record);
            f.SupplyAt=Clock+(p.Trained(4)?16:24);
            p.Tell("Здоровье, броня и батареи восстановлены");
        }
        return true;
    }
}

public sealed partial class Rules
{
    public Defense Battle {get;private set;}
    public double RaidAt {get;private set;}
    public IEnumerable<Player> OnBase=>Crew.Where(q=>q.Body==null);
    public bool Editable(Player p)=>p.Body==null || Battle.Stage==Phase.Practice;
    void Refit(Player p)
    {
        if(p.Body!=null)
        {
            var body=p.Body;
            Battle.Shots.RemoveAll(b=>b.Owner==p.Id);
            p.Body=new Fighter(p.Record){Spawn=body.Spawn, Home=body.Home, HomeRoom=body.HomeRoom};
        }
        Dirty=true;
    }
    string Arm(Player p,string op,int id)
    {
        var s=p.Record;
        if(op=="extract")
        {
            if(p.Body==null)return "Вы уже на базе";
            ReturnToStation(p);
            return "@close";
        }
        if(op is "primary" or "rig")
        {
            if(!Editable(p)||p.Body?.Mounted==true||id<0||id>=3)return "Смена комплекта недоступна";
            if(op=="primary")s.Primary=id;else s.Rig=id;
            Refit(p);
            return "Комплект сохранён";
        }
        if(p.Test!=null||p.Trip!=0||p.Tool!=0||Carrying(p)||Flight?.Solo==p.Id||
            Flight!=null && Flight.Team.ContainsKey(p.Id))return "Сначала завершите текущее задание и освободите руки";
        if(p.Body==null)
        {
            if(TravelDeck!=null && !Passage.BattleEntry(p.Feet))return "Войдите на боевую площадку возле шлюза 6 на второй палубе";
            if(p.Room is not (0 or 8))return "Выйдите в галерею или зайдите на полигон";
            if(Battle!=null && (Battle.Team.Count>=Defense.Limit||Battle.Finished||Battle.Wave>=3||
                Battle.Deployed.Contains(p.Id)))return "Высадка закрыта до следующего боя";
            if(op=="drill" && Battle?.Running==true)return "Палуба в бою • можно вступить в оборону";
            if(op=="defend" && Now<RaidAt)return "Оборона готовится • пока доступен тир";
            Battle??=new Defense();
            Battle.Add(p);
        }
        if(op=="defend" && Battle.Stage==Phase.Practice)
        {
            if(Now<RaidAt)return "Следующий бой через "+Math.Ceiling(RaidAt-Now)+" с";
            Battle.Begin(Blackout,Data.Lines[0]);
            Announce("Нулевой шлюз • тревога");
        }
        return "@close";
    }
    void ReturnToStation(Player p)
    {
        if(p.Body==null)return;
        Battle.Remove(p);
        if(Battle.Team.Count!=0)return;
        if(Battle.Running){RaidAt=Now+15;Announce("Оборона отменена • отряд покинул палубу");}
        Battle=null;
    }
    void CombatTick(float dt)
    {
        var battle=Battle;
        if(battle==null)return;
        bool resolved=battle.Finished;
        battle.Tick(dt);
        if(battle.CourseChanged){Dirty=true;battle.CourseChanged=false;}
        if(!battle.Finished)return;
        if(!resolved)
        {
            bool won=battle.Stage==Phase.Victory;
            int kills=0;
            var victors=new Dictionary<int,int>();
            foreach(var p in battle.Team)
            {
                var f=p.Body;
                kills+=f.Kills;
                if(f.Damage>0 || f.Revives>0 || f.Repairs>0 || f.Assists>0)victors[p.Id]=p.Job;
            }
            if(won && victors.Count>0)
            {
                Reward(victors,Defense.Title);
                Stock(1,1);
            }
            else if(!won&&Data.Lines[0]==1)Line(0,-1);
            foreach(var p in battle.Team)
            {
                var f=p.Body;
                bool paid=won&&victors.ContainsKey(p.Id);
                p.Record.LastDefense=$"{battle.Status} • {f.Kills} целей • урон {f.Damage} • спасено {f.Revives}"+(paid?" • +40 кр. / +25 XP":" • без зачёта");
                if(paid)p.Record.Defenses++;
                string award=paid?p.Record.Defenses switch {1=>Decorations.Unlocked(2),10=>Decorations.Unlocked(5),_=>""}:"";
                p.Tell(p.Record.LastDefense+award);
            }
            RaidAt=Now+(won?45:20);
            Announce(battle.Status+" • уничтожено "+kills);
        }
        if(battle.Clock>=battle.Until)
            foreach(var player in battle.Team.ToArray())ReturnToStation(player);
    }
}
