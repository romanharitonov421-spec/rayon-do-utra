using System;

namespace Rayon;

public sealed partial class DeckArt
{
    // One assembly for the fitting room and the two live play spaces.
    // The leg chains fold at the knees. All armour sockets follow the torso.
    public void AddUniform(Uniform kit,Point3 foot,float yaw,bool crouch=false,float step=0,bool detailed=true)
    {
        int first=Parts.Count;
        var o=kit.Look;
        string paint=Outfit.Colors[o.Paint];
        string coat=kit.Suit switch {1=>"#AA8096",2=>"#94DAD2",_=>"#D6E4ED"};
        string mesh=kit.Rig switch {1=>"#317689",2=>"#344665",_=>"#61738B"};
        string shell=o.Model==1?"#527586":o.Model==2?"#7787A0":coat;
        string optic=kit.Face switch {2=>Amber,3=>"#7EBCFF",4=>"#D1AAFF",_=>Teal};
        float width=ChestWidth(o);
        float hip=crouch?14:35;
        var basePose=Pose.Facing(foot,yaw);
        pose=basePose;
        for(int side=-1;side<=1;side+=2)
        {
            float stride=crouch?-5:side*(step*6+1);
            float lift=crouch?0:Math.Max(0,side*step)*2;
            var ankle=pose.At(stride,side*6.6f,5+lift);
            var knee=pose.At(crouch?9:1+stride*.53f,side*(crouch?7:6),crouch?10:17+lift);
            var thigh=pose.At(0,side*5,hip);
            Box(stride+1,side*6.6f,2.4f+lift,12,8,4.7f,Black,shape:Form.Wing);
            Box(stride+.3f,side*6.6f,4+lift,8,8,5.5f,Plate,shape:Form.Mantle);
            Box(stride+1,side*6.6f,.87f+lift,12.4f,8.2f,1.3f,Black);
            Ray(ankle,knee,7.2f,mesh,false);
            Ray(knee,thigh,8.2f,Black,false);
            Ray(knee+(thigh-knee)*.22f,thigh,8.4f,shell,false);
            if(!detailed)continue;
            Box(stride+4,side*6.6f,3.5f+lift,6,8.3f,3.8f,shell,shape:Form.Mantle);
            Box(crouch?9:1+stride*.53f,side*(crouch?7:6),crouch?10:17+lift,8,7.8f,6,Black,shape:Form.Mantle);
            var shin=knee-ankle;
            var ridge=pose.Forward*2.9f;
            Ray(ankle+ridge+shin*.24f,ankle+ridge+shin*.77f,4.2f,coat,false);
            Ray(ankle+ridge*1.6f+shin*.24f,ankle+ridge*1.6f+shin*.77f,1.1f,paint);
            Ray(knee+ridge,knee+ridge*1.5f,6.6f,mesh,false);
            var upper=thigh-knee;
            Ray(knee+upper*.28f+ridge,knee+upper*.78f+ridge,4.7f,coat,false);
            Ray(knee+upper*.36f,knee+upper*.43f,8.7f,mesh,false);
            Ray(ankle+shin*.24f,ankle+shin*.31f,7.7f,Black,false);
            Ray(ankle+shin*.71f,ankle+shin*.75f,7.7f,Black,false);
        }
        // Pelvis, webbing, split breastplate and separate neck seal.
        var centre=basePose.At(crouch?4:0,0,hip);
        pose=Pose.Facing(centre,yaw,crouch?17:0);
        Box(0,0,2,13,18,8,Black);
        Box(0,0,8,13,16,11,mesh,shape:Form.Cuirass);
        Box(0,0,14,15,width,11,shell,shape:Form.Cuirass);
        Box(0,0,21,10,12,7,Black,shape:Form.Cuirass);
        Box(0,0,22,10.6f,12.5f,.8f,Plate,shape:Form.Mantle);
        Box(.7f,0,4.4f,15,20,3.4f,Black);
        Box(8.7f,0,4.4f,2,5,3.3f,coat);
        if(detailed)
        {
            for(int i=0;i<3;i++)Box(6.6f,0,7+i*1.7f,2,12,1.2f,Plate);
            Box(9.8f,0,4.4f,.3f,2.6f,1.2f,paint,true);
            Box(0,0,19.5f,14,18,2,mesh);
            for(int side=-1;side<=1;side+=2)
            {
                Ray(pose.At(8,side*8.6f,17),pose.At(8,side*1.7f,13.2f),2.3f,paint);
                Ray(pose.At(8,side*8.3f,14.4f),pose.At(8,side*4,12.2f),.7f,mesh,false);
                Box(8,side*6.4f,4.2f,3,4.6f,4.4f,Plate);
                Box(9.6f,side*6.4f,5.1f,.45f,4.2f,1,mesh);
            }
            Box(8.1f,0,16.3f,1,4,2,Black);
            Box(8.8f,0,16.3f,.6f,2.7f,.73f,optic,true);
        }
        else Box(8,0,16,2,16,2,paint,true);
        if(kit.Badge>0)Box(8.1f,6,18,2,3.4f,3,kit.Badge==3?Teal:kit.Badge==4?Amber:Indigo,true);
        // Distinct silhouettes on the model selector, independent of ballistic protection.
        if(o.Model==1)
        {
            Ray(pose.At(8,9,19),pose.At(8,-7,4),2.8f,Black,false);
            Box(9,-1,10,2,4.4f,5,mesh);
            Box(10,-1,10,.4f,4,1,paint,true);
        }
        if(o.Model==2)
        {
            Box(0,0,19.6f,17,25,4,Plate);
            Box(9,0,19.8f,1,19,1.3f,paint,true);
            for(int i=-1;i<=1;i++)Box(8.9f,i*4,8.3f,2,3.7f,5,coat);
        }
        for(int side=-1;side<=1;side+=2)
        {
            float y=side*(width*.5f+3.1f);
            var shoulder=pose.At(0,y,16);
            var elbow=pose.At(-1-side*step*2,y+side,5);
            var wrist=pose.At(3-side*step*3,y,-4);
            Ray(shoulder,elbow,6.3f,Black,false);
            Ray(elbow,wrist,6.8f,shell,false);
            Box(3-side*step*3,y,-5,5.8f,5.3f,5.8f,Black,shape:Form.Mantle);
            if(detailed)for(int n=0;n<4;n++)
                Box(4-side*step*3,y+(n-1.5f)*1.12f,-7.3f,3.6f,1.04f,3.4f,Plate,shape:Form.Mantle);
            Box(0,y,15,10.6f,8,9.3f,coat,shape:Form.Mantle);
            Box(0,y+side*3.9f,15,7,.6f,2.2f,paint,true);
            if(detailed)
            {
                Box(0,y,9.8f,7.5f,7,3.8f,mesh);
                Box(3.5f-side*step*3,y,-3.3f,6.6f,7,1.7f,mesh);
                Box(1,y+side*3.5f,2,5.1f,1.7f,3,Black);
                Box(1,y+side*4.4f,2,3.2f,.4f,1.2f,optic,true);
                Box(5.8f-side*step*3,y,-5,.9f,4.3f,2.5f,Plate);
            }
            if(o.Shoulder==2||o.Shoulder==1&&side>0)
            {
                Box(0,y,19,14,11,5,mesh,shape:Form.Mantle);
                Box(0,y+side*4.8f,15.4f,12,2.6f,10,shell,shape:Form.Wing);
                Box(0,y+side*6.2f,16,9,.7f,2,paint,true);
                Box(7.1f,y,19,1,8,3.2f,paint,true);
            }
            if(o.Pack==2)
            {
                Box(-11,side*5,13,8,7.6f,19,mesh);
                Box(-11,side*5,13,8.4f,8,5.3f,Black);
                Box(-11,side*5,13,8.8f,8.4f,2,optic,true);
                Box(-11,side*5,22.4f,6,6,2,shell);
                Box(-11,side*5,3.8f,5,5,1.85f,paint,true);
            }
        }
        if(o.Pack==1)
        {
            Box(-10,0,12,6,16,16,Plate);
            Box(-13.1f,0,13,1.2f,13,9,Black);
            for(int row=0;row<3;row++)Box(-13.9f,1,11+row*2,.7f,8,1,paint,true);
            Box(-11,6,26,1.3f,1.3f,23,Black);
            Box(-11,6,37,2,2,2,optic,true);
        }
        int helmet=Parts.Count;
        // The faceted visor has two independent, angled optics and an open jaw.
        pose=Pose.Facing(pose.At(.5f,0,29),yaw);
        Box(0,0,1.2f,17.5f,17,17,shell,false,true,shape:Form.Crown);
        Box(2.2f,0,.3f,12,16,10.7f,shell,shape:Form.Visor);
        Box(6,0,1.1f,6.5f,15.7f,6.6f,Black,shape:Form.Visor);
        Box(0,0,-4,13.3f,13,5.7f,mesh,shape:Form.Cuirass);
        Box(0,0,8,11,3.4f,2,paint,true);
        for(int side=-1;side<=1;side+=2)
        {
            Box(0,side*8.1f,0,6.7f,2.5f,7.8f,mesh);
            Box(0,side*9.5f,.5f,4,1,4.5f,paint);
            Ray(pose.At(9.4f,side*1.5f,.6f),pose.At(9.4f,side*6.3f,2),1.6f,optic);
            if(detailed)
            {
                Ray(pose.At(7.8f,side*2.6f,-6),pose.At(8.7f,side*7,-2.3f),2.3f,coat,false);
                Box(1,side*5.7f,5.6f,12,2.4f,1.8f,paint);
            }
        }
        if(o.Helmet==1)
        {
            Box(8.8f,0,5,7,18,1.9f,Plate);
            Box(9,6.5f,3.2f,8,5.1f,5.1f,Black);
            Box(13,6.5f,3.2f,1.6f,3.6f,3.6f,Amber,true,true);
            Box(0,-9,6,2,2,12,Black);
            Box(0,-9,11.8f,2.3f,2.3f,1.8f,optic,true);
        }
        if(o.Helmet==2)
        {
            Box(8,0,-4.5f,6.4f,10,6.8f,Black);
            for(int side=-1;side<=1;side+=2)
            {
                Box(9.8f,side*5.5f,-4.8f,6,5.1f,5.3f,Plate);
                Box(12.8f,side*5.5f,-4.8f,1.2f,3,3,paint,true);
            }
            for(int i=0;i<3;i++)Box(11.3f,0,-3.3f-i*1.4f,.6f,3.7f,.6f,Rim);
        }
        int insignia=Parts.Count;
        var head=pose.Origin;
        AddInsignia(kit,foot,yaw,crouch,detailed);
        for(int i=first;i<Parts.Count;i++)
        {
            var part=Parts[i];
            var delta=part.Pose.Origin-foot;
            bool cap=i>=helmet && (i<insignia || delta.Z>hip+23);
            if(cap)delta=head-foot+(part.Pose.Origin-head)*.72f;
            float radius=cap?.72f:1;
            var point=foot+new Point3(delta.X*.82f,delta.Y*.76f,delta.Z);
            var size=part.Size;
            float Scale(Point3 axis)=>.78f+.22f*Math.Abs(axis.Z);
            Parts[i]=part with {
                Pose=part.Pose with { Origin=point },
                Size=new Point3(size.X*Scale(part.Pose.Forward),size.Y*Scale(part.Pose.Left),size.Z*Scale(part.Pose.Up))*radius
            };
        }
    }
}

