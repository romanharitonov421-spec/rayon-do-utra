namespace Rayon;

public sealed class Car
{
    public int Stop=1;
    public float Z=Passage.Stops[1];
    public bool Moving=>Z!=Passage.Stops[Stop];
}

public sealed class Express
{
    public int Lane, Target;
    public Point3 From;
    public float Time;
    public float Finish => Passage.Stops[Target]+1;
}

public sealed class Transit
{
    public readonly Car[] Cars=[new(),new()];
    public readonly float[] Open=new float[Passage.Doors.Count];
    readonly double[] closeAt=new double[Passage.Doors.Count];
    readonly int[,] gates=new int[2,5];

    public Transit()
    {
        foreach(var h in Passage.Doors)
        {
            var c=Passage.Cells[h.B];
            if(c.Lift>=0)gates[c.Lift,c.Level]=h.Id;
        }
    }

    public void Spawn(Player p)
    {
        p.Feet=p.Record?.Bunk==true ? Passage.Floor(Passage.Rooms[7],Passage.Rooms[7].Center) : Passage.Spawn;
        p.Yaw=p.Record?.Bunk==true ? -90 : 90;
        Locate(p);
    }

    public static void Locate(Player p)
    {
        Cabin cell=Passage.Find(p.Feet);
        p.Room=cell?.Room??0;
        // Dock jobs must never be triggered by coordinates on other decks.
        p.Pos=cell==Passage.DockCell ? Passage.Local(p.Feet) : p.Feet.Flat()+new P(16000,16000);
    }

    public bool Sight(Point3 a,Point3 b)
    {
        var c=Passage.Find(a);
        if(c==null || Math.Abs(a.Z-b.Z)>3 || !c.Contains(b.Flat()))return false;
        foreach(var prop in Passage.Obstacles[c.Id])
        {
            if(prop.Height<49)continue;
            var box=new Barrier(new(prop.X,prop.Y),prop.W,prop.D,prop.Height);
            if(box.Hit(new(a.Flat(),52),new(b.Flat()-a.Flat(),0))<1)return false;
        }
        return true;
    }

    public int Passenger(Point3 at)
    {
        for(int i=0;i<2;i++)
            if(Math.Abs(at.Z-Cars[i].Z-1)<2 && Passage.Lifts[i,0].Contains(at.Flat(),.01f))return i;
        return -1;
    }

    static bool Straddles(Rules g,Gate h) => g.Crew.Any(q=>q.Body==null && q.Pod==null &&
        Math.Abs(q.Feet.Z-Passage.Stops[Passage.Cells[h.A].Level]-1)<2 && h.Occupied(q.Feet.Flat()));

    bool Blocked(Rules game,int lift)
    {
        for(int i=0;i<5;i++)
            if(Cars[lift].Z==Passage.Stops[i] && Straddles(game,Passage.Doors[gates[lift,i]]))return true;
        return false;
    }

    public static Gate Facing(Player p)
    {
        var c=Passage.Find(p.Feet);
        if(c==null)return null;
        P v=P.Heading(p.Yaw);
        float best=139;
        Gate answer=null;
        foreach(var h in Passage.Exits[c.Id])
        {
            var d=h.Center-p.Feet.Flat();
            float dist=d.Length();
            if(dist>=best || dist>29 && d.X*v.X+d.Y*v.Y<dist*.57f)continue;
            best=dist;
            answer=h;
        }
        return answer;
    }

    public string Use(Rules game,Player p,bool reverse)
    {
        if(p.Pod!=null)return "Экспресс в пути";
        int lift=Passenger(p.Feet);
        if(lift>=0)
        {
            var car=Cars[lift];
            if(car.Moving)return "Лифт в пути";
            if(Blocked(game,lift))return "Освободите порог";
            int dest=car.Stop+(reverse?-1:1);
            if(dest<0 || dest>=5)return "Конечная остановка";
            if(dest==4 && game.Crew.Any(q=>q.Body==null && Passenger(q.Feet)==lift && !game.Access(q,6)))
                return "На пятую палубу нужен допуск штаба всем пассажирам";
            car.Stop=dest;
            return Passage.Titles[dest];
        }
        var c=Passage.Find(p.Feet);
        if(c==null)return "Кабина в пути";
        if(c.Shuttle>=0 && c.Center.Distance(p.Feet.Flat())<=70)
        {
            if(c.Level==3 && !game.Access(p,6))return "На мостик нужен допуск штаба";
            if(game.Carrying(p) || p.Tool!=0)return "Освободите руки";
            if(game.Crew.Any(q=>q.Pod?.Lane==c.Shuttle))return "Экспресс занят";
            p.Pod=new Express {Lane=c.Shuttle,Target=c.Level==3?5:3,From=p.Feet};
            Rules.StopInput(p);
            return "Экспресс • 27 с";
        }
        if(c.Kind=="flagship" && p.Feet.Flat().Distance(Passage.Desk(c))<=88)
            return game.Officer(p) && !reverse ? "@officer" : "@tasks";
        var door=Facing(p);
        if(door==null)return null;
        var to=Passage.Cells[door.Other(c.Id)];
        if(to.Room!=0 && !game.Access(p,to.Room))return "Нет допуска • "+to.Title;
        if(to.Lift>=0)
        {
            var car=Cars[to.Lift];
            if(car.Moving || Blocked(game,to.Lift))return "Лифт занят";
            if(car.Stop!=to.Level && game.Crew.Any(q=>q.Body==null && Passenger(q.Feet)==to.Lift))
                return "В кабине пассажиры";
            car.Stop=to.Level;
            return car.Moving?"Лифт вызван":"Кабина на этаже";
        }
        closeAt[door.Id]=game.Now+4;
        return door.Title+" • открытие";
    }

