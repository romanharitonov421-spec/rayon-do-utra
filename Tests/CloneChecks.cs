using System.Text.Json;
using Rayon;

internal static class CloneChecks
{
    static void Check(bool success,string detail)
    {
        if(!success)throw new Exception("Примерочная Workshop • "+detail);
    }

    static Dictionary<string,int> Groups(CloneKit kit,Uniform u)
    {
        var groups=new Dictionary<string,int>();
        kit.Dress(u,groups.Add);
        return groups;
    }

    static void CheckGuide()
    {
        const string file="WORKSHOP.html";
        if(!File.Exists(file))return;
        var html=File.ReadAllText(file);
        var data=html.Split("id=\"profiles\">")[1].Split("</script>")[0];
        using var guide=JsonDocument.Parse(data);
        var root=guide.RootElement;
        for(int rank=1;rank<=7;rank++)
        for(int division=0;division<Formation.Catalog.Length;division++)
        for(int job=0;job<Rules.Jobs.Length;job++)
        {
            var kit=CloneKit.For(new(default,1,0,0,0,Rank:rank,Job:job,Division:division));
            int index=root.GetProperty("rows")[rank-1][division][job].GetInt32();
            var model=root.GetProperty("models")[index];
            Check(model[0].GetString()==kit.Title && model[1].GetString()==kit.Pack &&
                "mount://gmod/"+model[2].GetString()+".vmdl"==kit.Path &&
                html.Contains("filedetails/?id="+kit.Pack),"профиль в справочнике Workshop");
        }
    }

    public static void Run()
    {
        var session=new UniformReview(1801000000);
        session.Menu.Show("outfit");
        var seen=new HashSet<string>();
        var grades=new HashSet<string>();
        int cases=0;
        for(int rank=1;rank<Rules.Ranks.Length;rank++)
        {
            for(int division=0;division<Formation.Catalog.Length;division++)
            {
                for(int job=0;job<Rules.Jobs.Length;job++)
                {
                    var u=session.Displayed;
                    Check((u.Rank,u.Division,u.Job)==(rank,division,job),"смена профиля через учебную примерочную");
                    var kit=CloneKit.For(u);
                    Check(kit!=null && kit.Path.StartsWith("mount://gmod/models/") &&
                        kit.Path.EndsWith(".mdl.vmdl")&&!kit.Path.Contains("arms")&&!kit.Path.Contains(".."),"только персонажи из каталога");
                    seen.Add(kit.Path);
                    if(division==0 && job==0)grades.Add(kit.Path+JsonSerializer.Serialize(Groups(kit,u)));
                    Check((kit.Pack=="1814727199")==(division==4),"сохранение стиля «Тени»");
                    if(division==1 && job==0)
                        Check(kit.Path.EndsWith(rank>=6?"88th/officer1.mdl.vmdl":"88th/trooper1.mdl.vmdl"),"офицерский комплект 88-го");
                    if(division==2 && job is 1 or 5)
                        Check(Groups(kit,u)["helmet"]==(job==1?1:0),"разные шлемы эскадрильи");
                    var decorated=u with {Look=new(2,1,1,2,4),Decor=new(4,1,2,5,3)};
                    Check(CloneKit.For(decorated)==kit,"покупки не меняют должность");
                    Check(Groups(kit,u).Keys.ToHashSet().SetEquals(Groups(kit,decorated).Keys),"смена комплекта не оставляет старые детали");
                    session.NextJob();
                    cases++;
                }
                session.Transfer();
            }
            if(rank<7)session.Promote();
        }
        Check(cases==294 && seen.Count==28 && seen.SetEquals(CloneKit.All.Select(m=>m.Path)),"покрытие каталога");
        Check(grades.Count==7,"различимые ступени в Академии");
        string[] packs=["2846668241","3102090653","1814727199","2044717854"];
        for(int mask=0;mask<16;mask++)
        {
            var studio=new UniformReview(1801000000,true);
            bool Installed(Uniform u)=>(mask&(1<<Array.IndexOf(packs,CloneKit.For(u).Pack)))!=0;
            studio.StartWith(Installed);
            studio.Menu.Show("outfit");
            var u=studio.Displayed;
            Check(u.Rank==1&&studio.Menu.Page.Info.Contains("Студия"),"временный кадет");
            Check(mask==0?u.Job==0&&u.Division==0:Installed(u),"частичная установка Workshop");
        }
        var sample=session.Displayed;
        foreach(var invalid in new[]{sample with {Rank=0},sample with {Rank=8},sample with {Job=7},
            sample with {Division=-1},sample with {Division=6},sample with {FixedKit=true}})
            Check(CloneKit.For(invalid)==null,"возврат штатной модели");
        var g=new Rules(new Archive(),1801000000);
        var p=g.Join("review",true);
        g.Act(p,"register",1,value:"Тест");
        foreach(int slot in new[]{0,1,2,3,4,5,6})
        {
            var code=default(DressCode).Cycle(slot);
            var fixedUniform=g.DressFor(p.Record,code);
            Check(CloneKit.For(JsonSerializer.Deserialize<Uniform>(JsonSerializer.Serialize(fixedUniform)))==null,"приоритет устава");
        }
        Check(CloneKit.For(g.UniformFor(p.Record))!=null,"без устава доступен выбор");
        string wire=JsonSerializer.Serialize(g.UniformFor(p.Record));
        Check(!wire.Contains("FixedKit")&&!wire.Contains("mount://"),"без лишних полей и путей в обычном кадре");
        CheckGuide();
        Console.WriteLine($"OK • {cases} сочетания звания, должности и части • {seen.Count} моделей Workshop");
    }
}
