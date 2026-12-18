using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Sandbox;
using static Sandbox.Internal.GlobalGameNamespace;

namespace Rayon;

// Editor-only playtest entry point. Runtime mounts stay with the owner of the
// installed games. This scene does not create a lobby or open the live archive.
public sealed class VenatorTest : Component
{
    [Property] public bool Studio {get;set;}
    string Place=>Studio?"Примерочная":"Venator";
    readonly CloneWardrobe clones=new();
    readonly CloneView soldier=new();
    int revision;
    PointLight keyLight;
    const string Map=VenatorPack.Map;
    const string Props="mount://gmod/models/lordtrilobite/starwars/";
    readonly DeckArt model=new();
    readonly List<(Vector3 floor,float heading)> spots=new();
    Client.Batch parts;
    CameraComponent eye;
    Display hud;
    UniformReview review;
    Uniform last;
    int location,angle;
    float startAt,toastUntil;
    bool started;
    string status;
    GameObject Node()=>new(GameObject){NetworkMode=NetworkMode.Never};

    protected override void OnStart()
    {
        if(Scene.IsEditor||Application.IsDedicatedServer)return;
        eye=Node().Components.Create<CameraComponent>();
        eye.IsMainCamera=true;
        eye.Priority=-10;
        eye.FieldOfView=62;
        eye.ZNear=1;
        eye.ZFar=48000;
        eye.BackgroundColor="#091727";
        var panel=Node();
        panel.Components.Create<ScreenPanel>();
        hud=panel.Components.Create<Display>();
        hud.Send=Handle;
        hud.HideCross=true;
        hud.Status=Place+"   /   Проверка Garry’s Mod";
        hud.Hint="Ожидайте подключения Workshop";
        // Start after the initial scene has finished loading. A second load
        // inside OnLoad would cancel the scene that owns this component.
        startAt=Time.Now+.25f;
    }
    void Fail(string stage,string reason)
    {
        GarrisonHost.TraceStage("venator."+stage);
        hud.Status=Place+"   /   Проверка остановлена";
        hud.Hint=reason;
        hud.Events="См. VENATOR.md и журнал [RDU100]";
    }
    async Task BeginReview()
    {
        try
        {
            GarrisonHost.TraceStage("venator.mounting");
            var mount=await Sandbox.Mounting.Directory.Mount("gmod");
            if(!this.IsValid())return;
            if(mount?.IsMounted!=true){Fail("nomount","Проверьте установку Garry’s Mod в Steam и подключение gmod.");return;}
            clones.Scan(mount);
            if(Studio)
            {
                var sun=Node().Components.Create<DirectionalLight>();
                sun.WorldRotation=new Angles(45,28,0).ToRotation();
                sun.LightColor="#FFECD8";
                sun.SkyColor="#93A7CB";
                spots.Add((Vector3.Zero,180));
                StartFitting("Студия");
                return;
            }
            if(mount.GetByPath(Map)==null){Fail("nomap","Нет карты rp_venator_extensive_v1_4. Проверьте набор 1257128301.");return;}
            // Other mounted sources contain models under the same prefix.
            // Check the pack's own model names instead of counting the whole directory.
            int found=0;
            foreach(string path in VenatorPack.Models)
                if(mount.GetByPath(Props+path+".mdl.vmdl")!=null)found++;
            GarrisonHost.TraceStage(found==VenatorPack.Models.Length?"venator.props":"venator.incomplete");
            hud.Status="Venator   /   Загрузка палубы";
            var load=new SceneLoadOptions {IsAdditive=true,ShowLoadingScreen=true};
            bool loaded=load.SetScene(Map) && await Scene.LoadAsync(load);
            if(!this.IsValid())return;
            if(!loaded){Fail("failed","Движок не загрузил сцену Venator.");return;}
            GarrisonHost.TraceStage("venator.loaded");
            foreach(var spawn in Scene.GetAllComponents<SpawnPoint>())FindView(spawn.WorldPosition);
            // Measured on version 1.4. Use it only when the importer omitted
            // start entities, and only if collision confirms a clear view.
            if(spots.Count==0)FindView(new Vector3(-6496,-4416,-3646));
            if(spots.Count==0){Fail("nofloor","Карта загружена, но не найдена площадка с полом и свободным обзором.");return;}
            StartFitting($"Venator   /   Rogue One {found} из {VenatorPack.Models.Length}");
        }
        catch(OperationCanceledException)
        {
            if(this.IsValid())Fail("cancelled","Загрузка прервана.");
        }
        catch(Exception ex)
        {
            if(this.IsValid())Fail("error","Ошибка подключения Workshop. Проверьте зависимости в Steam.");
            Log.Warning("[RDU100] venator.exception • "+ex.GetType().Name);
        }
    }