    public void Tick(Rules game,float dt)
    {
        foreach(var h in Passage.Doors)
        {
            var cell=Passage.Cells[h.B];
            bool allow=cell.Lift<0 ? closeAt[h.Id]>game.Now :
                !Cars[cell.Lift].Moving && Cars[cell.Lift].Stop==cell.Level;
            if(!allow && Open[h.Id]>=.9f && Straddles(game,h))allow=true;
            Open[h.Id]=Math.Clamp(Open[h.Id]+(allow?2f:-2f)*dt,0,1);
        }
        for(int i=0;i<2;i++)
        {
            var car=Cars[i];
            if(!car.Moving || Blocked(game,i))continue;
            bool shut=true;
            for(int j=0;j<5;j++)if(Open[gates[i,j]]>0)shut=false;
            if(!shut)continue;
            float next=car.Z+Math.Clamp(Passage.Stops[car.Stop]-car.Z,-180*dt,180*dt);
            foreach(var p in game.Crew)
            {
                if(p.Body!=null || Passenger(p.Feet)!=i)continue;
                p.Feet=new(p.Feet.Flat(),next+1);
                Locate(p);
                if(next==Passage.Stops[car.Stop])p.Tell(Passage.Titles[car.Stop]+" • выход");
            }
            car.Z=next;
        }
    }

    public void Walk(Rules game,Player p,float dt)
    {
        if(p.Pod is { } pod)
        {
            pod.Time+=dt;
            float t=Math.Clamp(pod.Time/27,0,1);
            float z=pod.From.Z+(pod.Finish-pod.From.Z)*(t*t*(3-2*t));
            p.Feet=new(pod.From.Flat(),z);
            if(t==1)
            {
                p.Feet=new(pod.From.Flat(),pod.Finish);
                p.Pod=null;
                p.Yaw=-90;
                Rules.StopInput(p);
                p.Tell(Passage.Titles[pod.Target]);
            }
            Locate(p);
            return;
        }
        int lift=Passenger(p.Feet);
        if((lift>=0 && Cars[lift].Moving) || p.Tool==5 || game.Now-p.InputAt>.45 ||
            p.Forward==0 && p.Strafe==0)return;
        var f=P.Heading(p.Yaw);
        var move=(f*p.Forward+new P(f.Y,-f.X)*p.Strafe).Unit();
        float speed=p.Sprint ? p.Profile switch {1=>246,2=>214,_=>225} : 150;
        if(game.Carrying(p))speed*=p.Profile==2?1:p.Profile==1?.8f:.9f;
        int n=(int)Math.Ceiling(speed*dt/8);
        if(n==0)return;
        var d=move*(speed*dt/n);
        for(int i=0;i<n;i++)
        {
            Step(game,p,new(d.X,0));
            Step(game,p,new(0,d.Y));
        }
        Locate(p);
        if(game.Cargo(p) is Crate cargo && p.Pos.Distance(new(0,296))<78 && game.Flight.Route==2)
            cargo.Checked=true;
    }

    // A crossing is possible only through a matching portal on both sides.
    // Re-check the entrant's own clearance even while another player holds the door.
    void Step(Rules game,Player p,P delta)
    {
        if(delta==default)return;
        var here=Passage.Find(p.Feet);
        if(here==null)return;
        var target=p.Feet.Flat()+delta;
        const float margin=Passage.Radius+4;
        if(!here.Contains(target,margin))
        {
            bool valid=false;
            foreach(var gate in Passage.Exits[here.Id])
            {
                if(Math.Abs(gate.Depth(target))>margin+9 || gate.Lateral(target)>gate.Width/2f-margin ||
                    Open[gate.Id]<.97f)continue;
                var dest=Passage.Cells[gate.Other(here.Id)];
                if(dest.Room!=0 && !game.Access(p,dest.Room))continue;
                if(dest.Lift>=0 && (Cars[dest.Lift].Moving || Cars[dest.Lift].Stop!=here.Level))continue;
                if(!here.Contains(target) && !dest.Contains(target))continue;
                if(here==Passage.DockCell && (game.Carrying(p)||p.Tool!=0))continue;
                valid=true;
                break;
            }
            if(!valid)return;
        }
        if(here==Passage.Range && target.X>=Passage.Range.X-Passage.Range.Width/2+margin &&
            !Deck.Free(Passage.Arena(new(target,301)),Passage.Radius))return;
        if(Passage.Obstacles[here.Id].Any(x=>x.Blocks(target,Passage.Radius)))return;
        p.Feet=new(target,p.Feet.Z);
    }
}
