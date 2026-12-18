namespace Rayon;

public sealed record Goal(string Key,string Name,int Cell,P At,bool Access=true,bool Job=false);
public sealed record Marker(int Level,P At,string Instruction="");
public sealed record Course(string Key,string Title,string Hint,List<Marker> Path,bool Blocked=false);

public static class Routes
{
    static Goal AtDesk(Rules game,Player p,int room,string key,string title,bool job)
    {
        Cabin c=Passage.Rooms[room];
        return new(key,title,c.Id,Passage.Desk(c),game.Access(p,room),job);
    }

    public static IEnumerable<Goal> Targets(Rules g,Player p,Port[] active)
    {
        if(p.Record.ShipRound<3)
        {
            int room=new[]{2,3,1}[p.Record.ShipRound];
            yield return AtDesk(g,p,room,"round","Обход · "+Station.Rooms[room],true);
        }
        foreach(var t in active)
        {
            if(t.Key is "round" or "miro" or "helper" or "freight" or "ship")continue;
            if(t.Key=="post" && t.Id!=p.Job || t.Key=="antenna" && p.Job!=3)continue;
            bool delivery=g.Duty?.Carrier.Contains(p.Id)==true;
            if(t.Key=="deposit" && !delivery || t.Key=="collect" && delivery)continue;
            if(t.Key=="clinic" && p.Tool!=2 || t.Key=="bay" && p.Tool!=4)continue;
            if(t.Key=="crate" && g.Carrying(p))continue;
            yield return new(t.Key+t.Id,t.Name,Passage.DockCell.Id,ShipLayout.Cells[0].World(t.At).Flat(),true,true);
        }
        if(g.Flight?.Route==2 && g.Cargo(p) is {Checked:false})
            yield return new("gate","Проверка груза",Passage.DockCell.Id,ShipLayout.Cells[0].World(new(0,296)).Flat(),true,true);
        for(int i=1;i<=12;i++)yield return AtDesk(g,p,i,"room"+i,Station.Rooms[i],false);
        yield return new("defense","Тир и оборона",Passage.Range.Id,ShipLayout.Cells[13].World(Deck.Starts[0]).Flat());
        foreach(var t in DockPorts)
            yield return new(t.Key,t.Name,Passage.DockCell.Id,ShipLayout.Cells[0].World(t.At).Flat(),true,
                t.Key is "launch" or "desk" || g.Flight!=null && t.Key is ("load" or "power" or "dock" or "go" or "radio"));
        var bridge=Passage.Cells.Single(x=>x.Kind=="flagship");
        yield return new("bridge","Капитанский мостик",bridge.Id,Passage.Desk(bridge),g.Access(p,6));
        for(int i=0;i<2;i++)
        {
            var c=Passage.Shuttles[i,0];
            yield return new("express"+i,c.Title,c.Id,c.Center);
        }
        var corridor=Passage.Cells.Single(x=>x.Kind=="walk" && x.X==0 && x.Level==2);
        yield return new("transit","Пост транзита",corridor.Id,corridor.Center);
    }
    public static readonly Port[] DockPorts=Station.Ports.Where(t=>t.Key is not ("door" or "exit" or "panel" or "base")).ToArray();

    readonly record struct Edge(int Next,int Gate,string Action,float Cost);
    static IEnumerable<Edge> Connections(Rules g,Player p,Cabin c)
    {
        foreach(var h in Passage.Exits[c.Id])
        {
            var to=Passage.Cells[h.Other(c.Id)];
            if(to.Room!=0 && !g.Access(p,to.Room))continue;
            yield return new(to.Id,h.Id,"",c.Center.Distance(h.Center)+h.Center.Distance(to.Center)+55);
        }
        if(c.Lift>=0)
        {
            if(c.Level>0)yield return new(Passage.Lifts[c.Lift,c.Level-1].Id,-1,"Shift + E · вниз",450);
            if(c.Level<4 && (c.Level!=3 || g.Access(p,6)))
                yield return new(Passage.Lifts[c.Lift,c.Level+1].Id,-1,"E · вверх",450);
        }
        if(c.Shuttle>=0 && (c.Level==5 || g.Access(p,6)) && !g.Carrying(p) && p.Tool==0)
            yield return new(Passage.Shuttles[c.Shuttle,c.Level==3?1:0].Id,-1,"E · экспресс",4050);
    }

