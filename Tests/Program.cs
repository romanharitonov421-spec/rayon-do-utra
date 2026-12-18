using Rayon;
using System.Text.Json;

if(args.Length==1&&args[0]=="--loopback"){Loopback.Run();return;}

const long utc=1800000000;
int count=0;
void Check(bool ok,string name)
{
    if(!ok)throw new Exception(name);
    count++;
}
Rules New()=>new(new Archive(),utc){OnShip=args.Contains("--ship")};
Player Add(Rules g,string name="Роман",bool admin=false)
{
    var p=g.Join(name,admin);g.Act(p,"register",1,value:name);Check(p.Id>0,"регистрация");return p;
}
void Run(Rules g,int ticks)
{
    for(int i=0;i<ticks;i++)g.Tick(.1f,utc+i/10);
}
string Use(Rules g,Player p,string key,bool alt=false,int id=-1)
{
    var point=Station.Ports.Concat(g.Outdoor()).First(t=>t.Key==key&&(id<0||t.Id==id));
    p.Pos=point.At;p.Yaw=0;return g.Use(p,alt);
}
foreach(int route in new[]{1,2})
{
    var g=New();var p=Add(g);
    Use(g,p,"launch",true);
    if(route==2)Use(g,p,"power");
    Use(g,p,"power",true);
    Run(g,600);
    Check(g.Flight==null&&p.Record.Routes==route&&p.Record.Balance==30,"Миро "+route);
    Check(g.Data.Stock[route-1]==6,"поставка");
}
{
    var g=New();var p=Add(g);var q=Add(g,"Антоха",true);
    Check(!g.Access(p,6)&&g.Access(q,6),"штаб");
    Use(g,p,"door",id:9);Check(p.Room==9&&!g.Access(q,9),"каюта");
    Use(g,p,"exit",id:9);Check(p.Room==0&&g.Access(q,9),"выход");
    g.Act(q,"appoint",p.Id);Check(g.Access(p,5),"квартирмейстер");
    Use(g,p,"door",id:5);g.Act(q,"appoint",p.Id);Run(g,1);Check(p.Room==0,"отзыв");
    g.Act(p,"ask",0);g.Act(p,"approve",1);Use(g,p,"store");Check(g.Data.Stock[0]==3,"самовыдача");
    g.Act(q,"approve",1);Use(g,p,"store");Use(g,p,"store");Check(g.Data.Stock[0]==2&&g.Data.Lines[0]==1,"склад");
    p.Record.Flights=22;Check(p.Record.Rank()==4,"сержант");
    g.Act(q,"defer",p.Id,4);g.Act(q,"promote",p.Id,4);Check(p.Record.Rank()==4,"отсрочка");
    p.Record.Flights++;g.Act(q,"promote",p.Id,4);g.Act(q,"promote",p.Id,4);Check(p.Record.Rank()==5,"аттестация");
    g.Act(q,"bonus",p.Id,100);g.Act(q,"bonus",p.Id,100,revision:1);Check(p.Record.Balance==100,"премия");
    var ui=new Terminal(g,p);ui.Show("bank");ui.Click(ui.Page.Token,0,"25");int token=ui.Page.Token;
    ui.Click(token,0,"");ui.Click(token,0,"");g.Act(p,"send",q.Id,25);
    Check(q.Record.Balance==25&&p.Record.Balance==75,"повтор перевода");
    g.Act(p,"buy",3,revision:1);g.Act(p,"buy",3,revision:2);
    Check(p.Record.Badge==3&&p.Record.Balance==15,"магазин");
    p.Record.Seconds=899.95;Run(g,2);Check(p.Record.Balance==145,"оклад");
    g.Leave(p);p=g.Join("Роман");Check(p.Record.Balance==145&&!p.Quartermaster,"возврат");
    var copy=JsonSerializer.Deserialize<Archive>(JsonSerializer.Serialize(g.Data));
    Check(copy.Valid()&&copy.People.Count==2,"сохранение");
    var json=JsonSerializer.Serialize(Frame.Capture(g,1));
    Check(!json.Contains("Balance")&&!json.Contains("Account")&&!json.Contains("Answer"),"личные данные");
    Check(JsonSerializer.Deserialize<Frame>(json).Crew[0].At==g.Crew.First().Pos,"снимок");
}
for(int j=1;j<=6;j++)
{
    var g=New();var p=Add(g);
    if(!g.CanChoose(p.Record,j))
    {
        var instructor=Add(g,"Инструктор",true);
        g.Act(instructor,"grant",j,p.Id);
        g.Leave(instructor);
    }
    g.Act(p,"job",j);
    for(int i=0;i<12;i++)
    {
        g.Act(p,"study");
        while(p.Test is Quiz t)
        {
            int num=t.Number;int answer=t.Answer;
            g.Act(p,"answer",num,answer);
            g.Act(p,"answer",num,answer);
        }
    }
    Check(p.Record.Skill[j]==3&&p.Record.Salary()==95,"мастер "+j);
    Use(g,p,"desk");
    var field=g.Field;
    switch(j)
    {
        case 1:while(field.Dial!=field.Required)Use(g,p,"post",id:1);Use(g,p,"post",true,1);break;
        case 2:
            Use(g,p,"post",id:2);
            for(int i=0;i<170;i++){g.InputState(p,0,0,0,false,true);if(i>45)p.Pos=p.Pos.Towards(Rules.Clinic,9);Run(g,1);}
            break;
        case 3:Use(g,p,"antenna",id:field.Site);break;
        case 4:
            Use(g,p,"post",id:4);
            for(int i=0;i<70;i++){p.Pos=field.Posts[3].Place;Run(g,1);}
            Use(g,p,"post",id:4);break;
        case 5:
            Use(g,p,"post",id:5);
            for(int i=0;i<75;i++){var d=(Rules.Pad-field.Ship).Unit();g.InputState(p,d.Y,d.X,0,false,false);Run(g,1);}
            break;
        case 6:Use(g,p,"desk");break;
    }
    Check(field.Posts[j-1].Ready,"пост "+j);
    Run(g,650);Check(g.Field==null&&p.Record.Jobs==1&&p.Record.Balance==40,"помощники "+j);
}
foreach(string key in Rules.Titles.Keys)
{
    var g=New();var p=Add(g);
    Run(g,202);var d=g.Duty;d.Key=key;
    for(int i=0;i<d.Sites.Length;i++)
    {
        switch(key)
        {
            case "survey":p.Pos=d.Sites[i];Run(g,82);break;
            case "escort":
                for(int n=0;n<120 && d.Drone.Distance(d.Sites[i])>=2;n++){p.Pos=d.Drone;Run(g,1);}
                Use(g,p,"reboot");break;
            case "supply":case "rescue":Use(g,p,"collect",id:i);Use(g,p,"deposit");break;
            default:Use(g,p,"node",id:i);break;
        }
    }
    Check(g.Duty==null&&p.Record.Balance==40,"дежурство "+key);
}
{
    var g=New();var p=Add(g);g.Data.Stock[1]=0;g.Data.Lines[0]=-1;
    Check(g.ChooseDuty().key=="supply","дефицит");
    g.Data.Stock[1]=1;Check(g.ChooseDuty().key=="repair","ремонт");
    Run(g,3000);Check(g.Shift==0,"утро");Run(g,3100);Check(g.Shift==1,"день");
    Check(p.Record.Balance==0,"нет выплат за бездействие");
}
if(args.Length>0)Check(JsonSerializer.Deserialize<Archive>(File.ReadAllText(args[0])).Valid(),"импорт");
Console.WriteLine($"OK • {count} проверок");

CombatChecks.Run();

PhoenixChecks.Run();

NextChecks.Run(args.Length>1?args[1]:null);

UniformChecks.Run();
CloneChecks.Run();
ShipChecks.Run();
WalkChecks.Run();
MapChecks.Run();
VisualChecks.Run();
