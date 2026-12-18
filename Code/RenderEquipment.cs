using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Sandbox;
using static Sandbox.Internal.GlobalGameNamespace;

namespace Rayon;

internal sealed partial class Client
{
    readonly Dictionary<Fixture,Model> props=new();
    readonly CloneView walkSelf=new();
    readonly DeckArt walkArmor=new();
    Batch walkBody;
    readonly FieldGuard testGuard=new();
    bool shoulder,bodyVisible,trial;
    float walkPhase;
    PointLight key,rim;
    async Task LoadProps(Sandbox.Mounting.BaseGameMount mount)
    {
        foreach(var type in Enum.GetValues<Fixture>())
        {
            try
            {
                string path=ShipEquipment.Path(type);
                if(mount.GetByPath(path)==null)continue;
                var m=await Model.LoadAsync(path);
                if(!root.IsValid())return;
                if(m==null||m.IsError||m.Bounds.Size.z<=0||m.Bounds.Size.x<=0||m.Bounds.Size.y<=0 || !float.IsFinite(m.Bounds.Size.Length))continue;
                props[type]=m;
            }
            catch(Exception e)
            {
                Log.Warning("[RDU100] fixtures.failed • "+type+" • "+e.GetType().Name);
            }
        }
        GarrisonHost.TraceStage(props.Count==Enum.GetValues<Fixture>().Length?"fixtures.ready":"fixtures.partial");
    }
    bool Place(Fixture type,P at,float floor,float yaw,float height,float width=0,float depth=0)
    {
        if(!props.TryGetValue(type,out var m))return false;
        if(modelCount==models.Count)models.Add(Node().Components.Create<ModelRenderer>());
        var r=models[modelCount++];
        r.Enabled=true;r.Model=m;r.MaterialOverride=null;r.Tint=Color.White;
        var b=m.Bounds;var size=b.Size;
        float k=height/size.z;
        r.LocalScale=new(width>0?width/size.x:k,depth>0?depth/size.y:k,k);
        r.LocalRotation=new Angles(0,yaw,0).ToRotation();
        r.LocalPosition=new Vector3(at.X,at.Y,floor)-r.LocalRotation*(new Vector3(b.Center.x,b.Center.y,b.Mins.z)*r.LocalScale);
        return true;
    }
    bool PropAt(Port t,P at)
    {
        float distance=at.Distance(t.At);
        if(distance>1250)return true;
        if(ShipEquipment.Dock(t) is not Fixture type)return false;
        float height=type switch {Fixture.Storage=>25,Fixture.Cargo or Fixture.Supply=>26,Fixture.Power=>32,Fixture.Projector=>37,_=>46};
        float bottom=fixtureZ+(t.Shape=="held"?32:0);
        if(!Place(type,t.At,bottom,90,height))return false;
        if(type==Fixture.Projector)Place(Fixture.Galaxy,t.At,bottom+height+6,Time.Now*11,9);
        if(distance<280)Label(t.At,height+25,t.Name,White);
        return true;
    }
    void StationProp(Hatch h,P at,bool lit)
    {
        float z=h.Terminal.Z;
        float yaw=h.W>h.D?(h.Service>0?-90:90):(h.Service>0?180:0);
        var type=ShipEquipment.Console(h.Room);
        float height=type switch {Fixture.Storage=>32,Fixture.Projector=>40,_=>49};
        if(!Place(type,at,z,yaw,height))
        {
            Box(at,z+3,28,26,6,Dark,yaw);
            Box(at,z+20,14,16,34,"#384957",yaw);
            Box(at,z+40,19,30,15,"#435F71",yaw);
            Box(at+P.Heading(yaw)*10,z+41,2,23,9,lit?Aqua:Orange,yaw);
        }
        else if(type==Fixture.Projector)Place(Fixture.Galaxy,at,z+45,Time.Now*11,10);
        Box(at,z+1,36,32,1,lit?Aqua:Orange,yaw);
    }
    void DrawHatch(Hatch h,float height,bool access)
    {
        float yaw=h.W>h.D?0:90;
        float width=Math.Max(h.W,h.D);
        float floor=h.Z+h.H-height;
        int leaves=width>=110?2:1;
        // Keep the visual aperture aligned with the authoritative door fraction.
        for(int i=0;i<leaves;i++)
        {
            var at=h.At+P.Heading(yaw)*((i-(leaves-1)*.5f)*width/leaves);
            if(!Place(Fixture.Door,at,floor,yaw+180*i,height,width/leaves,Math.Min(h.W,h.D)))
            {
                Box(at,floor+height/2,width/leaves,Math.Min(h.W,h.D),height,Dark,yaw);
                Box(at,floor+height*.56f,width/leaves*.78f,Math.Min(h.W,h.D)+1,height*.71f,"#43586B",yaw);
            }
        }
        Box(h.At,floor+1,h.W+1,h.D+1,2,access?Aqua:"#FF5968");
    }
    void WalkCamera(bool moving)
    {
        var foot=new Point3(camera,cameraZ);
        var eyeAt=foot+new Point3(0,0,62);
        eye.LocalPosition=Vec(eyeAt);
        if(page==null && nav?.Open!=true && Input.Keyboard.Pressed("u"))
        {
            shoulder=!shoulder;
            GarrisonHost.TraceStage(shoulder?"camera.shoulder":"camera.eyes");
        }
        if(page==null && nav?.Open!=true && Input.Keyboard.Pressed("f7"))
        {
            trial=!trial;
            if(trial)shoulder=true;
            notice=trial?"Локальная примерка • Полевая броня 88":"Уставная форма";
            noticeUntil=Time.Now+3;
        }
        bool show=shoulder && me!=null && !enclosed;
        if(show)
        {
            var pose=Pose.Facing(eyeAt,yaw,pitch);
            var boom=pose.At(-91,-19,11);
            var trace=host.Scene.Trace.Ray(Vec(eyeAt),Vec(boom)).Size(new Vector3(10,10,10)).Run();
            float limit=ShipEquipment.Boom(eyeAt,boom,world.Hatches);
            if(trace.Hit)limit=Math.Min(limit,trace.Fraction);
            show=!trace.StartedSolid && limit>.38f;
            if(show)
            {
                eye.LocalPosition=Vec(eyeAt+(boom-eyeAt)*(limit-.04f));
                if(moving)walkPhase+=Time.Delta*9;
                bool mounted=trial && testGuard.Show(root,Vec(foot),yaw,moving?"walk":"stand");
                if(mounted)walkSelf.Hide();
                else
                {
                    if(trial)
                    {
                        trial=false;
                        notice="Не загружена Полевая броня 88 • откройте guard.vmdl в ModelDoc";
                        noticeUntil=Time.Now+5;
                    }
                    testGuard.Hide();
                    mounted=walkSelf.Draw(clones,root,me.Garb,Vec(foot),yaw,moving?"walk_all":"idle_all_01");
                }
                if(!mounted)
                {
                    walkBody??=new Batch(root,Material.Load("materials/dev/primary_white.vmat"),Material.Load("materials/dev/primary_white_emissive.vmat"));
                    walkArmor.Parts.Clear();
                    walkArmor.AddUniform(me.Garb,foot,yaw,false,moving?MathF.Sin(walkPhase):0);
                    walkBody.Paint(walkArmor.Parts);
                }
                else ClearWalkBody();
            }
        }
        if(!show && bodyVisible)HideWalker();
        bodyVisible=show;
        if(key==null)
        {
            key=Node().Components.Create<PointLight>();
            rim=Node().Components.Create<PointLight>();
            key.Shadows=rim.Shadows=false;
            key.Radius=205;rim.Radius=145;
        }
        var front=Point3.Aim(yaw,0);var side=Point3.Aim(yaw+90,0);
        key.LocalPosition=Vec(eyeAt+front*43+side*35+new Point3(0,0,22));
        rim.LocalPosition=Vec(eyeAt-front*49-side*41);
        key.LightColor=world?.Dark==true?"#FC6846":"#C1DFF1";
        rim.LightColor="#45DCD4";
        key.Enabled=!enclosed;rim.Enabled=show;
    }
    void ClearWalkBody()
    {
        if(walkBody==null||walkArmor.Parts.Count==0)return;
        walkArmor.Parts.Clear();walkBody.Paint(walkArmor.Parts);
    }
    void HideWalker()
    {
        if(bodyVisible){testGuard.Hide();walkSelf.Hide();ClearWalkBody();bodyVisible=false;}
        if(key!=null){key.Enabled=false;rim.Enabled=false;}
    }
}

internal sealed partial class Client
{
    bool beacon=true;
    void DrawGuide(Point3 feet)
    {
        if(!beacon || me==null || nav.Target==null || nav.Steps.Count==0 || Passage.Riding(feet)>=0)return;
        var target=nav.Next().At;
        if(feet.Flat().Distance(target.Flat())<18)return;
        var dir=(target.Flat()-feet.Flat()).Unit();
        var pivot=feet+new Point3(0,0,55);
        var end=pivot+new Point3(dir*67+new P(-dir.Y,dir.X)*19,2+1.6f*MathF.Sin(Time.Now*2.7f));
        float distance=ShipEquipment.Boom(pivot,end,world.Hatches);
        var hit=host.Scene.Trace.Ray(Vec(pivot),Vec(end)).Size(new Vector3(18,18,16)).Run();
        if(hit.StartedSolid)return;
        if(hit.Hit)distance=Math.Min(distance,hit.Fraction);
        if(distance<.55f)return;
        var pos=pivot+(end-pivot)*(distance-.07f);
        float angle=MathF.Atan2(dir.Y,dir.X)*180/MathF.PI;
        uniforms.AddBeacon(pos,angle+180,Time.Now,world.Dark);
    }
}
