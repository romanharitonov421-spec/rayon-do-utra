using Rayon;
using System.Text.Json;

internal static class CombatChecks
{
    const long Utc=1800000000;
    static int checks;
    static void Check(bool success,string detail)
    {
        if(!success)throw new Exception("Бой • "+detail);
        checks++;
    }
    static Rules Game()=>new(new Archive(),Utc);
    static Player Add(Rules g,int i=1)
    {
        var p=g.Join("private-"+i);
        g.Act(p,"register",1,value:"Тест-"+i);
        return p;
    }
    static void Step(Rules g,int frames=1)
    {
        for(int i=0;i<frames;i++)g.Tick(1/30f,Utc+(long)g.Now);
    }
    static void Aim(Rules g,Player p,Point3 target,Controls keys=Controls.Focus|Controls.Fire)
    {
        var d=target-new Point3(p.Pos,p.Body.Eye);
        g.InputState(p,0,0,MathF.Atan2(d.Y,d.X)*180/MathF.PI,false,false,
            -MathF.Atan2(d.Z,d.Flat().Length())*180/MathF.PI,keys);
    }
    static void Click(Terminal ui,string text)
    {
        int i=ui.Page.Actions.FindIndex(line=>line.Contains(text));
        Check(i>=0,"кнопка "+text);
        ui.Click(ui.Page.Token,i,"");
    }
    static void Entry()
    {
        var g=Game();
        var p=Add(g);
        var other=Add(g,2);
        var menu=new Terminal(g,p);
        menu.Show("profile");
        Click(menu,"Арсенал");Click(menu,"Выбрать оружие");Click(menu,"Призма");Click(menu,"Оплот");
        Click(menu,"К высадке");Click(menu,"общий тир");
        Check(menu.Page==null && p.Room==Deck.Room && p.Body.Weapon==1 && p.Body.Plates==140,"вход через планшет");
        Check(!Frame.Capture(g,1).Crew.Any(a=>a.Id==p.Id),"раздельная передача");
        Check(Frame.Capture(g,2,true).Crew.Length==1,"видимость отряда");
        g.Act(p,"job",4);Check(p.Job==0,"запрет смены профессии на палубе");
        Aim(g,p,g.Battle.Enemies[0].Center);
        Step(g);
        var wire=JsonSerializer.Serialize(Frame.Capture(g,1,true));
        var packet=JsonSerializer.Deserialize<Frame>(wire);
        Check(packet.Combat.Stage==Phase.Practice && packet.Combat.Drones[0].At==g.Battle.Enemies[0].Center &&
            packet.Combat.Shots[0].At==g.Battle.Shots[0].At && packet.Combat.Events[0].Kind==Effect.Fire,
            "сериализация боя");
        Check(!wire.Contains("private-")&&!wire.Contains("Ledger")&&!wire.Contains("Account"),"личные поля");
        Step(g,10);
        Check(g.Battle.Enemies[0].Health==73 && p.Body.Damage==0 && p.Record.Balance==0,"ядро мишени без оплаты");
        menu.Show("armory");Click(menu,"Начать оборону");
        Check(p.Body.Magazine==6 && g.Battle.Enemies.Count==0 && g.Battle.Shots.Count==0,"очистка тира");
        g.Act(p,"primary",0);
        Check(p.Record.Primary==1,"запрет комплекта в бою");
        g.Act(other,"defend");
        var home=p.Body.Home;
        menu.Show("armory");Click(menu,"Покинуть");Click(menu,"Подтвердить");
        Check(p.Room==0 && p.Pos==home && p.Body==null,"эвакуация");
        g.Act(p,"defend");Check(p.Body==null,"запрет повторного входа");
        g.Leave(other); Check(g.Battle==null,"последний участник");
        var copy=JsonSerializer.Deserialize<Archive>(JsonSerializer.Serialize(g.Data));
        Check(copy.Valid()&&new Rules(copy,Utc).Join(p.Account).Record.Rig==2,"сохранение комплекта");
        copy.People[p.Account].Primary=3;
        Check(!copy.Valid(),"валидация оружия");
        var fresh=Game();
        var rookie=Add(fresh);
        var at=Station.Ports.First(t=>t.Key=="armory").At;
        rookie.Pos=at-new P(50,0);
        Check(fresh.Act(rookie,"use")=="@armory","терминал в мире");
        rookie.Tool=2;fresh.Act(rookie,"drill");Check(rookie.Body==null,"занятые руки");
        rookie.Tool=0;fresh.Act(rookie,"defend");
        for(int i=2;i<=7;i++)fresh.Act(Add(fresh,i),"defend");
        Check(fresh.Battle.Team.Count==Defense.Limit && fresh.Find(7).Body==null,"лимит палубы");
    }
    static void Ballistics()
    {
        var g=Game();var p=Add(g);g.Act(p,"drill");
        var f=p.Body;
        var b=g.Battle;
        var dummy=b.Enemies[0];
        var box=Deck.Cover[0];
        p.Pos=box.At-new P(130,0);
        dummy.At=box.At+new P(90,0);
        Aim(g,p,dummy.Center);g.Tick(.1f,Utc);
        Check(dummy.Health==dummy.MaxHealth && b.Shots.Count==0 && f.Magazine==27,"укрытие на медленном кадре");
        Check(!Deck.Sight(dummy.Center,new Point3(p.Pos,62)),"обратная видимость");
        var low=Deck.Cover[2];
        var from=low.At-new P(125,0);
        var to=low.At+new P(125,0);
        Check(Deck.Sight(new(from,62),new(to,62))&&!Deck.Sight(new(from,33),new(to,33)),"приседание");
        Check(!Deck.Free(low.At,16) && Deck.Free(from,16),"коллизия укрытия");
        Step(g,30);
        Check(f.Magazine>=26,"прекращение огня при потере пакета");
        for(int i=0;i<80;i++){Aim(g,p,dummy.Center);Step(g);}
        Check(f.LockedUntil>b.Clock && f.Magazine>0,"перегрев");
        int ammo=f.Magazine;
        Step(g,10);Check(f.Magazine==ammo,"блокировка");
        g.Act(p,"reload");Step(g,52);
        Check(f.Magazine==28 && f.Reserve==112-(28-ammo),"перенос батарей");
        g.Act(p,"slot",2);Step(g,10);
        Aim(g,p,dummy.Center);Step(g);Check(f.Backup==11&&f.Magazine==28,"отдельная обойма");
        g.Act(p,"reload");g.Act(p,"slot",1);Step(g,60);Check(f.Backup==11,"смена прерывает зарядку");
        g.Act(p,"slot",99);Check(f.Weapon==0,"неверный слот");
        g.Act(p,"rig",2);
        f=p.Body;f.ImmuneUntil=0;
        f.Hit(74,b.Clock,Armory.Rigs[2]);Check(f.Shield==0&&f.Plates==110&&f.Health==90,"щит → пластины → здоровье");
        Step(g,140);Check(f.Shield<5,"задержка щита");Step(g,90);Check(f.Shield==34&&f.Plates==110,"регенерация");
        f.Reserve=0;f.Magazine=0;g.Act(p,"reload");Check(f.ReloadUntil==0,"нет запаса");
        g.Act(p,"slot",3);Step(g,9);
        p.Pos=box.At-new P(74,0);dummy.At=box.At+new P(74,0);
        Aim(g,p,dummy.Center,Controls.Fire);Step(g,24);
        Check(dummy.Health==250,"удар не проходит сквозь стену");
        p.Pos=Deck.Starts[0]; dummy.At=p.Pos+new P(90,0);
        Aim(g,p,dummy.Center,Controls.Fire);Step(g);
        Check(dummy.Health==150,"удар клинком");
        Step(g,24);
        f.Shield=20; f.ShieldAt=b.Clock+2;
        b.Shots.Add(new(){At=new(p.Pos+new P(30,0),45),Velocity=new(-800,0,0),Power=20});
        Aim(g,p,dummy.Center,Controls.Focus);Step(g);
        Check(b.Shots.Count==1 && b.Shots[0].Owner==p.Id && f.Shield==13,"отражение");
        Step(g,3);Check(dummy.Health<150,"возврат выстрела");
        int hp=f.Health;
        b.Shots.Add(new(){At=new(p.Pos-new P(30,0),45),Velocity=new(800,0,0),Power=32});
        Step(g);Check(f.Health<hp,"удар со спины");
        dummy.Shield=50;
        g.Act(p,"pulse");Check(dummy.Shield==0&&dummy.Stunned>b.Clock,"импульс");
        dummy.Shield=50;g.Act(p,"pulse");Check(dummy.Shield==50,"пауза импульса");
        var at=p.Pos;
        g.InputState(p,1,1,float.NaN,false,false,0,Controls.Fire);Step(g);Check(p.Pos==at && float.IsFinite(p.Yaw),"нечисловой ввод");
        g.Act(p,"primary",2);dummy.At=p.Pos+new P(500,0);Step(g,10);Aim(g,p,dummy.Center);Step(g);
        Check(p.Body.Magazine==7 && b.Shots.Count==7,"веер");
        var ally=Add(g,2);g.Act(ally,"drill");ally.Pos=p.Pos+new P(25,0);
        Step(g,10);Check(ally.Body.Health==100&&ally.Body.Shield==60,"без огня по своим");
    }
    static void Casualties()
    {
        var g=Game();var p=Add(g);var q=Add(g,2);
        g.Act(q,"job",2);g.Act(p,"defend");g.Act(q,"defend");
        Step(g,100);
        q.Pos=p.Pos+new P(60,0);
        var f=p.Body;
        f.Hit(1000,g.Battle.Clock,Armory.Rigs[0]);
        Check(!f.Alive,"ранение");
        var fallen=p.Pos;
        for(int i=0;i<38&&!f.Alive;i++)
        {
            g.InputState(p,1,1,0,true,false,0,Controls.Fire);
            g.InputState(q,0,0,0,false,true);Step(g);
        }
        Check(f.Alive&&q.Body.Revives==1&&f.Recovery&&p.Pos==fallen&&f.Magazine==28,"помощь медика");
        g.Battle.Core=200;q.Pos=Deck.Reactor.Flat()+new P(97,0);
        for(int i=0;i<88;i++){g.InputState(q,0,0,0,false,true);Step(g);}
        Check(g.Battle.Core==290 && !q.Body.Patch,"ремонт реактора");
        q.Pos=Deck.Stations[0];q.Body.Plates=0;
        for(int i=0;i<45;i++){g.InputState(q,0,0,0,false,true);Step(g);}
        Check(q.Body.Plates==70 && q.Body.SupplyAt>g.Battle.Clock,"станция снабжения");
        q.Body.Plates=0;
        for(int i=0;i<45;i++){g.InputState(q,0,0,0,false,true);Step(g);}
        Check(q.Body.Plates==0,"пауза выдачи");
        g.Leave(q);f.Hit(1000,g.Battle.Clock,Armory.Rigs[0]);Step(g,245);
        Check(!f.Recovery&&f.Alive,"один резервный возврат");
        Step(g,92);f.Hit(9999,g.Battle.Clock,Armory.Rigs[0]);Step(g);
        Check(g.Battle.Stage==Phase.Defeat&&p.Record.Balance==0,"поражение без выплаты");
        Step(g,425);Check(p.Body==null&&g.Battle==null,"возврат на базу");
    }
    static void Raid(int size,int primary,bool idle)
    {
        var g=Game();
        var first=Add(g);
        Step(g,630);
        double remaining=g.Duty.End-g.Now;
        for(int i=1;i<=size;i++)
        {
            var p=i==1?first:Add(g,i);
            g.Act(p,"primary",primary);g.Act(p,"rig",(i-1)%3);g.Act(p,"defend");
        }
        var b=g.Battle;
        int peak=0;bool telegraph=false;
        while(!b.Finished && b.Clock<220)
        {
            foreach(var p in b.Team)
            {
                if(idle || !p.Body.Alive)continue;
                var origin=new Point3(p.Pos,p.Body.Eye);
                var e=b.Enemies.Where(t=>Deck.Sight(origin,t.Center)).OrderBy(t=>t.At.Distance(p.Pos)).FirstOrDefault();
                if(e==null)continue;
                bool empty=p.Body.Magazine==0 && p.Body.Reserve==0;
                // The plasma fan is a close-range weapon. Draw the sidearm along the long runway.
                g.Act(p,"slot",empty || primary==2 && e.At.Distance(p.Pos)>620?2:1);
                if(p.Body.Heat>80)continue;
                if(e.At.Distance(p.Pos)<480&&e.Shield>0)g.Act(p,"pulse");
                Aim(g,p,e.Center);
            }
            Step(g);
            peak=Math.Max(peak,b.Shots.Count);
            telegraph|=b.Enemies.Any(e=>e.Charging);
        }
        Console.WriteLine($"Raid party={size} kit={primary} idle={idle} {b.Stage} wave={b.Wave} time={b.Clock:F1} core={b.Core} peak={peak}");
        Check(b.Finished&&peak<=Defense.ShotLimit,"ограничение симуляции");
        Check(Math.Abs(g.Duty.End-g.Now-remaining)<.01,"пауза дежурства");
        if(idle)
        {
            Check(telegraph&&b.Stage==Phase.Defeat && first.Record.Balance==0,"бездействие");
            return;
        }
        Check(b.Stage==Phase.Victory && b.Wave==3 && b.Reinforced,"оборона тремя волнами");
        Check(first.Record.Balance==40 && first.Record.Defenses==1 && first.Record.Xp()==25,"зачёт");
        Check(g.Data.Stock[1]==4,"одна деталь за весь отряд");
        Step(g,140);Check(first.Record.Balance==40&&g.Data.Stock[1]==4,"повтор награды");
    }
    static void Coverage()
    {
        var g=Game();
        var p=Add(g);
        var q=Add(g,2);
        // Firing anywhere except the deck cannot affect the station or create an encounter.
        var start=p.Pos;
        for(int i=0;i<60;i++)
        {
            g.InputState(p,0,0,0,false,false,0,Controls.Fire);Step(g);
        }
        Check(g.Battle==null&&p.Pos==start&&p.Record.Balance==0,"безопасная зона");
        g.Act(p,"drill");g.Act(q,"drill");
        var b=g.Battle;
        var target=b.Enemies[0];
        target.At=p.Pos+new P(310,0);
        q.Pos=p.Pos+new P(88,0);
        Step(g,95);
        Aim(g,p,target.Center);
        Step(g,1);Rules.StopInput(p);Step(g,6);
        Check(q.Body.Health==100&&q.Body.Shield==60&&target.Health==214,"союзник на линии огня");
        target.Shield=60;
        var box=Deck.Cover[0];
        p.Pos=box.At-new P(100,0);
        target.At=box.At+new P(96,0);
        g.Act(p,"pulse");Check(target.Shield==60,"защита от импульса за стеной");
        var lo=Deck.Cover[2];
        p.Pos=lo.At-new P(90,0);
        var pos=new Point3(lo.At+new P(91,0),52);
        void EnemyShot()=>b.Shots.Add(new(){At=pos,Velocity=new(-3100,0,0),Power=12});
        EnemyShot();
        g.InputState(p,0,0,0,false,false,0,Controls.Crouch);
        Step(g,2);Check(p.Body.Shield==60,"уклонение за низким укрытием");
        g.InputState(p,0,0,0,false,false);
        EnemyShot();Step(g,2);Check(p.Body.Shield==48,"ростовая мишень над укрытием");
        var center=Deck.Reactor;
        p.Pos=Deck.Starts[0];
        for(int i=0;i<100;i++)
        {
            g.InputState(p,1,0,180,true,false);Step(g);
        }
        Check(p.Pos.Distance(center.Flat())>=69,"нет прохода внутрь реактора");
        g.Act(p,"defend");
        var state=p.Body;
        g.Act(p,"drill");g.Act(p,"primary",2);g.Act(p,"defend");
        Check(ReferenceEquals(state,p.Body) && state.Weapon==0,"перевооружение и сброс волны заблокированы");
        g.Leave(p);
        p=g.Join(p.Account);
        g.Act(p,"defend");Check(p.Body==null,"повторное подключение не выдаёт новую жизнь");
        g.Leave(q);g.Act(p,"defend");Check(g.Battle==null,"пауза после отмены");
        g.Act(p,"drill");Check(p.Body!=null,"тир доступен в паузе");
    }

