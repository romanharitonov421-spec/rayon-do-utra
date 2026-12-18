using System.Text.Json;
using Rayon;

internal static partial class Program
{
    static JsonElement View(Run t,Connection c=null)
    {
        using var v=JsonDocument.Parse(Wire.Encode(Projection.Snapshot(t.Game,c??t.Self,t.Ms)));
        return v.RootElement.Clone();
    }

    static void Press(Run t,string starts,string input="",Connection who=null)
    {
        var link=who??t.Self;
        var screen=link.Menu.Page;
        int button=screen?.Actions.FindIndex(x=>x.TrimStart().StartsWith(starts,StringComparison.Ordinal))??-1;
        Check(button>=0,"button "+starts+" / "+screen?.Title+" / "+string.Join(" | ",screen?.Actions??[]));
        link.Accept(new Order{Op="click",Token=screen.Token,Index=button,Value=input},t.Ms);
        t.Tick(4);
    }

    static void CheckCadet()
    {
        var t=new Run(false);
        var p=t.P;
        var snap=View(t);
        Check(snap.GetProperty("serviceNumber").GetString()==p.Record.Number(),"wrong service number");
        Check(!t.Game.Officer(p) && Routes.Plan(t.Game,p,t.Goal("bridge")).Blocked,"cadet bridge access");
        foreach(int room in new[]{2,3,1})
        {
            t.Visit("round");
            Check(p.Room==room,"cadet route");
            t.Input("use");t.Tick(15);
        }
        Check(p.Record.Balance==25 && p.Record.ShipRound==3,"cadet route payment");
        t.Input("armory");Press(t,"Войти в общий тир");
        Check(p.Body==null,"remote deployment");
        t.Input("close");t.Visit("defense");
        t.Input("armory");Press(t,"Войти в общий тир");
        Check(p.Body!=null,"cadet shooting range");
        int ammo=p.Body.Ammo;
        t.Self.Accept(new Order{Op="move",Keys=1,Yaw=90,Pitch=0},t.Ms);
        t.Tick(6);
        Check(p.Body.Ammo<ammo,"no shot");
        t.Input("reload");t.Tick(88);
        Check(p.Body.Ammo==ammo,"reload");
        t.Input("slot",3);
        Check(p.Body.Weapon==Armory.Blade,"blade selection");
        t.Input("armory");Press(t,"Вернуться на базу");
        Check(p.Body==null && Passage.Find(p.Feet)==Passage.Range,"return from shooting range");
        Console.WriteLine("PASS cadet clearance, first route, local deployment, firing, reload and extraction");
    }

    static void CheckDock()
    {
        var t=new Run();
        int seen=0;
        var dock=Passage.DockCell;
        foreach(var port in Routes.DockPorts)
        {
            t.Visit(port.Key);
            var feet=t.P.Feet;
            Check(Passage.Find(feet)==dock && t.P.Pos.Distance(port.At)<10,"approach "+port.Key);
            Check(Passage.Obstacles[dock.Id].All(b=>!b.Blocks(feet.Flat(),Passage.Radius)),"dock clearance");
            if(Passage.DockTerminal(port) is not Fixture device)continue;
            var target=new P(device.X,device.Y);
            var point=ShipLayout.Cells[0].World(port.At).Flat();
            var toward=(target-point).Unit();
            var route=FloorRoute.Detour(dock,point,target+toward*76);
            Check(route.Count>0,"directed into "+port.Key);
            t.Walk(25,toward.Y>0?90:-90);
            Check(t.P.Feet.Flat().Distance(target)>26 && t.P.Feet.Flat().Distance(point)<45,"walked through "+port.Key);
            seen++;
        }
        Check(seen==9,"dock terminal count");
        Console.WriteLine("PASS 11 dock approaches, 9 physical terminals and navigation around obstacles");
    }

