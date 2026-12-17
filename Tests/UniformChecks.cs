using System.Text.Json;
using Rayon;

internal static class UniformChecks
{
    const long Utc=1801000000;
    const string Account="76561197960265729";
    static int checks;
    static Rules Game()=>new(new Archive(),Utc);
    static Player Add(Rules g,string name,bool admin=false,string account=null)
    {
        var p=g.Join(account??"local-"+name,admin);
        g.Act(p,"register",1,value:name);
        return p;
    }
    static void Check(bool success,string detail)
    {
        if(!success)throw new Exception("Форма • "+detail);
        checks++;
    }
    static void Click(Terminal menu,string label)
    {
        int i=menu.Page.Actions.FindIndex(x=>x.Contains(label));
        if(i<0)throw new Exception("Нет действия "+label+" в "+menu.Page.Title);
        menu.Click(menu.Page.Token,i,"");
    }
    static Archive Copy(Archive a)=>JsonSerializer.Deserialize<Archive>(JsonSerializer.Serialize(a));
    static Uniform Seen(Rules g,Player p)
    {
        var json=JsonSerializer.Serialize(Frame.Capture(g,1,p.Body!=null));
        if(json.Contains(Account)||json.Contains("supporters")||json.Contains("helios")||json.Contains("DressOrders"))
            throw new Exception("Закрытая информация в сетевом кадре");
        return JsonSerializer.Deserialize<Frame>(json).Crew.Single(q=>q.Id==p.Id).Garb;
    }
    static void UniformPolicy()
    {
        var g=Game();
        var admin=Add(g,"Штаб",true);var officer=Add(g,"Офицер");
        var p=Add(g,"Тест");var other=Add(g,"Смена");
        var s=p.Record;
        g.Data.Officers.Add(officer.Account);
        g.Act(admin,"formation",other.Id,2,value:"cadet");
        g.Act(admin,"grant",6,p.Id);g.Act(p,"job",6);
        var ui=new Terminal(g,p);
        ui.Show("officer");
        Check(!ui.Page.Actions.Contains("Устав формы")&&!g.Officer(p),"должность не даёт прав штаба");
        g.PublishOrder(p,"cadet",0,default(DressCode).Cycle(0));
        Check(g.Data.DressOrders.Count==0,"запрет неофицеру");
        g.Act(p,"look",1,2);g.Act(p,"look",4,4);
        g.Act(p,"decor",1,1);g.Act(p,"decor",2,1);
        var before=Seen(g,p);
        var a=new Terminal(g,admin);
        var b=new Terminal(g,officer);
        foreach(var panel in new[]{a,b})
        {
            panel.Show("profile");Click(panel,"Командование");Click(panel,"Устав формы");Click(panel,"Академия");
            Click(panel,"Шлем");Click(panel,"Раскраска");Click(panel,"Оснастка");Click(panel,"Отделка части");
            Click(panel,"Предпросмотр устава");
            Check(panel.Page.Preview.Look.Helmet==0&&panel.Page.Preview.Division==0,"предпросмотр устава в штабе");
            Click(panel,"Повернуть");Click(panel,"Назад к уставу");
            Click(panel,"Опубликовать");
            Check(panel.Page.Info.Contains("Шлем") && panel.Page.Info.Contains("Штатный"),"подтверждение со списком");
        }
        Check(Seen(g,p)==before,"черновик не применяется");
        Click(b,"Подтвердить");
        var order=g.Data.Order("cadet");
        Check(order.Revision==1&&order.Code.Pins(1)&&order.Code.Pins(4),"редакция устава");
        Check(g.Data.Service.History[0].Contains(officer.Tag)&&p.Notice.Contains("Устав"),"журнал и уведомление");
        var locked=Seen(g,p);
        Check(locked.Look.Helmet==0&&locked.Look.Paint==0&&locked.Decor.Kit==0&&locked.Decor.Trim==0,
            "оснастка обязательна, нашивка без отделки");
        Check(s.Look==before.Look&&s.Decor==before.Decor,"сохранены личные настройки");
        Click(a,"Подтвердить");
        Check(admin.Notice.Contains("уже изменён")&&g.Data.Order("cadet")==order,"не потеряна правка второго офицера");
        g.Act(p,"look",1,1);g.Act(p,"look",4,2);g.Act(p,"decor",2,2);
        Check(s.Look==before.Look&&s.Decor==before.Decor,"отклонены запрещённые команды");
        g.Act(p,"look",0,1);
        Check(Seen(g,p).Look.Model==1,"свободная деталь доступна");
        g.Act(other,"look",1,1);
        Check(Seen(g,other).Look.Helmet==1,"другая часть не затронута");
        ui.Show("profile");Click(ui,"Модель и бодигруппы");
        Check(ui.Page.Preview.Look==Seen(g,p).Look&&ui.Page.Info.Contains("по уставу")&&
            !ui.Page.Actions.Any(x=>x.StartsWith("Шлем")),"примерочная показывает обязательные детали");
        Click(ui,"Устав моего");
        Check(ui.Page.Info.Contains("Только нашивка"),"чтение устава рядовым");
        var loaded=Copy(g.Data);
        var restart=new Rules(loaded,Utc);
        Check(Seen(restart,restart.Join(p.Account))==Seen(g,p),"восстановление формы после рестарта");
        g.Act(admin,"formation",p.Id,4,value:"cadet");
        Check(Seen(g,p).Look.Helmet==2&&Seen(g,p).Division==4&&Seen(g,p).Decor.Trim==1,"смена профиля возвращает личные детали");
        g.Act(admin,"formation",p.Id,0,value:"shadow");
        Check(Seen(g,p).Look.Helmet==0,"устав возвращается при переводе");
        a.Show("orders");Click(a,"Академия");Click(a,"Снять все");Click(a,"Опубликовать");Click(a,"Подтвердить");
        Check(Seen(g,p).Look.Helmet==2 && g.Data.Order("cadet").Revision==2,"сброс сохраняет номер редакции");
        g.PublishOrder(admin,"cadet",0,order.Code);
        Check(g.Data.Order("cadet").Code==default,"защита от устаревшего черновика после сброса");
        g.Act(admin,"drill");g.PublishOrder(admin,"cadet",2,order.Code);
        Check(g.Data.Order("cadet").Revision==2,"штабное действие с палубы запрещено");
        g.Leave(officer);g.PublishOrder(officer,"cadet",2,order.Code);
        Check(g.Data.Order("cadet").Revision==2,"устаревший сеанс не меняет форму");
    }
    static void Awards()
    {
        var g=Game();
        var admin=Add(g,"Штаб",true);
        var p=Add(g,"Медик");
        var s=p.Record;
        var ui=new Terminal(g,p);ui.Show("profile");
        Click(ui,"Модель и");Click(ui,"Знаки службы");Click(ui,"По званию");Click(ui,"Мантия");
        Check(ui.Page.Preview.Decor.Regalia==4 && ui.Page.Info.Contains("Только примерка") &&
            Seen(g,p).Decor.Regalia==0,"частная примерка недоступной вещи");
        g.Act(p,"decor",0,4);
        Check(s.Decor==default,"кадет не может надеть мантию");
        foreach(int i in Enumerable.Range(1,4))
        {
            int rank=Decorations.Minimum[i];
            s.Flights=Rules.Requirements[rank-1]-1;
            g.Act(p,"decor",0,i);
            Check(s.Decor.Regalia==i-1,"порог звания "+rank);
            s.Flights++;
            if(rank>4)
            {
                g.Act(p,"decor",0,i);
                Check(s.Decor.Regalia==i-1,"требуется аттестация "+rank);
                g.Act(admin,"promote",p.Id,s.Grade);
            }
            g.Act(p,"decor",0,i);
            Check(Seen(g,p).Decor.Regalia==i&&Seen(g,p).Rank==rank,"повышение "+rank);
        }
        for(int i=1;i<=5;i++)g.Act(p,"decor",3,i);
        Check(s.Decor.Medal==0,"нет незаработанных наград");
        g.Act(p,"drill");
        ui.Show("armory");Click(ui,"Модель и");Click(ui,"Знаки службы");Click(ui,"Награды");Click(ui,"Страж шлюза");
        Check(!ui.Page.Actions.Any(x=>x.StartsWith("Надеть")),"не показываем кнопку до победы");
        g.Act(p,"defend");
        var battle=g.Battle;
        battle.Stage=Phase.Assault;battle.Wave=3;
        p.Body.Damage=12;
        g.Tick(.05f,Utc);
        Check(s.Defenses==1&&Decorations.Earned(s,2)&&p.Notice.Contains("Страж шлюза"),"победа с вкладом открывает медаль");
        g.Act(p,"decor",3,2);
        Check(s.Decor.Medal==0,"форма заблокирована в бою");
        g.Act(p,"extract");
        ui.Show("profile");Click(ui,"Гардероб");Click(ui,"Знаки службы");Click(ui,"Награды");
        Click(ui,"Страж шлюза");Click(ui,"Надеть");
        Check(Seen(g,p).Decor.Medal==2,"награда надевается через гардероб");
        s.Iskra=3;s.Routes=1;s.Skill[1]=2;s.Defenses=9;
        Check(!Decorations.Earned(s,1)&&!Decorations.Earned(s,3)&&!Decorations.Earned(s,4)&&!Decorations.Earned(s,5),
            "частичный прогресс не открывает награды");
        Check(Decorations.Progress(s,1).EndsWith("2 / 3")&&Decorations.Progress(s,2).EndsWith("1 / 1")&&
            Decorations.Progress(s,3).EndsWith("1 / 2")&&Decorations.Progress(s,4).EndsWith("2 / 3")&&
            Decorations.Progress(s,5).EndsWith("9 / 10"),"счётчики наград");
        s.Iskra=7;s.Routes=3;s.Skill[1]=3;s.Defenses=10;
        foreach(int i in new[]{1,3,4,5})
        {
            g.Act(p,"decor",3,i);
            Check(Seen(g,p).Decor.Medal==i,"ретроактивная награда "+i);
        }
        var personal=s.Decor;
        g.PublishOrder(admin,s.Formation,0,default(DressCode).Cycle(5).Cycle(8));
        Check(Seen(g,p).Decor.Medal==0&&Seen(g,p).Decor.Regalia==0&&s.Decor==personal,"устав скрывает отличия, но сохраняет их");
        g.Act(p,"decor",3,1);
        Check(s.Decor==personal,"нельзя подменить скрытый знак");
        g.PublishOrder(admin,s.Formation,1,default);
        Check(Seen(g,p).Decor==personal,"возврат отличий");
        g.Act(p,"decor",3,0);
        Check(Seen(g,p).Decor.Medal==0&&Decorations.Earned(s,5),"снятие не стирает достижение");
        g.Act(p,"job",2);
        Check(Seen(g,p).Job==2,"медик");
        g.Act(admin,"restrict",2);
        Check(Seen(g,p).Job==0,"отзыв профессии меняет оснастку сразу");
        g.Act(p,"drill");g.Act(p,"board");g.Act(p,"decor",2,1);
        Check(p.Body.Mounted&&Seen(g,p).Decor.Trim==0,"примерка недоступна в машине");
    }
    static void Support()
    {
        var g=Game();
        var admin=Add(g,"Штаб",true);
        var p=Add(g,"Факел",account:Account);
        var s=p.Record;
        var ui=new Terminal(g,p);
        ui.Show("profile");Click(ui,"Модель и");Click(ui,"Знаки службы");Click(ui,"Поддержка");Click(ui,"Гелиос");
        Check(ui.Page.Preview.Decor.Finish==1&&Seen(g,p).Decor.Finish==0,"примерка без доната");
        g.Act(p,"buy",6);g.Act(p,"decor",4,1);g.Act(admin,"grantfinish",p.Id,1);
        Check(s.Decor.Finish==0&&s.Owned.Count==0,"покупки за кредиты и выдачи командованием нет");
        Dictionary<string,string[]> rights=new(){[Account]=["helios","pulsar"]};
        Check(g.LoadSupporters(rights),"серверный список поддержки");
        ui.RefreshUniform();
        Click(ui,"Надеть");
        Check(Seen(g,p).Decor.Finish==1,"собственный предмет");
        g.Act(p,"decor",4,2);g.Act(admin,"decor",4,1);
        Check(Seen(g,admin).Decor.Finish==0&&s.Decor.Finish==1,"проверяется аккаунт и конкретная отделка");
        g.Act(p,"decor",4,3);
        Check(Seen(g,p).Decor.Finish==3,"второй предмет");
        var first=s.Id;
        g.Act(admin,"slots",first,2);
        g.Act(p,"newchar",0,2,value:"Резерв");
        var id=g.Data.Reserves[Account].Single().Id;
        g.Act(p,"selectchar",id);
        Check(p.Id==id&&Seen(g,p).Decor.Finish==0,"выбор отделки раздельный");
        g.Act(p,"decor",4,1);
        Check(Seen(g,p).Decor.Finish==1,"поддержка на весь аккаунт");
        g.Act(p,"selectchar",first);
        Check(Seen(g,p).Decor.Finish==3,"исходный выбор сохраняется");
        g.PublishOrder(admin,"cadet",0,default(DressCode).Cycle(9));
        g.Act(p,"decor",4,1);
        Check(s.Decor.Finish==3&&Seen(g,p).Decor.Finish==0,"донат не обходит устав");
        g.PublishOrder(admin,"cadet",1,default);
        var again=new Rules(Copy(g.Data),Utc);
        var restored=again.Join(Account);
        Check(restored.Record.Decor.Finish==3&&Seen(again,restored).Decor.Finish==0,"сохранение само по себе не даёт прав");
        again.LoadSupporters(rights);
        Check(Seen(again,restored).Decor.Finish==3,"восстановление по реестру");
        g.Act(p,"drill");
        var f=p.Body;
        var old=(f.MaxPlates,f.Health,f.Shield,f.Magazine,f.Gun,s.Salary(),s.Xp(),s.Balance,s.Grants.Count);
        g.LoadSupporters(new());
        Check(Seen(g,p).Decor.Finish==0,"отзыв действует в тире");
        g.LoadSupporters(rights);
        g.Act(p,"decor",4,1);
        Check(old==(f.MaxPlates,f.Health,f.Shield,f.Magazine,f.Gun,s.Salary(),s.Xp(),s.Balance,s.Grants.Count)&&
            p.Body==f && s.Patches==Patch.None,"нет бонусов, перезарядки или сброса урона");
        foreach(var invalid in new Dictionary<string,string[]>[]{
            null,new(){["session-test"]=["helios"]},new(){[Account]=["helios","helios"]},
            new(){[Account]=null},new(){[Account]=["jet"]},new(){[Account]=["helios"],["bad"]=["aurora"]},
            new(){[Account]=[]},new(){[Account]=[""]},new(){[Account]=[null]}
        })
        {
            g.LoadSupporters(rights);
            Check(!g.LoadSupporters(invalid)&&Seen(g,p).Decor.Finish==0,"повреждённые записи не оставляют доступ");
        }
    }

