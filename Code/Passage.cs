using System;
using System.Linq;

namespace Rayon;

public sealed record Hatch(int X,int Y,int Z,int W,int D,int H,string Name,int Service,int Lift)
{
    public P At=>new(X,Y);
    public P Axis=>W>D?new(0,1):new(1,0);
    public float Depth(P p)=>(W>D?p.Y-Y:p.X-X)*(Service<0?-1:1);
    public float Across(P p)=>Math.Abs(W>D?p.X-X:p.Y-Y);
    public int Room=>Math.Abs(Service);
    public string Title=>Lift>=0?"Лифт "+(Lift+1):Room>0?Station.Rooms[Room]:Name;
    public bool Level(Point3 p)=>Math.Abs(p.Z-Z)<48;
    public bool InDoor(Point3 p)=>Level(p)&&Math.Abs(Depth(p.Flat()))<Math.Min(W,D)/2+15 && Across(p.Flat())<Math.Max(W,D)/2+14;
    public bool Inside(Point3 p)=>Room>0&&Level(p)&&Depth(p.Flat()) is >0 and <200 && Across(p.Flat())<100;
    public Point3 Terminal=>new(At+Axis*(Math.Sign(Service)*128),Room==4?Z-16:Z);
}

public static partial class Passage
{
    public static readonly int[] Stops=[-3936,-3648,-2944,-2512,-1344];
    public static readonly P[] Shafts=[new(-6288,-4272),new(-6000,-4272)];
    public static readonly Point3 Spawn=new(-6288,-4464,-3647);
    public static bool Cabin(P pos,int lift,float margin=0)
    {
        var d=pos-Shafts[lift];
        return Math.Abs(d.X)<128+margin && Math.Abs(d.Y)<128+margin;
    }
    public static int Channel(Hatch h,P at)=>h.Room is 6 or 8
        ?Math.Clamp((int)MathF.Round((at.X-h.X)/40)+1,0,2):0;
    public static int Call(Point3 at,float yaw)
    {
        var forward=P.Heading(yaw);
        int index=-1;
        float best=122;
        for(int i=0;i<Doors.Length;i++)
        {
            var h=Doors[i];
            if(!h.Level(at))continue;
            var d=h.At-at.Flat();
            float dist=d.Length();
            if(dist>=best || dist>25 && d.X*forward.X+d.Y*forward.Y<.55f*dist)continue;
            index=i;best=dist;
        }
        return index;
    }
    public static string DeckName(float z)
    {
        if(Math.Abs(z-1088)<48)return "Мостик";
        if(Math.Abs(z+3408)<48)return "Док";
        for(int i=0;i<Stops.Length;i++)if(Math.Abs(z-Stops[i])<48)return "Палуба "+(i+1);
        return "Z "+MathF.Round(z);
    }
    public static bool Dock(Point3 at)=>Math.Abs(at.Z+3408)<24 && Math.Abs(at.X+6112)<950 && Math.Abs(at.Y+576)<660;
    public static P Arena(Point3 at)=>new(6310+(at.Y+2912)/.78f,-(at.X+4256)/.78f);
    public static bool BattleEntry(Point3 at)=>Math.Abs(at.Z+3648)<6 && Deck.Free(Arena(at),24);
    public static P Local(Point3 at)=>new(45+(at.Y+576)/.44f,750-(at.X+6112)/.44f);
    public static int Riding(Point3 at)
    {
        for(int i=0;i<Shafts.Length;i++)if(Cabin(at.Flat(),i,-14) && at.Z>=Stops[0]-4 && at.Z<=Stops[^1]+5)return i;
        return -1;
    }
}

