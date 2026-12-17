using System;
using System.Text.Json.Serialization;

namespace Rayon;

public sealed record Uniform(Outfit Look,int Face,int Suit,int Badge,int Rig,int Stripe=-1,int Mark=0,
    int Rank=0,int Job=0,int Division=0,Decorations Decor=default,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool FixedKit=false);

public readonly record struct Outfit(int Model,int Helmet,int Shoulder,int Pack,int Paint)
{
    public static readonly string[] Groups=["Модель","Шлем","Наплечники","Спина","Раскраска"];
    public static readonly string[][] Parts=[
        ["Линейный","Следопыт","Бастион"],
        ["Штатный","Оптика","Респиратор"],
        ["Пластины","Один щиток","Двойной щиток"],
        ["Без модуля","Радиостанция","Энергоранец"],
        ["Янтарь","Лагуна","Иней","Коралл","Ирис"]
    ];
    public static readonly string[] Colors=["#FFA34C","#29EBD2","#78BEFF","#FF556D","#B992FF"];
    public bool Valid()=>Model is >=0 and <3 && Helmet is >=0 and <3 && Shoulder is >=0 and <3 &&
        Pack is >=0 and <3 && Paint>=0 && Paint<Colors.Length;
    public int Value(int group)=>group switch {0=>Model,1=>Helmet,2=>Shoulder,3=>Pack,_=>Paint};
    public Outfit Change(int group,int n)=>group switch {
        0=>this with {Model=n},1=>this with {Helmet=n},2=>this with {Shoulder=n},
        3=>this with {Pack=n},4=>this with {Paint=n},_=>this
    };
    public int Cycle(int group,int step)=>(Value(group)+step+Parts[group].Length)%Parts[group].Length;
}

[Flags]
public enum Mods { None=0, Scope=1, Battery=2, Cooler=4, Laser=8, All=15 }

public sealed partial class Rules
{
    string Customize(Player p,string op,int slot,int value)
    {
        if(!Editable(p)||p.Body?.Mounted==true)return "Сначала выйдите из машины и завершите бой";
        var s=p.Record;
        var code=Data.Order(s.Formation).Code;
        if(op=="decor")
        {
            string reason=DecorationLock(s,slot,value,code);
            if(reason.Length>0)return reason;
            s.Decor=s.Decor.Change(slot,value);
            Dirty=true;
            return Decorations.Titles[slot]+" • "+Decorations.Parts[slot][value];
        }
        if(op=="look")
        {
            if(slot<0||slot>=Outfit.Groups.Length||value<0||value>=Outfit.Parts[slot].Length)
                return "Проверьте деталь";
            if(code.Pins(slot))return "По уставу • "+code.Choice(slot);
            s.Look=s.Look.Change(slot,value);
            Dirty=true;
            return Outfit.Groups[slot]+" • "+Outfit.Parts[slot][value];
        }
        if(slot is <0 or >3 || value is <0 or >1 || s.Primary!=0)return "Модуль недоступен";
        var flag=(Mods)(1<<slot);
        s.Attachments=value==1?s.Attachments|flag:s.Attachments&~flag;
        Refit(p);
        return "Шквал • "+Armory.Modules[slot]+(value==1?" установлен":" снят");
    }
}