    static void ShopAndArchives()
    {
        var g=Game();
        var staff=Add(g,"Штаб",true);var p=Add(g,"Боец");
        var s=p.Record;
        s.Balance=1000;s.Iskra=7;
        g.Act(p,"buy",1);g.Act(p,"buy",4,revision:1);
        g.Data.Squads.Add(new(){Id=g.Data.NextSquad++,Level=1,Name="Крыло",Color=2,Members=[s.Id]});
        var initial=Seen(g,p);
        Check(initial.Stripe==2&&initial.Suit==1&&initial.Badge==4,"гардероб и отряд");
        var ui=new Terminal(g,p);ui.Show("shop");Click(ui,"Форма медика");
        int balance=s.Balance;
        var code=default(DressCode).Cycle(10).Cycle(11);
        g.PublishOrder(staff,"cadet",0,code);Click(ui,"Подтвердить");
        Check(s.Balance==balance&&!s.Owned.Contains(2),"покупка отклонена при изменении устава");
        g.Act(p,"wear",4,revision:s.LedgerVersion);
        var masked=Seen(g,p);
        Check(masked.Suit==0&&masked.Badge==0&&masked.Stripe==-1&&s.Badge==4,"скрыты форма, предметы и отряд");
        g.PublishOrder(staff,"cadet",1,default);
        Check(Seen(g,p)==initial,"после снятия устава предметы возвращены");
        foreach(var bad in new DressCode[]{
            new(default,32,0),new(default,-1,0),new(default,0,128),new(default,0,-1),
            new(new(0,0,0,0,5),16,0)
        })
        {
            g.PublishOrder(staff,"cadet",2,bad);
            Check(g.Data.Order("cadet").Revision==2,"неверные настройки отклонены");
            var copy=Copy(g.Data);
            copy.DressOrders["cadet"]=new(3,bad);
            Check(!copy.Valid(),"валидация правил в архиве");
        }
        foreach(var (slot,value) in new[]{(-1,0),(5,0),(0,5),(1,2),(2,3),(3,6),(4,4),(1,-1)})
        {
            g.Act(p,"decor",slot,value);
            Check(s.Decor==default,"ошибочный выбор не принят");
        }
        var a=Copy(g.Data);a.DressOrders=null;Check(!a.Valid(),"нет каталога уставов");
        a=Copy(g.Data);a.DressOrders["fake"]=new(1,default);Check(!a.Valid(),"неизвестное подразделение");
        a=Copy(g.Data);a.DressOrders["cadet"]=default;Check(!a.Valid(),"нулевая версия");
        a=Copy(g.Data);a.People[p.Account].Decor=new(5,0,0,0,0);Check(!a.Valid(),"неизвестная регалия");
        var legacy=JsonSerializer.Deserialize<Archive>("""{"Next":2,"People":{"local":{"Name":"Боец","Id":1,"Face":1,"Look":{"Model":2,"Paint":4}}}}""");
        var old=new Rules(legacy,Utc);
        Check(Seen(old,old.Join("local")).Look==new Outfit(2,0,0,0,4)&&old.Data.DressOrders.Count==0,
            "архив до версии 0.9.2");
        for(int i=0;i<DressCode.Rows;i++)
        {
            var next=default(DressCode).Cycle(i);
            Check(next.Valid()&&next!=default&&next.Cycle(i,-1)==default,"обратимое правило "+i);
        }
    }

