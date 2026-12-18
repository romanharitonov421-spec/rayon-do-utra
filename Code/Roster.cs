using System;
using System.Collections.Generic;
using System.Linq;

namespace Rayon;

// Durable state only. Steam IDs never leave the host.
public sealed partial class Archive
{
    public int Version { get; set; } = 8;
    public int NextSquad {get;set;}=1;
    public List<Squad> Squads {get;set;}=new();
    public ServiceBook Service { get; set; }
    public long Revision { get; set; }
    public int Next { get; set; } = 1;
    public Dictionary<string, Soldier> People { get; set; } = new();
    public int[] Lines { get; set; } = new int[3];
    public int[] Stock { get; set; } = [3,3];
    public string Previous { get; set; } = "";
    public List<string> Log { get; set; } = new();
    public double ShiftTime { get; set; }
    public List<string> Officers { get; set; } = new();
    public List<string> Issues { get; set; } = new();

    public bool Valid()
    {
        if (Service?.Valid()==false || Next<1 || Next==int.MaxValue || Revision<0 || !double.IsFinite(ShiftTime) || ShiftTime<0 || Version!=8 || Lines?.Length!=3 || Stock?.Length!=2 || People==null || Log==null ||
            Officers==null || Issues==null || Lines.Any(n=>n is < -1 or >1) || Stock.Any(n=>n is <0 or >6)) return false;
        return OrdersValid() && CharactersValid() && Squad.Valid(this);
    }
}

public sealed partial class Soldier
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int Face { get; set; }
    public int Flights { get; set; }
    public int Jobs { get; set; }
    public int Routes { get; set; }
    public int Grade { get; set; } = 4;
    public int Retry { get; set; }
    public int Job { get; set; }
    public int[] Practice { get; set; } = new int[7];
    public int[] Skill { get; set; } = new int[7];
    public int ShipRound { get; set; }
    public int Balance { get; set; }
    public long LedgerVersion { get; set; }
    public int Spent { get; set; }
    public long Day { get; set; }
    public long LastBonus { get; set; }
    public double Seconds { get; set; }
    public List<string> Ledger { get; set; } = new();
    public List<int> Owned { get; set; } = new();
    public int Suit { get; set; }
    public int Badge { get; set; }
    public int Light { get; set; }
    public bool Bunk { get; set; }
    // Defaults preserve the 0.8 archive schema and old Steam profiles.
    public int Primary { get; set; }
    public int Rig { get; set; }
    public List<int> Grants { get; set; } = new();
    public Outfit Look { get; set; }
    public Mods Attachments { get; set; }
    public int Iskra { get; set; }
    public int Defenses { get; set; }
    public string LastDefense { get; set; } = "";
    public Uniform Uniform()=>new(Look,Face,Suit,Badge,Rig);
    public int Rank() => Math.Min(Grade, Math.Max(PriorRank,Rules.Requirements.Count(n=>Flights>=n)));
    public int Xp() => (int)Math.Min(int.MaxValue,PriorXp+Jobs*25L+((Routes&1)+(Routes>>1))*50);
    public int Salary() => Rules.Wages[Rank()]+Rules.Bonuses[Skill[Job]];
    public bool Review() => Rank() is >=4 and <7 && Flights>=Rules.Requirements[Rank()] && Flights>=Retry;
    public string Tag() => $"{Number()}  {Name}";
    public bool Valid() => Batch is >=0 and <=9999 && Serial>=0 && PriorRank is >=0 and <=7 && PriorRank<=Grade &&
        PriorXp>=0 && Spent is >=0 and <=300 && Origin!=null && Origin.Length<=80 && ServiceValid() && ServiceBook.ValidJobs(Grants) && Look.Valid() && Decor.Valid() && (Attachments & ~Mods.All)==0 &&
        Iskra is >=0 and <=7 && Primary is >=0 and <=2 && Rig is >=0 and <=2 && Defenses>=0 && LastDefense!=null && Id>0 && Grade is >=4 and <=7 && Face is >=1 and <=4 && Job is >=0 and <=6 &&
        ShipRound is >=0 and <=3 && Routes is >=0 and <=3 && Flights>=0 && Jobs>=0 && Light is >=0 and <=2 && double.IsFinite(Seconds) && Seconds>=0 && Skill?.Length==7 && Practice?.Length==7 && Skill.All(n=>n is >=0 and <=3) && Balance>=0 &&
        Suit is >=0 and <=2 && Badge is 0 or 3 or 4 or 5 && Ledger!=null && Owned!=null && !string.IsNullOrWhiteSpace(Name);
    public void Post(int amount,string memo,long utc)
    {
        Balance=checked(Balance+amount);
        Ledger.Insert(0,$"{DateTimeOffset.FromUnixTimeSeconds(utc):dd.MM HH:mm}   {amount:+#;-#;0}   {memo}");
        if (Ledger.Count>16) Ledger.RemoveRange(16,Ledger.Count-16);
    }
}

