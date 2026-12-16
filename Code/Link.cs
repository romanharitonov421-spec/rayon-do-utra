using System;
using System.Linq;

namespace Rayon;

// Public wire format. No account keys, balances, answers or officer lists.
public sealed record Actor(int Id,string Tag,P At,float Yaw,int Room,int Job,int Face,int Suit,int Badge,int Light,int Tool,int Signal);
public sealed class Frame
{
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
    public static Frame Capture(Rules g,long n)
    {
        var d=g.Duty;var f=g.Flight;var m=g.Field;
        int Seconds(double until)=>(int)Math.Max(0,Math.Ceiling(until-g.Now));
        return new(){
            Number=n,Crew=g.Crew.Select(q=>new Actor(q.Id,q.Tag,q.Pos,q.Yaw,q.Room,q.Job,q.Record.Face,q.Record.Suit,q.Record.Badge,q.Record.Light,q.Tool,
                m!=null&&q.Job==3&&!m.Posts[2].Ready?Math.Clamp(100-(int)(q.Pos.Distance(Rules.Signals[m.Site])/12),0,100):-1)).ToArray(),
            Points=g.Outdoor().ToArray(),Stock=g.Data.Stock,Shift=g.Shift,Dark=g.Blackout,
            Status=Rules.Shifts[g.Shift]+"   /   "+g.Alert,
            Duty=d==null?$"Дежурство через {Seconds(g.NextJob)} с":$"{Rules.Titles[d.Key]}   {d.Count()}/{d.Sites.Length}   {Seconds(d.End)} с",
            Sortie=f==null?"":$"Вылет   {((f.Route==0?f.Selected:f.Route)==1?"платформа":"коридор")}   {(f.Route==0?"без питания":"в сети")}   {Seconds(f.End)} с",
            Posts=m==null?"":$"Рейс 17   {m.Posts.Count(t=>t.Ready)}/6   {Seconds(m.End)} с",
            Latest=g.Data.Log.FirstOrDefault()??"Гарнизон готов"
        };
    }
}
