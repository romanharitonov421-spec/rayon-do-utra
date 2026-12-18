using System;
using System.Collections.Generic;
using System.Linq;

namespace Rayon;

public sealed partial class Rules
{
    // Private to the connection. Never accept this mask as authorization for Use or Walk.
    public int MapFlags(Player p)
    {
        if(p.Id==0)return 0;
        int mask=0;
        for(int i=1;i<=12;i++)if(Access(p,i))mask|=1<<i;
        if(p.Record.ShipRound<Rounds.Length)mask|=Rounds[p.Record.ShipRound].Id<<16;
        if(Cargo(p) is { Checked:false } && Flight.Route==2)mask|=Navigator.Gate;
        if(Carrying(p) || p.Tool!=0)mask|=Navigator.HandsFull;
        if(Duty?.Carrier.Contains(p.Id)==true)mask|=Navigator.Deliver;
        return mask;
    }
}

public sealed record MapGoal(string Key,string Name,Point3 At,int Room=0,bool Task=false);
public readonly record struct Waypoint(Point3 At,string Action="");

public sealed class Navigator
{
    public const int HandsFull=1<<20,Deliver=1<<21,Gate=1<<22;
    public static readonly string[] Names=["01","02","Док","03","04","05","Мостик"];
    public static int Level(float z)=>z switch {
        < -3792=>0, < -3528=>1, < -3176=>2, < -2728=>3, < -1928=>4, < -128=>5, _=>6
    };
    public static string Floor(float z)=>Level(z) switch {2=>"Док",6=>"Мостик",var n=>"Палуба "+Names[n]};
    public static bool Allowed(int flags,int room)=>room==0 || (flags&(1<<room))!=0;

    public sealed record Region(Point3 Min,int W,int D,int Room)
    {
        public Point3 Center=>Min+new Point3(W*.5f,D*.5f,0);
        public float Distance(Point3 p)
        {
            float x=p.X-Math.Clamp(p.X,Min.X,Min.X+W);
            float y=p.Y-Math.Clamp(p.Y,Min.Y,Min.Y+D);
            float z=p.Z-Min.Z;
            return x*x+y*y+4*z*z;
        }
    }
    readonly record struct Edge(int To,Point3 Via,string Action="",int Permit=0,bool ExpressOnly=false);
    public readonly List<Region> Areas=new();
    readonly List<List<Edge>> links=new();
    readonly int[,] cars=new int[2,5];
    int surveyed;
    int Add(Region area)
    {
        Areas.Add(area);links.Add(new());
        return Areas.Count-1;
    }
    public Navigator()
    {
        var rows=Survey.Mesh.Split('\n').Select(l=>l.Split(' ').Select(int.Parse).ToArray()).ToArray();
        foreach(var a in rows)Add(new(new(a[0],a[1],a[2]),a[3],a[4],a[5]));
        surveyed=Areas.Count;
        for(int i=0;i<rows.Length;i++)
        {
            var a=rows[i];
            for(int j=6;j<a.Length;j+=4)
            {
                var at=new Point3(a[j+1],a[j+2],a[j+3]);
                links[i].Add(new(a[j],at));links[a[j]].Add(new(i,at));
            }
        }
        for(int c=0;c<2;c++)for(int s=0;s<5;s++)
        {
            int car=cars[c,s]=Add(new(new(Passage.Shafts[c],Passage.Stops[s]),0,0,0));
            foreach(var h in Passage.Doors.Where(h=>h.Lift==c && h.Z==Passage.Stops[s]))
            {
                var outAt=new Point3(h.At+new P(0,Math.Sign(h.Y+4272)*56),h.Z);
                int hall=Nearest(outAt);
                if(hall<0)continue;
                links[hall].Add(new(car,outAt,$"Лифт {c+1} • E у двери, войдите"));
                links[car].Add(new(hall,outAt,"Выйдите из лифта"));
            }
            if(s==0)continue;
            int lower=cars[c,s-1];
            links[lower].Add(new(car,Areas[lower].Min,"E вверх • "+(s+1),s==4?6:0));
            links[car].Add(new(lower,Areas[car].Min,"Shift + E вниз • "+s));
        }
        for(int i=0;i<Express.Pads.Length;i++)
        {
            var from=Express.Pads[i];
            int a=Nearest(from),b=Nearest(Express.Pads[i^1]);
            if(a>=0 && b>=0)links[a].Add(new(b,from,"E • экспресс",i%2==0?6:0,true));
        }
    }

    int Nearest(Point3 p)
    {
        float best=56*56;
        int index=-1;
        for(int i=0;i<surveyed;i++)
        {
            var r=Areas[i];
            if(Math.Abs(p.Z-r.Min.Z)>26)continue;
            float d=r.Distance(p);
            if(d<best){best=d;index=i;}
        }
        return index;
    }

    public List<Waypoint> Route(Point3 feet,MapGoal goal,int flags,out string problem)
    {
        problem="";
        int lift=Passage.Riding(feet);
        int start=Nearest(feet),end=Nearest(goal.At);
        if(lift>=0)
        {
            int stop=Array.FindIndex(Passage.Stops,z=>Math.Abs(z-feet.Z)<5);
            if(stop<0){problem="Лифт в пути";return new();}
            start=cars[lift,stop];
        }
        if(!Allowed(flags,goal.Room)){problem="Нет допуска или каюта занята";return new();}
        if(start<0 || end<0){problem="Вне измеренной зоны";return new();}
        int n=Areas.Count;
        var cost=new float[n];Array.Fill(cost,float.PositiveInfinity);
        var prev=new int[n];var entry=new Edge[n];
        var queue=new PriorityQueue<int,float>();
        cost[start]=0;queue.Enqueue(start,0);
        while(queue.TryDequeue(out int a,out float total))
        {
            if(total>cost[a])continue;
            if(a==end)break;
            foreach(var edge in links[a])
            {
                int b=edge.To;
                if(!Allowed(flags,edge.Permit) || edge.ExpressOnly && (flags&HandsFull)!=0)continue;
                if(Areas[b].Room!=Areas[a].Room && !Allowed(flags,Areas[b].Room))continue;
                float length=(Areas[a].Center-edge.Via).Length()+(edge.Via-Areas[b].Center).Length();
                float next=total+length+(edge.Action.Length>0?120:0);
                if(next>=cost[b])continue;
                cost[b]=next;prev[b]=a;entry[b]=edge;queue.Enqueue(b,next);
            }
        }
        if(!float.IsFinite(cost[end]))
        {
            problem=(flags&HandsFull)!=0 && Level(goal.At.Z)!=Level(feet.Z) && (Level(goal.At.Z)==6 || Level(feet.Z)==6)
                ?"Освободите руки для экспресса":"Нет доступного прохода";
            return new();
        }
        var result=new List<Waypoint>{new(goal.At)};
        for(int i=end;i!=start;i=prev[i])
        {
            var e=entry[i];
            if(i>=surveyed)result.Add(new(Areas[i].Center));
            if(e.ExpressOnly)result.Add(new(Express.Pads[Array.IndexOf(Express.Pads,e.Via)^1]));
            result.Add(new(e.Via,e.Action));
        }
        result.Reverse();
        return result;
    }
}
