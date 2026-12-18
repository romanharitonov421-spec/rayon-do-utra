using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Sandbox;
using Sandbox.Compression;
using System.Text;
using static Sandbox.Internal.GlobalGameNamespace;

namespace Rayon;

public sealed class GarrisonHost : Component, Component.INetworkListener
{
    [Property] public bool FreeWalk {get;set;}
    internal Transit Navigation=>game?.TravelDeck;
    [Property] public bool Venator {get;set;}
    // Fixed markers only. Never emit account IDs, player input or save data.
    internal static void TraceStage(string stage)=>Log.Info("[RDU100] "+stage);
    sealed class Session
    {
        public Player User;
        public Terminal Menu;
        public double Window;
        public int LastMap=-1;
        public int Commands,Inputs,LastMotion;
        public bool Allow(double now,bool input)
        {
            if(now>=Window){Window=now+1;Commands=Inputs=0;}
            return input?++Inputs<=45:++Commands<=12;
        }
    }
    readonly Dictionary<Connection,Session> clients=new();
    Rules game;
    Client client;
    bool firstSave;
    double supportAt;
    string supportFile;
    Phase? logged;
    long sequence;
    int motion;
    double chartAt;
    double updateAt,saveAt,heartbeat;
    static long Utc()=>DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    static readonly string[] Slots=["rayon-a.json","rayon-b.json"];

