using System;
using System.Collections.Generic;
using System.Linq;

namespace Rayon;

public sealed partial class Archive
{
    public const int MaxCharacters=12;
    public Dictionary<string,List<Soldier>> Reserves {get;set;}=new();
    public Dictionary<string,int> Slots {get;set;}=new();
    public int Capacity(string account)=>Slots.TryGetValue(account,out int n)?n:1;
    public IEnumerable<Soldier> AllSoldiers()=>People.Values.Concat(Reserves.Values.SelectMany(x=>x));
    public IEnumerable<Soldier> Profiles(string account)
    {
        if(People.TryGetValue(account,out var current))yield return current;
        if(Reserves.TryGetValue(account,out var rest))
            foreach(var s in rest)yield return s;
    }
    bool CharactersValid()
    {
        if(Reserves==null||Slots==null||
            Slots.Any(x=>!People.ContainsKey(x.Key)||x.Value is <1 or >MaxCharacters)||
            Reserves.Any(x=>!People.ContainsKey(x.Key)||x.Value==null||x.Value.Count>=Capacity(x.Key)))return false;
        var ids=new HashSet<int>();
        var numbers=new HashSet<string>();
        return AllSoldiers().All(s=>s!=null && s.Valid() && ids.Add(s.Id) &&
            numbers.Add(s.Number()) && Next>s.Id);
    }
}

public sealed partial class Soldier
{
    public int Batch {get;set;}
    public int Serial {get;set;}
    public int PriorRank {get;set;}
    public int PriorXp {get;set;}
    public string Origin {get;set;}="";
    public string Number()=>Batch==0?$"RG-{Id:0000}":$"{Batch:00}-{(Serial==0?Id:Serial):0000}";
}

public sealed partial class Rules
{
    public int UsedBonus(Player p)=>Data.Profiles(p.Account).Where(x=>x.Day==Utc/86400).Sum(x=>x.Spent);
    public Soldier Resolve(string number)
    {
        number=number.Trim().ToUpperInvariant();
        if(number.Contains('-'))return Data.AllSoldiers().FirstOrDefault(s=>s.Number()==number);
        return int.TryParse(number,out int id)?ByNumber(id):null;
    }
    Soldier NewRecord(string name,int face)
    {
        var date=DateTimeOffset.FromUnixTimeSeconds(Utc);
        int batch=Math.Max(1,(date.Year-2026)*12+date.Month-7+1);
        var s=new Soldier {Id=Data.Next++,Name=name,Face=face,Batch=batch};
        // Imported personnel can have an RP serial independent of their internal id.
        while(Data.AllSoldiers().Any(other=>other.Number()==s.Number()))s.Id=Data.Next++;
        return s;
    }
    bool CanChange(Player p)=>p.Pod==null && p.Body==null && p.Tool==0 && p.Test==null && p.Room==0 &&
        !Carrying(p) && p.Trip==0 && Flight?.Solo!=p.Id && Flight?.Team.ContainsKey(p.Id)!=true &&
        Field?.Team.ContainsKey(p.Id)!=true && Duty?.Team.ContainsKey(p.Id)!=true;

    string Characters(Player p,string op,int id,int value,string input)
    {
        if(op=="slots")
        {
            var target=Find(id);
            if(!Officer(p)||target==null||value<1||value>Archive.MaxCharacters||
                !p.Admin&&p==target||value<Data.Profiles(target.Account).Count())return "Нельзя изменить число мест";
            Data.Slots[target.Account]=value;
            Dirty=true;
            target.Tell("Доступно личных дел • "+value);
            return "Лимит профилей • "+value;
        }
        if(!CanChange(p))return "Выйдите в галерею и завершите работу";
        string name=input.Trim();
        if(op=="rename")
        {
            if(!NameOk(name))return "Нужно 3–18 букв и цифр. Можно использовать дефис";
            p.Record.Name=name;
            Dirty=true;
            return p.Tag;
        }
        if(op=="newchar")
        {
            if(!NameOk(name)||value is <1 or >4)return "Проверьте позывной и внешность";
            if(Data.Profiles(p.Account).Count()>=Data.Capacity(p.Account))return "Нет свободного места";
            if(!Data.Reserves.TryGetValue(p.Account,out var reserve))Data.Reserves[p.Account]=reserve=new();
            var fresh=NewRecord(name,value);
            reserve.Add(fresh);
            Dirty=true;
            return "Создано дело • "+fresh.Tag();
        }
        if(!Data.Reserves.TryGetValue(p.Account,out var list))return "Резерв пуст";
        int pos=list.FindIndex(x=>x.Id==id);
        if(pos<0)return "Чужое или недоступное дело";
        LeaveUnit(p);
        StopInput(p);
        p.Quartermaster=p.Prepared=false;
        Array.Clear(p.Radios);
        p.Messages.Clear();
        p.Target=p.Hits=0;
        p.Active=Now;
        p.RangeUntil=p.RangeNext=0;
        if(TravelDeck==null)p.Pos=new(420,170);
        var prior=p.Record;
        p.Record=Data.People[p.Account]=list[pos];
        list[pos]=prior;
        if(TravelDeck==null && p.Record.Bunk)Enter(p,7);
        Dirty=true;
        return p.Tag;
    }
}

public sealed partial class Terminal
{
    void CharacterPage()
    {
        var s=p.Record;
        var data=game.Data;
        int n=data.Profiles(p.Account).Count(),limit=data.Capacity(p.Account);
        Page.Title="Личные дела   /   "+n+" из "+limit;
        Line("На службе • "+s.Tag());
        if(s.Origin.Length>0)Line("Служба до перевода • "+s.Origin);
        Line("У каждого дела свои допуски, деньги и снаряжение. Смена у дока или в галерее.");
        Page.Input="Позывной • 3–18 букв и цифр";
        foreach(var q in data.Profiles(p.Account).Where(x=>x!=s))
            Button("Выбрать   /   "+q.Tag(),_=>{
                Confirm("Перейти на "+q.Tag()+"?",()=>game.Act(p,"selectchar",q.Id));
                return null;
            });
        Button("Сменить позывной",v=>{
            Confirm("Новый позывной • "+v,()=>game.Act(p,"rename",value:v));return null;
        });
        if(n<limit)
            foreach(int i in Enumerable.Range(1,4))
                Button("Создать в резерве   /   внешность 0"+i,v=>{
                    Confirm("Создать личное дело • "+v+"?",()=>game.Act(p,"newchar",0,i,value:v));
                    return null;
                });
        Go("На службу","profile");
    }
}
