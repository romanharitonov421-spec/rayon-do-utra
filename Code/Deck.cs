using System;
using System.Collections.Generic;

namespace Rayon;

// The same geometry drives rendering, movement, line of sight and swept projectile tests.
public readonly record struct Point3(float X, float Y, float Z)
{
    public Point3(P xy, float z) : this(xy.X,xy.Y,z) {}
    public P Flat() => new(X,Y);
    public float Dot(Point3 b) => X*b.X+Y*b.Y+Z*b.Z;
    public float Length() => MathF.Sqrt(Dot(this));
    public Point3 Unit() => this*(1/MathF.Max(.001f,Length()));
    public static Point3 operator +(Point3 a,Point3 b) => new(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
    public static Point3 operator -(Point3 a,Point3 b) => new(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
    public static Point3 operator *(Point3 a,float k) => new(a.X*k,a.Y*k,a.Z*k);
    public static Point3 Aim(float yaw,float pitch)
    {
        float rad=pitch*MathF.PI/180;
        return new(P.Heading(yaw)*MathF.Cos(rad),-MathF.Sin(rad));
    }
}

public readonly record struct Barrier(P At,float W,float D,float H)
{
    public bool Blocks(P p,float radius) =>
        Math.Abs(At.X-p.X)<W/2+radius && Math.Abs(At.Y-p.Y)<D/2+radius;

    // The returned value is a fraction of this step, or >1 for a miss.
    public float Hit(Point3 start,Point3 delta,float margin=0)
    {
        float low=0, high=1;
        return Clip(start.X-At.X,delta.X,W/2+margin,ref low,ref high)
            && Clip(start.Y-At.Y,delta.Y,D/2+margin,ref low,ref high)
            && Clip(start.Z-H/2,delta.Z,H/2,ref low,ref high) ? low : 2;
    }
    static bool Clip(float x,float step,float half,ref float low,ref float high)
    {
        if(Math.Abs(step)<.00001f)return Math.Abs(x)<=half;
        float a=(-half-x)/step, b=(half-x)/step;
        low=Math.Max(low,Math.Min(a,b));
        high=Math.Min(high,Math.Max(a,b));
        return high>=low;
    }
}

public static class Deck
{
    public const int Room=13;
    public const float Left=5200,Right=7420,Side=745;
    public static readonly Point3 Reactor=new(5350,0,66);
    public static readonly P[] Stations=[new(5440,485),new(5440,-485)];
    public static readonly P[] Starts=[new(5550,0),new(5550,-100),new(5550,100),new(5550,-200),new(5550,200),new(5550,300)];
    public static readonly Barrier[] Cover=[
        new(new(5740,248),86,180,118), new(new(5740,-248),86,180,118),
        new(new(5960,86),64,122,46), new(new(5960,-86),64,122,46),
        new(new(6130,515),156,100,154), new(new(6130,-515),156,100,154),
        new(new(6480,265),100,170,126), new(new(6480,-265),100,170,126),
        new(new(6830,480),96,196,46), new(new(6830,-480),96,196,46)
    ];
    public static readonly Barrier[] Walls=[
        new(new(Left-8,0),16,Side*2,345),new(new(Right+8,0),16,Side*2,345),
        new(new((Left+Right)/2,Side+8),Right-Left,16,345),
        new(new((Left+Right)/2,-Side-8),Right-Left,16,345)
    ];
    public static bool Free(P p,float radius)
    {
        if(p.X<Left+radius||p.X>Right-radius||Math.Abs(p.Y)>Side-radius||
            p.Distance(Reactor.Flat())<radius+53)return false;
        foreach(var b in Cover)if(b.Blocks(p,radius))return false;
        return true;
    }
    public static P Move(P at,P step,float radius)
    {
        var x=at+new P(step.X,0);
        if(Free(x,radius))at=x;
        var y=at+new P(0,step.Y);
        return Free(y,radius)?y:at;
    }
    public static bool Sight(Point3 a,Point3 b)
    {
        foreach(var wall in Cover)if(wall.Hit(a,b-a)<=1)return false;
        return true;
    }
    public static float Surface(Point3 a,Point3 d)
    {
        float best=2;
        if(d.Z<0 && a.Z+d.Z<=0)best=-a.Z/d.Z;
        if(d.Z>0 && a.Z+d.Z>=345)best=(345-a.Z)/d.Z;
        foreach(var box in Walls)best=Math.Min(best,box.Hit(a,d));
        foreach(var box in Cover)best=Math.Min(best,box.Hit(a,d));
        return best;
    }
    public static float Sphere(Point3 a,Point3 d,Point3 center,float radius)
    {
        var offset=a-center;
        float c=offset.Dot(offset)-radius*radius;
        if(c<=0)return 0;
        float b=offset.Dot(d),k=d.Dot(d);
        if(b>=0||k<.0000001f)return 2;
        float det=b*b-k*c;
        if(det<0)return 2;
        float t=(-b-MathF.Sqrt(det))/k;
        return t<=1?t:2;
    }
}