public sealed class Player
{
    public string Account;
    public Soldier Record;
    public bool Admin, Quartermaster, Leader;
    public string Unit="Основной", Notice="";
    public int Profile, Room, Tool, Target, Hits;
    public double ScanUntil;
    public double Active, InputAt, NextUse, Trip, RangeUntil, RangeNext;
    public bool Prepared, ToField, Held, Sprint;
    public float Forward, Strafe, Yaw;
    public Express Pod;
    public Point3 Feet;
    public P Pos=new(420,170);
    public Quiz Test;
    public Fighter Body;
    public int Id => Record?.Id??0;
    internal Rules Server;
    public int Job => Record?.Job??0;
    public bool Trained(int job)=>job>0 && job<Rules.Jobs.Length && Record!=null &&
        (Job==job || Record.Certified(job) && Server.CanChoose(Record,job));
    public string Tag => Record?.Tag()??"Новобранец";
    public readonly int[] Radios=new int[3];
    public readonly List<string> Messages=new();
    public double NextRadio;
    public void Tell(string message) => Notice=message;
    public void Listen(string message)
    {
        Messages.Insert(0,message);
        if(Messages.Count>4)Messages.RemoveAt(4);
        Tell(message);
    }
}

public sealed class Requisition
{
    public int Id, Owner, Line;
    public string Unit;
    public int ApprovedBy;
    public double Until;
}

public sealed partial class Rules
{
    public static readonly string[] Ranks = ["", "Кадет","Рядовой","Капрал","Сержант","Старшина","Лейтенант","Капитан"];
    public static readonly int[] Requirements = [0,1,3,6,10,15,21];
    public static readonly int[] Wages = [0,60,75,90,110,130,155,180];
    public static readonly int[] Bonuses = [0,10,20,35];
    public static readonly string[] Items = ["Стандарт","Городская форма","Форма медика","Полярная звезда","Янтарный рассвет","Туманность"];
    public static readonly int[] Prices = [0,120,240,60,100,150];
    public static readonly string[] Reasons = ["Инициатива","Помощь взводу","Наставничество"];
    public Archive Data { get; }
    public readonly Dictionary<string,Player> Online=new();
    public readonly List<Requisition> Requests=new();
    public readonly Random Dice;
    public double Now { get; private set; }
    public long Utc { get; private set; }
    public bool Dirty { get; set; }
    int ticket;
    public Rules(Archive data, long utc, int seed=17)
    {
        if (!data.Valid()) throw new ArgumentException("Недопустимое сохранение");
        Data=data; Utc=utc; Dice=new Random(seed);
        StartService();
    }
    public bool Officer(Player p) => p.Admin || Data.Officers.Contains(p.Account);
    public Player Find(int id) => id>0 ? Online.Values.FirstOrDefault(x=>x.Id==id) : null;
    public IEnumerable<Player> Crew => Online.Values.Where(x=>x.Id>0);
    public Transit TravelDeck { get; init; }
    public Player Join(string account,bool admin=false)
    {
        if (Online.TryGetValue(account,out var known)) return known;
        var p=new Player {Account=account, Admin=admin, Server=this};
        if (Data.People.TryGetValue(account,out var person))
        {
            p.Record=person;
            if (person.Bunk) Enter(p,7);
        }
        TravelDeck?.Spawn(p);
        Online.Add(account,p);
        return p;
    }
    void LeaveUnit(Player p)
    {
        Requests.RemoveAll(r=>r.Owner==p.Id);
        if (p.Leader)
        {
            var next=Crew.FirstOrDefault(q=>q!=p && q.Unit==p.Unit);
            if (next!=null) next.Leader=true;
        }
        p.Unit="Основной"; p.Profile=0; p.Leader=false;
    }
    public void Leave(Player p)
    {
        ReturnToStation(p); LeaveUnit(p); Drop(p); Online.Remove(p.Account);
        if (!Crew.Any()) { Duty=null; Flight=null; Field=null; NextJob=0; }
        Dirty=true;
    }
    public void Announce(string msg)
    {
        Data.Log.Insert(0,$"{DateTimeOffset.FromUnixTimeSeconds(Utc):HH:mm}  {msg}");
        if (Data.Log.Count>12) Data.Log.RemoveAt(Data.Log.Count-1);
        Dirty=true;
    }
    internal static bool NameOk(string s) => s.Length is >=3 and <=18 && !s.StartsWith('-') && !s.EndsWith('-') &&
        !s.Contains("--") && s.Any(char.IsLetter) && s.All(c=>c=='-'||char.IsAsciiLetterOrDigit(c)||c is >= 'А' and <= 'я' or 'Ё' or 'ё');

    public string Register(Player p,string name,int face)
    {
        if (p.Id>0 || face<1 || face>4 || !NameOk(name)) return "Позывной — 3–18 букв и цифр, допустим дефис.";
        p.Record=NewRecord(name,face);
        Data.People.Add(p.Account,p.Record);
        Announce(p.Tag+" заступает на службу");
        return p.Tag;
    }

