using Rayon;

static class VisualChecks
{
    internal static void Run()
    {
        void Check(bool ok,string name){if(!ok)throw new Exception("Витрина • "+name);}
        foreach(var shape in Enum.GetValues<Form>())
        {
            var triangles=Surface.Build(shape);
            var edges=new Dictionary<(Point3,Point3),int>();
            void Edge(Point3 a,Point3 b)
            {
                edges[(a,b)]=edges.GetValueOrDefault((a,b))+1;
            }
            Check(triangles.Count>=32,"детализация "+shape);
            foreach(var face in triangles)
            {
                Check(Math.Abs(face.Normal.Length()-1)<.001f,"нормаль "+shape);
                Edge(face.A,face.B);Edge(face.B,face.C);Edge(face.C,face.A);
            }
            Check(edges.All(e=>e.Value==1 && edges.ContainsKey((e.Key.Item2,e.Key.Item1))),"замкнутая поверхность "+shape);
        }
        var art=new DeckArt();
        for(int i=0;i<Exhibits.Titles.Length;i++)
        {
            Exhibits.Build(art,i,.2f);
            Check(art.Parts.Count>=40 && art.Parts.All(p=>p.Size.X>0 && p.Size.Y>0 && p.Size.Z>0 && float.IsFinite(p.Pose.Origin.Length())),"экспонат "+i);
            if(Exhibits.Armor(i) is Uniform u)
            {
                Check(CloneKit.For(u)!=null,"связь формы с каталогом");
                Check(art.Parts.Any(p=>p.Shape==Form.Crown) && art.Parts.Any(p=>p.Shape==Form.Cuirass),"броня");
            }
        }
        var hatch=Passage.Doors.First(h=>h.Room==5);
        var open=Enumerable.Repeat(1f,Passage.Doors.Length).ToArray();
        Point3 At(int n)=>new(hatch.At+hatch.Axis*n,hatch.Z+60);
        Check(ShipEquipment.Boom(At(-50),At(50),open)==1,"проход камеры");
        open[Array.IndexOf(Passage.Doors,hatch)]=0;
        Check(ShipEquipment.Boom(At(-50),At(50),open)<.5f,"блокировка у створки");
        foreach(var fixture in Enum.GetValues<Fixture>())
            Check(ShipEquipment.Path(fixture).StartsWith("mount://gmod/models/") && ShipEquipment.Path(fixture).EndsWith(".mdl.vmdl"),"локальный источник");
        Check(Briefing.Assignment(2<<16).Contains("Академия") && Briefing.Assignment(3<<16).Contains("Медблок") && Briefing.Assignment(1<<16).Contains("Ангар"),"проводник");
        Console.WriteLine("OK • 10 профилей сетки, 5 экспонатов, камера, проводник и 11 ссылок Workshop");
    }
}
