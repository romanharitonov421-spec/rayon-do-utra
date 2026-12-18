using System;

namespace Rayon;

public sealed partial class DeckArt
{
    static Point3 Mix(Point3 a,Point3 b,float t)=>a+(b-a)*t;
    static string BoltTint(int kind)=>kind>=0?Armory.Weapons[kind].Color:Raider.Types[-kind].Tint;
    public void BuildMachines(CombatFrame frame,CombatFrame previous,float blend,int viewer,bool external=false)
    {
        Parts.Clear();
        float t=(float)frame.Clock;
        string fuel=frame.Core<frame.Capacity*.34f?Hot:Teal;
        pose=Pose.Facing(Deck.Reactor,t*36);
        float pulse=48+4*MathF.Sin(t*4);
        Box(0,0,0,pulse,pulse,80,fuel,true,true);
        Box(0,0,0,80,80,5,Black);
        Box(0,0,0,81,81,2,White,true);
        AddSkiff(frame.Craft,t,!external && frame.Craft.Driver==viewer);
        foreach(var unit in frame.Drones)
        {
            if(unit.Trainee>0 && unit.Trainee!=viewer)continue;
            var at=unit.At;
            if(previous!=null)
                foreach(var old in previous.Drones)
                    if(old.Id==unit.Id){at=Mix(old.At,at,blend);break;}
            DroneModel(unit,at,t);
        }
        foreach(var s in frame.Shots)
        {
            if(s.Trainee>0&&s.Trainee!=viewer)continue;
            var pos=s.At;
            if(previous!=null)
                foreach(var old in previous.Shots)
                    if(old.Id==s.Id&&old.Kind==s.Kind){pos=Mix(old.At,pos,blend);break;}
            var tail=pos-s.Velocity.Unit()*(s.Kind==1?98:s.Kind==2?29:54);
            float width=s.Kind<0?5:s.Kind==2?1.8f:3;
            Ray(tail,pos,width,BoltTint(s.Kind));
            Ray(pos-s.Velocity.Unit()*13,pos,width*1.35f,White);
        }
        foreach(var ev in frame.Events)
        {
            float age=(float)(frame.Clock-ev.Time);
            if(ev.Kind==Effect.Rescue)
            {
                pose=Pose.Facing(ev.At+new Point3(0,0,180*age));
                Box(0,0,0,6,25,6,Teal,true);
                Box(0,0,0,6,6,25,Teal,true);
            }
            if(ev.Kind==Effect.Pulse)
            {
                var old=new Point3(ev.At.X+age*1880,ev.At.Y,ev.At.Z);
                for(int j=1;j<=18;j++)
                {
                    var q=ev.At+Point3.Aim(j*20,0)*(age*1880);
                    Ray(old,q,4,ev.Owner==0?Hot:Teal);old=q;
                }
            }
            if(ev.Kind==Effect.Fire && ev.Owner!=viewer && age<.10 && ev.Value!=Armory.Blade)
            {
                pose=Pose.Facing(ev.At);
                Box(0,0,0,24,24,24,BoltTint(ev.Value),true,true);
            }
            if(ev.Kind is Effect.Kill or Effect.Critical or Effect.Hit or Effect.Impact or Effect.Core or Effect.Deflect)
            {
                bool kill=ev.Kind==Effect.Kill;
                if(!kill && age>.12f)continue;
                int count=kill?12:3;
                for(int i=0;i<count;i++)
                {
                    var dir=Point3.Aim(137*i+ev.Id,(i*31+ev.Id)%130-65);
                    float dist=age*(kill?390:172);
                    var end=ev.At+dir*dist+new Point3(0,0,-300*age*age);
                    Ray(end-dir*(kill?17:7),end,kill?4:2,i%3==0?White:ev.Kind==Effect.Deflect?Teal:Amber);
                }
            }
        }
    }

