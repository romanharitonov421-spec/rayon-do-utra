using System;
using Sandbox;
using static Sandbox.Internal.GlobalGameNamespace;

namespace Rayon;

// Offline showroom. No lobby, archive, Workshop downloads or player permissions.
public sealed class FleetGallery : Component
{
    readonly DeckArt art=new();
    Client.Batch parts;
    CameraComponent eye;
    Display hud;
    readonly FieldGuard guard=new();
    static readonly string[] Actions=["stand","walk","scan"];
    int index,action;
    bool closeup;
    float angle,tilt,zoom;
    bool spin;

    protected override void OnStart()
    {
        if(Scene.IsEditor || Application.IsDedicatedServer)return;
        GameObject Node()=>new(GameObject){NetworkMode=NetworkMode.Never};
        var stage=Node();
        parts=new Client.Batch(stage,Material.Load("materials/dev/primary_white.vmat"),Material.Load("materials/dev/primary_white_emissive.vmat"));
        eye=Node().Components.Create<CameraComponent>();
        eye.IsMainCamera=true;eye.FieldOfView=48;eye.ZNear=.5f;eye.ZFar=1800;
        eye.BackgroundColor="#08141F";
        var sun=Node().Components.Create<DirectionalLight>();
        sun.WorldRotation=new Angles(52,147,0).ToRotation();
        sun.LightColor="#FFE5C1";sun.SkyColor="#93BEDB";
        var rim=Node().Components.Create<PointLight>();
        rim.WorldPosition=new(-73,35,70);rim.LightColor="#56DCCF";rim.Radius=185;rim.Shadows=false;
        var gui=Node();gui.Components.Create<ScreenPanel>();
        hud=gui.Components.Create<Display>();hud.HideCross=true;
        hud.Hint="1–5   Экспонат      A / D   Поворот      W / S   Масштаб      R   Сброс      Пробел   Вращение";
        Choose(1);
        GarrisonHost.TraceStage("gallery.ready");
    }
    void Choose(int n)
    {
        guard.Hide();
        closeup=false;action=0;
        index=n;angle=n switch {0=>-39,2=>-51,3=>68,4=>-29,_=>24};
        tilt=n==2?25:n==0?14:7;zoom=1;spin=false;
        hud.Status="ФЕНИКС   /   "+Exhibits.Titles[n];
        hud.Events=Exhibits.Details[n];hud.Guide=$"0{n+1}     /     05";
        if(n==1)
        {
            art.Parts.Clear();
            hud.Guide="E   Анимация      F   Крупный план";
            hud.Status="ФЕНИКС   /   Полевая броня 88";
        }
        else Exhibits.Build(art,n,Time.Now);
        parts.Paint(art.Parts);
    }
    protected override void OnUpdate()
    {
        if(eye==null)return;
        for(int i=0;i<5;i++)if(Input.Keyboard.Pressed((i+1).ToString()))Choose(i);
        if(Input.Keyboard.Pressed("r"))Choose(index);
        if(Input.Keyboard.Pressed("space"))spin=!spin;
        int Key(string k)=>Input.Keyboard.Down(k)?1:0;
        angle+=(Key("d")-Key("a")+(spin?.19f:0))*Time.Delta*85;
        zoom=Math.Clamp(zoom+(Key("s")-Key("w"))*Time.Delta,.62f,1.6f);
        if(index==1)
        {
            if(Input.Keyboard.Pressed("e"))action=(action+1)%Actions.Length;
            if(Input.Keyboard.Pressed("f"))closeup=!closeup;
            if(!guard.Show(GameObject,Vector3.Zero,0,Actions[action]))
                hud.Events="Откройте models/phoenix/guard/guard.vmdl в ModelDoc и проверьте импорт FBX.";
        }
        if(index is 0 or 2)
        {
            Exhibits.Build(art,index,Time.Now);
            parts.Paint(art.Parts);
        }
        var focus=index switch {1 when closeup=>new Vector3(0,0,57),0=>new Vector3(0,0,0),3=>new Vector3(21,-7,-7),_=>new Vector3(0,0,35)};
        float distance=index switch {1 when closeup=>81,0=>48,2=>238,3=>58,_=>182};
        eye.WorldRotation=new Angles(tilt,angle+180,0).ToRotation();
        eye.WorldPosition=focus-eye.WorldRotation.Forward*(distance*zoom);
    }
}
