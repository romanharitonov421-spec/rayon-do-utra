using System.Text.Json;
using Rayon;

internal static class PhoenixChecks
{
    const long Utc=1801000000;
    static int checks;
    static void Check(bool success,string detail)
    {
        if(!success)throw new Exception("Феникс • "+detail);
        checks++;
    }
    static Rules Game()=>new(new Archive(),Utc);
    static Player Add(Rules g,int n,bool admin=false)
    {
        var p=g.Join("private-"+n,admin);
        g.Act(p,"register",n%4+1,value:"Тест-"+n);
        return p;
    }
    static void Wait(Rules g,int frames=1)
    {
        for(int i=0;i<frames;i++)g.Tick(1/30f,Utc+(long)g.Now);
    }
    static void Aim(Rules g,Player p,Raider d)
    {
        var delta=d.Center-new Point3(p.Pos,p.Body.Eye);
        g.InputState(p,0,0,MathF.Atan2(delta.Y,delta.X)*180/MathF.PI,false,false,
            -MathF.Atan2(delta.Z,delta.Flat().Length())*180/MathF.PI,Controls.Fire|Controls.Focus);
    }
    static void Click(Terminal t,string label,string input="")
    {
        int i=t.Page.Actions.FindIndex(x=>x.Contains(label));
        Check(i>=0,"Нет действия "+label+" в меню "+t.Page.Title);
        t.Click(t.Page.Token,i,input);
    }
    static Archive Copy(Archive a)=>JsonSerializer.Deserialize<Archive>(JsonSerializer.Serialize(a));
    static void Access()
    {
        var g=Game();
        var staff=Add(g,1,true);
        var cadet=Add(g,2);
        var other=Add(g,3);
        Check(g.Data.Service.Closed.SequenceEqual(new[]{5,6}),"стартовые правила");
        g.Act(cadet,"job",5);
        g.Act(cadet,"grant",5,cadet.Id);
        g.Act(cadet,"open",5);
        g.Act(cadet,"job",5);
        Check(cadet.Job==0 && !cadet.Trained(5),"нет самовыдачи");
        var ui=new Terminal(g,staff);
        ui.Show("profile");
        Click(ui,"Командование");
        Click(ui,"Вайтлист профессий");
        Click(ui,"Пилот");
        Click(ui,"Выдать   "+cadet.Tag);
        int stale=ui.Page.Token;
        Click(ui,"Подтвердить");
        ui.Click(stale,0,"");
        Check(cadet.Record.Grants.SequenceEqual(new[]{5}) && g.Data.Service.History.Count==1,"выдача по кнопке без повтора");
        g.Act(staff,"grant",6,cadet.Id);
        g.Act(cadet,"job",6);
        Check(cadet.Job==6 && !g.Officer(cadet),"командир без прав администратора");
        g.Act(cadet,"grant",5,other.Id);
        Check(!g.CanChoose(other.Record,5),"нет выдачи через должность");
        g.Act(cadet,"job",5);
        g.Act(cadet,"study");
        Check(cadet.Test!=null,"экзамен разрешённой профессии");
        g.Act(staff,"revoke",5,cadet.Id);
        Check(cadet.Job==0 && cadet.Test==null && cadet.Record.Grants.SequenceEqual(new[]{6}),"точечный отзыв прекращает обучение");
        g.Act(cadet,"job",1);
        cadet.Record.Skill[2]=1;
        Check(cadet.Trained(2)&&cadet.Trained(1)&&cadet.Record.Salary()==60,"два курса и одна надбавка");
        g.Act(staff,"restrict",2);
        Check(!cadet.Trained(2) && cadet.Job==1 && cadet.Record.Skill[2]==1,"отзыв второго допуска без потери курса");
        g.Act(staff,"grant",2,cadet.Id);
        Check(cadet.Trained(2),"курс восстановлен после обратной выдачи");
        g.Act(staff,"restrict",1);
        Check(cadet.Job==0,"закрытие набора");
        g.Act(staff,"open",1);
        g.Act(cadet,"job",1);
        Check(cadet.Job==1,"повторное открытие");
        var id=cadet.Id;
        g.Leave(cadet);
        Click(ui,"Выдать по номеру",id.ToString());
        Click(ui,"Подтвердить");
        var saved=Copy(g.Data);
        Check(saved.Valid(),"архив допусков");
        var again=new Rules(saved,Utc);
        var returned=again.Join(cadet.Account);
        again.Act(returned,"job",5);
        Check(returned.Job==5 && returned.Trained(2),"офлайн-выдача и повторный вход");
        var raw=JsonSerializer.Serialize(Frame.Capture(again,1));
        Check(!raw.Contains("Grants")&&!raw.Contains("History")&&!raw.Contains("private-"),"журнал и вайтлист не передаются");
        saved.People[cadet.Account].Grants.Add(85);
        Check(!saved.Valid(),"некорректный модуль в сохранении");
        var legacy=Copy(g.Data);
        legacy.Service=null;
        legacy.People[cadet.Account].Grants.Clear();
        legacy.People[cadet.Account].Job=5;
        var migrated=new Rules(legacy,Utc);
        var vet=migrated.Join(cadet.Account);
        Check(vet.Job==5 && vet.Record.Grants.Contains(5),"сохранение прежней должности");
        migrated.Act(migrated.Join(staff.Account,true),"revoke",5,vet.Id);
        Check(new Rules(Copy(legacy),Utc).Join(cadet.Account).Job==0,"миграция не возвращает отозванный доступ");
        var roster=g.Data.Service;
        for(int i=0;i<22;i++)g.Act(staff,i%2==0?"restrict":"open",3);
        Check(roster.History.Count==16 && g.Data.Valid(),"ограниченный журнал");
    }
    static void Appearance()
    {
        var g=Game();
        var p=Add(g,1);
        var menu=new Terminal(g,p);
        menu.Show("profile");
        Click(menu,"Модель и бодигруппы");
        int angle=menu.Page.Angle;
        Click(menu,"Повернуть");
        Check(menu.Page.Angle!=angle,"поворот в примерочной");
        foreach(string part in Outfit.Groups)Click(menu,part);
        var look=p.Record.Look;
        Check(look==new Outfit(1,1,1,1,1) && menu.Page.Preview.Look==look,"независимые части");
        g.Act(p,"look",0,3);g.Act(p,"look",-1,1);g.Act(p,"look",4,-1);
        Check(p.Record.Look==look && p.Record.Rig==0,"валидация не меняет броню");
        var round=Copy(g.Data);
        Check(round.Valid() && new Rules(round,Utc).Join(p.Account).Record.Look==look,"возврат в сохранённую форму");
        round.People[p.Account].Look=look with {Pack=160};
        Check(!round.Valid(),"проверка бодигрупп при загрузке");
        var packet=JsonSerializer.Deserialize<Frame>(JsonSerializer.Serialize(Frame.Capture(g,2)));
        Check(packet.Crew[0].Garb.Look==look,"видимость деталей напарнику");
        var art=new DeckArt();
        var variants=new HashSet<int>();
        for(int model=0;model<3;model++)
        for(int helm=0;helm<3;helm++)
        for(int shoulder=0;shoulder<3;shoulder++)
        for(int pack=0;pack<3;pack++)
        for(int paint=0;paint<5;paint++)
        {
            var o=new Outfit(model,helm,shoulder,pack,paint);
            art.Parts.Clear();
            art.AddUniform(p.Record.Uniform() with {Look=o},default,22);
            var fingerprint=new HashCode();
            foreach(var part in art.Parts)
            {
                if(part.Size.X<=0||part.Size.Y<=0||part.Size.Z<=0||!float.IsFinite(part.Pose.Origin.X))
                    throw new Exception("Неверная геометрия формы");
                fingerprint.Add(part);
            }
            variants.Add(fingerprint.ToHashCode());
        }
        Check(variants.Count==405,"405 различимых комплектов");
        Click(menu,"Арсенал");Click(menu,"Модули");
        foreach(string label in Armory.Modules)Click(menu,label);
        Check(p.Record.Attachments==Mods.All,"независимые модули");
        Click(menu,"К высадке");Click(menu,"общий тир");
        var f=p.Body;
        Check(f.Gun.Power==21 && f.Gun.Heat==5 && f.Magazine==40 && f.Reserve==100 && f.Gun.Reload==2.1f,"модули работают");
        Check(Armory.AimFov(f.Weapon,f.Installed)==40 && Armory.Weapons[0].Capacity==28,"настройка локальна");
        g.Act(p,"slot",2);
        Check(f.Gun.Power==23 && f.Gun.Capacity==12,"модули не меняют запасной ствол");
        g.Act(p,"primary",1);
        Check(p.Body.Installed==Mods.None && p.Body.Magazine==6,"винтовка независима");
        g.Act(p,"primary",0);
        Check(p.Body.Installed==Mods.All,"возврат к карабину");
        g.Act(p,"defend");
        g.Act(p,"look",1,2);
        g.Act(p,"mod",0,0);
        Check(p.Record.Look==look && p.Record.Attachments==Mods.All,"замок до конца боя");
    }
    static void Training()
    {
        var g=Game();var p=Add(g,1);
        var ui=new Terminal(g,p);ui.Show("armory");Click(ui,"общий тир");
        var b=g.Battle;
        Aim(g,p,b.Enemies[0]);Wait(g);Rules.StopInput(p);Wait(g,6);
        Check(p.Record.Iskra==1,"урок попадания");
        g.Act(p,"reload");g.Act(p,"slot",2);Wait(g,60);
        Check(p.Record.Iskra==1,"прерывание замены без зачёта");
        g.Act(p,"slot",1);g.Act(p,"reload");Wait(g,60);
        Check(p.Record.Iskra==3,"завершённая замена батареи");
        ui.Show("armory");Click(ui,"Спарринг");
        var d=b.Enemies.Single(e=>e.Trainee==p.Id);
        var pos=d.At;
        Wait(g,17);
        Check(d.At!=pos && d.Type==Drone.Sentry,"манёвр дроида");
        bool locked=false,shot=false;
        for(int i=0;i<120;i++){Wait(g);locked|=d.Charging;shot|=b.Shots.Any(x=>x.Trainee==p.Id);}
        Check(locked&&shot && p.Body.Health==100 && p.Body.Shield==60 && b.Core==400,"предупреждение и безопасный выстрел");
        var other=Add(g,2);g.Act(other,"drill");other.Pos=p.Pos;
        for(int i=0;i<32;i++){Aim(g,other,d);Wait(g);}
        Check(d.Health==d.MaxHealth && d.Shield==25,"чужой спарринг защищён");
        for(int i=0;i<110&&d.Health>0;i++){Aim(g,p,d);Wait(g);}
        Check(p.Record.Iskra==7 && !b.Enemies.Contains(d),"курс пройден");
        Check(p.Record.Balance==0 && p.Record.Xp()==0 && p.Body.Damage==0,"нет фарма");
        g.Act(p,"spar");g.Act(p,"spar");
        Check(b.Enemies.All(e=>e.Trainee==0),"остановка спарринга");
        g.Act(other,"spar");g.Leave(other);
        Check(b.Enemies.Count==4,"уборка дроида при отключении");
        g.Act(p,"defend");g.Act(p,"spar");
        Check(!b.Enemies.Any() && p.Record.Iskra==7,"курс сохранён, спарринг закрыт");
    }
    static void Vehicles()
    {
        var g=Game();
        var p=Add(g,1);var q=Add(g,2);var staff=Add(g,3,true);
        g.Act(p,"drill");g.Act(q,"drill");
        var b=g.Battle;
        var c=b.Craft;
        g.Act(p,"board");g.Act(q,"board");
        Check(c.Pilot==p.Id && p.Body.Mounted && !q.Body.Mounted,"одно место и учебный доступ");
        g.Act(p,"rig",2);g.Act(p,"slot",2);g.Act(p,"reload");g.Act(p,"pulse");
        Check(p.Record.Rig==0 && p.Body.Weapon==0 && p.Body.PulseAt==0 && p.Body.ReloadUntil==0,"блокировка ручного оружия");
        var start=p.Pos;
        g.InputState(p,1,0,0,false,false,0,Controls.Fire);Wait(g);
        Check(b.Shots.Count(s=>s.Kind==Armory.Cannon)==2 && p.Body.Magazine==28,"спаренный огонь");
        Wait(g,35);
        Check(c.At==p.Pos && c.At.X>start.X && c.Velocity==default,"торможение при потере пакета");
        for(int i=0;i<75;i++){g.InputState(p,0,0,0,false,false,0,Controls.Fire);Wait(g);}
        Check(c.LockedUntil>b.Clock,"перегрев пушек");
        for(int i=0;i<170;i++){g.InputState(p,1,0,0,true,false);Wait(g);}
        Check(Deck.Free(c.At,Skiff.Radius) && c.At.X<Deck.Cover[2].At.X && c.LockedUntil==0,"преграда и охлаждение");
        var packet=JsonSerializer.Deserialize<Frame>(JsonSerializer.Serialize(Frame.Capture(g,3,true)));
        Check(packet.Combat.Craft.Driver==p.Id && packet.Combat.Craft.At==p.Pos,"место и корпус в снимке");
        g.Act(p,"board");
        Check(c.Pilot==0 && !p.Body.Mounted && Deck.Free(p.Pos,16),"безопасный выход");
        p.Pos=Deck.Starts[0];g.Act(p,"board");
        Check(!p.Body.Mounted,"дистанция посадки");
        p.Pos=c.At-new P(100,0);g.Act(p,"board");
        g.Act(p,"defend");
        Check(!p.Body.Mounted&&b.Craft.Pilot==0&&b.Craft.Hull==Skiff.MaxHull,"сброс учебной техники");
        g.Act(p,"board");Check(!p.Body.Mounted,"запрет в операции без допуска");
        g.Act(staff,"grant",5,p.Id);
        g.Act(p,"board");Check(!p.Body.Mounted,"у допуска нет автоматической квалификации");
        p.Record.Skill[5]=1;
        g.Act(p,"board");Check(p.Body.Mounted&&p.Job==0,"второй допуск пилота");
        g.Act(staff,"revoke",5,p.Id);
        Check(!p.Body.Mounted && b.Craft.Pilot==0 && p.Record.Skill[5]==1,"отзыв во время движения");
        g.Act(staff,"grant",5,p.Id);
        g.Act(p,"board");Check(p.Body.Mounted,"повторная посадка");
        b.Stage=Phase.Assault;b.Wave=1;
        b.Shots.Add(new(){At=new(p.Pos+new P(60,0),50),Velocity=new(-1500,0,0),Power=90});
        Wait(g);
        Check(b.Craft.Hull==190&&p.Body.Health==100,"сначала повреждается техника");
        g.Act(p,"board");g.Act(p,"board");
        Check(b.Craft.Hull==190 && p.Body.Mounted,"пересадка не чинит корпус");
        b.Stage=Phase.Assault;
        b.Shots.Add(new(){At=new(p.Pos+new P(60,0),50),Velocity=new(-1500,0,0),Power=290});
        Wait(g);
        Check(b.Craft.Hull==0 && !p.Body.Mounted && b.Craft.Pilot==0 && p.Body.Health==100,"аварийный выход");
        g.Act(p,"board");Check(!p.Body.Mounted,"нет захвата уничтоженной машины");
        var h=Game();var first=Add(h,1);var next=Add(h,2);
        h.Act(first,"drill");h.Act(next,"drill");h.Act(first,"board");h.Leave(first);
        h.Act(next,"board");Check(next.Body.Mounted,"освобождение после разрыва связи");
    }
    static void Squads()
    {
        var g=Game();
        var p=Add(g,1);var q=Add(g,2);var r=Add(g,3);var staff=Add(g,4,true);
        var ui=new Terminal(g,p);
        ui.Show("unit");Click(ui,"Реестр");
        g.Act(p,"found",value:"Рассвет");
        Check(!g.Data.Squads.Any(),"заявка после «Искры»");
        p.Record.Iskra=q.Record.Iskra=r.Record.Iskra=7;
        Click(ui,"Обновить");Click(ui,"Создать заявку","Рассвет");
        var team=g.Data.Squads.Single();
        int id=team.Id;
        Click(ui,"Сменить цвет");Click(ui,"Сменить знак");
        g.Act(q,"found",value:"РАССВЕТ");g.Act(q,"apply",id);g.Act(q,"apply",id);
        Check(g.Data.Squads.Count==1 && team.Applicants.SequenceEqual(new[]{q.Id}),"нет дублей регистрации");
        g.Act(q,"accept",id,q.Id);g.Act(p,"accept",id,r.Id);
        Check(team.Members.Count==1,"нельзя навязать членство");
        Click(ui,"Обновить");Click(ui,"Принять");
        g.Act(staff,"ratify",id);
        Check(team.Level==0,"нужны три выпускника");
        g.Act(r,"apply",id);g.Act(p,"accept",id,r.Id);
        g.Act(p,"ratify",id);
        Check(team.Level==0 && !g.Officer(p),"командир не может зарегистрировать себя");
        var control=new Terminal(g,staff);
        control.Show("officer");Click(control,"Регистрация отрядов");Click(control,"Регистрация   /");
        g.Act(p,"stripe",id);
        Click(control,"Подтвердить");
        Check(team.Level==0,"подмена символики после открытия заявки");
        Click(control,"Регистрация   /");Click(control,"Подтвердить");
        Check(team.Level==1 && team.Members.Count==3 && p.Record.Balance==0,"бесплатная регистрация");
        var frame=Frame.Capture(g,1);
        Check(frame.Crew.Where(x=>x.Id!=staff.Id).All(x=>x.Garb.Stripe==team.Color&&x.Garb.Mark==team.Mark) &&
            frame.Crew.First(x=>x.Id==staff.Id).Garb.Stripe==-1,"нашивки по принадлежности");
        g.Act(p,"defend");g.Act(q,"defend");
        var battle=g.Battle;
        battle.Stage=Phase.Assault;battle.Wave=3;
        p.Body.Damage=44;q.Body.Revives=1;
        Wait(g,8);
        Check(team.Operations==1 && team.Flame==60 && p.Record.Balance==40,"один совместный зачёт");
        g.Act(p,"extract");g.Act(q,"extract");
        g.Act(p,"transfer",id,q.Id);
        Check(team.Members[0]==q.Id && !g.Officer(q),"передача роли без административных прав");
        var a=Copy(g.Data);
        Check(a.Valid() && new Rules(a,Utc).SquadOf(r.Id).Operations==1,"устойчивость отряда");
        a.Squads[0].Members.Add(r.Id);
        Check(!a.Valid(),"нельзя удвоить членство в архиве");
        for(int i=5;i<=9;i++)
        {
            var next=Add(g,i);next.Record.Iskra=7;
            g.Act(next,"apply",id);g.Act(q,"accept",id,next.Id);
        }
        team.Operations=3;team.Advance();Check(team.Level==2,"второй уровень");
        team.Operations=10;team.Flame=299;team.Advance();Check(team.Level==2,"порог Пламени");
        team.Flame=300;team.Advance();Check(team.Level==3,"третий уровень");
        team.Operations=25;team.Flame=800;team.Advance();Check(team.Level==4,"четвёртый уровень");
        g.Act(q,"honour",id);Check(team.Level==4,"нет самонаграждения");
        g.Act(staff,"honour",id);Check(team.Level==5,"почётное пламя");
        g.Act(r,"resign",id);
        Check(g.SquadOf(r.Id)==null && g.UniformFor(r.Record).Stripe==-1 && team.Flame==800 && g.Data.Valid(),"свободный возврат в роту");
    }
    public static void Run()
    {
        Access();Appearance();Training();Vehicles();Squads();
        Console.WriteLine($"OK • {checks} проверок корпуса «Феникс»");
    }
}
