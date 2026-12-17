using Rayon;

// Exercises the real server permissions with an instructor account that exists
// only in the simulator's memory. The recruit never receives admin rights.
sealed class Desk
{
    readonly Rules game;
    readonly Player recruit,instructor;
    int page;
    public bool Flags=>page==1;
    public bool Orders=>page==2;
    public DressCode Draft;
    public bool DemoSupport;
    public void NextTab()
    {
        page=(page+1)%3;
        Selection=0;
        Message=Flags?"P меняет профиль и снимает прежние флаги.":Orders?
            "Черновик • Enter публикует устав во временном гарнизоне.":"Enter проверит доступ от лица бойца.";
        Draft=game.Data.Order(recruit.Record.Formation).Code;
    }
    public void Promote()
    {
        var s=recruit.Record;
        int rank=s.Rank();
        if(rank==7){Message="Высшее звание достигнуто";return;}
        s.Flights=Math.Max(s.Flights,Rules.Requirements[rank]);
        if(rank>=4)game.Act(instructor,"promote",s.Id,s.Grade);
        Message="Учебное повышение • "+Rules.Ranks[s.Rank()];
    }
    public void Support()
    {
        DemoSupport=!DemoSupport;
        var entries=new Dictionary<string,string[]>();
        if(DemoSupport)entries[recruit.Account]=Decorations.Skus.Skip(1).ToArray();
        if(!game.LoadSupporters(entries))throw new InvalidOperationException("Ошибка учебной выдачи");
        Message=DemoSupport?"Все три отделки выданы в тире. Платежей нет.":"Учебная поддержка снята.";
    }
    public void Publish()
    {
        string key=recruit.Record.Formation;
        Message=game.PublishOrder(instructor,key,game.Data.Order(key).Revision,Draft);
    }

    public int Selection=4;
    public string Message="Выберите строку и попробуйте сменить должность.";
    public Desk(Rules game,Player recruit)
    {
        this.game=game;
        this.recruit=recruit;
        game.Act(recruit,"extract");
        instructor=game.Join("local-instructor",true);
    }
    public void Return()
    {
        game.Leave(instructor);
        recruit.Notice="";
    }
    public void Change(int step)
    {
        int n=Orders?DressCode.Rows:Flags?Formation.Functions.Length:Rules.Jobs.Length-1;
        Selection=(Selection+n+step)%n;
    }
    public void Issue()
    {
        var s=recruit.Record;
        int job=Selection+1;
        if(!Flags)
            Message=game.Act(instructor,s.Grants.Contains(job)?"revoke":"grant",job,recruit.Id);
        else
            Message=game.Act(instructor,s.Has((Patch)(1<<Selection))?"strip":"award",
                recruit.Id,Selection,value:s.Formation);
    }
    public void Policy()
    {
        int job=Selection+1;
        Message=game.Act(instructor,game.Data.Service.Closed.Contains(job)?"open":"restrict",job);
    }
    public void Select()
    {
        int job=Selection+1;
        Message=game.Act(recruit,"job",job);
        if(recruit.Job==job)Message="Основная профессия • "+Rules.Jobs[job];
    }
    public void Transfer()
    {
        var key=recruit.Record.Formation;
        int index=Array.FindIndex(Formation.Catalog,x=>x.Key==key);
        Message=game.Act(instructor,"formation",recruit.Id,(index+1)%Formation.Catalog.Length,value:key);
    }
    public void Handle(Desktop d)
    {
        if(d.Press(43))NextTab();
        if(d.Press(82))Change(-1);
        if(d.Press(81))Change(1);
        if(Orders)
        {
            if(d.Press(79))Draft=Draft.Cycle(Selection);
            if(d.Press(80))Draft=Draft.Cycle(Selection,-1);
            if(d.Press(42))Draft=default;
            if(d.Press(40))Publish();
            if(d.Press(21))Promote();
            if(d.Press(14))Support();
            return;
        }
        if(d.Press(44))Issue();
        if(Flags)
        {
            if(d.Press(19))Transfer();
        }
        else
        {
            if(d.Press(21))Policy();
            if(d.Press(40))Select();
        }
    }
}

