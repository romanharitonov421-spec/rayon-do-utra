namespace Rayon;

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
        string station=TravelDeck==null?"у маяка":"у терминала";
        return $"Обход {step+1}/3   •   {next.Id:00} {Station.Rooms[next.Id]}   •   E {station}   •   {next.Name}";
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
