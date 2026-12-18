using System;
using System.Threading.Tasks;
using Sandbox;
using static Sandbox.Internal.GlobalGameNamespace;

namespace Rayon;

internal sealed partial class Client
{
    internal bool Ready { get; private set; }
    int cell=-1;
    float mountAt;
    bool startedMount;

    void PrepareShip()
    {
        eye.ZFar=48000;
        eye.Priority=100;
        hud.Status="VENATOR   /   Подключение Workshop";
        hud.HideCross=true;
        mountAt=Time.Now+.25f;
    }
    void WaitForShip()
    {
        if(startedMount || Time.Now<mountAt)return;
        startedMount=true;
        _=LoadShip();
    }
    void ShipError(string stage,string reason)
    {
        GarrisonHost.TraceStage("ship."+stage);
        hud.Status="VENATOR   /   Загрузка остановлена";
        hud.Hint=reason;
        hud.Events="См. SHIP.md   •   02-REPORT.cmd";
    }
    async Task LoadShip()
    {
        try
        {
            GarrisonHost.TraceStage("ship.mounting");
            var mount=await Sandbox.Mounting.Directory.Mount("gmod");
            if(!root.IsValid())return;
            if(mount?.IsMounted!=true || mount.GetByPath(VenatorPack.Map)==null)
            {
                ShipError("missing",host.FreeWalk?"Проверьте подписки и запустите 08-WALK.cmd.":"Проверьте подписки и запустите 07-SHIP.cmd.");
                return;
            }
            clones.Scan(mount);
            var options=new SceneLoadOptions{IsAdditive=true,ShowLoadingScreen=true};
            bool loaded=options.SetScene(VenatorPack.Map) && await host.Scene.LoadAsync(options);
            if(!root.IsValid())return;
            if(!loaded){ShipError("failed","Не удалось загрузить Venator v1.4.");return;}
            if(host.FreeWalk)
            {
                PrepareWalk();
                _=LoadProps(mount);
            }
            else for(int i=0;i<ShipLayout.Cells.Length;i++)
            {
                var pad=ShipLayout.Cells[i];
                var floor=Vec(pad.Floor);
                var down=host.Scene.Trace.Ray(floor+Vector3.Up*64,floor-Vector3.Up*8).Run();
                if(!down.Hit || down.StartedSolid || Math.Abs(down.EndPosition.z-floor.z)>3 || down.Normal.z<.95f)
                {
                    ShipError("floor","Не подтверждён пол • "+(i==ShipLayout.Gallery?"Галерея":i==0?"Док":Station.Rooms[i]));
                    return;
                }
            }
            if(!host.FreeWalk)PlaceCell(0);
            hud.HideCross=false;
            hud.Menu=page;
            hud.Hint="";
            Fit(page);
            Ready=true;
            GarrisonHost.TraceStage("ship.ready");
        }
        catch(Exception ex)
        {
            if(!root.IsValid())return;
            ShipError("exception","Ошибка импорта Venator. Проверьте журнал редактора.");
            Log.Warning(ex.GetType().Name);
        }
    }

    // Only the occupied cell is dressed. The mounted scene stays in world space.
    void PlaceCell(int next)
    {
        if(cell==next)return;
        cell=next;
        var pad=ShipLayout.Cells[cell];
        root.WorldScale=Vector3.One*pad.Scale;
        root.WorldRotation=new Angles(0,pad.Turn?90:0,0).ToRotation();
        root.WorldPosition=Vec(pad.World(default))+Vector3.Up*3;
        modelCount=0;
        if(cell==0)
        {
            foreach(var b in Station.Blocks)
                if(b.At.X>=-1110 && b.At.X<1200 && b.At.Y>=-1250 && b.At.Y<=2750 && b.Z>.4f)
                    DrawFixture(b);
            Rail(45,-1250,2310,6);
            Rail(45,2750,2310,6);
            Rail(-1110,750,6,4000);
            Rail(1200,-665,6,1170);
            Rail(1200,1415,6,2670);
            Box(new(1200,0),110,16,160,6,Aqua);
        }
        else if(cell==ShipLayout.Gallery)
        {
            foreach(var b in Station.Blocks)
                if(b.At.X>=1200 && b.At.X<=3100 && Math.Abs(b.At.Y)<=95 && b.D<=190 && b.Z>.4f)
                    DrawFixture(b);
            Box(new(1200,0),110,16,160,6,Aqua);
        }
        else if(cell!=Deck.Room)
        {
            float width=cell<9?380:190;
            var center=pad.Center;
            foreach(var b in Station.Blocks)
                if(Math.Abs(b.At.X-center.X)<width/2 && Math.Abs(b.At.Y-center.Y)<=190 && b.W<=width)
                    DrawFixture(b);
            foreach(int sign in new[]{-1,1})
                Rail(center.X+sign*width/2,center.Y,6,380);
            Rail(center.X,Station.Side(cell)*475,width,6);
            Rail(center.X,Station.Side(cell)*95,width,6);
        }
        fixedCount=modelCount;
    }
    void DrawFixture(Part b)=>Box(b.At,b.Z,b.W,b.D,b.H,"#"+b.Color);
    void Rail(float x,float y,float w,float d)
    {
        Box(new(x,y),17,w,d,34,Dark);
        Box(new(x,y),36,w,d,3,Aqua);
    }
}