    static void Geometry()
    {
        var art=new DeckArt();
        var gear=new Uniform(default,1,0,0,0,Rank:7);
        int Fingerprint(Uniform uniform,bool crouch=false)
        {
            art.Parts.Clear();
            art.AddUniform(uniform,default,12,crouch);
            var fingerprint=new HashCode();
            foreach(var part in art.Parts)
            {
                if(part.Size.X<=0||part.Size.Y<=0||part.Size.Z<=0||!float.IsFinite(part.Pose.Origin.X))
                    throw new Exception("Повреждённая деталь формы");
                fingerprint.Add(part);
            }
            return fingerprint.ToHashCode();
        }
        foreach(bool crouch in new[]{false,true})
        {
            Check(Enumerable.Range(1,7).Select(rank=>Fingerprint(gear with {Rank=rank},crouch)).Distinct().Count()==7,"различимые погоны");
            Check(Enumerable.Range(0,7).Select(job=>Fingerprint(gear with {Job=job},crouch)).Distinct().Count()==7,"семь профессий");
            Check(Enumerable.Range(0,6).Select(unit=>Fingerprint(gear with {Division=unit},crouch)).Distinct().Count()==6,"шесть частей");
            for(int i=0;i<Decorations.Parts.Length;i++)
            {
                int count=Decorations.Parts[i].Length;
                Check(Enumerable.Range(0,count).Select(n=>Fingerprint(gear with {Decor=gear.Decor.Change(i,n)},crouch))
                    .Distinct().Count()==count,"разные варианты "+Decorations.Titles[i]);
            }
        }
    }
    static void Venator()
    {
        var test=new UniformReview(Utc);
        var menu=test.Menu;
        menu.Show("outfit");
        Check(menu.Page.Info.Contains("Venator")&&!menu.Page.Actions.Contains("Арсенал"),"осмотр формы из тестовой сцены");
        for(int i=0;i<6;i++)test.Promote();
        test.NextJob();test.NextJob();
        test.Transfer();
        Check(test.Displayed.Rank==7&&test.Displayed.Job==2&&test.Displayed.Division==1,
            "временный профиль капитана-медика");
        test.Unlock();
        test.ToggleSupport();
        Click(menu,"Знаки службы");Click(menu,"Награды");Click(menu,"Несокрушимый");Click(menu,"Надеть");
        Click(menu,"Все знаки");Click(menu,"Поддержка");Click(menu,"Аврора");Click(menu,"Надеть");
        menu.Close();
        Check(test.Displayed.Decor.Medal==5&&test.Displayed.Decor.Finish==2,"демонстрация без реестра");
        menu.Show("orders");Click(menu,"Воргла");Click(menu,"Донат");Click(menu,"Опубликовать");Click(menu,"Подтвердить");
        Check(test.Displayed.Decor.Finish==0&&test.Displayed.Decor.Medal==5,"учебный устав на карте");
        test.Transfer();
        Check(test.Displayed.Decor.Finish==2&&test.Displayed.Division==2,"оставить действие устава в прежней части");
        test.ToggleSupport();
        Check(test.Displayed.Decor.Finish==0&&!test.SampleFinishes,"отзыв демонстрационной отделки");
        var fresh=new UniformReview(Utc);
        Check(fresh.Displayed.Decor==default&&fresh.Displayed.Rank==1&&!fresh.SampleFinishes,
            "перезапуск без сохранения демонстрации");
        Check(VenatorPack.Models.Distinct().Count()==16 && VenatorPack.Map=="mount://gmod/maps/rp_venator_extensive_v1_4.bsp.scene",
            "доступ к карте и моделям только через mount");
    }

    public static void Run()
    {
        UniformPolicy();Awards();Support();ShopAndArchives();Geometry();Venator();
        Console.WriteLine($"OK • {checks} проверок формы и устава");
    }
}
