using System;
using System.Linq;
using System.Collections.Generic;

namespace Rayon;

public sealed class Operation
{
    public string Key;
    public int Line, Step, Side;
    public P[] Sites;
    public bool[] Done;
    public int[] Carrier;
    public double End, Resume;
    public float Scan;
    public P Drone;
    public Dictionary<int,int> Team=new();
    public P Home()=>new(-820,Side*680);
    public int Count()=>Done.Count(v=>v);
}

public sealed partial class Rules
{
    public static readonly string[] Names=["Энергия","Связь","Разведка"];
    public static readonly string[] Resources=["Энергоячейки","Запчасти"];
    public static readonly string[] Tiers=["авария","норма","резерв"];
    static readonly string[] Keys=["escort","relay","rescue"];
    public static readonly Dictionary<string,string> Titles=new(){
        ["escort"]="Тихий ход",["relay"]="Помехи в эфире",["rescue"]="Потерянный сигнал",
        ["supply"]="Срочная поставка",["repair"]="Ручной запуск",["survey"]="Обзор сектора"
    };
    public Operation Duty;
    public double NextJob,Aux;
    public int Order=-1;
    public bool Blackout => Aux<=Now && (Data.Lines[0]<0 || Data.Stock[0]==0);
    public int Travel => Aux>Now?9-3*Math.Max(0,Data.Lines[0]):9-3*Data.Lines[0]+(Data.Stock[0]==0?3:0);
    public int Delay => 45-15*Data.Lines[1];
    public int Distract => 20+10*Data.Lines[2]-(Data.Stock[1]==0?5:0);
    public int Cost(string key)=>key switch{"supply"=>-1,"repair" or "rescue"=>1,_=>0};
    public int Reserved(int stock)=>Duty!=null && Cost(Duty.Key)==stock?1:0;
    void Stock(int k,int n)=>Data.Stock[k]=Math.Clamp(Data.Stock[k]+n,0,6);
    void Line(int k,int n)=>Data.Lines[k]=Math.Clamp(Data.Lines[k]+n,-1,1);

    public string Supply(Player p,string verb,int id)
    {
        var r=Requests.FirstOrDefault(x=>x.Id==id);
        if(verb=="ask")
        {
            if(id<0||id>2||(!p.Leader&&p.Unit!="Основной")||Requests.Any(x=>x.Unit==p.Unit))return "Одна заявка от командира взвода";
            if(Data.Lines[id]!=0)return "Запрашивать резерв можно только в норме";
            Requests.Add(new(){Id=++ticket,Owner=p.Id,Unit=p.Unit,Line=id,Until=Now+300});
            return "Заявка принята на 5 минут";
        }
        if(r==null || r.Until<=Now)return "Заявка закрыта";
        if(verb=="withdraw" && r.Owner==p.Id){Requests.Remove(r);return "Отозвана";}
        if(r.Owner==p.Id||(!Officer(p)&&!p.Quartermaster))return "Нет полномочий";
        if(verb=="approve" && r.ApprovedBy==0)r.ApprovedBy=p.Id;
        else if(verb=="reject")Requests.Remove(r);
        else return "Проверьте статус";
        Find(r.Owner)?.Tell(verb=="approve"?"Заявка одобрена. Заберите у склада":"Заявка отклонена");
        return "Решение записано";
    }

    public string Issue(Player p)
    {
        var r=Requests.FirstOrDefault(x=>x.Owner==p.Id && x.Unit==p.Unit && x.Until>Now);
        if(r==null)return "@supply";
        if(r.ApprovedBy==0 && Crew.Skip(1).Any())return "Ожидайте решения";
        int k=r.Line==2?1:0;
        if(Data.Lines[r.Line]!=0||Data.Stock[k]<=Reserved(k))return "Система не в норме или запас зарезервирован";
        Requests.Remove(r); Stock(k,-1);Line(r.Line,1);
        Data.Issues.Insert(0,$"{p.Tag} · {r.Unit} · {Names[r.Line]} · {(r.ApprovedBy==0?"терминал":"RG-"+r.ApprovedBy)}");
        if(Data.Issues.Count>5)Data.Issues.RemoveAt(5);
        Announce("Резерв · "+Names[r.Line]);return "Выдано";
    }

    public (string key,int line) ChooseDuty()
    {
        if(Data.Stock.Contains(0))return ("supply",0);
        int min=Data.Lines.Min();
        var ids=Enumerable.Range(0,3).Where(i=>Data.Lines[i]==min).OrderBy(i=>Dice.Next()).ToList();
        int focus=ids.FirstOrDefault(i=>Keys[i]!=Data.Previous,ids[0]);
        if(min<0)return (Data.Previous=="repair"?Keys[focus]:"repair",focus);
        if(Order>=0 && Keys[Order]!=Data.Previous){int i=Order;Order=-1;return (Keys[i],i);}
        if(min==1 && Data.Previous!="survey")return ("survey",2);
        if(Keys[focus]==Data.Previous)focus=(focus+Dice.Next(1,3))%3;
        return (Keys[focus],focus);
    }

