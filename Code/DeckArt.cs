using System;
using System.Collections.Generic;

namespace Rayon;

// Local axes follow the game's +X forward, +Y left, +Z up convention.
public readonly record struct Pose(Point3 Origin,Point3 Forward,Point3 Left,Point3 Up)
{
    public Point3 At(float x,float y,float z)=>Origin+Forward*x+Left*y+Up*z;
    public static Pose Facing(Point3 at,float yaw=0,float pitch=0,float roll=0)
    {
        var front=Point3.Aim(yaw,pitch);
        var left=Point3.Aim(yaw+90,0);
        var up=Point3.Aim(yaw,pitch-90);
        return new Pose(at,front,left,up).Bank(roll);
    }
    public Pose Bank(float degrees)
    {
        if(degrees==0)return this;
        float rad=degrees*MathF.PI/180, s=MathF.Sin(rad),c=MathF.Cos(rad);
        return new(Origin,Forward,Left*c+Up*s,Up*c-Left*s);
    }
}
public readonly record struct MeshPart(Pose Pose,Point3 Size,string Tint,bool Glow,bool Round,Form Shape=Form.Panel);

public sealed partial class DeckArt
{
    const string Hull="#21344B",Plate="#425E78",Black="#0E192C",Rim="#738CA3",Ice="#B4CADB",
        Teal="#56FAEB",Amber="#FFB355",Hot="#FF485F",White="#F2FFFF",Indigo="#8E92FF";
    public readonly List<MeshPart> Parts=new();
    Pose pose;
    void Box(float x,float y,float z,float w,float d,float h,string tint,bool glow=false,bool round=false,Form shape=Form.Panel)
    {
        Parts.Add(new(pose with { Origin=pose.At(x,y,z) },new(w,d,h),tint,glow,round,round && shape==Form.Panel?Form.Orb:shape));
    }
    void Ray(Point3 a,Point3 b,float width,string tint,bool glow=true)
    {
        var dir=b-a;
        float length=dir.Length();
        if(length<.1f)return;
        var center=(a+b)*.5f;
        var rot=Pose.Facing(center,MathF.Atan2(dir.Y,dir.X)*180/MathF.PI,
            -MathF.Atan2(dir.Z,dir.Flat().Length())*180/MathF.PI);
        Parts.Add(new(rot,new(length,width,width),tint,glow,false,Form.Tube));
    }
    public void BuildDeck(bool ship=false)
    {
        Parts.Clear();
        const float span=Deck.Right-Deck.Left,mid=Deck.Left+span/2;
        if(!ship)BuildSky();
        pose=Pose.Facing(new(mid,0,0));
        if(!ship)Box(0,0,-12,span,Deck.Side*2,24,"#202E44");
        // Recessed runway strips, white threshold markers and three distinct lanes.
        for(int i=-5;i<=5;i++)
        {
            Box(i*198,0,.08f,2,1490,.14f,Black);
            Box(0,i*140,.1f,span,2,.18f,Black);
        }
        foreach(int s in new[]{-1,1})
        {
            Box(0,115*s,.25f,span,8,.35f,Plate);
            Box(0,111*s,.5f,span,1.8f,.3f,Teal,true);
            Box(0,s*672,.25f,span,6,.35f,Amber,true);
            for(int i=-5;i<=5;i++)
            {
                Box(i*198,s*135,.4f,68,6,.5f,Rim);
                Box(i*198,s*716,120,31,54,240,Hull);
                Box(i*198,s*684,130,7,4,125,Teal,true);
                Box(i*198,s*738,39,190,20,76,Plate);
                Box(i*198,s*725,76,187,6,6,Rim);
                Box(i*198,s*716,240,170,54,12,Plate);
                Box(i*198,s*690,233,128,6,4,White,true);
            }
            for(int i=-3;i<=3;i++)
            {
                float x=mid+i*296;
                Ray(new(x-39,694*s,3),new(x+32,670*s,3),5,Amber);
                Ray(new(x-52,694*s,3),new(x+19,670*s,3),5,Amber);
            }
            Box(0,s*754,165,span,18,330,Black);
            Box(0,s*739,300,span,10,8,Indigo,true);
            for(int x=-900;x<=925;x+=300)
            {
                Box(x,s*728,325,45,56,68,Plate);
                Ray(new(mid+x,s*706,299),new(mid+x,s*440,405),17,Hull,false);
            }
        }
        foreach(int s in new[]{-1,1})
        {
            pose=Pose.Facing(new(s==1?Deck.Right:Deck.Left,0,0),s==1?0:180);
            string tint=s==1?Hot:Teal;
            Box(8,0,175,16,1490,350,Hull);
            Box(-6,0,329,15,1490,14,Plate);
            for(int i=-2;i<=2;i++)
            {
                Box(12,i*282,377,33,64,88,Black);
                Box(12,i*282,421,36,64,5,tint,true);
                Box(10,i*282,452,6,6,64,Rim);
                Box(10,i*282,484,9,9,9,tint,true);
            }
            for(int lane=-1;lane<=1;lane++)
            {
                float y=lane*455;
                Box(-4,y,130,8,382,260,Black);
                Box(-10,y,119,8,335,238,"#182B43");
                for(int row=0;row<8;row++)Box(-15,y,20+row*28,3,331,3,Hull);
                foreach(int f in new[]{-1,1})
                {
                    Box(-21,y+f*185,123,40,26,246,Plate);
                    Box(-42,y+f*186,117,4,5,201,tint,true);
                    Box(-18,y+f*9,117,4,5,208,Rim);
                }
                Box(-24,y,251,45,405,23,Plate);
                Box(-48,y,251,4,218,7,tint,true);
                for(int j=0;j<lane+2;j++)Box(-14,y+(j-lane*.5f-.5f)*26,288,5,13,35,Ice);
            }
        }
        // Only the central hull of each barricade is solid. Edge strips stay within its footprint.
        foreach(var b in Deck.Cover)
        {
            pose=Pose.Facing(new Point3(b.At,0));
            float w=b.W,d=b.D,h=b.H;
            var trim=h>100?Amber:Teal;
            Box(0,0,h*.5f,w,d,h,Hull);
            Box(0,0,h-4,w+1,d+1,8,Rim);
            Box(0,0,h-10,w+2,d+2,3,trim,true);
            Box(0,0,6,w+2,d+2,12,Black);
            foreach(int s in new[]{-1,1})
            {
                Box(s*w*.5f,0,h*.5f,2,d-20,h*.48f,Plate);
                Box(s*w*.5f,d*.42f,h*.52f,4,8,h*.68f,Black);
                Box(s*w*.5f,-d*.42f,h*.52f,4,8,h*.68f,Black);
                Box(s*(w*.5f+2),d*.30f,h*.26f,2,12,4,Ice);
                Box(s*(w*.5f+1),0,h*.5f,2,d*.48f,4,Black);
                Box(s*(w*.5f+2),0,h*.5f,2,d*.21f,2,trim,true);
                Box(0,d*.5f*s,h*.5f,w*.72f,2,h*.45f,Plate);
            }
        }
        foreach(var v in Deck.Stations)
        {
            pose=Pose.Facing(new Point3(v,0));
            Box(0,0,1.5f,123,123,3,Black);
            Box(0,0,3.4f,105,105,1,Teal,true);
            Box(0,0,4.1f,97,97,1,Hull);
            Box(0,0,5,67,17,1,Teal,true);
            Box(0,0,5,17,67,1,Teal,true);
        }
        pose=Pose.Facing(Deck.Reactor);
        Box(0,0,-58,113,113,16,Plate);
        Box(0,0,-46,88,88,8,Teal,true);
        Box(0,0,48,88,88,12,Plate);
        Box(0,0,56,59,59,6,Teal,true);
        for(int i=0;i<4;i++)
        {
            pose=Pose.Facing(Deck.Reactor,45+i*90);
            Box(52,0,0,14,14,112,Rim);
            Box(60,0,0,2,5,73,Teal,true);
        }
    }
    void BuildSky()
    {
        // An orbital skyline outside the bounds, beyond every playable firing lane.
        pose=Pose.Facing(new(0,0,0));
        var stars=new Random(918);
        for(int i=0;i<130;i++)
        {
            float radius=i%11==0?13:stars.Next(4,9);
            Box(10500,stars.Next(-4400,4400),stars.Next(585,2530),4,radius,radius,i%4==0?Teal:Ice,true);
        }
        var planet=new Point3(9870,-1120,1120);
        pose=Pose.Facing(planet);
        Box(0,0,0,1290,1560,1560,"#8CCFFF",true,true);
        Box(-55,-26,-10,1290,1540,1540,"#4777BA",true,true);
        Box(-118,-95,-66,1290,1480,1480,"#244174",true,true);
        Box(-186,-163,-91,1290,1390,1390,"#18284F",true,true);
        var orbit=pose.Bank(-12);
        for(int j=0;j<2;j++)
        {
            float radius=1010+j*90;
            for(int i=0;i<32;i++)
            {
                float a=i*MathF.PI/16,b=(i+1)*MathF.PI/16;
                Point3 Ring(float rad)=>orbit.At(MathF.Sin(rad)*radius,MathF.Cos(rad)*radius,MathF.Sin(rad)*radius*.16f);
                Ray(Ring(a),Ring(b),j==0?22:5,j==0?"#81A1D4":"#EDD1B3");
            }
        }
    }
}
