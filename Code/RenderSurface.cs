using Sandbox;
using System.Collections.Generic;

namespace Rayon;

internal static class RenderSurface
{
    static readonly Dictionary<Form,Model> models=new();
    public static Model Get(Form shape)
    {
        if(models.TryGetValue(shape,out var model))return model;
        var vertices=new List<Vertex>();
        foreach(var face in Surface.Build(shape))
        {
            var n=new Vector3(face.Normal.X,face.Normal.Y,face.Normal.Z);
            var t=Vector3.Cross(n,System.Math.Abs(n.z)<.95f?Vector3.Up:Vector3.Forward).Normal;
            void Emit(Point3 p,float u,float v)
            {
                vertices.Add(new Vertex(new Vector3(p.X,p.Y,p.Z),n,new Vector4(t,1),new Vector2(u,v)));
            }
            Emit(face.A,0,0);Emit(face.B,1,0);Emit(face.C,0,1);
        }
        var mesh=new Mesh(Material.Load("materials/dev/primary_white.vmat"));
        mesh.CreateVertexBuffer<Vertex>(vertices.Count,vertices);
        mesh.Bounds=new BBox(new Vector3(-.5f),new Vector3(shape==Form.Cuirass?.54f:.5f,.5f,.5f));
        model=Model.Builder.AddMesh(mesh).Create();
        models.Add(shape,model);
        return model;
    }
}
