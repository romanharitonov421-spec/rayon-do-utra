using System;
using System.Collections.Generic;

namespace Rayon;

// The first five rows govern the old bodygroups. The remaining rows govern
// personal decorations. A default order leaves the original outfit intact.
public readonly record struct DressCode(Outfit Standard,int Fixed,int Limits)
{
    public const int Store=5,Team=6;
    public static readonly string[] Categories=[
        "Регалии","Оснастка","Отделка части","Награды","Донат","Магазин","Знак отряда"
    ];
    public static readonly string[] Restricted=[
        "Только погоны","Обязательна","Только нашивка","Скрыты","Скрыт","Скрыт","Скрыт"
    ];
    public static int Rows=>Outfit.Groups.Length+Categories.Length;
    public bool Valid()=>Standard.Valid() && Fixed>=0 && Fixed<(1<<Outfit.Groups.Length) &&
        Limits>=0 && Limits<(1<<Categories.Length);
    public bool Pins(int slot)=>(Fixed&(1<<slot))!=0;
    public bool Restricts(int slot)=>(Limits&(1<<slot))!=0;
    public Outfit Apply(Outfit look)
    {
        for(int i=0;i<Outfit.Groups.Length;i++)
            if(Pins(i))look=look.Change(i,Standard.Value(i));
        return look;
    }
    public static string Label(int row)=>row<Outfit.Groups.Length?Outfit.Groups[row]:Categories[row-Outfit.Groups.Length];
    public string Choice(int row)
    {
        if(row<Outfit.Groups.Length)return Pins(row)?Outfit.Parts[row][Standard.Value(row)]:"На выбор";
        int category=row-Outfit.Groups.Length;
        return Restricts(category)?Restricted[category]:"Разрешено";
    }
    public DressCode Cycle(int row,int step=1)
    {
        if(row>=Outfit.Groups.Length)return this with {Limits=Limits^(1<<(row-Outfit.Groups.Length))};
        int count=Outfit.Parts[row].Length+1;
        int next=((Pins(row)?Standard.Value(row)+1:0)+count+step)%count;
        return this with {
            Standard=Standard.Change(row,Math.Max(0,next-1)),
            Fixed=next==0?Fixed&~(1<<row):Fixed|(1<<row)
        };
    }
}

public readonly record struct DressOrder(long Revision,DressCode Code);

public sealed partial class Archive
{
    public Dictionary<string,DressOrder> DressOrders {get;set;}=new();
    public DressOrder Order(string key)=>DressOrders.TryGetValue(key,out var order)?order:default;
    bool OrdersValid()
    {
        if(DressOrders==null||DressOrders.Count>Formation.Catalog.Length)return false;
        foreach(var entry in DressOrders)
            if(Formation.Get(entry.Key)==null||entry.Value.Revision<1||!entry.Value.Code.Valid())return false;
        return true;
    }
}

public sealed partial class Rules
{
    public string PublishOrder(Player actor,string key,long revision,DressCode code)
    {
        if(!Online.TryGetValue(actor.Account,out var user)||user!=actor||actor.Id==0||!Officer(actor)||actor.Body!=null)
            return "Публикация доступна командованию на базе";
        var unit=Formation.Get(key);
        if(unit==null||!code.Valid())return "Проверьте подразделение и детали формы";
        var live=Data.Order(key);
        if(live.Revision!=revision||revision==long.MaxValue)return "Устав уже изменён. Загрузите действующий вариант";
        if(code==live.Code)return "Изменений нет";
        Data.DressOrders[key]=new(revision+1,code);
        string msg=$"Устав • {unit.Name} • ред. {revision+1}"+(code==default?" • свободная форма":"");
        Audit(actor,msg);
        foreach(var p in Crew)
            if(p.Record.Formation==key)p.Tell(msg);
        return msg;
    }
}