    public static Course Plan(Rules g,Player p,Goal goal)
    {
        Course Stop(string reason,bool blocked=true) => new(goal?.Key??"",goal?.Name??"Навигация",reason,[],blocked);
        if(goal==null)return Stop("M · выберите цель",false);
        if(!goal.Access)return Stop("Нет допуска или каюта занята");
        if(p.Pod!=null)return Stop($"Экспресс · {Math.Ceiling(27-p.Pod.Time)} с",false);
        int car=g.TravelDeck.Passenger(p.Feet);
        if(car>=0 && g.TravelDeck.Cars[car].Moving)return Stop("Лифт в пути",false);
        var start=Passage.Find(p.Feet);
        if(start==null)return Stop("Ожидайте остановки",false);
        if(start==Passage.DockCell && goal.Cell!=start.Id && (g.Carrying(p)||p.Tool!=0))
            return Stop("Освободите руки · R");

        var queue=new PriorityQueue<int,float>();
        var distances=new float[Passage.Cells.Count];
        Array.Fill(distances,float.MaxValue);
        var previous=new (int From,Edge Step)[distances.Length];
        distances[start.Id]=0;
        queue.Enqueue(start.Id,0);
        while(queue.TryDequeue(out int id,out float score))
        {
            if(id==goal.Cell)break;
            if(distances[id]<score)continue;
            foreach(var edge in Connections(g,p,Passage.Cells[id]))
            {
                float cost=score+edge.Cost;
                if(distances[edge.Next]<=cost)continue;
                distances[edge.Next]=cost;
                previous[edge.Next]=(id,edge);
                queue.Enqueue(edge.Next,cost);
            }
        }
        if(distances[goal.Cell]==float.MaxValue)return Stop("Закрыт переход");
        var steps=new Stack<(int From,Edge Step)>();
        for(int id=goal.Cell;id!=start.Id;id=previous[id].From)steps.Push(previous[id]);

        var markers=new List<Marker>();
        foreach(var (from,edge) in steps)
        {
            var a=Passage.Cells[from];
            var b=Passage.Cells[edge.Next];
            if(edge.Gate<0)
            {
                markers.Add(new(a.Level,a.Center,edge.Action+" · "+Passage.Titles[b.Level]));
                markers.Add(new(b.Level,b.Center));
                continue;
            }
            var h=Passage.Doors[edge.Gate];
            var v=(h.Center-a.Center).Unit();
            if(h.AcrossX)v=new(Math.Sign(v.X),0);else v=new(0,Math.Sign(v.Y));
            float lateral=h.Lateral(p.Feet.Flat());
            if(markers.Count==0 && lateral>h.Width*.5f-22)
                markers.Add(new(a.Level,h.Center-v*78));
            bool open=g.TravelDeck.Open[h.Id]>=.97f;
            markers.Add(new(a.Level,h.Center+v*(open?36:0),
                open ? "Пройдите · "+b.Title : a.Lift>=0 ? "Дождитесь открытия" : b.Lift>=0 ? "E · вызвать "+b.Title : "E · "+b.Title));
        }
        Cabin last=Passage.Cells[goal.Cell];
        markers.Add(new(last.Level,goal.At,goal.Key=="defense"?"B · арсенал":goal.Key=="bridge"?"E · Тактический стол":"E · "+goal.Name));
        markers.InsertRange(0,FloorRoute.Detour(start,p.Feet.Flat(),markers[0].At));
        var first=markers[0];
        float dist=p.Feet.Flat().Distance(first.At);
        string hint=first.Instruction;
        if(dist>(markers.Count==1?50:135) || hint=="")hint=$"{Math.Max(1,(int)Math.Ceiling(dist/40))} м · "+
            (first.Instruction.Length>0?first.Instruction:"Выровняйтесь перед дверью");
        return new(goal.Key,goal.Name,hint,markers);
    }
}
