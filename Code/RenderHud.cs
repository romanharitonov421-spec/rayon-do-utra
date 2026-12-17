using System;
using Sandbox;
using Sandbox.UI;

namespace Rayon;

public sealed partial class Display
{
    internal Trooper Suit;
    internal VehicleState Vehicle;
    internal string Warning="";
    internal float HurtUntil;
    internal bool Scoped;
    Panel combat,flash,scope;
    Label vitals,weaponLabel,ability,magazine,hit,direction;
    Panel hpBar,shieldBar,plateBar,heatBar;
    float hitUntil;
    int total;
    Effect lastHit;
    void StartBattleHud()
    {
        combat=Panel.AddChild<Panel>();
        combat.Style.Set("position: absolute; width: 100%; height: 100%; align-items: center; justify-content: center; pointer-events: none;");
        CreateScanner();
        flash=combat.AddChild<Panel>();
        flash.Style.Set("position: absolute; width: 100%; height: 100%; border: 10px solid #ff4d5755; background-color: #ff314216;");
        scope=combat.AddChild<Panel>();
        scope.Style.Set("position: absolute; width: 61vh; height: 61vh; border-radius: 50%; border: 3px solid #7df2ea; background-color: #69aff010; align-items: center; justify-content: center;");
        Text(scope,"—     ·     ·                 ·     ·     —","color: #97fbff; font-size: 24px;");
        Text(scope,"ФЕНИКС   /   ОПТИКА","position: absolute; top: 16%; color: #97fbff;");
        const string style="position: absolute; width: 286px; bottom: 4%; flex-direction: column; padding: 14px; background-color: #0c1929ef; border-radius: 7px;";
        var left=combat.AddChild<Panel>();
        left.Style.Set(style+"left: 2%;");
        var right=combat.AddChild<Panel>();
        right.Style.Set(style+"right: 2%;");
        Panel Bar(Panel holder,string color)
        {
            var track=holder.AddChild<Panel>();
            track.Style.Set("height: 6px; background-color: #35465a; margin: 3px 0px;");
            var fill=track.AddChild<Panel>();
            fill.Style.Set("height: 100%; background-color: "+color+";");
            return fill;
        }
        vitals=Text(left,"","font-size: 16px; margin-bottom: 5px;");
        hpBar=Bar(left,"#64ebb2");plateBar=Bar(left,"#e1e9ff");shieldBar=Bar(left,"#61cbff");
        ability=Text(left,"","font-size: 15px; color: #84dfed; margin-top: 6px;");
        weaponLabel=Text(right,"","font-weight: 700; font-size: 19px;");
        magazine=Text(right,"","font-weight: 700; font-size: 26px; margin: 4px 0;");
        heatBar=Bar(right,"#ffab56");
        hit=Text(combat,"","position: absolute; top: 54%; font-size: 21px; font-weight: 700; color: #ffdb8d; text-shadow: 1px 1px 3px black;");
        direction=Text(combat,"","position: absolute; top: 32%; font-size: 24px; font-weight: 700; color: #ff907a; text-shadow: 1px 1px 4px black;");
    }
    internal void ConfirmHit(Effect kind,int amount)
    {
        if(Time.Now>hitUntil || kind==Effect.Deflect || lastHit==Effect.Deflect)total=0;
        total+=amount;
        lastHit=kind;
        hitUntil=Time.Now+.34f;
    }
    internal void ClearFeedback()
    {
        hitUntil=HurtUntil=0;
        Warning="";
        Scoped=false;
    }
    void PaintBattleHud()
    {
        bool on=Suit!=null && Menu==null;
        combat.Style.Set(on?"display: flex;":"display: none;");
        if(!on)return;
        var s=Suit;
        var rig=Armory.Rigs[s.Rig];
        var gun=Armory.Weapons[s.Weapon];
        void Fill(Panel bar,int value,int max)=>bar.Style.Set($"width: {Math.Clamp(value*100/max,0,100)}%;");
        Fill(hpBar,s.Health,100);Fill(plateBar,s.Plates,s.MaxPlates);Fill(shieldBar,s.Shield,rig.Shield);
        Fill(heatBar,Vehicle?.Heat??s.Heat,100);
        vitals.Text=$"ОЗ {s.Health}    Броня {s.Plates}    Щит {s.Shield}";
        ability.Text=(s.Pulse>0?$"Q   ЭМИ {Math.Ceiling(s.Pulse)} с":"Q   ЭМИ готов")+(s.Recovery?"   /   +1 жизнь":"");
        weaponLabel.Text=gun.Name+"    /    "+rig.Name;
        magazine.Text=s.Weapon==Armory.Blade?(s.Guard?"Отражение":"Клинок"):
            $"{s.Ammo:00}  /  "+(s.Weapon==Armory.Pistol?"∞":s.Reserve.ToString())+$"    {s.Heat}%";
        if(Vehicle!=null)
        {
            weaponLabel.Text="Вихрь   /   корпус "+Vehicle.Hull+" из "+Skiff.MaxHull;
            magazine.Text="Нагрев   "+Vehicle.Heat+"%";
            ability.Text="Пилот    /    F покинуть машину";
        }
        direction.Text=Warning;
        scope.Style.Set(Scoped?"display: flex;":"display: none;");
        flash.Style.Set(Time.Now<HurtUntil?"display: flex;":"display: none;");
        hit.Text=Time.Now>hitUntil?"":lastHit switch {
            Effect.Deflect=>"ОТРАЖЕНО",Effect.Critical=>"ЯДРО   "+total,
            Effect.Kill=>"ЦЕЛЬ СНЯТА   "+total,_=>"×   "+total};
    }
}
