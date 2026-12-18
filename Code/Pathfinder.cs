using System;

namespace Rayon;

public sealed partial class DeckArt
{
    // P-8 service beacon. Local X is the optical axis, with two independently
    // banked duct assemblies. All positions are relative to the optical head.
    public void AddBeacon(Point3 at,float yaw,float time,bool warning=false)
    {
        string signal=warning?Amber:Teal;
        const string ivory="#DBE4E2",gold="#E29138",glass="#0B1920",alloy="#48606B";
        var body=Pose.Facing(at,yaw,2*MathF.Sin(time*1.6f),3*MathF.Sin(time*1.9f));
        pose=body;
        Box(-1,0,0,13,11,10,glass,shape:Form.Pod);
        Box(-2,0,2.1f,12,11.3f,7,ivory,shape:Form.Pod);
        Box(-2,0,-2.5f,11.5f,10.8f,5.9f,alloy,shape:Form.Pod);
        Box(-3,0,5.1f,6,2.5f,1.3f,gold,shape:Form.Wing);
        Box(-7.3f,0,0,3.8f,7.3f,7.3f,glass,shape:Form.Tube);
        for(int i=0;i<4;i++)Box(-8.1f+i*.65f,0,0,.32f,7.9f,7.9f,i==0?gold:alloy,shape:Form.Tube);
        Box(-9,0,0,.45f,5,5,signal,true,shape:Form.Tube);
        Box(3,0,0,5.5f,10.6f,10.6f,ivory,shape:Form.Tube);
        Box(5.5f,0,0,1.1f,9.3f,9.3f,gold,shape:Form.Tube);
        Box(6.1f,0,0,1.5f,8.5f,8.5f,glass,shape:Form.Tube);
        Box(6.86f,0,0,.5f,7.1f,7.1f,signal,true,shape:Form.Tube);
        Box(7.1f,0,0,1.1f,6.1f,6.1f,glass,shape:Form.Tube);
        Box(7.44f,0,0,1.5f,4.7f,4.7f,"#217781",false,true);
        Box(8,0,0,.75f,2.6f,2.6f,signal,true,true);
        Box(8.33f,.34f,.45f,.34f,1,1,White,true,true);
        for(int i=0;i<8;i++)
        {
            pose=body.Bank(45*i+time*19);
            Box(6.9f,0,3.99f,.31f,.46f,.48f,alloy,shape:Form.Tube);
        }
        foreach(int s in new[]{-1,1})
        {
            pose=body;
            Ray(body.At(-2,4*s,1),body.At(0,8*s,.6f),2.3f,alloy,false);
            Ray(body.At(-4,4*s,-1),body.At(-3,8*s,.6f),1.25f,glass,false);
            pose=Pose.Facing(body.At(-1,8.6f*s,.5f),yaw,3+6*MathF.Sin(time*2.4f+s),s*13);
            Box(0,0,0,12,4,4,ivory,shape:Form.Pod);
            Box(1,0,1,7,4.22f,2.6f,gold,shape:Form.Wing);
            Box(-5,0,0,4,3.8f,3.8f,alloy,shape:Form.Tube);
            Box(-7,0,0,.4f,3,3,signal,true,shape:Form.Tube);
            Box(5,0,0,2,3.2f,3.2f,glass,shape:Form.Tube);
            Box(6,0,0,.33f,2.1f,2.1f,signal,true,shape:Form.Tube);
            for(int j=0;j<4;j++)Box(-3+j*.9f,s*2.15f,0,.4f,.3f,1.55f,glass);
            var elbow=body.At(2,5.6f*s,-5.7f);
            Ray(body.At(-1,3*s,-3),elbow,1.32f,ivory,false);
            Ray(elbow,body.At(5,4.7f*s,-6.1f),.9f,alloy,false);
        }
        pose=body;
        Ray(body.At(-4,2,4),body.At(-6,2,9),.48f,glass,false);
        Box(-6,2,9,1,1,1,signal,true,true);
    }
}

public static class Briefing
{
    public static string Assignment(int flags)=>((flags>>16)&15) switch {
        2=>"01   Академия   •   Получите маршрутный лист",
        3=>"02   Медблок   •   Заберите аптечку",
        1=>"03   Ангар   •   Передайте аптечку экипажу",
        _=>"Смена   •   M выбирает следующую цель"
    };
}
