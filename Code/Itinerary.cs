using System;
using System.Collections.Generic;
using System.Linq;

namespace Rayon;

public sealed class Itinerary
{
    public readonly Navigator Chart=new();
    public int Flags;
    public Point3 Feet;
    public int Deck;
    public bool Open;
    public bool Follow=true;
    public int Zoom=1;
    public List<MapGoal> Goals=new();
    public MapGoal Target {get;private set;}
    public List<Waypoint> Steps=new();
    public string Problem="";
    public int Revision;
    Point3 planned,finish;
    int permissions=-1;
    bool started;
    string selected;
    public void ShowDeck(int deck)
    {
        Follow=false;Deck=deck;Revision++;
    }
    public void Center()
    {
        Follow=true;Deck=Navigator.Level(Feet.Z);Revision++;
    }
    public void Select(string key)
    {
        selected=key;
        Target=Goals.Find(g=>g.Key==key);
        if(Target!=null)ShowDeck(Navigator.Level(Target.At.Z));
        Revision++;Plan();
    }
    public void Cycle(bool back)
    {
        if(Goals.Count==0)return;
        int n=Goals.FindIndex(g=>g.Key==selected);
        if(n<0 && back)n=0;
        Select(Goals[(n+(back?Goals.Count-1:1))%Goals.Count].Key);
    }
    public static IEnumerable<MapGoal> ListGoals(int flags,Actor self,Frame frame)
    {
        int round=(flags>>16)&15;
        if(round>0)
        {
            var h=Passage.Doors.First(d=>d.Room==round);
            yield return new("round","Обход • "+h.Title,h.Terminal,round,true);
        }
        var dock=ShipLayout.Cells[0];
        foreach(var t in frame.Points)
        {
            if(t.Key is "round" or "miro" or "helper" or "freight" or "ship")continue;
            if(t.Key=="post" && t.Id!=self.Job || t.Key=="antenna" && self.Job!=3)continue;
            if(t.Key=="deposit" && (flags&Navigator.Deliver)==0 || t.Key=="collect" && (flags&Navigator.Deliver)!=0)continue;
            if(t.Key=="clinic" && self.Tool!=2 || t.Key=="bay" && self.Tool!=4)continue;
            if(t.Key=="crate" && (flags&Navigator.HandsFull)!=0)continue;
            yield return new(t.Key+t.Id,t.Name,dock.World(t.At),0,true);
        }
        if((flags&Navigator.Gate)!=0)yield return new("gate","Проверка груза",dock.World(new(0,296)),0,true);
        foreach(var t in Station.Ports)
        {
            if(t.Key is "desk" or "launch" || !string.IsNullOrEmpty(frame.Sortie) && t.Key is ("power" or "load" or "go" or "radio" or "dock"))
                yield return new(t.Key,t.Name,dock.World(t.At),0,true);
        }
        for(int i=1;i<=12;i++)
        {
            var h=Passage.Doors.First(d=>d.Room==i);
            yield return new("room"+i,h.Title,h.Terminal,i);
        }
        yield return new("defense","Оборона реактора",ShipLayout.Cells[13].World(Rayon.Deck.Starts[0]));
        yield return new("port","Док",dock.Floor);
        for(int i=0;i<Express.Pads.Length;i++)
            yield return new("pod"+i,(i%2==0?"Экспресс ":"Мостик ")+(i<2?"Л":"П"),Express.Pads[i],i%2==0?0:6);
    }

    public void Refresh(Actor self,Frame frame)
    {
        Feet=self.Feet;
        if(Follow)Deck=Navigator.Level(Feet.Z);
        var next=ListGoals(Flags,self,frame).ToList();
        if(Goals.Count!=next.Count || next.Where((g,i)=>Goals[i].Key!=g.Key || Goals[i].Name!=g.Name || Goals[i].Room!=g.Room).Any())Revision++;
        Goals=next;
        if(!started && Flags!=0)
        {
            started=true;
            selected=Goals.FirstOrDefault(g=>g.Task)?.Key;
        }
        Target=Goals.Find(g=>g.Key==selected);
        if(selected!=null && Target==null)
        {
            selected=null;Steps.Clear();Problem="Цель завершена или недоступна";Revision++;
            return;
        }
        if(Target!=null && (Flags!=permissions || (Feet-planned).Length()>22 || (Target.At-finish).Length()>12 ||
            Passage.Riding(Feet)!=Passage.Riding(planned) || Problem=="Лифт в пути" && Passage.Stops.Any(z=>Math.Abs(z-Feet.Z)<5)))Plan();
    }
    void Plan()
    {
        permissions=Flags;planned=Feet;Problem="";
        if(Target==null){Steps.Clear();return;}
        finish=Target.At;
        Steps=Chart.Route(Feet,Target,Flags,out Problem);
    }
    public Waypoint Next()
    {
        foreach(var w in Steps)
            if(w.Action!="" || (Feet-w.At).Length()>25)return w;
        return new(Target?.At??Feet);
    }
    public string Hint()
    {
        if(Problem!="")return Problem;
        if(Target==null)return "Выберите помещение или задачу";
        var w=Next();
        if(w.Action!="" && (Feet-w.At).Length()<80)return w.Action;
        if((Feet-Target.At).Length()<38)return "Вы на месте";
        float length=0;
        var last=Feet;
        foreach(var step in Steps){length+=(last-step.At).Length();last=step.At;}
        return $"Осталось ≈ {Math.Ceiling(length/40)} м   •   "+Navigator.Floor(Target.At.Z);
    }
}
