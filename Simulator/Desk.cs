using Rayon;

// Exercises the real server permissions with an instructor account that exists
// only in the simulator's memory. The recruit never receives admin rights.
sealed class Desk
{
    readonly Rules game;
    readonly Player recruit,instructor;
    public bool Flags;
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
        int n=Flags?Formation.Functions.Length:Rules.Jobs.Length-1;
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
        if(d.Press(43)){Flags=!Flags;Selection=0;Message=Flags?"P меняет профиль и снимает прежние флаги.":"Enter проверит доступ от лица бойца.";}
        if(d.Press(82))Change(-1);
        if(d.Press(81))Change(1);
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
    public void Personnel(Desk desk,Rules game,Player p)
    {
        cairo_surface_mark_dirty(surface);
        var s=p.Record;
        var unit=Formation.Get(s.Formation);
        Rect(0,0,1024,576,Dark);
        Rect(0,0,1024,4,Teal);
        Text(40,47,"88-Й КОРПУС    /    УЧЕБНЫЙ ШТАБ",Teal,13,true);
        Text(782,47,"ЛОКАЛЬНЫЙ ТИР    /    0.9.1",Orange,12,true);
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
        Text(40,548,"Tab   /   "+(desk.Flags?"Профессии":"Флаги и профили")+"            F1   /   Вернуться в тир",Teal,14,true);
        cairo_surface_flush(surface);
    }
}
