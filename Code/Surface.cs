using System;
using System.Collections.Generic;

namespace Rayon;

public enum Form { Panel, Tube, Cuirass, Crown, Visor, Mantle, Pod, Wing, Receiver, Orb }

// Cross sections in model space. Lofted armour and machinery share the same
// triangle data in the engine, asset checks and the portable showcase.
public static class Surface
{
    readonly record struct Ring(float Z,float X,float Y,float Offset=0);
    public readonly record struct Face(Point3 A,Point3 B,Point3 C,Point3 Normal);

    public static List<Face> Build(Form form)
    {
        bool axial=form is Form.Tube or Form.Pod or Form.Receiver;
        int sides=form switch {Form.Panel or Form.Wing or Form.Receiver=>8,Form.Tube or Form.Orb=>20,_=>16};
        float exponent=form switch {Form.Tube or Form.Orb=>1,Form.Visor or Form.Crown or Form.Pod=>.75f,_=>.54f};
        Ring[] rings=form switch {
            Form.Cuirass=>[new(-.5f,.66f,.66f),new(-.28f,.91f,.8f,.03f),new(.16f,1,1,.04f),new(.39f,.94f,.99f),new(.5f,.65f,.7f)],
            Form.Crown=>[new(-.5f,.67f,.7f,.06f),new(-.26f,.96f,.95f),new(.12f,1,1),new(.3f,.93f,.96f),new(.44f,.68f,.72f),new(.5f,.35f,.38f)],
            Form.Visor=>[new(-.5f,.58f,.63f,.08f),new(-.21f,.95f,.97f),new(.31f,1,1),new(.5f,.7f,.92f)],
            Form.Mantle=>[new(-.5f,.9f,.92f),new(-.22f,1,1),new(.18f,.96f,.95f),new(.43f,.69f,.67f),new(.5f,.43f,.41f)],
            Form.Wing=>[new(-.5f,.58f,.72f,-.08f),new(-.25f,1,1),new(.2f,.96f,.99f),new(.5f,.6f,.68f,.11f)],
            Form.Pod=>[new(-.5f,.54f,.6f),new(-.41f,.84f,.78f),new(-.11f,1,1),new(.31f,.95f,.95f),new(.48f,.65f,.65f),new(.5f,.39f,.39f)],
            Form.Receiver=>[new(-.5f,.78f,.78f),new(-.42f,1,1),new(.24f,1,1),new(.5f,.64f,.76f,.06f)],
            Form.Tube=>[new(-.5f,.82f,.82f),new(-.46f,1,1),new(.46f,1,1),new(.5f,.82f,.82f)],
            Form.Orb=>[new(-.5f,.09f,.09f),new(-.46f,.4f,.4f),new(-.35f,.72f,.72f),new(-.19f,.93f,.93f),new(0,1,1),new(.19f,.93f,.93f),new(.35f,.72f,.72f),new(.46f,.4f,.4f),new(.5f,.09f,.09f)],
            _=>[new(-.5f,.9f,.9f),new(-.4f,1,1),new(.4f,1,1),new(.5f,.9f,.9f)]
        };
        var faces=new List<Face>();
        Point3 Orient(float x,float y,float z)=>axial?new(z,x,y):new(x,y,z);
        float Curve(float x)=>MathF.Sign(x)*MathF.Pow(Math.Abs(x),exponent);
        Point3 At(Ring r,int i)
        {
            float a=(i%sides+.5f)*2*MathF.PI/sides;
            float k=.5f/Curve(MathF.Cos(MathF.PI/sides));
            return Orient(k*r.X*Curve(MathF.Cos(a))+r.Offset,k*r.Y*Curve(MathF.Sin(a)),r.Z);
        }
        void Add(Point3 a,Point3 b,Point3 c)
        {
            var u=b-a;var v=c-a;
            var n=new Point3(u.Y*v.Z-u.Z*v.Y,u.Z*v.X-u.X*v.Z,u.X*v.Y-u.Y*v.X);
            faces.Add(new(a,b,c,n*(1/n.Length())));
        }
        for(int i=0;i<sides;i++)
        {
            Add(Orient(rings[0].Offset,0,-.5f),At(rings[0],i+1),At(rings[0],i));
            Add(Orient(rings[^1].Offset,0,.5f),At(rings[^1],i),At(rings[^1],i+1));
            for(int j=1;j<rings.Length;j++)
            {
                var a=At(rings[j-1],i);var b=At(rings[j-1],i+1);
                var c=At(rings[j],i+1);var d=At(rings[j],i);
                Add(a,b,c);Add(a,c,d);
            }
        }
        return faces;
    }
}
