using Rayon;
using System.Text.Json;

internal static partial class Program
{
    const long Time=1801000000;
    static int checks;
    public static void Check(bool success,string label)
    {
        if(!success)throw new Exception(label);
        checks++;
    }

    public sealed class Run
    {
        public readonly Rules Game;
        public readonly Connection Self;
        public Player P=>Self.User;
        public long Ms;
        public Run(bool admin=true)
        {
            Game=new Rules(new Archive(),Time){OnShip=true,TravelDeck=new Transit()};
            Self=Register("Пилот",admin);
        }
        public Connection Register(string name,bool officer=false)
        {
            var c=new Connection(Game,name,officer);
            var menu=c.Menu.Page;
            c.Accept(new Order{Op="click",Token=menu.Token,Value=name},Ms);
            Check(c.User.Id>0 && c.User.Record.Name==name,"registration");
            c.Accept(new Order{Op="close"},Ms);
            return c;
        }
        public void Input(string op,int index=0,Connection target=null)
            =>(target??Self).Accept(new Order{Op=op,Index=index},Ms);
        public void Move(float yaw,float f=1,Connection target=null)
            =>(target??Self).Accept(new Order{Op="move",Yaw=yaw,F=f,Keys=8},Ms);
        public void Tick(int n=1)
        {
            for(int i=0;i<n;i++)
            {
                var old=P.Feet;
                Ms+=25;
                Game.Tick(.025f,Time+Ms/1000);
                Check((P.Feet-old).Length()<8,"discontinuous walk or elevator");
                Self.Observe();
            }
        }
        public void Walk(int ticks,float yaw,Connection target=null)
        {
            for(int i=0;i<ticks;i++){Move(yaw,1,target); Tick();}
            Move(yaw,0,target);
        }
        public Goal Goal(string key)=>Routes.Targets(Game,P,Game.Outdoor().ToArray()).First(t=>t.Key==key);
        public void Visit(string name) => Visit(Goal(name));
        public void Visit(Goal dest)
        {
            var p=P;
            int stuck=0;
            for(int i=0;i<6600;i++)
            {
                var point=p.Feet.Flat();
                if(p.Pod==null && Passage.Find(p.Feet)?.Id==dest.Cell && point.Distance(dest.At)<9)
                {
                    Move(p.Yaw,0);Tick(10);return;
                }
                var sim=Game.TravelDeck;
                int passenger=sim.Passenger(p.Feet);
                if(p.Pod!=null || passenger>=0 && sim.Cars[passenger].Moving){ Tick(4);continue; }
                var plan=Routes.Plan(Game,p,dest);
                Check(!plan.Blocked && plan.Path.Count>0,"no route "+dest.Name+" "+plan.Hint);
                var first=plan.Path[0];
                var d=first.At-point;
                float yaw=MathF.Atan2(d.Y,d.X)*180/MathF.PI;
                bool travel=first.Instruction.Contains("вверх") || first.Instruction.Contains("вниз") ||
                    first.Instruction.Contains("экспресс");
                if(plan.Path.Count>1 && first.Instruction.Contains("E ·") && d.Length()<(travel?55:96))
                {
                    Move(yaw,0);Tick();
                    Input("use",first.Instruction.Contains("Shift")?1:0);
                    Tick(22);
                }
                else
                {
                    Move(yaw);
                    Tick();
                }
                stuck=point.Distance(p.Feet.Flat())<.2f?stuck+1:0;
                if(stuck>90 || i==6599)
                    throw new Exception($"stuck heading to {dest.Name}, at {p.Feet} → {first} {Self.Toast}");
            }
            throw new Exception("did not arrive at "+dest.Name);
        }
    }

