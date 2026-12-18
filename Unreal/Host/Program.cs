using Rayon;
using System.Text;

Console.OutputEncoding=new UTF8Encoding(false);
string Option(string flag,string fallback)
{
    int i=Array.IndexOf(args,flag);
    if(i<0)return fallback;
    if(i==args.Length-1)throw new ArgumentException("Укажите значение "+flag);
    return args[i+1];
}
try
{
    if(args.Contains("--layout"))
    {
        var data=new { version=Wire.Version, levels=Passage.Titles, stops=Passage.Stops,
            cells=Passage.Cells,gates=Passage.Doors,fixtures=Passage.Props,
            cover=Deck.Cover,stations=Deck.Stations,reactor=Deck.Reactor };
        string target=Option("--layout","ship.json");
        File.WriteAllBytes(target,System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(data,Wire.Json));
        Console.WriteLine($"ship · {Passage.Cells.Count} cells · {Passage.Doors.Count} gates · {Passage.Props.Count} fixtures");
        return 0;
    }
    if(args.Contains("--art"))
    {
        Catalogue.Write(Option("--art","models.json"));
        return 0;
    }
    bool lan=args.Contains("--lan");
    int port=int.Parse(Option("--port",Wire.Port.ToString()));
    int parent=int.Parse(Option("--parent","0"));
    string dataFolder=Option("--data",Path.Combine("Saved","PhoenixHost"));
    using var storage=new Persistence(dataFolder,lan);
    using var server=new Server(storage,port,lan);
    using var stop=new CancellationTokenSource();
    Console.CancelKeyPress+=(_,ev)=>{ev.Cancel=true; stop.Cancel();};
    if(lan)Console.WriteLine("LAN · только для доверенной сети · приглашение сохранено в invite.key");
    string pidFile=Path.Combine(dataFolder,"online.pid");
    File.WriteAllText(pidFile,Environment.ProcessId.ToString());
    try { server.Run(stop.Token,parent); }
    finally { File.Delete(pidFile); }
    return 0;
}
catch(Exception ex)
{
    Console.Error.WriteLine("PHOENIX error · "+ex.GetType().Name+" · "+ex.Message);
    return 1;
}
