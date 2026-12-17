using Rayon;
using System.Text.Json;

internal static class NextChecks
{
    const long Utc=1801000000;
    static int checks;
    static void Check(bool success,string detail)
    {
        if(!success)throw new Exception("Служба • "+detail);
        checks++;
    }
    static Rules Game()=>new(new Archive(),Utc);
    static Player Add(Rules g,int n,bool admin=false)
    {
        var p=g.Join("local-"+n,admin);
        g.Act(p,"register",n%4+1,value:"Боец-"+n);
        return p;
    }
    static void Wait(Rules g,int n=1)
    {
        for(int i=0;i<n;i++)g.Tick(.1f,Utc+(long)g.Now);
    }
    static void Click(Terminal t,string label,string input="")
    {
        int i=t.Page.Actions.FindIndex(x=>x.Contains(label));
        Check(i>=0,"кнопка "+label);
        t.Click(t.Page.Token,i,input);
    }
    static void Characters()
    {
        var g=Game();
        var op=Add(g,1,true);var p=Add(g,2);
        int original=p.Id;
        var ui=new Terminal(g,p);
        Check(p.Record.Number().Contains('-') && g.Resolve(p.Record.Number())==p.Record,"партия и личный номер");
        g.Act(p,"slots",p.Id,2);
        g.Act(p,"newchar",0,2,value:"Второй");
        Check(g.Data.Profiles(p.Account).Count()==1,"нельзя расширить лимит самому");
        g.Act(op,"slots",p.Id,2);
        ui.Show("profile");Click(ui,"Личные дела");Click(ui,"Создать в резерве","Второй");Click(ui,"Подтвердить");
        var reserve=g.Data.Reserves[p.Account].Single();
        Check(reserve.Id!=original && reserve.Name=="Второй"&&p.Record.Name!="Второй","новое дело в резерве");
        g.Act(op,"slots",p.Id,1);
        Check(g.Data.Capacity(p.Account)==2,"нельзя потерять занятый слот");
        g.Act(op,"selectchar",reserve.Id);
        Check(op.Id==1,"чужое дело недоступно");
        g.Act(op,"grant",5,reserve.Id);g.Act(op,"bonus",p.Id,50);g.Act(op,"appoint",p.Id);
        g.Act(p,"channel",value:"22.01");
        p.Messages.Add("секрет");
        g.Act(p,"defend");
        g.Act(p,"selectchar",reserve.Id);
        Check(p.Id==original,"во время боя менять дело нельзя");
        g.Act(p,"extract");Click(ui,"Выбрать");Click(ui,"Подтвердить");
        Check(p.Id==reserve.Id && p.Record.Balance==0 && !p.Quartermaster && p.Messages.Count==0 &&
            p.Radios.All(x=>x==0) && p.Record.Grants.Contains(5),"изоляция данных разных персонажей");
        g.Act(op,"bonus",p.Id,50);
        Check(p.Record.Balance==0,"лимит получателя общий для двух персонажей");
        Click(ui,"Сменить позывной","Факел");Click(ui,"Подтвердить");
        Check(p.Record.Name=="Факел","смена позывного");
        g.Act(p,"selectchar",original);
        Check(p.Record.Balance==50 && !p.Record.Grants.Contains(5),"обратное переключение");
        p.Record.Iskra=reserve.Iskra=7;
        g.Act(p,"found",value:"Иней");
        var unit=g.SquadOf(original);
        g.Act(p,"selectchar",reserve.Id);
        g.Act(p,"apply",unit.Id);
        Check(unit.Applicants.Count==0,"нельзя заполнить отряд своими персонажами");
        g.Act(p,"selectchar",original);
        var saved=JsonSerializer.Deserialize<Archive>(JsonSerializer.Serialize(g.Data));
        Check(saved.Valid() && new Rules(saved,Utc).Join(p.Account).Id==original,"сохраняется последнее дело");
        saved.Reserves[p.Account][0].Id=original;Check(!saved.Valid(),"сквозная уникальность номеров");
    }
    static void Flags()
    {
        var g=Game();var officer=Add(g,1,true);var p=Add(g,2);
        var ui=new Terminal(g,officer);
        ui.Show("officer");Click(ui,"Профиль и флаги   /   "+p.Tag);Click(ui,"Воргла");Click(ui,"Подтвердить");
        Check(p.Record.Formation=="1st","реальный перевод через планшет");
        foreach(string role in new[]{"MED","JET","HEV","ARC","RC","ARF","CMD"})
        {
            Click(ui,"Выдать   "+role);Click(ui,"Подтвердить");
        }
        Check(p.Record.Patches==Patch.All && p.Trained(2)&&p.Trained(3)&&!p.Trained(6)&&!g.Officer(p),"семь флагов с отдельным доступом к штабу");
        g.Act(p,"drill");var b=g.Battle;
        Check(p.Body.MaxPlates==90 && p.Body.Reserve==140,"тяжёлая подготовка и резерв");
        g.Act(p,"pulse");Check(p.Body.PulseAt==15,"сокращённая пауза ЭМИ");
        P start=p.Pos;g.Act(p,"jet");Wait(g,5);
        Check(p.Pos.Distance(start)>150 && Deck.Free(p.Pos,16),"реактивный рывок");
        P after=p.Pos;g.Act(p,"jet");Wait(g,2);
        Check(p.Pos==after,"интервал ранца");
        g.Act(officer,"formation",p.Id,2,value:"1st");
        Check(p.Record.Formation=="1st","нет смены флагов на палубе");
        g.Act(p,"extract");
        p.Record.Skill[2]=1;
        g.Act(officer,"formation",p.Id,2,value:"1st");g.Act(officer,"award",p.Id,1,value:"17st");
        Check(p.Record.Formation=="17st" && p.Record.Patches==Patch.None && p.Trained(2),"сброс несовместимых флагов без потери обучения");
        g.Act(p,"award",p.Id,4,value:"17st");
        Check(p.Record.Patches==0 && g.Data.Valid(),"без самообслуживания");
    }
    static void Radio()
    {
        var g=Game();var a=Add(g,1);var b=Add(g,2);var c=Add(g,3);var d=Add(g,4);
        Check(Rules.Frequency("0.00",out int zero)&&zero==0&&Rules.Frequency("100,00",out int top)&&top==10000,"границы частоты");
        foreach(string s in new[]{"12.999","100.01","-1","12.",".0","NaN","x","9.2.1","1e3"})
            Check(!Rules.Frequency(s,out _),"отклонение "+s);
        var send=new Terminal(g,a);send.Show("radio");Click(send,"Открыть общую","91,5");
        var first=g.Channels.Single();
        g.Act(b,"channel",value:"91.50");Check(g.Channels.Count==1,"уникальная частота");
        var receive=new Terminal(g,b);receive.Show("radio");Click(receive,"Настроить");Click(receive,"91.50");Click(receive,"Приём I");
        Check(b.Radios[1]==first.Id && b.Radios[0]==0,"слот приёма");
        Click(send,"Передать текст","Док готов");
        Check(b.Messages.Count==1 && b.Notice.Contains("Док готов") && c.Messages.Count==0,"адресат на частоте");
        g.Act(a,"transmit",value:"повтор");
        g.Act(b,"transmit",value:"нет передатчика");
        Check(b.Messages.Count==1 && a.Messages.Count==1,"ограничение частоты и запрет передачи из пассивного слота");
        g.Act(c,"removechannel",first.Id);
        Check(g.Channels.Count==1 && !JsonSerializer.Serialize(Frame.Capture(g,1)).Contains("Док готов") &&
            !JsonSerializer.Serialize(g.Data).Contains("Док готов"),"канал частный и без истории в архиве");
        a.Record.Iskra=b.Record.Iskra=c.Record.Iskra=7;
        g.Act(a,"found",value:"Фьорд");
        var team=g.Data.Squads.Single();
        foreach(var q in new[]{b,c}){g.Act(q,"apply",team.Id);g.Act(a,"accept",team.Id,q.Id);}
        d.Admin=true;g.Act(d,"ratify",team.Id);
        g.Act(a,"channel",0,1,value:"99");
        var closed=g.Channels.Last();
        g.Act(b,"tune",closed.Id,2);g.Act(d,"tune",closed.Id,1);
        Check(closed.Unit==team.Id && d.Radios[1]==0 && b.Radios[2]==closed.Id,"доступ только отряду");
        Wait(g,17);
        g.Act(a,"transmit",value:"Готовность");
        Check(b.Messages.Count==2 && d.Messages.Count==0,"передача на втором приёмнике");
        g.Act(b,"resign",team.Id);
        Check(b.Radios[2]==0 && b.Radios[1]==first.Id && b.Messages.Count==0,"уход отключает закрытый канал");
        g.Act(a,"removechannel",first.Id);
        Check(b.Radios[1]==0 && g.Channels.Count==1,"отключение всех приёмников при удалении");
        closed.Expires=g.Now+.2;Wait(g,13);
        Check(g.Channels.Count==0 && a.Radios[0]==0,"истечение канала");
    }
    static void Medical()
    {
        var g=Game();var p=Add(g,1);var medic=Add(g,2);
        g.Act(medic,"job",2);g.Act(p,"defend");g.Act(medic,"defend");
        Wait(g,32);medic.Pos=p.Pos+new P(0,55);
        var f=p.Body;
        Check(Wounds.Locate(default,0,70,new(1,1,69))==Zone.Head&&
            Wounds.Locate(default,0,70,new(0,-12,47))==Zone.RightArm&&
            Wounds.Locate(default,0,70,new(0,5,21))==Zone.LeftLeg,"геометрия попадания");
        f.Hit(25,g.Battle.Clock,Armory.Rigs[0]);
        Check(f.Injury.Summary().Length==0,"щит не создаёт травму");
        f.Shield=0;f.Plates=0;
        f.Hit(22,g.Battle.Clock,Armory.Rigs[0],Zone.LeftLeg);
        Check(f.Injury.Limp&&f.Injury.Bleeding>0 && f.Health==78,"перелом и кровотечение");
        Wait(g,31);Check(f.Health==77,"периодический урон");
        g.Act(p,"treat");
        Check(f.Health==100&&f.Kits==0&&!f.Injury.Limp&&f.Injury.Bleeding==0,"самопомощь");
        f.Hit(30,g.Battle.Clock,Armory.Rigs[0],Zone.RightArm);
        g.Act(p,"treat");
        Check(f.Injury.Shaking&&f.Health==70,"нельзя лечиться без пакета");
        for(int i=0;i<14;i++){g.InputState(medic,0,0,0,false,true);Wait(g);}
        Check(f.Health==100 && !f.Injury.Shaking && medic.Body.Kits==2 && medic.Body.Assists==1 &&
            medic.Body.Revives==0,"лечение живого бойца без ложного воскрешения");
        g.Battle.Stage=Phase.Assault;g.Battle.Wave=3;g.Battle.Enemies.Clear();Wait(g);
        Check(medic.Record.Defenses==1 && medic.Record.Balance==40,"помощь засчитывается");
    }
    static void Radar()
    {
        var g=Game();var p=Add(g,1);var q=Add(g,2);
        g.Act(p,"drill");g.Act(q,"drill");g.Act(q,"spar");
        var frame=Frame.Capture(g,1,true);
        var scan=new Scanner();scan.Scan(frame.Combat,frame.Crew,p.Id,p.Pos,0);
        Check(scan.Blips.Count==5 && scan.Blips.Count(x=>x.Friendly)==1 && scan.Blips.Any(x=>x.Elevated),"свой, четыре мишени и скрытый чужой спарринг");
        for(int i=0;i<20;i++)scan.Adjust(true);
        scan.Scan(frame.Combat,frame.Crew,p.Id,p.Pos,90);
        Check(scan.Range==1000 && scan.Blips.Count==4 && scan.Bearing.Contains("270"),"компас и дальность");
        for(int i=0;i<24;i++)scan.Adjust(false);Check(scan.Range==8000,"верхняя граница");
        var box=Deck.Cover[0];
        var eye=new Point3(box.At+new P(90,0),62);
        var view=Scanner.Shoulder(eye,0,0,false);
        Check(view.Origin.X>box.At.X+box.W/2 && Deck.Sight(eye,view.Origin),"камера перед укрытием");
        var free=Scanner.Shoulder(new(p.Pos,62),0,0,false);
        Check(free.Origin.X<p.Pos.X-100,"камера в свободном пространстве");
    }
    public static void Run(string file)
    {
        {
            var game=Game();var p=game.Join("entry");var ui=new Terminal(game,p);
            ui.Show("register");Click(ui,"Профиль","Орбита");
            Check(ui.Section=="profile","после регистрации открыто дело");
            p.Pos=Station.Ports.Single(x=>x.Key=="wardrobe").At;
            Check(game.Act(p,"use")=="@outfit","гардероб на карте");
            p.Pos=Station.Ports.Single(x=>x.Key=="cadet").At;
            Check(game.Act(p,"use")=="@armory","терминал учебного курса");
        }
        Characters();Flags();Radio();Medical();Radar();
        if(file!=null)
        {
            var a=JsonSerializer.Deserialize<Archive>(File.ReadAllText(file));
            Check(a.Valid() && a.Officers.Count==0,"выгрузка NextRP принята");
            var g=new Rules(a,Utc);
            var p=g.Join(a.People.Keys.Single());
            Check(p.Record.Number()=="03-0021" && p.Record.Rank()==6 && p.Record.Balance==550 &&
                p.Record.Xp()==240 && p.Trained(2) && p.Record.Has(Patch.JET) && !g.Officer(p),"перенос из двух таблиц");
            g.Act(p,"selectchar",27);
            Check(p.Record.Number()=="03-0022" && p.Record.Balance==40 && p.Job==3,"переход между импортированными персонажами");
        }
        Console.WriteLine($"OK • {checks} проверок переноса NextRP");
    }
}
