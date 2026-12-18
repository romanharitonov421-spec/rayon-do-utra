namespace Rayon;

public sealed partial class DeckArt
{
    const string Gold="#FFCE69",Velvet="#262742";
    static float ChestWidth(Outfit look)=>look.Model==2?23:look.Model==1?17:20;

    // Imported models use the same 71-unit skeleton as the composite mannequin.
    public void AddInsignia(Uniform kit,Point3 foot,float yaw,bool crouch=false,bool detailed=true)
    {
        if(kit.Rank==0)return;
        pose=Pose.Facing(foot+new Point3(0,0,crouch?14:35),yaw,crouch?17:0);
        float side=ChestWidth(kit.Look)*.5f+3.1f;
        if(kit.Stripe>=0)
        {
            float y=side;
            float depth=kit.Look.Shoulder==0?5.5f:7.6f;
            var emblem=Outfit.Colors[kit.Stripe];
            Box(depth,y,15,1.3f,7,7,Black);
            for(int i=0;i<=kit.Mark;i++)
            {
                float v=(i-kit.Mark*.5f)*2;
                Ray(pose.At(depth+1,y+v*.45f,13),pose.At(depth+1,y+v,17),1.1f,emblem);
            }
        }
        var color=Formation.Catalog[kit.Division].Color;
        int tier=kit.Decor.Regalia;
        float cap=kit.Look.Shoulder==2?22:20;
        if(tier>0)
        {
            if(tier<3)
            {
                Box(0,-side,cap,15,12,2.4f,Velvet);
                Box(7.6f,-side,cap,.7f,12,1.8f,kit.Rank>=6?Gold:color,true);
            }
            if(tier==2 || tier==4)
            {
                // Slit waist coat. Shorten it when kneeling so the hem stays above ground.
                float h=crouch?12:21;
                for(int sign=-1;sign<=1;sign+=2)
                {
                    Box(-1,sign*10,3-h/2,16,2,h,Velvet);
                    Box(7,sign*10,3-h/2,1.1f,2.4f,h,color,true);
                    Box(-1,sign*10,4-h,16,2.3f,1.2f,Gold);
                    Box(8,sign*7.7f,3-h*.4f,1,4.7f,h*.8f,Velvet);
                    Box(8.7f,sign*7.7f,4-h*.8f,.8f,4.7f,.9f,Gold);
                }
            }
            if(tier>=3)
            {
                float hem=tier==3?0:crouch?-9:-19;
                for(int i=0;i<(tier==4?2:1);i++)
                {
                    int sign=i==0?-1:1;
                    float y=sign*side;
                    float top=i==0?cap:kit.Look.Shoulder>0?22:20;
                    Box(0,y,top,15,12,2.8f,Velvet);
                    Box(7.8f,y,top,.9f,12,2,Gold,true);
                    Box(-8.6f,y,(top+hem)*.5f,2.3f,14,top-hem,Velvet);
                    Box(-10,y+sign*5,(top+hem)*.5f,1,1.4f,top-hem,color,true);
                    Box(-8.6f,y,hem,3,14,1.3f,Gold);
                    Box(0,y+sign*6.2f,top-5,15,1.8f,11,Velvet);
                    Box(0,y+sign*7.2f,top-9,15,.8f,1.1f,Gold);
                }
            }
        }
        // Division colours on the right, independent squad insignia on the left.
        float x=kit.Look.Shoulder==2?8:6;
        Box(x,-side,15,1,7.8f,7.8f,Black);
        Box(x+.6f,-side,12,.5f,7,1,color,true);
        if(!detailed)return;
        UnitMark(kit.Division,x+1,-side,color);
        RankBoard(kit.Rank);
        if(kit.Decor.Trim==1)
        {
            Ray(pose.At(10,-8,18),pose.At(10,8,5),3.3f,Black,false);
            Ray(pose.At(11.9f,-8,18),pose.At(11.9f,8,5),1.6f,color);
        }
        if(kit.Decor.Kit==0)JobItem(kit.Job,side);
        if(kit.Decor.Medal!=0)Ribbon(kit.Decor.Medal);
        pose=Pose.Facing(pose.At(.5f,0,29),yaw);
        if(kit.Decor.Trim==2)
        {
            Box(8.6f,0,4.1f,1,16,1.3f,color,true);
            for(int i=-1;i<=1;i+=2)Box(0,i*8,4,16,1.5f,1.5f,color,true);
        }
        HelmetFinish(kit.Decor.Finish);
    }

    void UnitMark(int division,float x,float y,string color)
    {
        Point3 At(float u,float v)=>pose.At(x,y+u,15.6f+v);
        void Stroke(float a,float b,float c,float d)=>Ray(At(a,b),At(c,d),.89f,color);
        switch(division)
        {
            case 0:Stroke(-2,-2,0,2);Stroke(0,2,2,-2);break;
            case 1:Stroke(-3,2,0,-1);Stroke(0,-1,3,2);Stroke(0,2,0,-2);break;
            case 2:Stroke(-2,-2,-1,2);Stroke(1,-2,2,2);break;
            case 3:Stroke(-2,0,2,0);Stroke(0,-2,0,2);break;
            case 4:Stroke(-2,2,2,2);Stroke(2,2,-2,-2);Stroke(-2,-2,2,-2);break;
            case 5:Stroke(-2,0,0,2);Stroke(0,2,2,0);Stroke(2,0,0,-2);Stroke(0,-2,-2,0);break;
        }
    }