    static void CheckPortals()
    {
        var t=new Run();
        var admin=t.Self;
        var friend=t.Register("Связист");
        var room=Passage.Rooms[2];
        t.Tick(15);
        friend.User.Feet=Passage.Floor(room,room.Center);
        Transit.Locate(friend.User);
        var snap=View(t);
        Check(snap.GetProperty("people").GetArrayLength()==1,"closed hatch exposed player");
        Check(!snap.GetProperty("visible").EnumerateArray().Any(id=>id.GetInt32()==room.Id),"culling through hatch");
        t.Input("use");t.Tick(7);
        Check(View(t).GetProperty("people").GetArrayLength()==2,"no person through partially open hatch");
        t.Tick(175);
        Check(View(t).GetProperty("people").GetArrayLength()==1,"visible after closure");
        var entrance=Passage.Exits[room.Id].Single();
        t.P.Feet=Passage.Floor(room,entrance.Center+new P(0,20));
        Transit.Locate(t.P);
        t.Move(90,0);
        Check(Sightlines.Boom(t.Game,t.P,0)<.1f,"camera crosses closed door");
        t.Input("use");t.Tick(23);
        Check(Sightlines.Boom(t.Game,t.P,0)>.6f,"camera blocked by open hatch");
        t.P.Feet=Passage.Spawn;Transit.Locate(t.P);
        t.Input("map");
        var menu=View(t).GetProperty("goals").EnumerateArray().ToArray();
        Check(menu.Select(x=>x.GetProperty("key").GetString()).Distinct().Count()==menu.Length,"duplicate goals");
        var coord=t.P.Feet;
        foreach(var item in menu)
        {
            t.Tick(4);
            var key=item.GetProperty("key").GetString();
            admin.Accept(new Order{Op="goal",Value=key},t.Ms);
            var route=View(t).GetProperty("course");
            Check(route.GetProperty("key").GetString()==key,"map selection "+key);
            Check(t.P.Feet==coord,"map teleported player");
        }
        t.Input("close");
        t.Input("profile");
        Press(t,"Модель и бодигруппы");
        int token=admin.Menu.Page.Token;
        Press(t,"Шлем");
        var look=t.P.Record.Look;
        Check(look.Helmet==1 && Style.From(admin.Menu.Page.Preview).Gear.Contains("helmet1"),"uniform variant");
        admin.Accept(new Order{Op="click",Token=token,Index=2},t.Ms);
        Check(t.P.Record.Look==look,"stale button replay");
        Check(!View(t).GetProperty("menu").GetProperty("info").GetString().Contains("Workshop"),"wrong platform UI");
        Console.WriteLine("PASS hatch visibility, shoulder arm, selectable goals, fitting room");
    }

    static void CheckPayroll()
    {
        var t=new Run();
        var q=t.Register("Курсант");
        var s=t.P.Record;
        int salary=s.Salary();
        s.Seconds=899.8;
        t.Walk(16,0);
        Check(s.Balance==salary,"payroll");
        t.Input("profile");
        Press(t,"Банк и переводы");
        Press(t,"Перевести","20");
        Check(q.User.Record.Balance==0,"transaction before confirmation");
        int token=t.Self.Menu.Page.Token;
        Press(t,"Подтвердить");
        var paid=s.Balance;
        t.Self.Accept(new Order{Op="click",Token=token,Index=0},t.Ms);
        Check(paid==salary-20 && s.Balance==paid && q.User.Record.Balance==20,"duplicate transfer");
        t.Tick(40);
        s.Post(100,"Проверка покупки",Time);
        t.Input("profile");Press(t,"Гардероб и магазин");
        Press(t,Rules.Items[3]);Press(t,"Подтвердить");
        Check(s.Owned.Contains(3) && s.Balance==paid+100-Rules.Prices[3],"buy");
        t.Input("profile");Press(t,"Гардероб и магазин");
        if(s.Badge!=3)Press(t,"Надеть");
        Check(Style.From(t.Game.UniformFor(s)).Gear.Contains("badge3"),"missing equip");
        t.Input("close");
        t.Input("supply");Press(t,"Запросить резерв");
        Check(t.Game.Requests.Count==1,"request creation");
        t.Input("close");
        t.Input("supply",0,q);
        Check(!q.Menu.Page.Actions.Any(a=>a.StartsWith("Одобрить")),"unprivileged approval");
        t.Input("close",0,q);
        t.Input("supply");Press(t,"Отозвать");t.Input("close");
        t.Input("supply",0,q);Press(t,"Запросить резерв","",q);t.Input("close",0,q);
        t.Input("supply");Press(t,"Одобрить");t.Input("close");
        Check(t.Game.Requests.Single().ApprovedBy==t.P.Id,"approval");
        t.Tick(16);
        t.Visit("room5");
        var before=t.Game.Data.Stock[0];
        var issued=View(t).GetProperty("things").EnumerateArray().Count(x=>x.GetProperty("model").GetString()=="cell");
        Check(issued==before,"warehouse mismatch");
        Check(t.Game.Issue(q.User)=="Выдано","approved requisition");
        Check(t.Game.Data.Stock[0]==before-1 && t.Game.Data.Lines[0]==1,"inventory after issue");
        var after=View(t).GetProperty("things").EnumerateArray().Count(x=>x.GetProperty("model").GetString()=="cell");
        Check(after==issued-1,"warehouse count did not change");
        Console.WriteLine("PASS pay, confirmed transfers, store equipment, requests and physical stock");
    }

