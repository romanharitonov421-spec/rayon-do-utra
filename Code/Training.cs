using System;
using System.Linq;

namespace Rayon;

public sealed partial class Defense
{
    public bool CourseChanged;
    void Credit(Player p,int lesson)
    {
        if(Stage!=Phase.Practice||(p.Record.Iskra&lesson)!=0)return;
        p.Record.Iskra|=lesson;
        if(p.Record.Iskra==7 && p.Record.Formation=="cadet")p.Record.Formation="1st";
        CourseChanged=true;
        p.Tell(p.Record.Iskra==7?"Искра пройдена • открыт реестр отрядов"+Decorations.Unlocked(1):
            "Искра • "+(lesson==1?"мишень поражена":lesson==2?"батарея заменена":"спарринг пройден"));
    }
    public string Spar(Player p)
    {
        if(Stage!=Phase.Practice || !p.Body.Alive)return "Спарринг доступен в тире";
        var old=Enemies.FirstOrDefault(e=>e.Trainee==p.Id);
        if(old!=null)
        {
            Enemies.Remove(old);
            Shots.RemoveAll(s=>s.Trainee==p.Id);
            return "Спарринг остановлен";
        }
        var d=Spawn(Drone.Sentry,new(5890,-94));
        d.Trainee=p.Id;
        d.Ready=Clock+1;
        return "Дозор • цельтесь в ядро. Учебные заряды безопасны";
    }
    void TrainingTick(float dt)
    {
        foreach(var e in Enemies)
        {
            if(e.Trainee==0||e.Stunned>Clock)continue;
            var p=Team.Find(q=>q.Id==e.Trainee);
            if(p==null)continue;
            var center=new Point3(p.Pos,p.Body.Eye*.76f);
            if(e.Charging)
            {
                if(Clock<e.FireAt)continue;
                FireSalvo(e);
                e.FireAt=0;
                e.Ready=Clock+e.Spec.Pause;
                continue;
            }
            e.At=e.At.Towards(new(5890,-100+36*MathF.Sin((float)Clock*1.35f+e.Id)),e.Spec.Speed*dt);
            var d=center-e.Center;
            e.Yaw=MathF.Atan2(d.Y,d.X)*180/MathF.PI;
            if(Clock>=e.Ready&&d.Length()<e.Spec.Reach&&Deck.Sight(e.Center,center))
            {
                e.Aim=center;
                e.FireAt=Clock+e.Spec.Windup;
            }
        }
    }
}