// The BSP connects the bridge towers by teleport triggers. Each express cabin
// instead has its own enclosed travel volume and a continuous server track.
public sealed class Express
{
    public static readonly Point3[] Pads=[
        new(-6624,-4336,-2511),new(-6896,-6272,1089),
        new(-5664,-4336,-2511),new(-5392,-6272,1089)
    ];
    public static int Nearby(Point3 at)=>Array.FindIndex(Pads,v=>(at-v).Length()<48);
    public Point3 From,To;
    public float Elapsed;
    public void Advance(Player p,float dt)
    {
        Elapsed+=dt;
        float t=Math.Clamp(Elapsed/27,0,1);
        p.Feet=From+(To-From)*(t*t*(3-2*t));
        if(t>=1)
        {
            p.Pod=null;
            p.Tell(To.Z>0?"Мостик":"Четвёртая палуба");
            Rules.StopInput(p);
        }
    }
}

public sealed class Car
{
    public float Z=Passage.Stops[1];
    public int Stop=1;
    public bool Moving=>Z!=Passage.Stops[Stop];
}

public sealed class Transit
{
    public readonly Car[] Cars=[new(),new()];
    public readonly float[] Open=new float[Passage.Doors.Length];
    readonly double[] closeAt=new double[Passage.Doors.Length];
    // The host supplies a swept hull against the mounted BSP. No client coordinates are accepted.
    public Func<Point3,P,Point3?> Sweep;
    public Func<Point3,Point3,bool> Sight;

    public void Spawn(Player p)
    {
        p.Feet=p.Record?.Bunk==true?Passage.Doors.First(h=>h.Room==7).Terminal:Passage.Spawn;
        p.Yaw=90;
        Locate(p);
    }
    internal static void Locate(Player p)
    {
        p.Room=0;
        foreach(var h in Passage.Doors)if(h.Inside(p.Feet)){p.Room=h.Room;break;}
        p.Pos=Passage.Dock(p.Feet)?Passage.Local(p.Feet):p.Feet.Flat();
    }
    bool Obstructed(Rules game,int lift)=>game.Crew.Any(q=>q.Body==null &&
        Math.Abs(q.Feet.Z-Cars[lift].Z)<48 && Passage.Cabin(q.Feet.Flat(),lift,30) && !Passage.Cabin(q.Feet.Flat(),lift,-15));

