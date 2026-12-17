using System;
using System.Collections.Generic;

namespace Rayon;

public readonly record struct Blip(float X,float Y,bool Friendly,bool Elevated);
public sealed class Scanner
{
    public const int Limit=64;
    public int Range {get;private set;}=3000;
    public readonly List<Blip> Blips=new(Limit);
    public string Bearing {get;private set;}="";
    static readonly string[] Compass=["С","СЗ","З","ЮЗ","Ю","ЮВ","В","СВ"];
    public void Adjust(bool less)=>Range=Math.Clamp(Range+(less?-500:500),1000,8000);
    public void Scan(CombatFrame frame,IEnumerable<Actor> allies,int self,P at,float yaw)
    {
        Blips.Clear();
        var forward=P.Heading(yaw);
        int bearing=((int)MathF.Round(yaw)%360+360)%360;
        Bearing=$"{Compass[((bearing+22)/45)%8]}  {(360-bearing)%360:000}°   /   {Range}";
        void Plot(P point,bool friendly,bool elevated=false)
        {
            var d=point-at;
            if(Blips.Count>=Limit||d.Length()>Range)return;
            float x=(d.X*forward.Y-d.Y*forward.X)/Range;
            float y=-(d.X*forward.X+d.Y*forward.Y)/Range;
            Blips.Add(new(x,y,friendly,elevated));
        }
        foreach(var q in allies)if(q.Id!=self)Plot(q.At,true);
        foreach(var d in frame.Drones)
            if(d.Trainee==0||d.Trainee==self)Plot(d.At.Flat(),false,d.At.Z>96);
    }
    // A shoulder camera shortens in front of solid cover. Shots always
    // originate from the server eye, including when aiming around corners.
    public static Pose Shoulder(Point3 eye,float yaw,float pitch,bool driving)
    {
        var aim=Pose.Facing(eye,yaw,pitch);
        var offset=aim.Forward*(driving?-171:-118)+aim.Left*(driving?0:-34)+aim.Up*(driving?55:29);
        float hit=Deck.Surface(eye,offset);
        var at=eye+offset*Math.Clamp(hit-.055f,0,1);
        var look=eye+aim.Forward*630-at;
        return Pose.Facing(at,MathF.Atan2(look.Y,look.X)*180/MathF.PI,
            -MathF.Atan2(look.Z,look.Flat().Length())*180/MathF.PI);
    }
}
