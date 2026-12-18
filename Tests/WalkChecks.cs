using Rayon;

static class WalkChecks
{
    public static void Run()
    {
        const long utc=1800000000;
        var nav=new Transit{Sweep=(start,to)=>new Point3(to,start.Z),Sight=(_,_)=>true};
        var g=new Rules(new Archive(),utc){OnShip=true,TravelDeck=nav};
        void Check(bool ok,string name){if(!ok)throw new Exception("Walk • "+name);}
        Player Add(string name,bool admin=false)
        {
            var p=g.Join(name,admin);
            g.Act(p,"register",1,value:name);
            return p;
        }
        var a=Add("Антон",true);
        var b=Add("Роман");
        void Tick(int ticks)
        {
            for(int i=0;i<ticks;i++)
            {
                var old=a.Feet;
                g.Tick(.05f,utc);
                Check((old-a.Feet).Length()<=12,"непрерывность");
            }
        }
        void Walk(Player p,int steps,float yaw)
        {
            for(int j=0;j<steps;j++)
            {
                g.InputState(p,1,0,yaw,false,false);
                Tick(1);
            }
            Rules.StopInput(p);
        }
        Tick(12);
        Check(a.Feet==Passage.Spawn && b.Feet==a.Feet,"старт");
        Walk(a,26,90);
        Check(Passage.Riding(a.Feet)==0,"вход в лифт");
        Walk(b,7,90);
        Check(g.Use(a,false).Contains("порог"),"порог");
        Walk(b,19,90);
        g.Use(a,false);
        Tick(6);Check(nav.Cars[0].Z==-3648,"закрытие перед ходом");
        Tick(42);Check(a.Feet.Z>-3647 && a.Feet.Z<-2943 && b.Feet.Z==a.Feet.Z,"два пассажира");
        Tick(55);Check(a.Feet.Z==-2943 && nav.Cars[1].Z==-3648,"остановка");
        g.Use(a,false);Tick(75);
        Check(a.Feet.Z==-2511 && g.Use(a,false).Contains("допуск"),"проверка всех пассажиров");
        Walk(b,30,90);
        Check(Passage.Riding(b.Feet)<0,"выход");
        g.Use(a,false);Tick(160);
        Check(a.Feet.Z==-1343,"командование");
        g.Use(a,true);Tick(160);Check(a.Feet.Z==-2511,"спуск");
        Walk(a,31,90);
        a.Feet=new(-6000,-4050,-2511);a.Yaw=-90;
        Check(g.Use(a,false).Contains("вызван"),"вызов пустой кабины");
        Tick(155);
        Check(nav.Cars[1].Z==-2512,"вторая кабина");
        foreach(var h in Passage.Doors.Where(h=>h.Room>0))
        {
            a.Feet=new(h.At-h.Axis*(Math.Sign(h.Service)*80),h.Z+1);
            Transit.Locate(a);
            float yaw=(h.W>h.D?90:0)+(h.Service<0?180:0);
            a.Yaw=yaw;
            Check(Passage.Doors[Passage.Call(a.Feet,yaw)]==h,"прицел "+h.Room);
            Walk(a,10,yaw);Check(a.Room==0,"закрытый шлюз "+h.Room);
            a.Feet=new(h.At-h.Axis*(Math.Sign(h.Service)*80),h.Z+1);
            if(h.Room==5)
            {
                b.Feet=a.Feet;b.Yaw=yaw;
                Check(g.Use(b,false).Contains("допуска"),"нет допуска");
            }
            g.Use(a,false);Tick(12);
            Walk(a,26,yaw);
            Check(a.Room==h.Room,"пешком в отсек "+h.Room);
            if(h.Room==5 || h.Room>=9)
            {
                b.Feet=new(h.At-h.Axis*(Math.Sign(h.Service)*80),h.Z+1);
                Transit.Locate(b);
                Walk(b,26,yaw);Check(b.Room==0,"доступ при открытой двери "+h.Room);
                b.Feet=Passage.Spawn;
            }
            Tick(100);
            a.Yaw=yaw+180;
            g.Use(a,false);Tick(12);
            Walk(a,26,yaw+180);Check(a.Room==0,"выход "+h.Room);
        }
        var frame=Frame.Capture(g,8);
        Check(frame.Hatches.Length==Passage.Doors.Length&&frame.Elevators.Length==2&&frame.Crew[0].Feet==a.Feet,"координаты в кадре");
        b.Feet=a.Feet=Express.Pads[0];
        Check(g.Use(b,false).Contains("допуск"),"ограничение мостика");
        g.Use(a,false);
        Tick(270);
        Check(a.Pod!=null && a.Feet.Z is >-800 and <-600 && Frame.Capture(g,9).Crew[0].InPod,"непрерывный экспресс");
        Tick(280);
        Check(a.Pod==null && (a.Feet-Express.Pads[1]).Length()<.01,"мостик");
        g.Use(a,false);Tick(550);
        Check(a.Pod==null && (a.Feet-Express.Pads[0]).Length()<.01,"возврат");
        nav.Sweep=(_,_)=>null;
        var saved=a.Feet;Walk(a,12,0);Check(a.Feet==saved,"препятствие BSP");
        g.Act(a,"drill");Check(a.Body==null,"нельзя переместиться через меню");
        a.Feet=ShipLayout.Cells[13].World(Deck.Starts[0])+new Point3(0,0,1);
        Transit.Locate(a);
        saved=a.Feet;
        g.Act(a,"drill");Check(a.Body!=null && a.Pos.Distance(Deck.Starts[0])<.01,"вход на месте");
        g.Act(a,"extract");Check(a.Body==null && (a.Feet-saved).Length()<.01,"выход на месте");
        Console.WriteLine($"OK • {Passage.Doors.Length} проёмов • 12 служб • 2 лифта • допуск, посадка, движение и выход");
    }
}
