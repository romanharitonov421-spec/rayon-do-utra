using System;
using System.Collections.Generic;
using System.Linq;

namespace Rayon;

// The first volunteer leads until handing over or leaving. IDs here are issued
// service numbers, never platform account IDs. Temporary flight teams are independent.
public sealed class Squad
{
    public int Id {get;set;}
    public string Name {get;set;}
    public int Color {get;set;}
    public int Mark {get;set;}
    public int Level {get;set;}
    public int Operations {get;set;}
    public int Flame {get;set;}
    public List<int> Members {get;set;}=new();
    public List<int> Applicants {get;set;}=new();
    public static readonly string[] Titles=["Заявка","Ячейка","Отряд","Усиленный отряд","Боевая группа","Почётное пламя"];
    public static readonly string[] Marks=["Полоса","Развилка","Три луча"];
    public string Emblem()=>Outfit.Parts[4][Color]+" • "+Marks[Mark];
    public void Advance()
    {
        if(Level==1 && Members.Count>=5 && Operations>=3)Level=2;
        if(Level==2 && Members.Count>=6 && Operations>=10 && Flame>=300)Level=3;
        if(Level==3 && Members.Count>=8 && Operations>=25 && Flame>=800)Level=4;
    }
    public static bool Valid(Archive data)
    {
        if(data.Squads==null || data.NextSquad<1)return false;
        if(data.Squads.Count==0)return true;
        var graduates=new Dictionary<int,string>();
        foreach(string account in data.People.Keys)
            foreach(var s in data.Profiles(account))
                if(s.Iskra==7)graduates.Add(s.Id,account);
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var ids=new HashSet<int>();
        foreach(var team in data.Squads)
        {
            if(team==null || team.Id<=0 || team.Id>=data.NextSquad || !ids.Add(team.Id) ||
                team.Name==null || !Rules.NameOk(team.Name) || !names.Add(team.Name) ||
                team.Level is <0 or >5 || team.Color<0 || team.Color>=Outfit.Colors.Length ||
                team.Mark<0 || team.Mark>=Marks.Length || team.Flame<0 || team.Operations<0 ||
                team.Members==null || team.Members.Count==0 || team.Applicants==null)return false;
            var uniqueAccounts=new HashSet<string>();
            foreach(int id in team.Members.Concat(team.Applicants))
                if(!graduates.Remove(id,out var account)||!uniqueAccounts.Add(account))return false;
        }
        return true;
    }
}

public sealed partial class Rules
{
    public Squad SquadOf(int id)=>Data.Squads.FirstOrDefault(x=>x.Members.Contains(id));
    public Uniform UniformFor(Soldier s)
    {
        var gear=s.Uniform();
        var team=SquadOf(s.Id);
        return team?.Level>0?gear with {Stripe=team.Color,Mark=team.Mark}:gear;
    }
    public Soldier ByNumber(int id)=>Data.AllSoldiers().FirstOrDefault(s=>s.Id==id);

    string Registry(Player p,string op,int id,int member,string text)
    {
        var team=Data.Squads.FirstOrDefault(x=>x.Id==id);
        if(op is "found" or "apply")
        {
            if(p.Record.Iskra!=7)return "Сначала пройдите курс «Искра» в тире";
            if(SquadOf(p.Id)!=null || Data.Squads.Any(t=>t.Applicants.Contains(p.Id)))
                return "Вы уже состоите в отряде или подали заявку";
            if(op=="found")
            {
                string name=text.Trim();
                if(!NameOk(name)||Data.Squads.Any(t=>t.Name.Equals(name,StringComparison.OrdinalIgnoreCase))||
                    name.Equals("Феникс",StringComparison.OrdinalIgnoreCase)||Data.NextSquad==int.MaxValue)
                    return "Нужно уникальное название из 3–18 букв и цифр. Можно использовать дефис";
                Data.Squads.Add(new(){Id=Data.NextSquad++,Name=name,Members=[p.Id],Color=p.Record.Look.Paint});
                Dirty=true;
                return "Заявка создана • примите ещё двух бойцов";
            }
            if(team==null)return "Заявка недоступна";
            if(Data.Profiles(p.Account).Any(s=>team.Members.Contains(s.Id)||team.Applicants.Contains(s.Id)))
                return "В одном отряде допускается один персонаж с каждого аккаунта";
            team.Applicants.Add(p.Id);
            Find(team.Members[0])?.Tell("Запрос на вступление • "+p.Tag);
            Dirty=true;
            return "Запрос отправлен командиру";
        }
        if(team==null)return "Обновите реестр";
        int lead=team.Members[0];
        switch(op)
        {
            case "cancelapply":
                if(!team.Applicants.Remove(p.Id))return "Запрос не найден";
                break;
            case "resign":
                if(!team.Members.Remove(p.Id))return "Вы не в этом отряде";
                foreach(var c in Channels.Where(x=>x.Unit==id).ToArray())
                {
                    if(c.Owner==p.Id)RemoveRadio(c);
                    else for(int i=0;i<3;i++)if(p.Radios[i]==c.Id)p.Radios[i]=0;
                }
                p.Messages.Clear();
                if(team.Members.Count==0)Data.Squads.Remove(team);
                else if(lead==p.Id)Find(team.Members[0])?.Tell("Вы приняли командование • "+team.Name);
                break;
            case "accept":case "decline":
                if(lead!=p.Id || !team.Applicants.Remove(member))return "Запрос недоступен";
                if(op=="accept")
                {
                    team.Members.Add(member);
                    team.Advance();
                }
                Find(member)?.Tell(team.Name+(op=="accept"?" • вы в отряде":" • запрос отклонён"));
                break;
            case "transfer":
                if(lead!=p.Id || member==lead || !team.Members.Remove(member))return "Выберите другого бойца отряда";
                team.Members.Insert(0,member);
                Find(member)?.Tell("Вы приняли командование • "+team.Name);
                break;
            case "insignia":case "stripe":
                if(lead!=p.Id || team.Level!=0)return "Изменения доступны командиру до регистрации";
                if(op=="insignia")team.Mark=(team.Mark+1)%Squad.Marks.Length;
                else team.Color=(team.Color+1)%Outfit.Colors.Length;
                break;
            case "ratify":case "honour":
                if(!Officer(p)||!p.Admin && Data.Profiles(p.Account).Any(s=>team.Members.Contains(s.Id)))return "Нужен независимый офицер";
                if(op=="ratify" && team.Level==0 && team.Members.Count>=3)
                {
                    team.Level=1;
                    Announce("Зарегистрирован отряд «"+team.Name+"»");
                }
                else if(op=="honour" && team.Level==4)
                {
                    team.Level=5;
                    Announce("Почётное пламя • "+team.Name);
                }
                else return "Проверьте состав и уровень отряда";
                break;
            default:return "Нет такого действия";
        }
        Dirty=true;
        return "Реестр обновлён • "+team.Name;
    }
    void SquadReward(Dictionary<int,int> participants,string key,int route)
    {
        foreach(var team in Data.Squads)
        {
            if(team.Level==0 || team.Members.Count(id=>participants.ContainsKey(id)&&Find(id)!=null)<2)continue;
            int points=key==Defense.Title?60:route!=0||key=="Рейс 17"?40:30;
            team.Operations++;
            team.Flame+=points;
            team.Advance();
            Announce($"«{team.Name}» • +{points} Пламени • {Squad.Titles[team.Level]}");
        }
    }
}
