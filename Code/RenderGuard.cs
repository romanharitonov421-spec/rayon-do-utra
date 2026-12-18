using Sandbox;
using System;
using System.Linq;
using static Sandbox.Internal.GlobalGameNamespace;

namespace Rayon;

// The field test uses the same rig in the gallery and on the local walk camera.
// Displaying it never changes the issued uniform or other players' characters.
internal sealed class FieldGuard
{
    const string File="models/phoenix/guard/guard.vmdl";
    SkinnedModelRenderer renderer;
    string active;
    bool failed;
    float waitUntil;

    public void Hide()
    {
        if(renderer!=null)renderer.Enabled=false;
    }

    public bool Show(GameObject parent,Vector3 feet,float yaw,string action)
    {
        if(failed)return false;
        try
        {
            if(renderer==null)
            {
                var model=Model.Load(File);
                if(model==null || model.IsError || !float.IsFinite(model.Bounds.Size.z) || model.Bounds.Size.z<=0)
                    throw new InvalidOperationException("guard.vmdl");
                var node=new GameObject(parent){NetworkMode=NetworkMode.Never};
                renderer=node.Components.Create<SkinnedModelRenderer>();
                renderer.Model=model;
                renderer.UseAnimGraph=false;
                renderer.LocalScale=Vector3.One*(71f/model.Bounds.Size.z);
                waitUntil=Time.Now+3;
                GarrisonHost.TraceStage("guard.loaded");
            }
            renderer.Enabled=true;
            renderer.LocalPosition=feet;
            renderer.LocalRotation=new Angles(0,yaw,0).ToRotation();
            if(action!=active)
            {
                var sequence=renderer.Sequence;
                var names=sequence.SequenceNames;
                if(!names.Any() && Time.Now<waitUntil)return true; // Renderer may not have a scene model yet.
                if(!names.Contains(action))throw new InvalidOperationException(action);
                sequence.Name=action;
                sequence.Looping=true;
                active=action;
            }
            return true;
        }
        catch(Exception ex)
        {
            failed=true;
            Hide();
            Log.Warning("[RDU100] guard.failed • "+action+" • "+ex.GetType().Name);
            return false;
        }
    }
}