    void StartJob()
    {
        var (key,line)=ChooseDuty();
        int count=Math.Min(5,OnBase.Count()+2);
        var d=new Operation{Key=key,Line=line,Side=Dice.Next(2)*2-1,Sites=new P[count],Done=new bool[count],Carrier=new int[count]};
        d.End=Now+(key switch{"repair"=>90,"supply" or "escort"=>150,"rescue"=>135,_=>120});
        for(int i=0;i<count;i++)d.Sites[i]=new(-820+1640*(i+1)/count,d.Side*(i%2==0?1100:680));
        d.Drone=d.Home();Duty=d;Announce("Дежурство · "+Titles[key]);
    }

    void FinishDuty(bool won)
    {
        var d=Duty; Duty=null;Data.Previous=d.Key;
        int k=Cost(d.Key);
        if(k>=0)Stock(k,-1);
        switch(d.Key)
        {
            case "supply": if(won){Stock(0,3);Stock(1,3);}break;
            case "repair":
                if(won)Line(d.Line,1);
                else {int i=Array.IndexOf(Data.Lines,1);if(i>=0)Line(i,-1);}
                break;
            case "survey": if(!won)Line(2,-1);break;
            default:Line(d.Line,won?1:-1);break;
        }
        if(won) Reward(d.Team,d.Key);
        NextJob=Now+Delay;
        Announce(Titles[d.Key]+(won?" • выполнено":" • время вышло"));
    }

    void DutyTick(float dt)
    {
        if(Duty==null)
        {
            if(NextJob==0)NextJob=Now+20;
            if(Now>=NextJob)StartJob();
            return;
        }
        var d=Duty;
        if(Now>=d.End){FinishDuty(false);return;}
        int i=Array.FindIndex(d.Done,x=>!x);
        if(i<0){FinishDuty(true);return;}
        if(d.Key=="relay" && Now>=d.Resume)
        {
            int j=Array.IndexOf(d.Done,true);
            if(j>=0)
            {
                d.Drone=d.Drone.Towards(d.Sites[j],68*dt);
                if(d.Drone.Distance(d.Sites[j])<3){d.Done[j]=false;d.Resume=Now+2;}
            }
        }
        if(d.Key is "escort" or "survey")
        {
            bool survey=d.Key=="survey";
            P spot=survey?d.Sites[i]:d.Drone;
            bool staffed=false;
            foreach(var p in Crew)
                if(p.Pos.Distance(spot)<(survey?140:200))
                {
                    staffed=true;
                    if(survey || d.Drone.Distance(d.Sites[i])>1) d.Team.TryAdd(p.Id,p.Job);
                }
            if(!staffed)return;
            if(!survey)d.Drone=d.Drone.Towards(d.Sites[i],105*dt);
            else if((d.Scan+=dt)>=8){d.Done[i]=true;d.Scan=0;if(d.Done.All(x=>x))FinishDuty(true);}
        }
    }

    IEnumerable<Port> DutyPorts()
    {
        var d=Duty;
        if(d==null) yield break;
        int i=Array.IndexOf(d.Done,false);
        if(i<0)yield break;
        if(d.Key=="repair")yield return new("node",d.Sites[i],"Аварийный пульт "+(i+1),i);
        if(d.Key=="survey")yield return new("beacon",d.Sites[i],$"Маяк • {(int)d.Scan}/8 с",i,"beacon");
        if(d.Key=="escort")yield return new("reboot",d.Drone,d.Drone.Distance(d.Sites[i])<2?"Перезапуск":"Сопровождайте",i,"drone");
        if(d.Key=="relay")
        {
            yield return new("jam",d.Drone,"Отвлечь помехи",0,"drone");
            for(int j=0;j<d.Done.Length;j++) if(!d.Done[j])yield return new("node",d.Sites[j],"Ретранслятор "+(j+1),j);
        }
        if(d.Key is "supply" or "rescue")
        {
            yield return new("deposit",d.Home(),"Пункт приёма");
            for(int j=0;j<d.Done.Length;j++)if(!d.Done[j]&&d.Carrier[j]==0)
                yield return new("collect",d.Sites[j],d.Key=="supply"?"Контейнер":"Разведчик",j,d.Key=="supply"?"crate":"drone");
        }
    }

    string UseDuty(Player p,Port port)
    {
        var d=Duty;
        if(d==null||Now>=d.End)return "Операция завершена";
        switch(port.Key)
        {
            case "jam":
                if(!d.Done.Contains(true)||Now<d.Resume)return "Дрон ещё не активен";
                d.Resume=Now+15; d.Drone=d.Home();break;
            case "collect":
                if(Carrying(p))return "Сначала освободите руки";
                d.Carrier[port.Id]=p.Id;return "Сдайте груз на пункте приёма";
            case "deposit":
                int i=Array.IndexOf(d.Carrier,p.Id);
                if(i<0)return "Вы ничего не несёте";
                d.Carrier[i]=0;d.Done[i]=true;break;
            case "reboot":if(d.Drone.Distance(d.Sites[port.Id])>=2)return "Идите рядом с дроном";
                d.Done[port.Id]=true;break;
            case "node":d.Done[port.Id]=true;break;
            default:return "Оставайтесь рядом";
        }
        d.Team.TryAdd(p.Id,p.Job);
        if(d.Done.All(x=>x)) FinishDuty(true);
        return "Действие принято";
    }
}
