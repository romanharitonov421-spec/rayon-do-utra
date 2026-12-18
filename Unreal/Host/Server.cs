using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Rayon;

public static class Wire
{
    public const int Version=1;
    public const int Port=24883;
    public const int MaxOrder=2048;
    public const int MaxSnapshot=256*1024;
    public static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition=JsonIgnoreCondition.WhenWritingNull,
        Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        NumberHandling=JsonNumberHandling.Strict,MaxDepth=20
    };
    public static byte[] Encode(object value)
    {
        var line=JsonSerializer.SerializeToUtf8Bytes(value,Json);
        if(line.Length>=MaxSnapshot)throw new InvalidDataException("frame.limit");
        Array.Resize(ref line,line.Length+1);
        line[^1]=10;
        return line;
    }
}

// One simulation writer. No coordinates, raw actions or permissions ever come from a client.
public sealed class Server : IDisposable
{
    sealed class Client(TcpClient transport,long connected)
    {
        public readonly TcpClient Transport=transport;
        public readonly byte[] Buffer=new byte[Wire.MaxOrder];
        public int Used;
        public long LastRead=connected,LastWrite=connected,Window=connected;
        public int Bytes;
        public Connection Link;
        public Task Pending=Task.CompletedTask;
        public bool Loopback=>IPAddress.IsLoopback(((IPEndPoint)Transport.Client.RemoteEndPoint).Address);
    }
    readonly List<Client> clients=[];
    readonly TcpListener listener;
    readonly Persistence storage;
    readonly Stopwatch clock=Stopwatch.StartNew();
    public readonly Rules Game;
    public int Port=>((IPEndPoint)listener.LocalEndpoint).Port;
    long sequence;
    bool commanderLeft;
    public static long Utc=>DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    public Server(Persistence store,int port,bool lan)
    {
        storage=store;
        Game=storage.Open(Utc);
        listener=new TcpListener(lan?IPAddress.Any:IPAddress.Loopback,port);
        listener.Start(24);
    }

    bool Handle(Client c,Order cmd,long now)
    {
        if(cmd==null)return false;
        if(c.Link!=null)
        {
            c.Link.Accept(cmd,now);
            return true;
        }
        if(cmd.Op!="hello" || cmd.Index!=Wire.Version || !Guid.TryParseExact(cmd.Value,"N",out var token))return false;
        if(!c.Loopback && (storage.Invitation.Length==0 || cmd.Invite!=storage.Invitation))return false;
        string key=token.ToString("N");
        bool owner=key==storage.Commander;
        string id=Persistence.Digest(key);
        if(owner && !c.Loopback || Game.Online.ContainsKey(id))return false;
        c.Link=new Connection(Game,id,owner);
        Console.WriteLine($"join · {clients.Count} · {(owner?"host":"crew")}");
        return true;
    }

    bool Read(Client c,long now)
    {
        var socket=c.Transport.Client;
        if(now-c.LastRead>(c.Link==null?8000:45000))return false;
        if(now-c.Window>=1000){c.Window=now;c.Bytes=0;}
        if(!socket.Poll(0,SelectMode.SelectRead))return true;
        int n=socket.Receive(c.Buffer,c.Used,c.Buffer.Length-c.Used,SocketFlags.None);
        if(n==0 || (c.Bytes+=n)>32*1024)return false;
        c.Used+=n;
        c.LastRead=now;
        int first=0;
        for(int i=0;i<c.Used;i++)
        {
            if(c.Buffer[i]!=10)continue;
            if(i==first || !Handle(c,JsonSerializer.Deserialize<Order>(c.Buffer.AsSpan(first,i-first),Wire.Json),now))
                return false;
            first=i+1;
        }
        c.Used-=first;
        if(first>0)Buffer.BlockCopy(c.Buffer,first,c.Buffer,0,c.Used);
        return c.Used<c.Buffer.Length;
    }
    void Disconnect(Client c)
    {
        c.Transport.Dispose();
        clients.Remove(c);
        if(c.Link==null)return;
        if(c.Link.User.Account==Persistence.Digest(storage.Commander))commanderLeft=true;
        Game.Leave(c.Link.User);
        storage.Write(Game,true);
        Console.WriteLine("leave · "+clients.Count);
    }
    void Send(Client c,long now)
    {
        if(!c.Pending.IsCompleted)
        {
            if(now-c.LastWrite>5000)Disconnect(c);
            return;
        }
        c.Pending.GetAwaiter().GetResult();
        var frame=Projection.Snapshot(Game,c.Link,sequence);
        byte[] bytes=Wire.Encode(frame);
        c.Pending=c.Transport.GetStream().WriteAsync(bytes.AsMemory()).AsTask();
        c.LastWrite=now;
    }

    public void Run(CancellationToken cancel,int parent=0)
    {
        using var owner=parent>0?Process.GetProcessById(parent):null;
        long last=clock.ElapsedMilliseconds,send=0,refresh=15000,parentCheck=0,flush=0;
        Console.WriteLine($"PHOENIX ready · protocol {Wire.Version} · TCP {Port} · {Passage.Cells.Count} cells · {Passage.Doors.Count} gates");
        while(!cancel.IsCancellationRequested)
        {
            long now=clock.ElapsedMilliseconds;
            if(now>=parentCheck && owner!=null)
            {
                if(owner.HasExited || commanderLeft)break;
                parentCheck=now+1000;
            }
            if(listener.Pending())
            {
                var socket=listener.AcceptTcpClient();
                if(clients.Count>=24)socket.Dispose();
                else {socket.NoDelay=true; clients.Add(new(socket,now));}
            }
            foreach(var c in clients.ToArray())
            {
                bool live;
                try { live=Read(c,now); }
                catch(Exception e) when(e is IOException or SocketException or JsonException or ObjectDisposedException)
                {live=false;}
                if(!live)Disconnect(c);
            }
            const int tick=25;
            if(now-last>250)last=now-250;
            while(now-last>=tick)
            {
                Game.Tick(.025f,Utc);
                last+=tick;
            }
            if(now>=refresh)
            {
                storage.Refresh(Game);
                foreach(var c in clients)c.Link?.Menu.RefreshUniform();
                refresh=now+15000;
            }
            if(now>=flush)
            {
                storage.Write(Game);
                flush=now+300;
            }
            if(now>=send)
            {
                sequence++;
                foreach(var c in clients.ToArray())
                {
                    if(c.Link==null)continue;
                    try {Send(c,now);}
                    catch(Exception e) when(e is IOException or SocketException or ObjectDisposedException)
                    {Disconnect(c);}
                }
                send=now+50;
            }
            Thread.Sleep(clients.Count==0?25:5);
        }
    }

    public void Dispose()
    {
        listener.Stop();
        foreach(var c in clients.ToArray())
        {
            if(c.Link!=null)Game.Leave(c.Link.User);
            c.Transport.Dispose();
        }
        clients.Clear();
        storage.Write(Game,true);
    }
}
