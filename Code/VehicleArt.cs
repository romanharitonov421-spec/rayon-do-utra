using System;

namespace Rayon;

public sealed partial class DeckArt
{
    public void AddSkiff(VehicleState craft,float time,bool driving)
    {
        if(driving)return;
        var glow=craft.Hull==0?Black:craft.Lock>0?Hot:Teal;
        var shell=craft.Hull==0?Hull:Ice;
        pose=Pose.Facing(new(craft.At,craft.Hull==0?12:24+1.1f*MathF.Sin(time*2.8f)),craft.Yaw);
        Box(0,0,0,84,66,21,Hull,shape:Form.Pod);
        Box(-7,0,12,69,55,14,shell,shape:Form.Wing);
        Box(26,0,8,48,31,11,Rim,shape:Form.Wing);
        Box(49,0,9,3,17,4,glow,true);
        Box(-8,0,28,43,39,24,Black,shape:Form.Crown);
        Box(8,0,28,21,36,13,"#376580",shape:Form.Visor);
        Box(19,0,32,1,29,2,glow,true);
        Box(-9,0,40,44,41,5,Plate,shape:Form.Mantle);
        for(int i=-1;i<=1;i++)
        {
            Box(-42,i*13,1,8,9,12,Black);
            Box(-46,i*13,1,3,7,8,glow,true);
        }
        for(int side=-1;side<=1;side+=2)
        {
            float y=side*37;
            Box(-1,y,1,96,23,24,Plate,shape:Form.Pod);
            Box(4,y,13,85,21,7,shell,shape:Form.Wing);
            Box(13,y,17,55,7,2,Amber,true);
            Box(-2,y+side*11,2,84,3,9,Black);
            Box(-2,y+side*13,2,64,1,2.3f,glow,true);
            Box(47,y,2,3,18,9,Black);
            Box(49,y,2,2,13,4,glow,true);
            foreach(int x in new[]{-29,29})
            {
                Box(x,y,-11,28,26,10,Black);
                Box(x,y,-16,23,22,4,glow,true);
            }
            Box(0,side*21,31,22,9,14,Rim);
            Box(12,side*22,44,29,14,16,Black);
            Box(14,side*22,51,30,10,5,shell);
            Box(31,side*22,48,38,7,7,Hull,shape:Form.Tube);
            Box(49,side*22,48,8,10,10,Plate,shape:Form.Tube);
            Box(53,side*22,48,2,7,7,glow,true,shape:Form.Tube);
            Box(54,side*22,48,1.7f,4.8f,4.8f,Black,shape:Form.Tube);
            for(int i=0;i<5;i++)
            {
                Box(27+i*3,side*22,48,1.55f,8.5f,8.5f,Plate,shape:Form.Tube);
                Box(-32+i*4,y+side*11,7,2,2,6,Black);
            }
            Box(-40,y,12,15,20,8,Hull,shape:Form.Wing);
            Box(27,y,11,26,17,6,Rim,shape:Form.Wing);
            Box(-12,y+side*12,2,16,2,11,Hull);
            Box(-12,y+side*13,2,7,2.5f,7,Amber,shape:Form.Mantle);
            Ray(pose.At(-30,side*17,24),pose.At(-22,side*19,42),2,Rim,false);
            Box(6,side*19,31,20,2,5,"#2A7C92",shape:Form.Visor);
        }
        if(craft.Driver>0)Box(0,0,45,17,9,5,Amber,true);
    }
    public void BuildCockpit(Point3 eye,float yaw,float pitch,int heat,float kick)
    {
        Parts.Clear();
        pose=Pose.Facing(eye,yaw,pitch);
        for(int side=-1;side<=1;side+=2)
        {
            Box(21,side*14,-10,23,7,9,Plate);
            Box(21,side*14,-6,20,6,2,Ice);
            Box(35-kick*3,side*14,-6,21,5,5,Black);
            Box(36-kick*3,side*14,-3.35f,16,2.6f,.55f,heat>75?Hot:Amber,true);
            Box(46-kick*3,side*14,-6,5,7,7,Rim);
            Box(47-kick*3,side*14,-6,1,7.2f,7.2f,Teal,true);
            if(kick>.5f)Box(50,side*14,-6,13*kick,8,8,Amber,true,true);
            Ray(pose.At(12,side*10,-6),pose.At(12,side*12,6),.96f,Hull,false);
            Ray(pose.At(12,side*10.4f,-6),pose.At(12,side*12.4f,6),.24f,Teal);
        }
        Box(11,0,-6,3,21,3,Hull);
        Box(11,0,-4.56f,3,16,.22f,Black);
        for(int i=-4;i<=4;i++)Box(10,i*1.24f,-4.4f,.74f,1,.25f,(i+4)*11<heat?Amber:Plate,true);
    }
    void Sentry(Contact d,float t)
    {
        string lamp=d.Stunned?Teal:d.Charge>0?Hot:Amber;
        var anchor=pose;
        float walk=d.Charge>0||d.Stunned?0:MathF.Sin(t*10+d.Id);
        Box(0,0,0,22,30,22,Plate);
        Box(0,0,-16,14,19,12,Black);
        Box(10,0,1,9,20,18,Hull);
        Box(15,0,1,4,16,16,lamp,true,true);
        Box(17,0,1,2,7,7,White,true,true);
        Box(0,0,15,7,10,12,Black);
        Box(4,0,23,18,21,11,Rim);
        Box(13,0,23,4,20,6,Black);
        Box(16,0,23,2,14,2,lamp,true);
        if(d.Shield>0)Box(0,0,11,25,37,2,Indigo,true);
        for(int s=-1;s<=1;s+=2)
        {
            float step=walk*s;
            var hip=anchor.At(0,s*7,-20);
            var knee=anchor.At(5+step*6,s*10,-33);
            var toe=anchor.At(step*10,s*10,-47+Math.Max(0,step)*4);
            Ray(hip,knee,8,Plate,false);
            Ray(knee,toe,6,Black,false);
            Box(5+step*6,s*10,-33,10,9,8,Rim);
            Box(step*10+2,s*10,-48+Math.Max(0,step)*4,14,9,6,Plate);
            Ray(anchor.At(0,s*16,6),anchor.At(-4,s*22,-9),8,Hull,false);
            Box(0,s*17,7,14,9,12,Ice);
            Box(0,s*22,-9,16,9,9,Plate);
            Box(13,s*22,-9,19,6,6,Black);
            Box(23,s*22,-9,2,5,5,lamp,true);
        }
    }
}