    void DroneModel(Contact d,Point3 at,float t)
    {
        var spec=Raider.Types[(int)d.Type];
        float r=spec.Radius;
        string tint=d.Stunned?Teal:spec.Tint;
        if(d.Charge>0)Ray(at,d.Lock,d.Charge<.3f?2.8f:1.35f,d.Charge<.3f?White:tint);
        pose=Pose.Facing(at,d.Yaw,0,d.Stunned?23:0);
        if(d.Type==Drone.Sentry){Sentry(d,t);return;}
        if(d.Type==Drone.Target)
        {
            if(at.Z>120)
            {
                Box(0,0,-36,10,38,5,Teal,true);
                Box(0,0,-40,10,30,3,Ice,true);
            }
            else
            {
                Box(0,0,-38,10,10,48,Plate);
                Box(0,0,-57,40,40,8,Rim);
            }
            Box(0,0,0,12,68,68,Plate,false,true);
            Box(5,0,0,8,56,56,Black,false,true);
            Box(9,0,0,4,24,24,tint,true,true);
            Box(11,0,0,4,9,9,White,true,true);
            return;
        }
        Box(0,0,0,1.52f*r,r*1.86f,r*1.85f,Black,false,true,shape:Form.Pod);
        Box(0,0,.68f*r,1.24f*r,1.35f*r,.28f*r,Plate,shape:Form.Mantle);
        Box(0,0,-.8f*r,.64f*r,.64f*r,.32f*r,Hull);
        Box(0,0,-.99f*r,.54f*r,.54f*r,.09f*r,tint,true);
        Box(.7f*r,0,0,.35f*r,r*.88f,r*.88f,Rim,false,true);
        Box(.82f*r,0,0,.32f*r,r*.7f,r*.7f,tint,true,true);
        float aperture=r*(d.Charge>0?.54f:.28f);
        Box(.96f*r,0,0,r*.18f,aperture,aperture,White,true,true);
        if(d.Shield>0)
        {
            Box(0,0,.51f*r,1.6f*r,2.1f*r,4,Indigo,true);
            Box(0,0,-.51f*r,1.6f*r,2.1f*r,4,Indigo,true);
        }
        for(int s=-1;s<=1;s+=2)
        {
            switch(d.Type)
            {
                case Drone.Wasp:
                    Ray(pose.At(-17,s*18,0),pose.At(14,s*38,9),9,Plate,false);
                    Ray(pose.At(14,s*38,9),pose.At(30,s*28,-11),4,tint);
                    Box(-18,s*18,0,22,10,10,Ice);
                    break;
                case Drone.Lancer:
                    Ray(pose.At(-10,22*s,0),pose.At(6,39*s,39*s),12,Rim,false);
                    Box(15,26*s,0,62,9,11,Plate,shape:Form.Tube);
                    Box(44,26*s,0,10,6,6,tint,true);
                    Box(-15,26*s,0,20,19,21,Hull);
                    break;
                case Drone.Bulwark:
                    Box(11,s*39,0,30,22,73,Rim,shape:Form.Wing);
                    Box(27,s*39,0,5,17,48,Hull);
                    Box(30,s*39,0,4,6,39,tint,true);
                    Box(14,s*16,-21,46,16,14,Plate);
                    Box(38,s*16,-21,5,13,9,tint,true);
                    break;
                case Drone.Warden:
                    Box(-8,66*s,0,46,49,116,Plate);
                    Box(17,66*s,0,13,36,98,Hull);
                    Box(28,66*s,0,10,8,78,tint,true);
                    Box(21,46*s,-36,95,24,24,Rim);
                    Box(68,46*s,-36,12,19,17,tint,true);
                    var bank=pose.Bank(t*65);
                    Ray(bank.At(-18,60*s,0),bank.At(-18,114*s,0),12,Black,false);
                    Ray(bank.At(-18,114*s,-37),bank.At(-18,114*s,37),9,tint);
                    break;
            }
        }
    }

