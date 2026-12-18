using System;

namespace Rayon;

// The ship chart uses world coordinates. North is +Y on every deck.
public sealed class DeckPlot
{
    public const int Width=640,Height=510;
    public readonly byte[] Pixels=new byte[Width*Height*4];
    public P Center;
    public float Scale;
    public P Pixel(Point3 p)=>new(Width/2+(p.X-Center.X)*Scale,Height/2-(p.Y-Center.Y)*Scale);

    void Rect(P at,int w,int h,int rgb)
    {
        int x=(int)MathF.Round(at.X)-w/2,y=(int)MathF.Round(at.Y)-h/2;
        for(int j=Math.Max(0,y);j<Math.Min(Height,y+h);j++)
        for(int i=Math.Max(0,x);i<Math.Min(Width,x+w);i++)
        {
            int k=4*(j*Width+i);
            Pixels[k]=(byte)(rgb>>16);Pixels[k+1]=(byte)(rgb>>8);Pixels[k+2]=(byte)rgb;Pixels[k+3]=255;
        }
    }
    void Line(P a,P b,int tint)
    {
        int n=Math.Max(1,(int)a.Distance(b));
        for(int i=0;i<=n;i++)Rect(a+(b-a)*((float)i/n),3,3,tint);
    }
    public void Draw(Itinerary nav,float yaw)
    {
        int deck=nav.Deck;
        bool Here(Point3 p)=>Navigator.Level(p.Z)==deck;
        var focus=nav.Target!=null && Here(nav.Target.At)?nav.Target.At.Flat():new P(-6144,-4272);
        Center=nav.Follow?nav.Feet.Flat():focus;
        Scale=nav.Zoom==2?.235f:.106f;
        if(nav.Zoom==0)
        {
            float x0=0,x1=-20000,y0=20000,y1=-20000;
            foreach(var r in nav.Chart.Areas)
            {
                if(!Here(r.Min))continue;
                x0=Math.Min(x0,r.Min.X);x1=Math.Max(x1,r.Min.X+r.W);
                y0=Math.Min(y0,r.Min.Y);y1=Math.Max(y1,r.Min.Y+r.D);
            }
            Center=new((x0+x1)/2,(y0+y1)/2);
            Scale=Math.Min((Width-54)/(x1-x0),(Height-54)/(y1-y0));
        }
        Rect(new(Width/2,Height/2),Width,Height,0x081521);
        for(int x=0;x<Width;x+=40)Rect(new(x,Height/2),1,Height,0x102836);
        for(int y=0;y<Height;y+=40)Rect(new(Width/2,y),Width,1,0x102836);
        for(int border=1;border>=0;border--)
        foreach(var r in nav.Chart.Areas)
        {
            if(!Here(r.Min))continue;
            int w=(int)Math.Ceiling((r.W+32)*Scale),h=(int)Math.Ceiling((r.D+32)*Scale);
            int fill=r.Room==0?0x204156:Navigator.Allowed(nav.Flags,r.Room)?0x216963:0x813F4D;
            Rect(Pixel(r.Center),w+2*border,h+2*border,border==1?0x5691A9:fill);
        }
        foreach(var door in Passage.Doors)
        {
            var p=new Point3(door.At,door.Z);
            if(!Here(p))continue;
            Rect(Pixel(p),Math.Max(2,(int)(door.W*Scale)),Math.Max(2,(int)(door.D*Scale)),
                door.Lift>=0?0xAE94FF:Navigator.Allowed(nav.Flags,door.Room)?0x77C3C4:0xFF6875);
        }
        foreach(var shaft in Passage.Shafts)
            if(deck is not (2 or 6))Rect(Pixel(new(shaft,0)),10,10,0xAE94FF);
        var last=nav.Feet;
        foreach(var step in nav.Steps)
        {
            if(Here(last) && Here(step.At))Line(Pixel(last),Pixel(step.At),0xFFC154);
            if(Here(step.At) && step.Action!="")Rect(Pixel(step.At),9,9,0xFFC154);
            last=step.At;
        }
        foreach(var goal in nav.Goals)
        {
            if(!Here(goal.At))continue;
            var at=Pixel(goal.At);
            if(goal==nav.Target){Rect(at,17,17,0xFFB338);Rect(at,11,11,0x132331);}
            Rect(at,7,7,!Navigator.Allowed(nav.Flags,goal.Room)?0xFF6875:goal.Task?0xFFCA70:0x7DF2DA);
        }
        if(Here(nav.Feet))
        {
            var pos=Pixel(nav.Feet);
            var f=P.Heading(yaw);
            Rect(pos,15,15,0x091929);Rect(pos,9,9,0xEFFFFF);
            Line(pos,pos+new P(f.X,-f.Y)*17,0xFFFFFF);
        }
    }
}
