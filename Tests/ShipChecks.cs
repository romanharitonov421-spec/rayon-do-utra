using Rayon;
using System.Text.Json;

static class ShipChecks
{
    public static void Run()
    {
        const long now=1800000000;
        var g=new Rules(new Archive(),now){OnShip=true};
        var admin=g.Join("host",true);
        var p=g.Join("cadet");
        g.Act(admin,"register",1,value:"Антон");
        g.Act(p,"register",1,value:"Роман");
        void Check(bool ok,string msg){if(!ok)throw new Exception("Venator • "+msg);}
        void Door(Player who,int id)
        {
            who.Pos=new(Station.X(id),0);
            who.Yaw=Station.Side(id)*90;
            g.Use(who,false);
        }
        void Leave(Player who)
        {
            who.Pos=new(Station.X(who.Room),Station.Side(who.Room)*157);
            who.Yaw=-Station.Side(who.Room)*90;
            g.Use(who,false);
            Check(who.Room==0 && Station.Inside(who.Pos),"возврат в галерею");
        }
        for(int i=1;i<=12;i++)
        {
            Door(admin,i);
            Check(admin.Room==i && ShipLayout.Contains(i,admin.Pos) && !Station.Blocked(admin.Pos),"вход "+i);
            Check(!ShipLayout.Contains(i,new(Station.X(i),0)),"шлюз "+i);
            if(i>=9){Door(p,i);Check(p.Room==0,"занятая каюта");}
            var panels=Station.Ports.Where(t=>t.Key=="panel"&&Rules.Visible(i,admin.Pos,t)).ToArray();
            Check(panels.Length==(i is 6 or 8?3:1),"панели "+i);
            foreach(var t in panels)
            {
                P near=t.At-new P(0,Station.Side(i)*60);
                Check(ShipLayout.Contains(i,near)&&!Station.Blocked(near)&&Rules.Nearest(near,admin.Yaw,i,Station.Ports.Concat(g.Outdoor()))==t,"подход "+i);
            }
            Leave(admin);
        }
        foreach(int i in new[]{4,5,6}){Door(p,i);Check(p.Room==0,"закрытый шлюз "+i);}
        g.Act(admin,"appoint",p.Id);Door(p,5);Check(p.Room==5,"должность");
        g.Act(admin,"appoint",p.Id);g.Tick(.1f,now);Check(p.Room==0,"отзыв");
        foreach(int i in new[]{1,2,3,1,1})
        {
            Door(p,i);
            var t=g.Outdoor().Single(t=>t.Key=="round"&&t.Id==i);
            p.Pos=t.At-new P(55,0);p.Yaw=0;
            Check(!Station.Blocked(p.Pos)&&ShipLayout.Contains(i,p.Pos),"подход к маяку");
            g.Use(p,false);g.Use(p,false);
            Leave(p);
        }
        var copy=JsonSerializer.Deserialize<Archive>(JsonSerializer.Serialize(g.Data));
        Check(copy.Valid()&&p.Record.Balance==25&&copy.People[p.Account].ShipRound==3,"одна премия и сохранение");
        foreach(var t in Station.Ports.Where(t=>Rules.Visible(0,default,t)))
            Check(ShipLayout.Contains(0,t.At),t.Key);
        foreach(var at in Rules.Posts.Concat(Rules.Signals).Append(Rules.Bay).Append(Rules.Clinic).Append(Rules.Pad))
            Check(ShipLayout.Contains(0,at),"рейс");
        for(int i=0;i<ShipLayout.Cells.Length;i++)
        {
            var pad=ShipLayout.Cells[i];
            Check(pad.World(pad.Center)==pad.Floor,"якорь");
            for(int j=0;j<i;j++)Check((pad.Floor-ShipLayout.Cells[j].Floor).Length()>440,"разнести площадки");
        }
        p.Pos=new(420,170);
        void Walk(float yaw,int ticks)
        {
            for(int n=0;n<ticks;n++)
            {
                g.InputState(p,1,0,yaw,false,false);
                g.Tick(.1f,now);
            }
        }
        Walk(-90,11);
        Walk(0,62);
        Check(ShipLayout.Cell(0,p.Pos)==ShipLayout.Gallery,"дойти до галереи от места появления");
        p.Yaw=-90;
        g.Use(p,false);
        Check(p.Room==2,"вход с маршрута");
        Walk(-90,14);
        Check(g.Use(p,false)=="@academy","подход к терминалу");
        Walk(90,14);
        g.Use(p,false);
        Check(p.Room==0,"выход после обхода");
        p.Pos=new(1190,0);
        g.InputState(p,1,0,0,false,false);g.Tick(.1f,now);
        Check(ShipLayout.Cell(0,p.Pos)==ShipLayout.Gallery,"проход из дока");
        p.Pos=new(1190,600);
        g.InputState(p,1,0,0,false,false);g.Tick(.1f,now);
        Check(p.Pos.X<1200,"без обхода шлюзов");
        Console.WriteLine("OK • Venator • 15 площадок, 12 шлюзов, допуски, обход и премия");
    }
}
