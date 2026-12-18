namespace Rayon;

public static class Sightlines
{
    // Distance along a shoulder camera ray before it meets a closed hatch, bulkhead or equipment.
    // Restricting the arm on the host keeps both clients consistent around corners.
    public static float Boom(Rules g,Player p,float pitch)
    {
        if(p.Pod!=null || g.TravelDeck.Passenger(p.Feet)>=0)return 0;
        var start=Projection.At(p);
        var cell=Passage.Find(start);
        if(cell==null)return 0;
        var eye=start+new Point3(0,0,p.Body?.Eye??62);
        var ray=Point3.Aim(Projection.Yaw(p),pitch)*-132+new Point3(0,0,27);
        float limit=1;
        if(p.Body!=null)
        {
            var a=new Point3(p.Pos,eye.Z-start.Z);
            var step=new Point3(ray.Y,-ray.X,ray.Z);
            limit=Math.Min(limit,Deck.Surface(a,step));
        }
        foreach(var prop in Passage.Obstacles[cell.Id])
        {
            var bounds=new Barrier(new(prop.X,prop.Y),prop.W,prop.D,prop.Height+4);
            limit=Math.Min(limit,bounds.Hit(new Point3(eye.Flat(),eye.Z-start.Z),ray,4));
        }
        if(cell==Passage.Range)
        {
            foreach(var b in Deck.Cover)
                limit=Math.Min(limit,b.Hit(new Point3(Passage.Arena(start),eye.Z-start.Z),new(ray.Y,-ray.X,ray.Z),5));
        }
        // The arm is shorter than any pair of consecutive doorways.
        for(int i=1;i<=33;i++)
        {
            float t=i/33f;
            if(t>limit)break;
            Point3 at=eye+ray*t;
            if(at.Z<start.Z+7 || at.Z>start.Z+149){limit=t;break;}
            if(cell.Contains(at.Flat(),11))continue;
            bool aperture=false;
            foreach(var gate in Passage.Exits[cell.Id])
            {
                if(g.TravelDeck.Open[gate.Id]<.97f || gate.Lateral(at.Flat())>gate.Width*.5f-9 ||
                    Math.Abs(gate.Depth(at.Flat()))>145 || at.Z-start.Z>104)continue;
                var other=Passage.Cells[gate.Other(cell.Id)];
                if(!Passage.Allowed(g,p,other))continue;
                aperture=true;
                break;
            }
            if(!aperture){limit=t;break;}
        }
        return Math.Clamp(limit-.052f,0,1);
    }

    // A fully closed door hides the entire adjoining compartment.
    // Flood through partially open doors too, so no wall pops in during its animation.
    public static HashSet<int> Visible(Transit transit,Cabin cell)
    {
        if(cell==null)return [];
        var cells=new HashSet<int>{cell.Id};
        var waiting=new Stack<int>();
        waiting.Push(cell.Id);
        while(waiting.TryPop(out int id))
        {
            foreach(var gate in Passage.Exits[id])
            {
                if(transit.Open[gate.Id]<.001f)continue;
                int next=gate.Other(id);
                if(cells.Add(next))waiting.Push(next);
            }
        }
        return cells;
    }

    public static ObjectView Guide(Player p,Course route,double now)
    {
        if(route==null || route.Path.Count==0 || p.Body!=null)return null;
        Marker step=route.Path[0];
        var to=step.At-p.Feet.Flat();
        float length=to.Length();
        if(length<43 || step.Level!=Passage.NearestLevel(p.Feet.Z))return null;
        var normal=to.Unit();
        var at=p.Feet.Flat()+normal*Math.Min(84,length-12)+new P(normal.Y,-normal.X)*25;
        if(Passage.Find(p.Feet)?.Contains(at,12)!=true)return null;
        return new("escort","guide",new(at,p.Feet.Z+40+(float)Math.Sin(now*2.7)*2),
            MathF.Atan2(normal.Y,normal.X)*180/MathF.PI);
    }
}