sealed partial class Overlay
{
    public void Editor(Desk desk,Rules game,Player p)
    {
        cairo_surface_mark_dirty(surface);
        var s=p.Record;
        var order=game.Data.Order(s.Formation);
        var unit=Formation.Get(s.Formation);
        Rect(0,0,500,576,Dark,.99);
        Rect(30,26,34,4,Hex(unit.Color));
        Text(30,54,"УЧЕБНЫЙ ШТАБ    /    "+unit.Name.ToUpperInvariant(),Hex(unit.Color),13,true);
        Text(30,92,"Устав формы",Light,28,true);
        Text(288,89,desk.Draft==order.Code?"Действует   /   "+order.Revision:"Черновик",desk.Draft==order.Code?Teal:Orange,15,true);
        for(int i=0;i<DressCode.Rows;i++)
        {
            int y=109+i*27;
            bool selected=i==desk.Selection;
            bool changed=desk.Draft.Choice(i)!=order.Code.Choice(i);
            Rect(30,y,443,25,selected?0x204461:0x12263a);
            if(selected)Rect(30,y,4,25,Teal);
            Text(44,y+18,DressCode.Label(i),selected?Light:Gray,13,selected);
            Text(243,y+18,desk.Draft.Choice(i),changed?Orange:Light,13,true);
            if(selected)Text(432,y+18,"‹  ›",Teal,15,true);
        }
        Text(30,458,desk.Message,Orange,12,true);
        Text(30,491,"↑ ↓   Раздел      ← →   Правило      Enter   Опубликовать",Light,13);
        Text(30,518,"Backspace   Сбросить черновик     Tab   Профессии",Gray,13);
        Text(30,548,"R   Повысить      K   Демо доната      F1   В тир",Teal,14,true);
        Rect(543,22,452,46,Dark,.9);
        Text(557,42,Rules.Ranks[s.Rank()]+"    /    "+Rules.Jobs[s.Job],Light,14,true);
        Text(557,59,"0.9.2    /    ЛОКАЛЬНЫЙ ТИР    /    ДОНАТ "+(desk.DemoSupport?"ВКЛ":"ВЫКЛ"),Gray,11,true);
        cairo_surface_flush(surface);
    }
    public void Personnel(Desk desk,Rules game,Player p)
    {
        cairo_surface_mark_dirty(surface);
        var s=p.Record;
        var unit=Formation.Get(s.Formation);
        Rect(0,0,1024,576,Dark);
        Rect(0,0,1024,4,Teal);
        Text(40,47,"88-Й КОРПУС    /    УЧЕБНЫЙ ШТАБ",Teal,13,true);
        Text(782,47,"ЛОКАЛЬНЫЙ ТИР    /    0.9.2",Orange,12,true);
        Text(40,93,desk.Flags?"Флаги подразделения":"Вайтлист профессий",Light,30,true);
        Text(566,90,s.Tag()+"    /    "+Rules.Jobs[p.Job],Teal,16,true);
        Text(40,134,desk.Flags?unit.Name:"ПРОФЕССИЯ",Gray,14,true);
        Text(412,134,desk.Flags?"В ПРОФИЛЕ":"НАБОР",Gray,13,true);
        Text(608,134,desk.Flags?"ФЛАГ":"ЗАПИСЬ",Gray,13,true);
        Text(784,134,"СТАТУС",Gray,13,true);
        for(int i=0;i<(desk.Flags?Formation.Functions.Length:Rules.Jobs.Length-1);i++)
        {
            int y=146+i*42;
            int job=i+1;
            var flag=(Patch)(1<<i);
            bool selected=i==desk.Selection;
            bool available=desk.Flags?(unit.Allowed&flag)!=0:game.CanChoose(s,job);
            bool personal=desk.Flags?s.Has(flag):s.Grants.Contains(job);
            Rect(40,y,942,38,selected?0x204461:0x14283E);
            if(selected)Rect(40,y,4,38,Teal);
            Text(55,y+25,desk.Flags?Formation.Functions[i]:Rules.Jobs[job],Light,15,true);
            Text(412,y+25,desk.Flags?(available?"Доступен":"Закрыт"):
                game.Data.Service.Closed.Contains(job)?"По списку":"Свободный",Gray,14);
            Text(608,y+25,personal?"Выдан":"—",personal?Teal:Gray,14);
            string state=desk.Flags?(personal?"Активен":available?"Можно выдать":"Нет в профиле"):
                job==p.Job?"На службе":available?"Можно выбрать":"Нет допуска";
            Text(784,y+25,state,available?Teal:Orange,14,true);
        }
        Text(40,467,desk.Message,Orange,15,true);
        Text(40,508,desk.Flags?"↑ ↓   Строка       Пробел   Выдать / снять       P   Перевести в следующий профиль":
            "↑ ↓   Строка      Пробел   Выдать / снять      R   Сменить правило      Enter   Выбрать профессию",Light,15);
        Text(40,548,"Tab   /   "+(desk.Flags?"Устав формы":"Флаги и профили")+"            F1   /   Вернуться в тир",Teal,14,true);
        cairo_surface_flush(surface);
    }
}
