namespace Rayon;

// Shortest unobstructed legs to the next portal or work station inside one compartment.
// Its furniture and the player's radius come from the same plan as Transit.Step.
internal sealed class FloorRoute
{
    const float Radius=Passage.Radius;
    readonly Barrier[] barriers;
    readonly Cabin room;
    P[] corners;
    List<(int To,float Cost)>[] edges;
    static readonly Lazy<FloorRoute>[] cache=Passage.Cells.Select(c=>new Lazy<FloorRoute>(()=>new(c))).ToArray();

    FloorRoute(Cabin cell)
    {
        room=cell;
        var seen=Passage.Obstacles[room.Id].Select(p=>new Barrier(new(p.X,p.Y),p.W,p.D,p.Height)).ToList();
        if(room==Passage.Range)
        {
            foreach(var wall in Deck.Cover)
                seen.Add(new(ShipLayout.Cells[Deck.Room].World(wall.At).Flat(),wall.D,wall.W,wall.H));
            seen.Add(new(ShipLayout.Cells[Deck.Room].World(Deck.Reactor.Flat()).Flat(),106,106,120));
        }
        barriers=seen.ToArray();
    }
    bool Free(P a,P b)
    {
        var origin=new Point3(a,1);
        var delta=new Point3(b-a,0);
        foreach(var box in barriers)
            if(box.Hit(origin,delta,Radius-.01f)<=1)return false;
        return true;
    }
    void Build()
    {
        List<P> points=[];
        foreach(var prop in barriers)
        foreach(int sx in new[]{-1,1})
        foreach(int sy in new[]{-1,1})
        {
            var p=prop.At+new P(sx*(prop.W*.5f+Radius+10),sy*(prop.D*.5f+Radius+10));
            if(room.Contains(p,Radius+5) && barriers.All(b=>!b.Blocks(p,Radius+2)))points.Add(p);
        }
        corners=points.Distinct().ToArray();
        edges=corners.Select(_=>new List<(int,float)>()).ToArray();
        for(int i=0;i<corners.Length;i++)
        for(int j=0;j<i;j++)
        {
            if(!Free(corners[i],corners[j]))continue;
            float cost=corners[i].Distance(corners[j]);
            edges[i].Add((j,cost));
            edges[j].Add((i,cost));
        }
    }

    List<Marker> Avoid(P current,P target)
    {
        if(Free(current,target))return [];
        if(corners==null)Build();
        int n=corners.Length;
        var prev=new int[n];
        var best=new float[n];
        var search=new PriorityQueue<int,float>();
        Array.Fill(prev,-1);
        for(int i=0;i<n;i++)
        {
            best[i]=float.MaxValue;
            if(!Free(current,corners[i]))continue;
            best[i]=current.Distance(corners[i]);
            search.Enqueue(i,best[i]+target.Distance(corners[i]));
        }
        while(search.TryDequeue(out int j,out float estimate))
        {
            if(estimate>best[j]+target.Distance(corners[j]))continue;
            if(Free(corners[j],target))
            {
                List<Marker> route=[];
                for(int k=j;k!=-1;k=prev[k])
                    route.Add(new(room.Level,corners[k],"Обойдите оборудование"));
                route.Reverse();
                return route;
            }
            foreach(var (to,cost) in edges[j])
            {
                if(best[j]+cost>=best[to])continue;
                best[to]=best[j]+cost;
                prev[to]=j;
                search.Enqueue(to,best[to]+target.Distance(corners[to]));
            }
        }
        return [];
    }

    public static List<Marker> Detour(Cabin cell,P current,P target)=>cache[cell.Id].Value.Avoid(current,target);
}