    public string Platoon(Player p,string action,string name,int profile)
    {
        if (Flight!=null) return "Смена взвода после вылета";
        name=name.Trim().ToUpperInvariant();
        if (action=="leave") { LeaveUnit(p); return p.Unit; }
        if (name.Length is <1 or >10 || !name.All(char.IsAsciiLetterOrDigit)) return "Позывной взвода — 1–10 латинских букв или цифр";
        var member=Crew.FirstOrDefault(x=>x.Unit==name);
        if (action=="create" && member==null && profile is 1 or 2)
        {
            LeaveUnit(p); p.Unit=name; p.Profile=profile; p.Leader=true;
        }
        else if (action=="join" && member!=null && p.Unit!=name)
        {
            LeaveUnit(p); p.Unit=name; p.Profile=member.Profile;
        }
        else return "Проверьте название взвода";
        return "Взвод "+p.Unit;
    }
    public string Personnel(Player p,string action,int target,int expected)
    {
        var t=Find(target);
        if (!Officer(p) || t==null) return "Требуются полномочия командования";
        if (action=="appoint")
        {
            bool on=!t.Quartermaster;
            foreach(var q in Crew) q.Quartermaster=false;
            t.Quartermaster=on;
            return on?"Квартирмейстер — "+t.Tag:"Смена завершена";
        }
        var s=t.Record;
        if (p==t || !s.Review() || s.Grade!=expected || action is not ("promote" or "defer")) return "Аттестация недоступна";
        if(action=="promote") {s.Grade++;s.Retry=0;} else s.Retry=s.Flights+1;
        var outcome=action=="promote"?Ranks[s.Rank()]:"Повтор после следующего вылета";
        Announce(t.Tag+" · "+outcome); t.Tell(outcome);
        return outcome;
    }
    public string Money(Player p,string action,int id,int amount,int reason,long revision)
    {
        var s=p.Record;
        if (revision!=s.LedgerVersion) return "Обновите выписку";
        if (action is "buy" or "wear")
        {
            if(Data.Order(s.Formation).Code.Restricts(DressCode.Store))return "Устав ограничивает гардероб. Кредиты не списаны";
            if(id<1 || id>=Items.Length) return "Нет такого предмета";
            if(action=="buy")
            {
                if(s.Owned.Contains(id)||s.Balance<Prices[id]) return "Проверьте баланс и гардероб";
                s.Post(-Prices[id],Items[id],Utc); s.Owned.Add(id); s.LedgerVersion++;
            }
            else if(!s.Owned.Contains(id)) return "Предмет не куплен";
            if(id<=2) s.Suit=s.Suit==id?0:id; else s.Badge=s.Badge==id?0:id;
            Dirty=true; return "Гардероб обновлён";
        }
        var t=Find(id);
        if(t==null || t==p || amount is <1 or >10000 || t.Record.Balance>int.MaxValue-amount) return "Неверный получатель или сумма";
        if(action=="bonus")
        {
            if(!Officer(p)||amount is not (25 or 50 or 100)||reason<0||reason>=Reasons.Length) return "Премия недоступна";
            if(s.Day!=Utc/86400){s.Day=Utc/86400;s.Spent=0;}
            if(UsedBonus(p)+amount>300 || Utc-Data.Profiles(t.Account).Max(x=>x.LastBonus)<900) return "Превышен лимит премий";
            s.Spent+=amount; t.Record.LastBonus=Utc;
            t.Record.Post(amount,Reasons[reason]+" · "+p.Tag,Utc);
        }
        else if(action=="send" && s.Balance>=amount)
        {
            s.Post(-amount,"Кому "+t.Tag,Utc); t.Record.Post(amount,"От "+p.Tag,Utc);
        }
        else return "Недостаточно средств";
        s.LedgerVersion++; Dirty=true; t.Tell($"+{amount} кр. от {p.Tag}");
        return $"Выплачено {amount} кр. • {t.Tag}";
    }

    void Pay(Player p,double dt)
    {
        if(p.Active<=Now) return;
        var s=p.Record;
        s.Seconds+=dt;
        if(s.Seconds<900) return;
        s.Seconds-=900;
        s.Post(s.Salary(),"Оклад · "+Ranks[s.Rank()]+" · "+Jobs[p.Job],Utc);
        p.Tell($"+{s.Salary()} кр. • Оклад"); Dirty=true;
    }

    void Reward(Dictionary<int,int> participants,string key,int route=0)
    {
        SquadReward(participants,key,route);
        int count=participants.Keys.Count(id=>Find(id)!=null);
        foreach(var pair in participants)
        {
            var p=Find(pair.Key);
            if(p==null) continue;
            var s=p.Record;
            s.Flights++;
            bool both=route!=0 && s.Routes!=3 && (s.Routes|route)==3;
            if(route==0) s.Jobs++; else s.Routes|=route;
            s.Post(route==0?40:30,key,Utc);
            int job=pair.Value;
            if(job>0 && (key=="Рейс 17" || job switch {
                1=>key is "escort" or "repair",2=>key=="rescue",3=>key is "relay" or "survey",
                4=>key=="supply"||route==2,5=>route!=0,6=>count>=2,_=>false})) Earn(p,job,2);
            p.Tell($"Зачёт • {Ranks[s.Rank()]} • +{(route==0?40:30)} кр."+(both?Decorations.Unlocked(3):""));
        }
        Dirty=true;
    }
}