    static void CheckSaves()
    {
        var folder=Directory.CreateTempSubdirectory("p88-isolated-").FullName;
        try
        {
            using var storage=new Persistence(folder,false);
            var rules=storage.Open(Time);
            var key=Persistence.Digest(storage.Commander);
            var link=new Connection(rules,key,true);
            link.Accept(new Order{Op="click",Token=link.Menu.Page.Token,Value="Орбита"},0);
            storage.Write(rules,true);
            link.User.Record.Post(12,"Контрольная запись",Time);
            storage.Write(rules,true);
            Check(storage.Open(Time).Data.People[key].Balance==12,"wrong latest slot");
            var slots=new[]{"rayon-a.json","rayon-b.json"}.Select(name=>Path.Combine(folder,name)).ToArray();
            File.WriteAllText(slots[0],"{bad");
            Check(storage.Open(Time).Data.People[key].Balance==0,"backup not used");
            File.WriteAllText(slots[1],"{bad");
            bool stopped=false;
            try {storage.Open(Time);}
            catch(InvalidDataException){stopped=true;}
            Check(stopped && slots.All(file=>File.ReadAllText(file)=="{bad"),"overwrote a corrupt save");
        }
        finally {Directory.Delete(folder,true);}
        Console.WriteLine("PASS revision selection, corrupt slot recovery and double failure without overwrites");
    }

    static void CheckDuty()
    {
        var t=new Run(false);
        var p=t.P;
        t.Input("profile");Press(t,"Академия и профессии");Press(t,"Пилот");
        Check(p.Job==0,"restricted pilot role");
        Press(t,"Инженер");
        Check(p.Job==1,"engineer blocked");
        for(int i=0;i<3;i++)
        {
            t.Tick(44);
            Press(t,i==2?"Сдать экзамен":"Практика");
            while(p.Test!=null)Press(t,p.Test.Choices[p.Test.Answer]);
        }
        Check(p.Record.Skill[1]==1 && p.Record.Salary()>Rules.Wages[p.Record.Rank()],"qualification salary");
        t.Input("close");
        t.Visit("desk");
        t.Input("use");t.Tick(12);
        var field=t.Game.Field;
        Check(field!=null,"missing Flight 17");
        t.Visit("post1");
        for(int i=0;i<5 && field.Dial!=field.Required;i++){t.Input("use");t.Tick(13);}
        t.Input("use",1);t.Tick(6);
        Check(field.Posts[0].Ready && field.Team.ContainsKey(p.Id),"engineer action");
        t.Tick(570);
        Check(field.Posts.Any(n=>n.Job!=1 && n.Drone),"no NPC helper");
        t.Tick(1500);
        Check(t.Game.Field==null && field.Posts.All(z=>z.Ready) && p.Record.Jobs>0,"NPC assisted mission");
        Console.WriteLine("PASS job access, practices, exam, salary supplement, solo Flight 17 with NPCs");
    }
}
