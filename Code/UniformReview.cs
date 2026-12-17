using System;

namespace Rayon;

// An isolated, disposable review session. No live Rules, disk archives, Steam
// identities, admin sessions or payment data are passed to this component.
public sealed class UniformReview
{
    readonly Rules rules;
    readonly Player trainer;
    public Player Recruit {get;}
    public Terminal Menu {get;}
    public bool SampleFinishes {get;private set;}
    public Uniform Displayed=>Menu.Page?.Preview??rules.UniformFor(Recruit.Record);
    public UniformReview(long utc,bool studio=false)
    {
        rules=new Rules(new Archive(),utc);
        trainer=rules.Join("review-instructor",true);
        rules.Act(trainer,"register",1,value:"Тренер");
        Recruit=rules.Join("76561197960265729",true);
        rules.Act(Recruit,"register",1,value:"Дозор-7");
        rules.Act(trainer,"grant",5,Recruit.Id);
        rules.Act(trainer,"grant",6,Recruit.Id);
        Menu=new Terminal(rules,Recruit){ReviewOnly=true,Studio=studio};
    }
    // A partial Workshop installation should open on a model the tester owns.
    // Use normal role/transfer actions and never promote the cadet to find one.
    public void StartWith(Func<Uniform,bool> installed)
    {
        var gear=Displayed;
        for(int job=0;job<Rules.Jobs.Length;job++)
            for(int division=0;division<Formation.Catalog.Length;division++)
            {
                if(!installed(gear with {Job=job,Division=division}))continue;
                for(int i=0;i<division;i++)Transfer();
                for(int i=0;i<job;i++)NextJob();
                return;
            }
    }
    public void NextJob()
    {
        Recruit.Tell(rules.Act(Recruit,"job",(Recruit.Job+1)%Rules.Jobs.Length));
        Menu.RefreshUniform();
    }
    public void Transfer()
    {
        var key=Recruit.Record.Formation;
        int target=(Formation.Index(key)+1)%Formation.Catalog.Length;
        Recruit.Tell(rules.Act(trainer,"formation",Recruit.Id,target,value:key));
        Menu.Show("outfit");
    }
    public void Promote()
    {
        var s=Recruit.Record;
        int rank=s.Rank();
        if(rank>=Rules.Requirements.Length){Recruit.Tell("Высшее звание достигнуто");return;}
        s.Flights=Math.Max(s.Flights,Rules.Requirements[rank]);
        if(rank>=4)rules.Act(trainer,"promote",s.Id,s.Grade);
        Recruit.Tell("Учебное повышение • "+Rules.Ranks[s.Rank()]);
        Menu.RefreshUniform();
    }
    public void Unlock()
    {
        var s=Recruit.Record;
        s.Iskra=7;
        s.Defenses=10;
        s.Routes=3;
        s.Skill[1]=3;
        Recruit.Tell("Все пять учебных знаков доступны до выхода из теста");
        Menu.RefreshUniform();
    }
    public void ToggleSupport()
    {
        SampleFinishes=!SampleFinishes;
        if(SampleFinishes)rules.LoadSupporters(new(){[Recruit.Account]=Decorations.Skus[1..]});
        else rules.LoadSupporters(new());
        Recruit.Tell(SampleFinishes?"Учебные отделки выданы • без оплаты":"Учебные отделки отозваны");
        Menu.RefreshUniform();
    }
}
