using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Sandbox;
using Sandbox.Animation;
using static Sandbox.Internal.GlobalGameNamespace;

namespace Rayon;

// Per-client and per-scene. Only load a visible model, one at a time. Completing
// a slow import never changes the selected soldier, it only fills the cache.
internal sealed class CloneWardrobe
{
    readonly HashSet<CloneKit> present=new();
    readonly Dictionary<CloneKit,Model> models=new();
    readonly Dictionary<(CloneKit,string),Graph> poses=new();
    CloneKit pending;
    public int Revision {get;private set;}
    public int Count=>present.Count;
    public bool Enabled;
    public bool Has(Uniform gear)=>CloneKit.For(gear) is { } kit && present.Contains(kit);

    public void Scan(Sandbox.Mounting.BaseGameMount mount)
    {
        foreach(var kit in CloneKit.All)
            if(mount.GetByPath(kit.Path)!=null)present.Add(kit);
        Enabled=Count>0;
        Revision++;
        GarrisonHost.TraceStage(Count==0?"clones.missing":Count==CloneKit.All.Length?"clones.indexed":"clones.partial");
    }

    async Task Import(CloneKit kit)
    {
        pending=kit;
        try
        {
            var mesh=await Model.LoadAsync(kit.Path);
            if(mesh==null||mesh.IsError||!float.IsFinite(mesh.Bounds.Size.z)||mesh.Bounds.Size.z<1)
                throw new InvalidOperationException("Bad model bounds");
            models[kit]=mesh;
            GarrisonHost.TraceStage("clones.loaded");
        }
        catch(Exception ex)
        {
            Reject(kit,ex);
        }
        finally
        {
            pending=null;
            Revision++;
        }
    }
    public void Reject(CloneKit kit,Exception ex)
    {
        models[kit]=null;
        Log.Warning("[RDU094] clones.failed • "+kit.Title+" / "+ex.GetType().Name);
    }
    public Model Get(CloneKit kit)
    {
        if(!Enabled||kit==null||!present.Contains(kit))return null;
        if(models.TryGetValue(kit,out var mesh))return mesh;
        if(pending==null)_=Import(kit);
        return null;
    }
    public string Describe(Uniform u)
    {
        if(!Enabled)return Count==0?"Феникс  /  нет моделей Workshop":"Феникс  /  C  •  модели Workshop";
        var kit=CloneKit.For(u);
        if(kit==null)return "Феникс  /  форма закреплена уставом";
        if(!present.Contains(kit))return "Феникс  /  нужна подписка "+kit.Pack;
        if(!models.TryGetValue(kit,out var model))return "Загрузка  /  "+kit.Title;
        if(model==null)return "Феникс  /  ошибка модели "+kit.Pack;
        string mode=poses.TryGetValue((kit,"idle_all_01"),out var pose)&&pose==null?"  •  без анимации":"";
        return kit.Title+mode+"  /  C  •  форма Феникса";
    }
    public Graph Pose(CloneKit kit,string name)
    {
        if(poses.TryGetValue((kit,name),out var graph))return graph;
        try
        {
            // Source 1 publishes the skeleton and clips as children of the
            // loaded model. Reuse its animations without exporting any assets.
            var skeleton=Skeleton.Load(kit.Path+"/skeleton.skel");
            var clip=Clip.Load(kit.Path+"/"+name+".anim");
            if(skeleton!=null&&!skeleton.IsError&&clip!=null&&!clip.IsError)
            {
                var builder=Graph.Builder;
                builder.WithSkeleton(skeleton);
                graph=builder.Create(builder.Clip(clip,new(){Looping=true,SampleRootMotion=false}));
                if(graph?.IsError==true)graph=null;
            }
        }
        catch(Exception ex)
        {
            Log.Warning("[RDU094] clones.clip • "+ex.GetType().Name);
        }
        if(graph==null)
        {
            GarrisonHost.TraceStage("clones.static");
            if(name!="idle_all_01")graph=Pose(kit,"idle_all_01");
        }
        poses[(kit,name)]=graph;
        return graph;
    }
}

internal sealed class CloneView
{
    SkinnedModelRenderer renderer;
    Uniform last;
    string pose;
    int actor;
    P previous;
    public bool Moved(int id,P at)
    {
        bool moved=actor==id&&previous.Distance(at)>.2f;
        actor=id;
        previous=at;
        return moved;
    }
    public void Hide()
    {
        if(renderer!=null)renderer.Enabled=false;
    }

    public bool Draw(CloneWardrobe wardrobe,GameObject parent,Uniform u,Vector3 foot,float yaw,string action="idle_all_01")
    {
        if(!wardrobe.Enabled){Hide();return false;}
        var kit=CloneKit.For(u);
        var mesh=wardrobe.Get(kit);
        if(mesh==null){Hide();return false;}
        try
        {
            renderer??=new GameObject(parent){NetworkMode=NetworkMode.Never}.Components.Create<SkinnedModelRenderer>();
            renderer.Enabled=true;
            if(renderer.Model!=mesh)
            {
                renderer.Model=mesh;
                pose=null;
                last=null;
            }
            if(last!=u)
            {
                kit.Dress(u,(name,index)=>{
                    if((mesh.Parts.Get(name)?.Choices.Count??0)<=index)
                        throw new InvalidOperationException("Unknown bodygroup "+name);
                    renderer.SetBodyGroup(name,index);
                });
                last=u;
            }
            if(pose!=action)
            {
                var graph=wardrobe.Pose(kit,action);
                renderer.UseAnimGraph=graph!=null;
                if(graph!=null)renderer.Animation.Graph=graph;
                pose=action;
            }
            renderer.LocalRotation=new Angles(0,yaw,0).ToRotation();
            // The chosen player models have their origin at the feet. Do not
            // scale the skeleton by the changing extents of the attachments.
            renderer.LocalPosition=foot;
            return true;
        }
        catch(Exception ex)
        {
            Hide();
            wardrobe.Reject(kit,ex);
            return false;
        }
    }
}
