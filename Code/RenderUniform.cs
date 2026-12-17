using System;
using System.Collections.Generic;
using Sandbox;

namespace Rayon;

internal sealed partial class Client
{
    readonly DeckArt uniforms=new(),fitting=new();
    readonly List<ModelRenderer> nativeCrew=new();
    // Only named project assets can override the prototypes. No file paths come from a client.
    readonly Model[] uniformsByModel=new Model[3];
    int nativeCount;
    Batch uniformMeshes,previewMeshes;
    GameObject stage;
    ModelRenderer nativePreview;
    static readonly Point3 Plinth=new(15200,0,0);
    static readonly string[] Socket=["helmet","shoulder","pack","paint"];
    void SetupUniforms()
    {
        stage=Node();
        var metal=Material.Load("materials/dev/primary_white.vmat");
        var light=Material.Load("materials/dev/primary_white_emissive.vmat");
        uniformMeshes=new Batch(root,metal,light);
        previewMeshes=new Batch(stage,metal,light);
        nativePreview=new GameObject(stage){NetworkMode=NetworkMode.Never}.Components.Create<ModelRenderer>();
        stage.Enabled=false;
        for(int i=0;i<uniformsByModel.Length;i++)
        {
            string path=$"models/phoenix/kit{i}.vmdl";
            if(!FileSystem.Mounted.FileExists(path) && !FileSystem.Mounted.FileExists(path+"_c"))continue;
            var m=Model.Load(path);
            if(m==null||m.IsError||m.Bounds.Size.z<=0)continue;
            bool valid=true;
            foreach(string socket in Socket)
            {
                int count=m.Parts.Get(socket)?.Choices.Count??0;
                if(count<(socket=="paint"?5:3)){valid=false;break;}
            }
            if(valid)uniformsByModel[i]=m;
            else GarrisonHost.TraceStage("outfit.fallback");
        }
    }
    void Dress(ModelRenderer r,Outfit o,Point3 foot,float yaw)
    {
        var m=uniformsByModel[o.Model];
        r.Enabled=true;
        r.Model=m;
        r.WorldRotation=new Angles(0,yaw,0).ToRotation();
        float k=71/m.Bounds.Size.z;
        r.WorldScale=new(k,k,k);
        r.WorldPosition=Vec(foot)-r.WorldRotation*new Vector3(m.Bounds.Center.x,m.Bounds.Center.y,m.Bounds.Mins.z)*k;
        for(int i=0;i<Socket.Length;i++)r.SetBodyGroup(Socket[i],o.Value(i+1));
    }
    void DrawUniform(Actor q,bool crouch)
    {
        float distance=camera.Distance(q.At);
        if(distance>1800)return;
        var foot=new Point3(q.At,0);
        if(!crouch && uniformsByModel[q.Garb.Look.Model]!=null)
        {
            if(nativeCount==nativeCrew.Count)nativeCrew.Add(Node().Components.Create<ModelRenderer>());
            Dress(nativeCrew[nativeCount++],q.Garb.Look,foot,q.Yaw);
            uniforms.AddInsignia(q.Garb,foot,q.Yaw,detailed:distance<380);
            return;
        }
        uniforms.AddUniform(q.Garb,foot,q.Yaw,crouch,detailed:distance<380);
    }
    void EndUniforms()
    {
        uniformMeshes.Paint(uniforms.Parts);
        for(int i=nativeCount;i<nativeCrew.Count;i++)nativeCrew[i].Enabled=false;
    }
    void Fit(Screen menu)
    {
        stage.Enabled=menu?.Preview!=null;
        if(!stage.Enabled)
        {
            if(fight==null)eye.FieldOfView=85;
            return;
        }
        fitting.Parts.Clear();
        var kit=menu.Preview;
        var look=kit.Look;
        var pivot=Plinth+new Point3(0,0,1);
        nativePreview.Enabled=uniformsByModel[look.Model]!=null;
        if(nativePreview.Enabled)
        {
            Dress(nativePreview,look,pivot,180+menu.Angle);
            fitting.AddInsignia(kit,pivot,180+menu.Angle);
        }
        else fitting.AddUniform(kit,pivot,180+menu.Angle);
        fitting.AddPlinth(Plinth);
        previewMeshes.Paint(fitting.Parts);
    }
    void FittingCamera()
    {
        eye.WorldRotation=Rotation.Identity;
        eye.FieldOfView=63;
        eye.WorldPosition=Vec(Plinth+new Point3(-148,41,38));
        eye.BackgroundColor="#091727";
    }
}