    void StartFitting(string label)
    {
        parts=new Client.Batch(GameObject,Material.Load("materials/dev/primary_white.vmat"),
            Material.Load("materials/dev/primary_white_emissive.vmat"));
        keyLight=Node().Components.Create<PointLight>();
        keyLight.LightColor="#FFE8D1";
        keyLight.Radius=210;
        keyLight.Shadows=false;
        status=$"{label}   /   Модели бойцов {clones.Count} из {CloneKit.All.Length}";
        hud.Guide="F1   Устав     F2   Примерочная\nF3   Профессия     F4   Подразделение";
        hud.Hint=(Studio?"":"V   Площадка     ")+"U   Поворот     R   Звание     C   Модели     Home   Сброс";
        ResetReview();
        GarrisonHost.TraceStage(Studio?"clones.ready":"venator.ready");
    }

    void ResetReview()
    {
        review=new UniformReview(DateTimeOffset.UtcNow.ToUnixTimeSeconds(),Studio);
        if(Studio && clones.Count>0)review.StartWith(clones.Has);
        review.Menu.Show("outfit");
        last=null;
        Refresh();
    }

    void FindView(Vector3 spawn)
    {
        var down=Scene.Trace.Ray(spawn+Vector3.Up*12,spawn-Vector3.Up*512).Run();
        if(!down.Hit||down.StartedSolid||down.Normal.z<.82f)return;
        var floor=down.EndPosition+Vector3.Up;
        var center=floor+Vector3.Up*38;
        for(int i=0;i<8;i++)
        {
            float heading=i*45;
            var direction=new Angles(0,heading,0).ToRotation().Forward;
            var sight=Scene.Trace.Ray(center,center+direction*152).Size(new Vector3(30,30,72)).Run();
            if(sight.Hit||sight.StartedSolid)continue;
            spots.Add((floor,heading));
            return;
        }
    }
    void Refresh()
    {
        hud.Menu=review.Menu.Page;
        Mouse.Visibility=hud.Menu==null?MouseVisibility.Hidden:MouseVisibility.Visible;
        var (floor,heading)=spots[location];
        var gear=review.Displayed;
        int rotation=(hud.Menu?.Preview!=null?hud.Menu.Angle:angle);
        eye.WorldPosition=floor+Vector3.Up*38+new Angles(0,heading,0).ToRotation().Forward*148;
        eye.WorldRotation=new Angles(0,heading+180+(hud.Menu?.Preview==null?0:16),0).ToRotation();
        keyLight.WorldPosition=Vector3.Lerp(floor,eye.WorldPosition,.55f)+Vector3.Up*60;
        if(gear!=last||rotation!=angle||revision!=clones.Revision)
        {
            revision=clones.Revision;
            angle=rotation;
            last=gear;
            model.Parts.Clear();
            if(!soldier.Draw(clones,GameObject,gear,floor,heading+angle))
                model.AddUniform(gear,new(floor.x,floor.y,floor.z),heading+angle);
            if(Studio)model.AddPlinth(new(0,0,-1));
            parts.Paint(model.Parts);
        }
        hud.Status=status;
        hud.PreviewSource=clones.Describe(gear);
        hud.Events=hud.PreviewSource+(Studio?"":$"   /   площадка {location+1} из {spots.Count}")+"\n"+
            Rules.Ranks[gear.Rank]+"   /   "+Rules.Jobs[gear.Job]+"   /   "+Formation.Catalog[gear.Division].Name;
        if(review.Recruit.Notice.Length>0)
        {
            hud.Toast=review.Recruit.Notice;
            review.Recruit.Notice="";
            toastUntil=Time.Now+3;
        }
    }
    void Handle(string op,int token,int index,string input)
    {
        if(review==null)return;
        if(op=="close")review.Menu.Close();
        else if(op=="click")review.Menu.Click(token,index,input);
        Refresh();
    }
    protected override void OnUpdate()
    {
        if(hud==null)return;
        if(!started&&Time.Now>=startAt){started=true;_=BeginReview();}
        if(review==null)return;
        if(Time.Now>toastUntil)hud.Toast="";
        if(Input.Keyboard.Pressed("home")){ResetReview();return;}
        if(Input.Keyboard.Pressed("c"))
        {
            clones.Enabled=clones.Count>0&&!clones.Enabled;
            last=null;
        }
        else if(Input.Keyboard.Pressed("tab"))review.Menu.Close();
        else if(Input.Keyboard.Pressed("f1"))review.Menu.Show("orders");
        else if(Input.Keyboard.Pressed("f2"))review.Menu.Show("outfit");
        else if(Input.Keyboard.Pressed("f3"))review.NextJob();
        else if(Input.Keyboard.Pressed("f4"))review.Transfer();
        else if(Input.Keyboard.Pressed("r"))review.Promote();
        else if(Input.Keyboard.Pressed("k"))review.ToggleSupport();
        else if(Input.Keyboard.Pressed("j"))review.Unlock();
        else if(Input.Keyboard.Pressed("v")){location=(location+1)%spots.Count;last=null;}
        else if(Input.Keyboard.Pressed("u")&&hud.Menu==null){angle=(angle+45)%360;last=null;}
        else if(revision==clones.Revision)return;
        Refresh();
    }
    protected override void OnDestroy()
    {
        if(hud!=null)Mouse.Visibility=MouseVisibility.Auto;
    }
}
