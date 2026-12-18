using Rayon;

static class MapChecks
{
    internal static void Run()
    {
        var nav=new Navigator();
        const int all=0x1ffe;
        void Check(bool ok,string detail){if(!ok)throw new Exception("Карта • "+detail);}
        List<Waypoint> Path(Point3 at,int flags=all)
        {
            var route=nav.Route(Passage.Spawn,new("test","test",at),flags,out var why);
            Check(route.Count>0 && route[^1].At==at,$"{at} • {why}");
            return route;
        }
        foreach(var door in Passage.Doors.Where(h=>h.Room>0))
        {
            var route=Path(door.Terminal);
            if(door.Room==3)Check(route.Any(w=>w.Action.Contains("Лифт")),"медблок через лифт");
        }
        var game=new Rules(new Archive(),1800000000){OnShip=true,TravelDeck=new Transit()};
        var p=game.Join("map");
        game.Act(p,"register",1,value:"Роман");
        int rights=game.MapFlags(p);
        var store=Passage.Doors.First(h=>h.Room==5);
        Check(nav.Route(Passage.Spawn,new("store","",store.Terminal,5),rights,out _).Count==0,"закрытый склад");
        Check(nav.Route(Passage.Spawn,new("bridge","",Express.Pads[1]),rights,out _).Count==0,"закрытый мостик");
        Check(Path(Express.Pads[1]).Any(w=>w.Action.Contains("экспресс")),"экспресс");
        foreach(var at in Rules.Posts.Concat(Rules.Signals).Append(Rules.Clinic).Append(Rules.Bay))
            Path(ShipLayout.Cells[0].World(at),rights);
        Path(ShipLayout.Cells[13].Floor,rights);
        var map=new Itinerary{Flags=rights};
        void Refresh()
        {
            map.Flags=game.MapFlags(p);
            var f=Frame.Capture(game,1);
            map.Refresh(f.Crew.Single(),f);
        }
        Refresh();
        Check(map.Target?.Room==2 && map.Steps.Count>0,"этап Академии");
        p.Record.ShipRound=1;Refresh();
        Check(map.Target?.Room==3 && map.Steps.Any(w=>w.Action.Contains("Лифт")),"следующий этап");
        map.Select("room5");Check(map.Problem!="" && map.Steps.Count==0,"склад недоступен");
        p.Quartermaster=true;Refresh();Check(map.Steps.Count>0,"новый допуск");
        p.Quartermaster=false;Refresh();Check(map.Steps.Count==0,"отзыв");
        game.Duty=new Operation{Key="repair",Sites=[new(820,1100)],Done=[false],Carrier=[0],End=80};
        Refresh();map.Select("node0");
        Check(map.Target?.At==ShipLayout.Cells[0].World(game.Duty.Sites[0]) && map.Steps.Count>0,"аварийный пульт");
        var plot=new DeckPlot();
        for(int i=0;i<Navigator.Names.Length;i++)
        {
            map.Zoom=0;map.ShowDeck(i);plot.Draw(map,90);
            Check(float.IsFinite(plot.Scale) && plot.Scale>0 && plot.Pixels.Any(b=>b==0x56),"отрисовка "+i);
        }
        map.Center();map.Zoom=1;plot.Draw(map,90);
        Check(plot.Pixel(p.Feet)==new P(320,255),"метка игрока");
        game.Duty=null;Refresh();Check(map.Target==null && map.Steps.Count==0,"сброс завершённого задания");
        map.Select("room3");p.Feet=new(Passage.Shafts[0],-3200);Refresh();
        Check(map.Problem=="Лифт в пути","кабина в движении");
        p.Feet=new(Passage.Shafts[0],-2943);Refresh();
        Check(map.Next().Action.Contains("вверх"),"следующая остановка");
        Check(nav.Route(new(0,0,0),map.Target,all,out _).Count==0,"неизвестная позиция");
        Console.WriteLine($"OK • навигация • {nav.Areas.Count} зон с лифтами, 12 отсеков, посты и мостик");
    }
}