public sealed partial class DeckArt
{
    public void AddHeldWeapon(Point3 at,float yaw,float pitch,int weapon)
    {
        pose=Pose.Facing(at,yaw,pitch);
        string glow=Armory.Weapons[weapon].Color;
        if(weapon==Armory.Blade)
        {
            Ray(pose.At(8,-13,-22),pose.At(17,-14,-8),4,Black,false);
            Ray(pose.At(17,-14,-8),pose.At(61,-14,31),3.7f,glow);
            return;
        }
        float length=weapon==Armory.Pistol?16:weapon==1?47:36;
        Box(11,-12,-12,16,6,9,Plate,shape:Form.Receiver);
        Box(11,-12,-16,4,3.8f,9,Black);
        Box(13,-12,-6,9,3,3,Hull,shape:Form.Tube);
        Box(17,-12,-6,.4f,2,2,glow,true,shape:Form.Tube);
        for(int i=0;i<5;i++)Box(19+i*1.6f,-12,-11,1,6,6,Rim,shape:Form.Tube);
        Box(10+length*.5f,-12,-11,length,4,5,Black,shape:Form.Tube);
        Box(10+length,-12,-11,2,4.2f,5.1f,glow,true,shape:Form.Tube);
        Box(11,-15,-11,9,1,1.2f,glow,true);
        Ray(pose.At(4,-13,-33),pose.At(14,-12,-15),5.4f,Plate,false);
    }
    public void AddPlinth(Point3 at)
    {
        pose=Pose.Facing(at);
        Box(0,0,-2.5f,49,49,6,Plate);
        Box(0,0,-.8f,49.5f,49.5f,.9f,Teal,true);
        Box(39,0,31,2,155,128,Black);
        for(int i=-2;i<=2;i++)
        {
            Box(37,i*28,31,2,27,127,Hull);
            Box(35.9f,i*28,31,.5f,24,1,Plate);
            Box(35.9f,i*28,68,.5f,16,.8f,Plate);
        }
        for(int s=-1;s<=1;s+=2)
        {
            Box(35,s*38,36,3,2,76,Teal,true);
            for(int j=0;j<12;j++)Box(34,s*33,j*6+3,.6f,j%3==0?4:2,.36f,Rim);
        }
    }
}
