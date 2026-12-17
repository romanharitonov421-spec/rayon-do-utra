using System;
using System.Linq;

namespace Rayon;

[Flags]
public enum Patch { None=0, HEV=1, MED=2, ARF=4, ARC=8, RC=16, JET=32, CMD=64, All=127 }

public sealed record Formation(string Key,string Name,Patch Allowed,string Color)
{
    public static readonly Formation[] Catalog=[
        new("cadet","Академия",Patch.None,"#FF973D"),
        new("1st","1-й дивизион «Воргла»",Patch.All,"#F55661"),
        new("17st","17-й специальный взвод",Patch.RC|Patch.CMD,"#58B0FF"),
        new("medic_test","Учебный медблок",Patch.None,"#40E9BC"),
        new("shadow","Тень",Patch.MED|Patch.CMD,"#B28AFF"),
        new("VK","Штаб",Patch.None,"#F0CD68")
    ];
    public static readonly string[] Functions=[
        "HEV   /   +20 брони","MED   /   Полевая медицина","ARF   /   Сканер",
        "ARC   /   ЭМИ за 15 с","RC   /   +1 батарея","JET   /   Рывок",
        "CMD   /   Координация рейса"
    ];
    public static int Index(string key)
    {
        for(int i=0;i<Catalog.Length;i++)if(Catalog[i].Key==key)return i;
        return -1;
    }
    public static Formation Get(string key)
    {
        int i=Index(key);
        return i<0?null:Catalog[i];
    }
}

public sealed partial class Soldier
{
    public string Formation {get;set;}="cadet";
    public Patch Patches {get;set;}
    public bool Has(Patch flag)=>(Patches&flag)!=0;
    public bool Certified(int job)=>Skill[job]>0 || job switch {
        2=>Has(Patch.MED),3=>Has(Patch.ARF),6=>Has(Patch.CMD),_=>false
    };
    public bool ServiceValid()=>Rayon.Formation.Get(Formation) is { } unit && (Patches&~unit.Allowed)==0;
}

public sealed partial class Rules
{
    string FormationAction(Player officer,string verb,int id,int index,string expected)
    {
        if(!Officer(officer))return "Назначение доступно командованию";
        var s=ByNumber(id);
        if(s==null||!officer.Admin&&Data.Profiles(officer.Account).Contains(s))
            return "Проверьте получателя";
        if(s.Formation!=expected)return "Профиль изменился • обновите дело";
        var live=Find(id);
        if(live?.Body!=null)return "Назначение после выхода с палубы";
        string info;
        if(verb=="formation")
        {
            if(index<0||index>=Formation.Catalog.Length)return "Нет такого профиля";
            var unit=Formation.Catalog[index];
            if(unit.Key==s.Formation)return "Этот профиль уже выбран";
            s.Formation=unit.Key;
            s.Patches=Patch.None;
            info="Профиль • "+unit.Name;
        }
        else
        {
            if(index<0||index>=Formation.Functions.Length)return "Нет такого знака";
            var patch=(Patch)(1<<index);
            if((Formation.Get(s.Formation).Allowed&patch)==0)return "Этот знак недоступен для профиля";
            bool add=verb=="award";
            if(add==s.Has(patch))return "Статус уже изменился";
            if(add)s.Patches|=patch;else s.Patches&=~patch;
            info=Formation.Functions[index]+(add?" • выдан":" • снят");
        }
        if(live!=null)
        {
            Enforce(live);
            live.Tell(info);
        }
        Audit(officer,info+" • "+s.Tag());
        return info;
    }
}

public sealed partial class Terminal
{
    int serviceTarget;
    void ServiceCard()
    {
        var s=game.ByNumber(serviceTarget);
        Go("Командование","officer");
        if(s==null)return;
        var unit=Formation.Get(s.Formation);
        Page.Title=s.Tag();
        Line(unit.Name+"   /   "+Rules.Ranks[s.Rank()]);
        Line("Флаги дополняют профессию. Смена профиля снимает флаги, сохраняя курсы и личные допуски.");
        foreach(int i in Enumerable.Range(0,Formation.Functions.Length))
        {
            var patch=(Patch)(1<<i);
            if((unit.Allowed&patch)==0)continue;
            bool issue=!s.Has(patch);
            string label=(issue?"Выдать   ":"Снять   ")+Formation.Functions[i];
            Button(label,_=>{
                Confirm(label+" • "+s.Tag(),()=>game.Act(p,issue?"award":"strip",s.Id,i,value:unit.Key));
                return null;
            });
        }
        foreach(int i in Enumerable.Range(0,Formation.Catalog.Length))
        {
            var to=Formation.Catalog[i];
            if(to==unit)continue;
            Button("Перевести   /   "+to.Name,_=>{
                Confirm("Перевод со снятием флагов • "+s.Tag()+" • "+to.Name,
                    ()=>game.Act(p,"formation",s.Id,i,value:unit.Key));
                return null;
            });
        }
    }
}
