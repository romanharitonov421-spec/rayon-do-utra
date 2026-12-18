using System;
using System.Linq;

namespace Rayon;

// Public wire format. No account keys, balances, answers or officer lists.
public sealed record Actor(int Id,string Tag,P At,float Yaw,int Room,int Job,Uniform Garb,int Light,int Tool,int Signal,Point3 Feet=default,bool InPod=false);
public sealed class Frame
{
    public float[] Hatches {get;set;}
    public float[] Elevators {get;set;}
    public CombatFrame Combat {get;set;}
    public long Number {get;set;}
    public Actor[] Crew {get;set;}
    public Port[] Points {get;set;}
    public int[] Stock {get;set;}
    public int Shift {get;set;}
    public bool Dark {get;set;}
    public string Status {get;set;}
    public string Duty {get;set;}
    public string Sortie {get;set;}
    public string Posts {get;set;}
    public string Latest {get;set;}
    public static Frame Capture(Rules g,long n,bool deck=false)
    {
        var d=g.Duty;var f=g.Flight;var m=g.Field;
        int Seconds(double until)=>(int)Math.Max(0,Math.Ceiling(until-g.Now));
        return new(){
            Hatches=deck?null:g.TravelDeck?.Open.ToArray(),
            Elevators=deck?null:g.TravelDeck?.Cars.Select(c=>c.Z).ToArray(),
            Combat=deck && g.Battle!=null?CombatFrame.Capture(g.Battle):null,
            Number=n,Crew=g.Crew.Where(q=>(q.Body!=null)==deck).Select(q=>new Actor(q.Id,q.Tag,q.Pos,q.Yaw,q.Room,q.Job,g.UniformFor(q.Record),q.Record.Light,q.Tool,
                m!=null&&q.Trained(3)&&!m.Posts[2].Ready?Math.Clamp(100-(int)(q.Pos.Distance(Rules.Signals[m.Site])/12),0,100):-1,q.Feet,q.Pod!=null)).ToArray(),
            Points=deck?Array.Empty<Port>():g.Outdoor().ToArray(),Stock=g.Data.Stock,Shift=g.Shift,Dark=g.Blackout,
            Status=Rules.Shifts[g.Shift]+"   /   "+g.Alert,
            Duty=d==null?$"Дежурство через {Seconds(g.NextJob)} с":$"{Rules.Titles[d.Key]}   {d.Count()}/{d.Sites.Length}   {Seconds(d.End)} с",
            Sortie=f==null?"":$"Вылет   {((f.Route==0?f.Selected:f.Route)==1?"платформа":"коридор")}   {(f.Route==0?"без питания":"в сети")}   {Seconds(f.End)} с",
            Posts=m==null?"":$"Рейс 17   {m.Posts.Count(t=>t.Ready)}/6   {Seconds(m.End)} с",
            Latest=g.Data.Log.FirstOrDefault()??"Гарнизон готов"
        };
    }
}