    public string Use(Rules game,Player p,bool reverse)
    {
        if(Sweep==null || Sight==null)return "Ожидайте загрузки корабля";
        if(p.Pod!=null)return "Экспресс в пути";
        int platform=Express.Nearby(p.Feet);
        if(platform>=0)
        {
            if(platform%2==0 && !game.Access(p,6))return "На мостик нужен допуск штаба";
            var target=Express.Pads[platform^1];
            if(!Sight(p.Feet,Express.Pads[platform]) || Sweep(target,target.Flat()) is not Point3 landing ||
                Math.Abs(landing.Z-target.Z)>3)return "Посадочная площадка недоступна";
            if(game.Carrying(p)||p.Tool!=0)return "Освободите руки";
            if(game.Crew.Any(q=>q.Pod!=null && Math.Sign(q.Pod.From.X+6144)==Math.Sign(target.X+6144)))return "Линия занята";
            p.Pod=new Express{From=p.Feet,To=landing};
            Rules.StopInput(p);
            return "Экспресс • 27 с";
        }
        int lift=Passage.Riding(p.Feet);
        if(lift>=0)
        {
            var car=Cars[lift];
            if(car.Moving)return "Лифт в пути";
            if(Obstructed(game,lift))return "Освободите порог";
            int target=car.Stop+(reverse?-1:1);
            if(target<0 || target>=Passage.Stops.Length)return "Конечная остановка";
            if(target==4 && game.Crew.Any(q=>q.Body==null && Passage.Riding(q.Feet)==lift && !game.Access(q,6)))
                return "На верхнюю палубу нужен допуск штаба всем пассажирам";
            car.Stop=target;
            return "Палуба "+(target+1);
        }
        int i=Passage.Call(p.Feet,p.Yaw);
        if(i<0)return null;
        var h=Passage.Doors[i];
        if(!Sight(p.Feet,new(h.At,h.Z)))return "Нет прямой видимости";
        if(h.Room>0 && !h.Inside(p.Feet) && !game.Access(p,h.Room))return "Нет допуска • "+h.Title;
        if(h.Lift>=0)
        {
            var car=Cars[h.Lift];
            if(car.Moving || Obstructed(game,h.Lift))return "Лифт занят";
            if(car.Z!=h.Z && game.Crew.Any(q=>q.Body==null && Passage.Riding(q.Feet)==h.Lift))return "В кабине пассажиры";
            car.Stop=Array.IndexOf(Passage.Stops,h.Z);
            if(car.Moving)return "Лифт вызван";
        }
        closeAt[i]=game.Now+4;
        return h.Title+" • открытие";
    }
    public void Tick(Rules game,float dt)
    {
        for(int i=0;i<Open.Length;i++)
        {
            var h=Passage.Doors[i];
            bool open=h.Lift<0?game.Now<closeAt[i]:!Cars[h.Lift].Moving && Cars[h.Lift].Z==h.Z;
            if(!open && Open[i]>.8f && game.Crew.Any(p=>p.Body==null && h.InDoor(p.Feet)))open=true;
            Open[i]=Math.Clamp(Open[i]+(open?2:-2)*dt,0,1);
        }
        for(int i=0;i<Cars.Length;i++)
        {
            var car=Cars[i];
            if(!car.Moving || Obstructed(game,i))continue;
            bool shut=true;
            for(int j=0;j<Open.Length;j++)if(Passage.Doors[j].Lift==i && Open[j]>0)shut=false;
            if(!shut)continue;
            float delta=Math.Clamp(Passage.Stops[car.Stop]-car.Z,-180*dt,180*dt);
            car.Z+=delta;
            foreach(var p in game.Crew)
                if(p.Body==null && Passage.Riding(p.Feet)==i)
                {
                    p.Feet=new(p.Feet.Flat(),car.Z+1);
                    Locate(p);
                }
        }
    }
    public void Walk(Rules game,Player p,float dt)
    {
        if(p.Pod!=null)
        {
            p.Pod.Advance(p,dt);
            Locate(p);
            return;
        }
        if(Sweep==null || p.Tool==5 || game.Now-p.InputAt>.45 || p.Forward==0&&p.Strafe==0)return;
        var f=P.Heading(p.Yaw);
        var delta=(f*p.Forward+new P(f.Y,-f.X)*p.Strafe).Unit()*(dt*(p.Sprint?225:150));
        int count=(int)Math.Ceiling(delta.Length()/10);
        for(int k=0;k<count;k++)
        {
            Step(game,p,new(delta.X/count,0));
            Step(game,p,new(0,delta.Y/count));
        }
        Locate(p);
        if(game.Cargo(p)!=null && p.Pos.Distance(new(0,296))<78 && game.Flight.Route==2)game.Cargo(p).Checked=true;
    }
    void Step(Rules game,Player p,P delta)
    {
        if(delta==default)return;
        var at=p.Feet;
        var to=at.Flat()+delta;
        var next=new Point3(to,at.Z);
        for(int j=0;j<Passage.Doors.Length;j++)
        {
            var h=Passage.Doors[j];
            if(!h.Level(at))continue;
            if(h.InDoor(next) && Open[j]<.95f)return;
            if(h.Room>0 && !h.Inside(at) && h.Inside(next) && !game.Access(p,h.Room))return;
        }
        for(int i=0;i<Cars.Length;i++)
        {
            if(at.Z<Passage.Stops[0]-5 || at.Z>Passage.Stops[^1]+5 || !Passage.Cabin(to,i,14))continue;
            var car=Cars[i];
            if(Math.Abs(car.Z-at.Z)>5 || car.Moving && !Passage.Cabin(to,i,-16))return;
            if(Passage.Cabin(to,i,-1) && Passage.Cabin(at.Flat(),i,14))
            {
                p.Feet=new(to,car.Z+1);
                return;
            }
        }
        if(Sweep(at,to) is Point3 end)p.Feet=end;
    }
}
