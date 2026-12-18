using System;
using System.Collections.Generic;

namespace Rayon;

// Preferences are per character. The host resolves them against current service,
// earned milestones and account entitlements every time it builds a visible uniform.
public readonly record struct Decorations(int Regalia,int Kit,int Trim,int Medal,int Finish)
{
    public static readonly string[] Titles=["По званию","Оснастка","Подразделение","Награды","Поддержка"];
    public static readonly string[][] Parts=[
        ["Только погоны","Наплечник","Полевая кама","Пелерина","Мантия капитана"],
        ["По должности","Без оснастки"],
        ["Нашивка","Перевязь","Кант шлема"],
        ["Без награды","Искра","Страж шлюза","Два пути","Мастер дела","Несокрушимый"],
        ["Без отделки","Гелиос","Аврора","Пульсар"]
    ];
    public static readonly string[] JobGear=[
        "Патронташ","Пояс механика","Медсумка","Дальномер","Подсумки","Шланг маски","Наручный пульт"
    ];
    public static readonly int[] Minimum=[0,4,5,6,7];
    public static readonly string[] Rewards=["","Курс «Искра»","1 победа в обороне","Оба маршрута","Мастер профессии","10 побед в обороне"];
    public static readonly string[] Finishes=["","Золотой лавр","Ледяные дуги","Лиловый гребень"];
    public static readonly string[] Skus=["","helios","aurora","pulsar"];
    public int Value(int slot)=>slot switch {0=>Regalia,1=>Kit,2=>Trim,3=>Medal,_=>Finish};
    public Decorations Change(int slot,int value)=>slot switch {
        0=>this with {Regalia=value},1=>this with {Kit=value},2=>this with {Trim=value},
        3=>this with {Medal=value},_=>this with {Finish=value}
    };
    public static bool Option(int slot,int value)=>slot>=0 && slot<Parts.Length && value>=0 && value<Parts[slot].Length;
    public bool Valid()
    {
        for(int i=0;i<Parts.Length;i++)if(!Option(i,Value(i)))return false;
        return true;
    }
    static (int progress,int goal) Milestone(Soldier s,int medal)
    {
        static int Steps(int bits)=>(bits&1)+((bits>>1)&1)+((bits>>2)&1);
        switch(medal)
        {
            case 1:return (Steps(s.Iskra),3);
            case 2:return (s.Defenses,1);
            case 3:return (Steps(s.Routes),2);
            case 4:
                int best=0;
                for(int i=1;i<s.Skill.Length;i++)best=Math.Max(best,s.Skill[i]);
                return (best,3);
            case 5:return (s.Defenses,10);
            default:return (0,0);
        }
    }
    public static bool Earned(Soldier s,int medal)
    {
        if(medal==0)return true;
        var (progress,goal)=Milestone(s,medal);
        return goal>0&&progress>=goal;
    }
    public static string Progress(Soldier s,int medal)
    {
        var (progress,goal)=Milestone(s,medal);
        return $"{Rewards[medal]}   •   {Math.Min(progress,goal)} / {goal}";
    }
    public static string Unlocked(int medal)=>"   •   Открыт знак «"+Parts[3][medal]+"»";
    public static string Detail(Soldier s,int slot,int value)
    {
        if(value==0)return slot==1?JobGear[s.Job]:Parts[slot][0];
        return slot switch {
            0=>"От звания «"+Rules.Ranks[Minimum[value]]+"»",
            1=>"Скрыть предмет профессии",
            2=>Formation.Get(s.Formation).Name,
            3=>Progress(s,value),
            _=>Finishes[value]
        };
    }
}

public sealed partial class Soldier
{
    public Decorations Decor {get;set;}
}

public sealed partial class Rules
{
    // Private, replaceable list from the host's data directory. It is not part
    // of the save, player commands, admin privileges or public snapshots.
    readonly Dictionary<string,int> finishes=new();
    public bool LoadSupporters(Dictionary<string,string[]> entries) => LoadSupporters(entries,
        key => key.Length==17 && ulong.TryParse(key,out var id) &&
            id>76561197960265728UL && id<=76561197960265728UL+uint.MaxValue);

    internal bool LoadSupporters(Dictionary<string,string[]> entries,Func<string,bool> validAccount)
    {
        finishes.Clear();
        if(entries==null)return false;
        foreach(var pair in entries)
        {
            if(!validAccount(pair.Key) ||
                pair.Value==null || pair.Value.Length==0 || pair.Value.Length>=Decorations.Skus.Length)
            {finishes.Clear();return false;}
            int mask=0;
            foreach(string sku in pair.Value)
            {
                int i=Array.IndexOf(Decorations.Skus,sku);
                if(i<=0 || (mask&(1<<i))!=0){finishes.Clear();return false;}
                mask|=1<<i;
            }
            finishes.Add(pair.Key,mask);
        }
        return true;
    }
    bool OwnsFinish(Soldier s,int value)=>Find(s.Id) is Player owner && owner.Record==s &&
        finishes.TryGetValue(owner.Account,out var mask) && (mask&(1<<value))!=0;

    // An empty reason is the single permission check used by equip and display.
    public string DecorationLock(Soldier s,int slot,int value,DressCode code)
    {
        if(!Decorations.Option(slot,value))return "Нет такой детали";
        if(value==0)return "";
        if(code.Restricts(slot))return "Устав • "+DressCode.Restricted[slot];
        if(slot==0&&s.Rank()<Decorations.Minimum[value])return "Недостаточно высокое звание";
        if(slot==3&&!Decorations.Earned(s,value))return "Знак ещё не получен";
        if(slot==4&&!OwnsFinish(s,value))return "Нужна подтверждённая поддержка";
        return "";
    }
    public Uniform UniformFor(Soldier s)=>DressFor(s,Data.Order(s.Formation).Code);
    public Uniform DressFor(Soldier s,DressCode code)
    {
        var decor=s.Decor;
        for(int i=0;i<Decorations.Parts.Length;i++)
            if(decor.Value(i)!=0 && DecorationLock(s,i,decor.Value(i),code).Length!=0)decor=decor.Change(i,0);
        bool store=!code.Restricts(DressCode.Store);
        var team=code.Restricts(DressCode.Team)?null:SquadOf(s.Id);
        bool emblem=team?.Level>0;
        return new Uniform(code.Apply(s.Look),s.Face,store?s.Suit:0,store?s.Badge:0,s.Rig,
            emblem?team.Color:-1,emblem?team.Mark:0,s.Rank(),s.Job,Formation.Index(s.Formation),decor,
            code.Fixed!=0||code.Restricts(0)||code.Restricts(1));
    }
}