    static void CheckRoutes()
    {
        var t=new Run();
        var user=t.P;
        t.Tick(25);
        var deck=t.Game.TravelDeck;
        Check(Passage.Doors.Count==117 && Passage.Cells.Count==119,"layout");
        foreach(var c in Passage.Cells)
        {
            Check(Passage.Exits[c.Id].Any(),"orphan room");
            Check(Passage.Find(Passage.Floor(c,c.Center))==c,"overlap "+c.Title);
            Check(!Routes.Plan(t.Game,user,new Goal("id",c.Title,c.Id,c.Center)).Blocked,"not connected "+c.Id);
        }
        t.Walk(32,90);
        Check(user.Room==0 && user.Feet.Y<104,"closed door");
        var still=user.Feet;t.Input("map");t.Walk(10,180);Check(user.Feet==still && t.Self.Map,"movement during map");t.Input("close");
        int before=user.Record.Balance;
        foreach(int room in new[]{2,3,1})
        {
            t.Visit("round");
            Check(user.Room==room,$"walk to {room}: {user.Room}, step={user.Record.ShipRound}, {user.Feet} · {t.Self.Toast}");
            t.Input("use");t.Tick(11);
        }
        Check(user.Record.ShipRound==3 && user.Record.Balance==before+25,"award");
        t.Input("use");t.Tick(11);
        Check(user.Record.Balance==before+25,"duplicate award");
        Console.WriteLine($"PASS desktop route · Academy > medicine > hangar · {t.Ms/1000.0:0.0}s · +25");
        for(int i=1;i<=12;i++)t.Visit("room"+i);
        t.Visit("bridge");
        Check(user.Feet.Z==1801,"bridge");
        t.Visit("defense");
        t.Input("armory");
        var page=t.Self.Menu.Page;
        t.Self.Accept(new Order{Op="click",Token=page.Token,Index=page.Actions.FindIndex(x=>x.Contains("общий тир"))},t.Ms);
        Check(user.Body!=null && user.Room==13,"combat menu deploy");
        var position=Projection.At(user);
        t.Input("spar");t.Tick(2);
        Check(t.Game.Battle.Enemies.Any(d=>d.Trainee==user.Id),"training");
        Check(Wire.Encode(Projection.Snapshot(t.Game,t.Self,99)).Length<Wire.MaxSnapshot,"combat packet");
        t.Input("armory");page=t.Self.Menu.Page;
        t.Self.Accept(new Order{Op="click",Token=page.Token,Index=page.Actions.FindIndex(x=>x.Contains("Вернуться на базу"))},t.Ms);
        Check(user.Body==null && (user.Feet-position).Length()<1,"exit at same point");
        t.Visit("launch");t.Input("use",1);t.Tick(11);
        Check(t.Game.Flight?.Solo==user.Id,"dock solo");
        t.Visit("power");t.Input("use",1);t.Tick(1000);
        Check(user.Record.Routes==1 && t.Game.Flight==null,"dock supply");
        Console.WriteLine("PASS 12 service points, bridge express, range, sparring and first cargo run");
    }

    static void CheckDoors()
    {
        var t=new Run();
        var guest=t.Register("Связист");
        var g=t.Game;
        var sim=g.TravelDeck;
        foreach(var h in Passage.Doors)
        {
            var a=Passage.Cells[h.A];
            var b=Passage.Cells[h.B];
            var forward=h.AcrossX?new P(Math.Sign(b.X-a.X),0):new P(0,Math.Sign(b.Y-a.Y));
            float yaw=MathF.Atan2(forward.Y,forward.X)*180/MathF.PI;
            if(b.Lift>=0)
            {
                var car=sim.Cars[b.Lift];
                car.Stop=b.Level;
                car.Z=Passage.Stops[b.Level];
            }
            t.P.Feet=Passage.Floor(a,h.Center-forward*72);
            Transit.Locate(t.P);
            t.Move(yaw,0);
            t.Tick(8);
            t.Input("use");t.Tick(24);
            Check(sim.Open[h.Id]>.99f,"did not open "+h.Id);
            if(b.Room is 4 or 5 or 6)
            {
                guest.User.Feet=t.P.Feet;Transit.Locate(guest.User);
                t.Walk(24,yaw,guest);
                Check(Passage.Find(guest.User.Feet)==a,"tailgate "+b.Title);
                guest.User.Feet=Passage.Spawn;
                Transit.Locate(guest.User);
            }
            t.Walk(24,yaw);
            Check(Passage.Find(t.P.Feet)==b,"failed entrance "+h.Id+" "+b.Title+" "+t.P.Feet);
            t.Walk(24,yaw+180);
            Check(Passage.Find(t.P.Feet)==a,"failed exit "+h.Id+" "+b.Title);
        }
        Console.WriteLine("PASS all 117 gates in both directions · personal entry checks");
    }

    static void CheckCars()
    {
        var t=new Run();
        var g=t.Game;
        var q=t.Register("Механик");
        var lift=Passage.Lifts[0,1];
        var car=g.TravelDeck.Cars[0];
        t.P.Feet=Passage.Floor(lift,lift.Center);
        q.User.Feet=Passage.Floor(lift,new(-400,124));
        t.Tick(25);t.Input("use");
        Check(!car.Moving,"threshold");
        q.User.Feet=t.P.Feet;t.Tick(10);
        for(int i=0;i<2;i++)
        {
            t.Input("use");t.Tick(112);
            Check(q.User.Feet.Z==t.P.Feet.Z && t.P.Feet.Z==601+i*300,"lift group");
        }
        t.Input("use");
        Check(!car.Moving,"unapproved rider");
        t.Walk(46,-90,q);t.Tick(14);
        t.Input("use");t.Tick(112);
        Check(t.P.Feet.Z==1201 && q.User.Feet.Z==901,"commander alone");
        Console.WriteLine("PASS lift threshold, two passengers and command clearance");
    }

    static void Main(string[] args)
    {
        if(args.Contains("--shared")){CombatChecks.Run();PhoenixChecks.Run();return;}
        CheckRoutes();CheckDoors();CheckCars();
        CheckCadet();CheckDock();CheckPortals();CheckPayroll();CheckSaves();CheckDuty();
        int record=Array.IndexOf(args,"--tour");
        if(record>=0)CaptureTour(args[record+1]);
        Console.WriteLine($"PASS · {checks} assertions");
    }
}