    static void MixedSession()
    {
        var g=Game();
        g.Data.Stock[0]=0;
        var all=Enumerable.Range(1,24).Select(i=>Add(g,i)).ToArray();
        for(int i=0;i<Defense.Limit;i++)g.Act(all[i],"defend");
        var b=g.Battle;
        Check(b.Core==340,"аварийный запас энергии");
        Step(g,635);
        Check(g.Duty?.Key=="supply","база играет независимо от палубы");
        var deck=Frame.Capture(g,8,true);
        var dock=Frame.Capture(g,8);
        Check(deck.Crew.Length==6 && dock.Crew.Length==18 && dock.Combat==null && deck.Points.Length==0,"24 участника, две группы");
        Check(deck.Crew.All(a=>a.Room==13) && !deck.Crew.Any(a=>dock.Crew.Any(x=>x.Id==a.Id)),"разделение списков");
        var raw=JsonSerializer.Serialize(deck);
        Check(JsonSerializer.Deserialize<Frame>(raw).Combat.Drones.Length==b.Enemies.Count,"доставка кадра шести бойцам");
        var lobby=Game();
        var trainer=Add(lobby,1);var courier=Add(lobby,2);
        lobby.Act(trainer,"drill");
        courier.Pos=Station.Ports.First(s=>s.Key=="launch").At;
        lobby.Act(courier,"use",1);
        Check(lobby.Flight?.Solo==courier.Id,"Миро на базе, другой игрок в тире");
        lobby.Act(courier,"defend");Check(courier.Body==null,"нельзя бросить Миро");
        for(int i=0;i<12;i++)
        {
            var sound=CombatEffects.MakeNoise(i);
            Check(sound.Length>0&&sound.Any(n=>n>0)&&sound.Any(n=>n<0),"эффект "+i);
        }
        var art=new DeckArt();art.BuildDeck();
        Check(art.Parts.Count>0 && art.Parts.All(x=>x.Size.X>0 && x.Size.Y>0 && x.Size.Z>0 &&
              Math.Abs(x.Pose.Forward.Dot(x.Pose.Up))<.001),"геометрия палубы");
        for(int i=0;i<5;i++)
        {
            art.BuildGun(i,1,new(5500,0,62),100,12,.2f,.25f,.2f,.3f,.6f,false,false);
            Check(art.Parts.Count>0 && art.Parts.All(x=>float.IsFinite(x.Pose.Origin.X)&&
                x.Size.X>0 && x.Size.Y>0 && x.Size.Z>0),"модель оружия "+i);
        }
    }
    public static void Run()
    {
        Entry();Ballistics();Casualties();Coverage();MixedSession();
        Raid(1,0,true); Raid(1,0,false); Raid(1,1,false); Raid(2,2,false); Raid(6,0,false);
        Console.WriteLine($"OK • {checks} проверок боя");
    }
}