    protected override async Task OnLoad()
    {
        if(Scene.IsEditor)return;
        if(FreeWalk && Application.IsDedicatedServer)throw new InvalidOperationException("Для обхода Venator нужен хост в редакторе.");
        TraceStage("scene.loading");
        if(!Networking.IsActive && Networking.IsHost)
        {
            await Task.DelayRealtimeSeconds(.1f);
            Networking.CreateLobby(new(){Hidden=true,DestroyWhenHostLeaves=true,MaxPlayers=24});
        }
    }
    void StartHost()
    {
        if(game!=null)return;
        var disk=FileSystem.Data;
        Archive best=null;
        foreach(var slot in Slots.Where(disk.FileExists))
        {
            try
            {
                var a=Json.Deserialize<Archive>(disk.ReadAllText(slot));
                if(a?.Valid()==true && (best==null||a.Revision>best.Revision))best=a;
            }
            catch(Exception e){Log.Warning(e.Message);}
        }
        if(best==null && Slots.Any(disk.FileExists))throw new InvalidOperationException("Нет читаемой копии гарнизона. Запись остановлена.");
        TraceStage(best==null?"archive.new":"archive.loaded");
        game=new Rules(best??new Archive(),Utc(),(int)(Utc()%int.MaxValue)){OnShip=Venator,TravelDeck=FreeWalk?new Transit():null};
        if(disk.FileExists("officers.json"))
        {
            var ids=Json.Deserialize<List<string>>(disk.ReadAllText("officers.json"));
            if(ids==null || ids.Any(i=>!ulong.TryParse(i,out var n)||n==0))throw new InvalidOperationException("Проверьте officers.json");
            game.Data.Officers=ids.Distinct().ToList();
        }
        ReadSupporters();
    }
    void ReadSupporters()
    {
        supportAt=Time.Now+15;
        const string path="supporters.json";
        var disk=FileSystem.Data;
        bool valid;
        try
        {
            string json=disk.FileExists(path)?disk.ReadAllText(path):"{}";
            if(json==supportFile)return;
            valid=game.LoadSupporters(Json.Deserialize<Dictionary<string,string[]>>(json));
            supportFile=json;
        }
        catch(Exception)
        {
            // A broken or unreadable grants file must never leave revoked perks active.
            game.LoadSupporters(null);
            supportFile=null;
            valid=false;
        }
        if(!valid)Log.Warning("[RDU100] supporters.invalid • Проверьте supporters.json");
        foreach(var pair in clients)
        {
            var session=pair.Value;
            if(session.Menu.Page?.Preview==null)continue;
            session.Menu.RefreshUniform();
            Reply(pair.Key,session);
        }
    }
    void Save()
    {
        if(game==null||!Networking.IsHost)return;
        var a=game.Data;
        if(!a.Valid())throw new InvalidOperationException("Недопустимое состояние гарнизона");
        long next=a.Revision+1;
        a.Revision=next;
        try
        {
            string path=Slots[next%2],json=Json.Serialize(a);
            FileSystem.Data.WriteAllText(path,json);
            if(FileSystem.Data.ReadAllText(path)!=json)throw new InvalidOperationException("Ошибка записи "+path);
            if(!firstSave){TraceStage("archive.saved");firstSave=true;}
            game.Dirty=false;
        }
        catch(Exception ex){a.Revision--;game.Dirty=true;Log.Error(ex.Message);}
        saveAt=game.Now+15;
    }
    public void OnActive(Connection c)
    {
        if(!Networking.IsHost||c.IsDedicatedServer||clients.ContainsKey(c))return;
        StartHost();
        if(!c.IsHost){c.CanSpawnObjects=false;c.CanRefreshObjects=false;c.CanDestroyObjects=false;}
        var id=c.SteamId.ValueUnsigned.ToString();
        if(id=="0")id="session-"+c.Id;
        if(game.Online.ContainsKey(id))return;
        var user=game.Join(id,c.IsHost);
        var session=new Session{User=user,Menu=new Terminal(game,user)};
        clients.Add(c,session);
        TraceStage(user.Id==0?"menu.registration":"menu.returning");
        session.Menu.Show(user.Id==0?"register":"tasks");
        Reply(c,session);
    }
    public void OnDisconnected(Connection c)
    {
        if(!clients.Remove(c,out var s))return;
        game.Leave(s.User);Save();
    }
    protected override void OnStart()
    {
        if(Scene.IsEditor)return;
        TraceStage("scene.started");
        if(!Application.IsDedicatedServer)
        {
            client=new Client(this);
            TraceStage("client.created");
        }
        if(Networking.IsHost)
        {
            StartHost();
            if(client!=null)
            {
                OnActive(Connection.Local);
                if(clients.TryGetValue(Connection.Local,out var self))Reply(Connection.Local,self);
            }
        }
        if(client!=null && (!Networking.IsHost||!clients.ContainsKey(Connection.Local)))Send("profile");
    }
    protected override void OnUpdate()
    {
        if(Scene.IsEditor)return;
        client?.Update();
        if(client!=null && Venator && !client.Ready)return;
        if(game==null||!Networking.IsHost)return;
        if(FreeWalk && Time.Now>=chartAt)
        {
            chartAt=Time.Now+.5;
            foreach(var pair in clients)
            {
                var session=pair.Value;
                int flags=game.MapFlags(session.User);
                if(session.LastMap==flags)continue;
                if(pair.Key==Connection.Local)client?.SetMapFlags(flags);
                else using(Rpc.FilterInclude(pair.Key))MapPermissions(flags);
                session.LastMap=flags;
            }
        }
        if(Time.Now>=supportAt)ReadSupporters();
        if(Application.IsDedicatedServer && Time.Now>=heartbeat)
        {
            heartbeat=Time.Now+15;
            FileSystem.Data.WriteAllText("rayon-heartbeat.txt",Utc().ToString());
        }
        bool wasFlying=game.Flight!=null;
        game.Tick(Time.Delta,Utc());
        if(wasFlying && game.Flight==null)TraceStage("flight.ended");
        if(game.Battle?.Stage!=logged)
        {
            logged=game.Battle?.Stage;
            TraceStage("combat."+(logged?.ToString()??"exit").ToLowerInvariant());
        }
        foreach(var pair in clients)
            if(pair.Value.User.Notice.Length>0)
            {
                pair.Value.Menu.RefreshUniform();
                Reply(pair.Key,pair.Value);
            }
        if(game.Now>=updateAt&&clients.Count>0)
        {
            updateAt=game.Now+(game.Battle==null?.075:.055);
            sequence++;
            SendFrame(false);
            if(game.Battle!=null)SendFrame(true);
            if(sequence==1)TraceStage("frame.first");
        }
        if((game.Dirty||game.Now>=saveAt)&&game.Crew.Any())Save();
    }
    // A spectator at the dock does not receive enemy positions, effects or projectiles.
    void SendFrame(bool deck)
    {
        bool local=false,remote=false;
        foreach(var pair in clients)
        {
            if((pair.Value.User.Body!=null)!=deck)continue;
            if(pair.Key==Connection.Local)local=true;else remote=true;
        }
        if(!local && !remote)return;
        var frame=Frame.Capture(game,sequence,deck);
        if(local)client?.Receive(frame);
        if(!remote)return;
        using(Rpc.FilterInclude(c=>clients.TryGetValue(c,out var s) && (s.User.Body!=null)==deck))
            Publish(LZ4.CompressFrame(Encoding.UTF8.GetBytes(Json.Serialize(frame))));
    }
    protected override void OnDestroy(){Save();client?.Dispose();}
    void Reply(Connection c,Session session)
    {
        var p=session.User;
        var menu=session.Menu.Page;
        if(c==Connection.Local)client?.Open(p.Id,menu,p.Notice);
        else using(Rpc.FilterInclude(c))PrivateState(p.Id,menu==null?"":Json.Serialize(menu),p.Notice);
        p.Notice="";
    }
    [Rpc.Broadcast(NetFlags.HostOnly|NetFlags.Unreliable)]
    void Publish(byte[] payload)
    {
        if(!Networking.IsHost)client?.Receive(Json.Deserialize<Frame>(Encoding.UTF8.GetString(LZ4.DecompressFrame(payload))));
    }
    [Rpc.Broadcast(NetFlags.HostOnly)]
    void PrivateState(int id,string menu,string notice)
    {
        if(!Networking.IsHost)client?.Open(id,menu==""?null:Json.Deserialize<Screen>(menu),notice);
    }
    [Rpc.Broadcast(NetFlags.HostOnly)]
    void MapPermissions(int flags)
    {
        if(!Networking.IsHost)client?.SetMapFlags(flags);
    }
    internal void Send(string op,int token=0,int index=0,string value="")
    {
        if(Networking.IsHost)Handle(Connection.Local,op,token,index,value);
        else Command(op,token,index,value);
    }
    [Rpc.Host]
    void Command(string op,int token,int index,string value)=>Handle(Rpc.Caller,op,token,index,value);
    void Handle(Connection c,string op,int token,int index,string value)
    {
        if(!clients.TryGetValue(c,out var s)||!s.Allow(Time.Now,false))return;
        var p=s.User;
        switch(op)
        {
            case "unit":case "profile":case "tasks":case "supply":case "armory":case "radio":
                Rules.StopInput(p);
                s.Menu.Show(op);break;
            case "slot":case "reload":case "pulse":case "treat":case "jet":case "board":case "spar":
                if(s.Menu.Page==null && p.Body!=null)
                {
                    bool riding=p.Body.Mounted;
                    var result=game.Act(p,op,token);
                    if(result.Length>0)p.Tell(result);
                    if(riding!=p.Body.Mounted)TraceStage(riding?"vehicle.exit":"vehicle.enter");
                    if(op=="spar"&&game.Battle.Stage==Phase.Practice)TraceStage("training.droid");
                }
                return;
            case "close":if(p.Id!=0)s.Menu.Close();break;
            case "click":
                bool deployed=p.Body!=null;
                bool registered=p.Id!=0;
                int job=p.Job;
                var look=p.Record?.Look;
                var mods=p.Record?.Attachments;
                var decor=p.Record?.Decor;
                s.Menu.Click(token,index,value);
                if(deployed!=(p.Body!=null))TraceStage(p.Body==null?"deck.exit":"deck.enter");
                if(!registered && p.Id!=0)TraceStage("player.registered");
                if(job!=p.Job)TraceStage("job.changed");
                if(registered && decor!=p.Record.Decor)TraceStage("decor.changed");
                if(registered && look!=p.Record.Look)TraceStage("outfit.changed");
                if(registered && mods!=p.Record.Attachments)TraceStage("weapon.modified");
                break;
            case "use":case "drop":
                if(s.Menu.Page!=null||game.Now<p.NextUse)return;
                p.NextUse=game.Now+.15;
                int room=p.Room;
                bool flying=game.Flight!=null;
                var msg=game.Act(p,op,token);
                if(room!=p.Room)TraceStage(p.Room==0?"room.exited":"room.entered");
                if(!flying && game.Flight!=null)TraceStage("flight.started");
                if(msg.StartsWith('@'))s.Menu.Show(msg.Substring(1));else p.Tell(msg);
                break;
            default:return;
        }
        Reply(c,s);
    }
    internal void Move(float f,float r,float yaw,bool sprint,bool use,float pitch,int buttons)
    {
        motion++;
        if(Networking.IsHost)Drive(Connection.Local,motion,f,r,yaw,sprint,use,pitch,buttons);
        else Motion(motion,f,r,yaw,sprint,use,pitch,buttons);
    }
    [Rpc.Host(NetFlags.Unreliable)]
    void Motion(int serial,float f,float r,float yaw,bool sprint,bool use,float pitch,int buttons)=>Drive(Rpc.Caller,serial,f,r,yaw,sprint,use,pitch,buttons);
    void Drive(Connection c,int serial,float f,float r,float yaw,bool sprint,bool use,float pitch,int buttons)
    {
        if(!clients.TryGetValue(c,out var s)||serial<=s.LastMotion||!s.Allow(Time.Now,true))return;
        s.LastMotion=serial;
        if(s.User.Id>0 && s.Menu.Page==null)
            game.InputState(s.User,f,r,yaw,sprint,use,pitch,(Controls)buttons);
    }
}