    void RankBoard(int rank)
    {
        Box(9.8f,-5.7f,18.1f,1,6.6f,3.8f,Black);
        int pips=rank<=3?rank:rank<=5?rank-3:rank-5;
        string metal=rank<=3?Ice:rank<=5?Teal:Gold;
        for(int i=0;i<pips;i++)
        {
            float y=-5.7f+(i-(pips-1)*.5f)*2;
            Box(10.5f,y,18.3f,.6f,1.1f,rank<4?1.7f:2.6f,metal,true);
        }
        if(rank>=6)Box(10.5f,-5.7f,16.8f,.6f,6,.6f,Gold,true);
    }

    void JobItem(int job,float side)
    {
        switch(job)
        {
            case 0:
                for(int i=-1;i<=1;i++)Box(10,i*3,3,2.6f,2.4f,5,Plate);
                break;
            case 1:
                Box(10,-7,1,4,8,7,Black);
                for(int i=0;i<3;i++)
                {
                    Box(11,-9+i*2,4,1.7f,1.3f,8+i,Amber);
                    Box(11,-9+i*2,9+i*.5f,2,1.6f,2,Plate);
                }
                Box(12,-7,2,1.8f,9,2,Ice);
                break;
            case 2:
                Box(11,-6,1,4.5f,11,9,White);
                Box(13.5f,-6,1,1,9,7,"#117679");
                Box(14.2f,-6,1,1,1.7f,6,White,true);
                Box(14.2f,-6,1,1,6,1.7f,White,true);
                break;
            case 3:
                Box(3,-10.5f,29,6,3,6,Black);
                Box(5.5f,-11,28,8,3.5f,3.5f,Plate);
                Box(10,-11,28,1.5f,3,3,Teal,true,true);
                Ray(pose.At(1,-11,30),pose.At(-1,-12,39),.9f,Ice,false);
                break;
            case 4:
                for(int sign=-1;sign<=1;sign+=2)
                {
                    Box(10,sign*6,1,4,8,9,"#946941");
                    Box(12.5f,sign*6,3,1,8,4,"#E1BD84");
                    Box(13,sign*6,1,1,1.9f,3,Plate);
                }
                break;
            case 5:
                Box(12,0,23,4,5,4,Plate);
                Ray(pose.At(13,0,23),pose.At(15,-3,14),2.6f,Black,false);
                Ray(pose.At(15,-3,14),pose.At(11,-10,10),2.6f,Black,false);
                Box(10,-10,10,3,4,5,Ice);
                Box(11.8f,-10,10,1,2,3,Teal,true);
                break;
            case 6:
                Box(7,-side,1,3.8f,9,10,Black);
                Box(9,-side,1,1.2f,7.8f,7.8f,"#105070");
                for(int i=-1;i<=1;i++)Box(10,-side,1+2*i,.9f,4-i,1,Teal,true);
                break;
        }
    }

    void Ribbon(int medal)
    {
        string ribbon=medal switch {1=>Teal,2=>"#E34C4C",3=>"#64B4FF",4=>Indigo,_=>Gold};
        Box(11,5.6f,13.4f,1,5,6,Black);
        Box(11.9f,5.6f,14.4f,1,4,3.8f,ribbon,true);
        Box(12.5f,5.6f,16.3f,.6f,5,.9f,Gold);
        if(medal==3||medal==5)
            for(int i=-1;i<=1;i+=2)Box(12.5f,5.6f+i*1.1f,14.4f,.7f,.5f,3,Ice);
        if(medal==4)Box(12.6f,5.6f,14.4f,.7f,1,3,White);
        Box(12.4f,5.6f,11.3f,1.8f,4,4,medal==1?Ice:Gold,true,medal!=4);
        if(medal==5)
            for(int i=-1;i<=1;i+=2)Ray(pose.At(12,5.6f,11),pose.At(12,5.6f+i*3.4f,13),1.2f,Gold);
    }

    void HelmetFinish(int finish)
    {
        for(int i=-1;i<=1;i+=2)
        {
            if(finish==1)
            {
                Ray(pose.At(8,i*7,4),pose.At(-6,i*9,8),1.3f,Gold);
                for(int j=0;j<3;j++)
                    Ray(pose.At(7-j*4,i*8,4+j),pose.At(4-j*4,i*9,8+j),1.5f,Gold);
            }
            if(finish==2)
            {
                Box(0,i*10.4f,1,7,1.6f,7,Indigo,false,true);
                Box(0,i*11.3f,1,5,1.4f,5,Teal,true,true);
                Ray(pose.At(7,i*8,3),pose.At(0,i*11,7),1.5f,Teal);
                Ray(pose.At(0,i*11,7),pose.At(-7,i*8,5),1.6f,Indigo);
            }
        }
        if(finish!=3)return;
        for(int i=0;i<5;i++)
        {
            float h=i<2?6+i*1.8f:10-i;
            Box(5-i*3,0,6+h/2,2.7f,2.6f,h,"#633BA0");
            Box(5-i*3,0,6+h,2.7f,3,1.4f,"#EBA8FF",true);
        }
    }
}