    public void BuildGun(int weapon,int rig,Point3 eye,float yaw,float pitch,float aim,float kick,
        float reload,float stride,float swing,bool block,bool hot,Mods installed=Mods.None,bool display=false)
    {
        Parts.Clear();
        var view=Pose.Facing(eye,yaw,pitch);
        float loading=MathF.Sin(Math.Clamp(reload,0,1)*MathF.PI);
        float bob=MathF.Sin(stride)*.35f*(1-aim);
        string armor=rig==2?Plate:rig==1?"#497383":Rim;
        var gun=Armory.Weapons[weapon];
        string glow=hot?Hot:gun.Color;
        if(weapon==Armory.Blade)
        {
            float cut=MathF.Sin(swing*MathF.PI);
            var grip=view.At(17,block?-3:-8+cut*14,-8+bob+cut*2);
            pose=Pose.Facing(grip,yaw,pitch-58+cut*36,0);
            var tip=block?view.At(28,16,10):view.At(38,-13+cut*41,14-12*cut);
            var dir=(tip-grip).Unit();
            Ray(grip-dir*6,grip+dir*4,2.3f,Black,false);
            Ray(grip+view.Left*3+dir*3,grip-view.Left*3+dir*3,1.4f,armor,false);
            Ray(grip+dir*2.7f,grip+dir*5,2.4f,armor,false);
            Ray(grip+dir*3.1f,grip+dir*3.45f,2.65f,glow);
            Ray(grip+dir*4,tip,1.65f,"#18C6C9");
            var inner=view.Forward*(-.92f);
            Ray(grip+dir*4+inner,tip+inner,1.03f,White);
            Ray(grip+dir*4+inner+view.Left*1.35f,tip+view.Left*.4f,.24f,glow);
            Ray(grip+dir*4+inner-view.Left*1.35f,tip-view.Left*.4f,.24f,glow);
            if(!display)Ray(view.At(6,-6,-12),grip,4,armor,false);
            for(int i=0;i<4;i++)Box(i*.75f-1.6f,0,.4f,.71f,2.85f,2,Black,true,true);
            if(block)Ray(view.At(6,6,-12),grip-dir*3,4,armor,false);
            return;
        }
        bool pistol=weapon==Armory.Pistol;
        float reach=pistol?8:weapon==1?22:14;
        var basePos=view.At(18-kick*1.6f+aim*2,-7.3f*(1-aim)+bob,-6.5f+aim*2.9f+kick*.39f-loading*2.7f+bob);
        pose=Pose.Facing(basePos,yaw+5*(1-aim)-loading*14,pitch-3*(1-aim)-kick*4+loading*16,loading*47);
        // Receiver, sliding battery, foregrip, insulated shroud and rear sight.
        if(!display)Ray(view.At(7,-7,-13),pose.At(0,0,-3),4.3f,armor,false);
        Box(0,0,-2.8f,3,2.5f,5,Black);
        Box(1,0,0,pistol?9:13,3.8f,3.6f,Hull,shape:Form.Receiver);
        Box(1,0,1.16f,pistol?9:13,3.4f,1.56f,armor,shape:Form.Wing);
        Box(-2,0,2.06f,2,2.7f,.6f,Black);
        Box(-3,0,2.17f,.36f,1.55f,.21f,glow,true);
        Box(1.5f,0,2.17f,5,1.42f,.51f,Black);
        for(int j=0;j<5;j++)Box(-.4f+j*.79f,0,2.48f,.42f,1.29f,.19f,j<3?glow:Rim,true);
        foreach(int s in new[]{-1,1})
        {
            Box(0,s*1.84f,.43f,8,.28f,.5f,Black);
            Box(-1,s*2,.43f,5,.15f,.23f,glow,true);
            Box(-1.3f,s*1.11f,2.63f,1,.28f,1.04f,Black);
            Box(-1.85f,s*1.11f,3.06f,.14f,.23f,.22f,glow,true);
            Box(2,s*1.4f,1.89f,5.6f,.37f,.31f,Plate);
        }
        Box(4,0,2.5f,.66f,.32f,1.2f,Black);
        Box(4,0,3.14f,.66f,.32f,.21f,glow,true);
        Box(-4-loading,0,-.25f,3.8f,3,2.6f,Black);
        Box(-6-loading,0,-.25f,.6f,2.35f,1.5f,glow,true);
        Box(3,0,-2.6f-loading*4,3.2f,2.5f,4.4f,Plate);
        Box(3,0,-2.4f-loading*4,3.5f,2.7f,.47f,glow,true);
        if(!pistol)
        {
            if(!display)Ray(view.At(8,5,-12),pose.At(8-loading*5,0,-2-loading*4),3.7f,armor,false);
            Box(9,0,-1.7f,5,3.3f,1.8f,Black);
            if(!display)for(int i=0;i<4;i++)
                Box(6+i*.88f-loading*5,1.99f,-1.73f-loading*4,.83f,1.9f,2.1f,Plate,false,true);
            if(!display)Box(5.1f-loading*5,2.4f,-3-loading*4,2.1f,2.8f,2.55f,Black);
            if(!display)Box(5-loading*5,2.4f,-1.7f-loading*4,1.26f,1.67f,.23f,glow,true);
            Box(9,0,1.15f,3.5f,2.59f,1.64f,Plate);
            Box(10.47f,0,1.17f,.39f,2.79f,1.72f,Amber);
            for(int i=0;i<4;i++)Box(5+i*1.1f,0,0,.47f,4.1f,2.9f,Black);
            Box(6,2.06f,0,4,.12f,.4f,glow,true);
        }
        if(weapon==1)
        {
            Box(2,0,2.1f,6,1.35f,1.3f,Black);
            Box(2,0,3.36f,10,2.2f,2.3f,Hull,shape:Form.Tube);
            Box(-3,0,3.36f,.5f,1.7f,1.6f,glow,true);
            Box(13,0,0,12,2.6f,2.9f,Plate);
            Box(13,1.33f,0,11,.17f,.42f,glow,true);
        }
        if(weapon==0)
        {
            if((installed&Mods.Scope)!=0)
            {
                Box(1.7f,0,2.4f,6,2,1.3f,Black);
                Box(2.4f,0,3.8f,7,3,2.5f,Plate);
                Box(-1.2f,0,3.8f,.3f,2.2f,1.65f,Teal,true);
                Box(-1.39f,0,3.8f,.12f,1.78f,1.2f,Black);
                Box(-1.49f,0,3.8f,.12f,.29f,.29f,Amber,true);
            }
            if((installed&Mods.Battery)!=0)
            {
                Box(3,0,-4.4f-loading*4,4.4f,5.6f,3.2f,Black);
                Box(3,0,-5.7f-loading*4,4.7f,5.8f,.54f,glow,true);
            }
            if((installed&Mods.Cooler)!=0)
                for(int i=0;i<4;i++)Box(10+i*.91f,0,.2f,.45f,4.3f,3.4f,i%2==0?Plate:Amber,i%2==1);
            if((installed&Mods.Laser)!=0)
            {
                Box(6,2.4f,.9f,4.8f,1.4f,1.5f,Black);
                Box(8.5f,2.4f,.9f,.3f,1,1,Hot,true);
                if(aim<.6f && reload<=0)Ray(pose.At(8.6f,2.4f,.9f),view.At(100,0,0),.09f,Hot);
            }
        }
        if(!pistol)
        {
            for(int i=0;i<6;i++)Box(reach-3.5f+i*.53f,0,0,.28f,2.2f,2.2f,i==0?glow:Plate,i==0,shape:Form.Tube);
            Box(reach-1,0,0,1.3f,2.05f,2.05f,Hull,shape:Form.Tube);
        }
        if(display && !pistol)
        {
            Box(-9,0,-.7f,7,2.3f,2.6f,Plate,shape:Form.Receiver);
            Box(-12,0,-1.7f,3.5f,3.5f,5.7f,Hull,shape:Form.Wing);
            Box(-13.7f,0,-1.7f,.6f,3.6f,5.7f,Black);
            Box(-9,0,.8f,6,2.4f,.55f,Black);
            Box(-1,0,-5,3,2.5f,4,Black,shape:Form.Receiver);
            for(int i=0;i<4;i++)Box(-1,0,-4-i*.64f,3.2f,2.74f,.26f,Plate);
            Box(13,0,0,4,2.55f,2.55f,Hull,shape:Form.Tube);
            Box(16,0,0,3,1.7f,1.7f,Black,shape:Form.Tube);
            for(int i=0;i<5;i++)Box(15+i*.55f,0,0,.3f,2.4f,2.4f,Plate,shape:Form.Tube);
            Box(18,0,0,2.1f,2.7f,2.7f,Hull,shape:Form.Tube);
            Box(19.08f,0,0,.26f,1.93f,1.93f,glow,true,shape:Form.Tube);
            Box(19.22f,0,0,.18f,1.48f,1.48f,Black,shape:Form.Tube);
        }
        int barrels=weapon==2?3:1;
        for(int i=0;i<barrels;i++)
        {
            float offset=(i-(barrels-1)*.5f)*1.5f;
            Box(reach-2.5f,offset,0,6,1.3f,1.42f,Black,shape:Form.Tube);
            Box(reach,offset,0,.62f,1.46f,1.65f,glow,true,shape:Form.Tube);
            if(kick>.6f)Box(reach+2,offset,0,5*kick,1.65f,1.65f,White,true,true);
        }
    }
}
