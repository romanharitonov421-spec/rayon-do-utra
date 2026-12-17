using Rayon;

// Low-spec test viewport. The same parts are sent to ModelRenderer by the s&box client.
sealed class Viewport
{
    public readonly int Width,Height;
    public readonly int[] Image;
    readonly float[] depth;
    readonly Dictionary<string,int> colors=new();
    Pose camera;
    float focal;
    readonly record struct Face(int A,int B,int C,int D);
    static readonly Face[] CubeFaces=[
        new(0,4,6,2),new(1,3,7,5),new(0,1,5,4),new(2,6,7,3),new(0,2,3,1),new(4,5,7,6)];
    static readonly Point3[] UnitSphere=Enumerable.Range(0,60).Select(i=>Point3.Aim(i%10*36,i/10*36-90)).ToArray();
    public Viewport(int w,int h)
    {
        Width=w;Height=h;
        Image=new int[w*h];
        depth=new float[w*h];
    }
    public void Begin(Pose eye,float fov)
    {
        camera=eye;
        focal=Width*.5f/MathF.Tan(fov*MathF.PI/360);
        ClearDepth();
        for(int y=0;y<Height;y++)
        {
            int v=Math.Clamp((int)(26*(y-Height*.5f)/focal-34*eye.Forward.Z+13),0,35);
            Array.Fill(Image,unchecked((int)0xff060D20)+v*0x010102,y*Width,Width);
        }
    }
    public void ClearDepth()=>Array.Clear(depth);
    int Shade(string hex,float strength)
    {
        if(!colors.TryGetValue(hex,out int rgb))
        {
            rgb=Convert.ToInt32(hex.Substring(1),16);
            colors[hex]=rgb;
        }
        int Channel(int shift)=>Math.Min(255,(int)(((rgb>>shift)&255)*strength));
        return unchecked((int)0xff000000)|(Channel(16)<<16)|(Channel(8)<<8)|Channel(0);
    }
    Point3 Local(Point3 v)
    {
        var d=v-camera.Origin;
        return new(d.Dot(camera.Forward),-d.Dot(camera.Left),-d.Dot(camera.Up));
    }
    public void Draw(List<MeshPart> parts)
    {
        Span<Point3> vert=stackalloc Point3[60];
        foreach(var part in parts)
        {
            var p=part.Pose;
            var center=Local(p.Origin);
            var extent=part.Size*.5f;
            float radius=extent.Length();
            if(center.X+radius<1 || Math.Abs(center.Y)>center.X*Width*.5f/focal+radius*2 ||
                Math.Abs(center.Z)>center.X*Height*.5f/focal+radius*2)continue;
            if(part.Round)
            {
                for(int i=0;i<UnitSphere.Length;i++)
                {
                    var q=UnitSphere[i];
                    vert[i]=Local(p.At(q.X*extent.X,q.Y*extent.Y,q.Z*extent.Z));
                }
                for(int i=0;i<50;i++)
                {
                    int j=i%10==9?i-9:i+1;
                    float bright=part.Glow?1.15f:.83f+.35f*UnitSphere[i].Z;
                    Quad(vert[i],vert[j],vert[j+10],vert[i+10],Shade(part.Tint,bright));
                }
                continue;
            }
            for(int i=0;i<8;i++)vert[i]=Local(p.At((i&1)==0?-extent.X:extent.X,
                (i&2)==0?-extent.Y:extent.Y,(i&4)==0?-extent.Z:extent.Z));
            for(int i=0;i<6;i++)
            {
                var axis=i<2?p.Forward:i<4?p.Left:p.Up;
                var normal=axis*(i%2==0?-1:1);
                var half=i<2?extent.X:i<4?extent.Y:extent.Z;
                if((camera.Origin-p.Origin).Dot(normal)<half)continue;
                var face=CubeFaces[i];
                float bright=part.Glow?1.12f:.77f+.37f*normal.Z-.17f*normal.X+.09f*normal.Y;
                Quad(vert[face.A],vert[face.B],vert[face.C],vert[face.D],Shade(part.Tint,bright));
            }
        }
    }
    // Clip the polygon to the near plane before the perspective divide.
    void Quad(Point3 a,Point3 b,Point3 c,Point3 d,int tint)
    {
        if(a.X<1&&b.X<1&&c.X<1&&d.X<1)return;
        Span<Point3> q=stackalloc Point3[]{a,b,c,d};
        Span<Point3> screen=stackalloc Point3[6];
        int n=0;
        var last=d;
        foreach(var v in q)
        {
            if((v.X>=1)!=(last.X>=1))
            {
                float t=(1-last.X)/(v.X-last.X);
                screen[n++]=Project(last+(v-last)*t);
            }
            if(v.X>=1)screen[n++]=Project(v);
            last=v;
        }
        for(int i=2;i<n;i++)Triangle(screen[0],screen[i-1],screen[i],tint);
    }
    Point3 Project(Point3 p)=>new(Width*.5f+p.Y*focal/p.X,Height*.5f+p.Z*focal/p.X,1/p.X);
    public bool Screen(Point3 pos,out Point3 pixel)
    {
        var local=Local(pos);
        pixel=local.X<1?default:Project(local);
        return local.X>=1 && pixel.X>0 && pixel.X<Width && pixel.Y>0 && pixel.Y<Height;
    }
    void Triangle(Point3 a,Point3 b,Point3 c,int tint)
    {
        if(b.Y<a.Y)(a,b)=(b,a);
        if(c.Y<a.Y)(a,c)=(c,a);
        if(c.Y<b.Y)(b,c)=(c,b);
        int start=Math.Max(0,(int)MathF.Ceiling(a.Y));
        int end=Math.Min(Height,(int)MathF.Ceiling(c.Y));
        if(start>=end)return;
        float slope=(c.X-a.X)/(c.Y-a.Y);
        float dz=(c.Z-a.Z)/(c.Y-a.Y);
        float width=b.X-a.X-slope*(b.Y-a.Y);
        if(Math.Abs(width)<.0001f)return;
        float inc=(b.Z-a.Z-dz*(b.Y-a.Y))/width;
        for(int y=start;y<end;y++)
        {
            float x0=a.X+slope*(y-a.Y);
            float x1=y<b.Y?a.X+(y-a.Y)*(b.X-a.X)/(b.Y-a.Y):b.X+(y-b.Y)*(c.X-b.X)/(c.Y-b.Y);
            int l=Math.Max(0,(int)MathF.Ceiling(Math.Min(x0,x1)));
            int r=Math.Min(Width,(int)MathF.Ceiling(Math.Max(x0,x1)));
            float z=a.Z+dz*(y-a.Y)+(l-x0)*inc;
            int k=y*Width+l;
            for(int x=l;x<r;x++,k++,z+=inc)
                if(z>depth[k]){depth[k]=z;Image[k]=tint;}
        }
    }
}
