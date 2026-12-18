using System;

namespace Rayon;

// The rules use deck-local coordinates, including for NPC paths and ballistics.
// Each cell is a measured, flat volume on rp_venator_extensive_v1_4.
public readonly record struct Berth(Point3 Floor,P Center,float Scale=1,bool Turn=false)
{
    public Point3 World(P p)
    {
        var offset=(p-Center)*Scale;
        return Floor+new Point3(Turn?new P(-offset.Y,offset.X):offset,0);
    }
}

public static class ShipLayout
{
    public const int Gallery=14;
    public static readonly Berth[] Cells=[
        new(new(-6112,-576,-3408),new(45,750),.44f,true),
        Room(1,-6144,-9824,-3040),Room(2,-6432,11072,-3344),
        Room(3,-4064,-480,-3648),Room(4,-6432,10496,-3344),
        Room(5,-8640,1472,-2976),Room(6,-6144,-5440,-1344),
        Room(7,-6144,-2976,-3648),Room(8,-8672,-7680,-2544),
        Room(9,-6432,8192,-3344),Room(10,-6432,8768,-3344),
        Room(11,-6432,9344,-3344),Room(12,-6432,9920,-3344),
        new(new(-4256,-2912,-3648),new(6310,0),.78f,true),
        new(new(-6432,6208,-3344),new(2150,0),1,true)
    ];
    static Berth Room(int id,int x,int y,int z)=>
        new(new(x,y,z),new(Station.X(id),285*Station.Side(id)));

    public static int Cell(int room,P p)=>room==0 && Station.Inside(p)?Gallery:room;
    public static bool Contains(int room,P p)
    {
        if(room==0)
            return p.X>=-1110 && p.Y>=-1250 && p.Y<=2750 &&
                (p.X<1200 || p.X<=3080 && Math.Abs(p.Y)<=78);
        if(room==Deck.Room)return p.X>=Deck.Left && p.X<=Deck.Right && Math.Abs(p.Y)<=Deck.Side;
        if(room<1||room>12)return false;
        float y=p.Y*Station.Side(room);
        return y>=112 && y<=458 && Math.Abs(p.X-Station.X(room))<=(room<9?173:78);
    }
}

public sealed partial class Rules
{
    static readonly Port[] Rounds=[
        Checkpoint(2,"Получить маршрутный лист"),
        Checkpoint(3,"Забрать аптечку"),
        Checkpoint(1,"Передать аптечку экипажу")
    ];
    static Port Checkpoint(int room,string name)=>
        new("round",new(Station.X(room)+68,Station.Side(room)*310),name,room,"beacon");

    public string RoundInfo(Player p)
    {
        int step=p.Record.ShipRound;
        if(step==Rounds.Length)return "Обход Venator завершён • 25 кр. зачислены";
        var next=Rounds[step];
        return $"Обход {step+1}/3   •   {next.Id:00} {Station.Rooms[next.Id]}   •   E у маяка   •   {next.Name}";
    }
    string Stamp(Player p,int room)
    {
        var s=p.Record;
        if(!OnShip || p.Room!=room || !Access(p,room))return "Нет допуска";
        if(s.ShipRound>=Rounds.Length || Rounds[s.ShipRound].Id!=room)return RoundInfo(p);
        if(s.ShipRound==Rounds.Length-1 && s.Balance>int.MaxValue-25)return "Счёт переполнен";
        if(++s.ShipRound==Rounds.Length)s.Post(25,"Обход Venator",Utc);
        Dirty=true;
        return RoundInfo(p);
    }
}
