using System;
using System.Collections.Generic;

namespace Rayon;

public enum Effect { Fire,Impact,Hit,Critical,Kill,Hurt,Core,Down,Deflect,Pulse,Reload,Lock,Rescue }
public sealed record Flash(int Id,double Time,Effect Kind,Point3 At,int Owner,int Value);
public sealed class Bolt
{
    // Owner 0 is hostile. Only the server creates bolts or changes their allegiance.
    public int Id,Owner,Kind,Power,Trainee;
    public Point3 At,Velocity;
    public float Travel;
}

public sealed partial class Defense
{
    int nextFx,nextBolt;
    public const int ShotLimit=144;
    void FlashAt(Effect kind,Point3 at,int owner=0,int value=0)
    {
        if(Events.Count>=72)Events.RemoveAt(0);
        Events.Add(new(++nextFx,Clock,kind,at,owner,value));
    }
    void Launch(int owner,int kind,Point3 start,Point3 velocity,int power,int trainee=0)
    {
        if(Shots.Count>=ShotLimit)return;
        Shots.Add(new(){Id=++nextBolt,Owner=owner,Kind=kind,At=start,Velocity=velocity,Power=power,Trainee=trainee});
    }
    public void Reload(Player p)
    {
        if(!Finished && p.Body.Reload(Clock))FlashAt(Effect.Reload,new(p.Pos,40),p.Id);
    }
    public void Ion(Player p)
    {
        var f=p.Body;
        if(!f.Alive || f.Mounted || f.PulseAt>Clock || Finished)return;
        var source=new Point3(p.Pos,f.Eye);
        f.PulseAt=Clock+(p.Record.Has(Patch.ARC)?15:20);
        FlashAt(Effect.Pulse,source,p.Id);
        foreach(var e in Enemies)
        {
            if(e.Trainee>0 && e.Trainee!=p.Id || e.At.Distance(p.Pos)>490||!Deck.Sight(source,e.Center))continue;
            e.Stunned=Clock+(e.Type==Drone.Warden?1:2.6);
            e.FireAt=0;
            e.Ready=e.Stunned+.35;
            if(Hostile)f.Damage+=e.Shield;
            e.Shield=0;
        }
        Shots.RemoveAll(b=>b.Owner==0 && (b.Trainee==0||b.Trainee==p.Id) && (b.At-source).Length()<490 && Deck.Sight(source,b.At));
    }
    void Shoot(Player p)
    {
        var f=p.Body;
        if(f.Weapon==Armory.Blade&&f.Focus)return;
        var origin=new Point3(p.Pos,f.Eye);
        if(f.Weapon!=Armory.Blade && f.Ammo==0){Reload(p);return;}
        if(!f.SpendShot(Clock))return;
        var gun=f.Gun;
        FlashAt(Effect.Fire,origin,p.Id,f.Weapon);
        if(f.LockedUntil>Clock)FlashAt(Effect.Lock,origin,p.Id);
        if(f.Weapon==Armory.Blade)
        {
            var face=Point3.Aim(p.Yaw,f.Pitch);
            foreach(var e in Enemies)
            {
                var diff=e.Center-origin;
                if(e.Health>0 && (e.Trainee==0||e.Trainee==p.Id) && diff.Length()<=139+e.Radius && diff.Unit().Dot(face)>.48f &&
                   Deck.Sight(origin,e.Center))Damage(p,e,gun.Power,false,e.Center);
            }
            return;
        }
        float cone=gun.Spread*(f.Focus?(gun.Rays>1?.72f:.17f):1);
        if(f.Weapon==0 && !f.Focus && (f.Installed&Mods.Laser)!=0)cone*=.6f;
        if(f.Crouch)cone*=.68f;
        if(f.Injury.Shaking)cone*=1.6f;
        if(p.Forward!=0||p.Strafe!=0)cone*=p.Sprint?2.4f:1.55f;
        // A tight first shot; consecutive hot shots bloom in a deterministic spiral.
        for(int i=0;i<gun.Rays;i++)
        {
            float angle=(nextFx+1)*2.39996f+i*1.0472f;
            float radius=gun.Rays>1?(i==0?0:cone):cone*Math.Max(0,f.Heat-gun.Heat)*.016f;
            var direction=Point3.Aim(p.Yaw+MathF.Cos(angle)*radius,f.Pitch+MathF.Sin(angle)*radius);
            Launch(p.Id,f.Weapon,origin,direction*gun.Speed,gun.Power);
        }
    }

    void Damage(Player p,Raider e,int power,bool critical,Point3 impact)
    {
        int absorbed=Math.Min(power,e.Shield);
        e.Shield-=absorbed;
        int damage=power-absorbed;
        if(critical)damage+=damage/2;
        damage=Math.Min(e.Health,damage);
        e.Health-=damage;
        if(Hostile)p.Body.Damage+=absorbed+damage;
        if(e.Type==Drone.Target)Credit(p,1);
        var kind=critical && damage>0?Effect.Critical:Effect.Hit;
        if(e.Health==0)
        {
            if(e.Type==Drone.Target)e.Health=e.MaxHealth;
            else
            {
                if(e.Trainee==p.Id)Credit(p,4);
                p.Body.Kills++;
                kind=Effect.Kill;
            }
        }
        FlashAt(kind,impact,p.Id,absorbed+damage);
    }
    void SimulateShots(float dt)
    {
        for(int i=Shots.Count-1;i>=0;i--)
        {
            var bolt=Shots[i];
            var step=bolt.Velocity*dt;
            bool terminated=bolt.Owner==0?HostileHit(bolt,step):FriendlyHit(bolt,step);
            if(terminated||bolt.Travel>3200)Shots.RemoveAt(i);
        }
    }
    static void AdvanceBolt(Bolt bolt,Point3 delta)
    {
        bolt.At+=delta;
        bolt.Travel+=delta.Length();
    }
    bool FriendlyHit(Bolt b,Point3 step)
    {
        var owner=Team.Find(q=>q.Id==b.Owner);
        if(owner==null)return true;
        float hit=Deck.Surface(b.At,step);
        Raider victim=null;
        foreach(var e in Enemies)
        {
            if(e.Health<=0 || e.Trainee>0 && e.Trainee!=b.Owner)continue;
            float t=Deck.Sphere(b.At,step,e.Center,e.Radius);
            if(t>=hit)continue;
            hit=t;victim=e;
        }
        if(hit>1){AdvanceBolt(b,step);return false;}
        var before=b.At;
        AdvanceBolt(b,step*hit);
        if(victim==null){FlashAt(Effect.Impact,b.At);return true;}
        // Test the diagonal through the shell, even if this substep only entered the outer hull.
        bool crit=Deck.Sphere(before,step.Unit()*(step.Length()+2*victim.Radius),
            victim.Center,victim.Radius*.34f)<=1;
        int power=b.Power;
        if(b.Kind==2)power=(int)(power*Math.Clamp(1.65f-b.Travel/900,.22f,1));
        Damage(owner,victim,power,crit,b.At);
        return true;
    }
    bool HostileHit(Bolt b,Point3 step)
    {
        float hit=Deck.Surface(b.At,step);
        float reactor=Deck.Sphere(b.At,step,Deck.Reactor,54);
        if(reactor<hit)hit=reactor;
        Player victim=null;
        foreach(var p in Team)
        {
            var f=p.Body;
            if(!f.Alive||Clock<f.ImmuneUntil)continue;
            if(b.Kind==-(int)Drone.Sentry && Stage==Phase.Practice && b.Trainee!=p.Id)continue;
            float size=f.Mounted?94:33;
            float t=new Barrier(p.Pos,size,size,f.Eye+9).Hit(b.At,step);
            if(t>=hit)continue;
            hit=t;victim=p;
        }
        if(hit>1){AdvanceBolt(b,step);return false;}
        AdvanceBolt(b,step*hit);
        if(victim==null)
        {
            if(reactor==hit && Hostile)
            {
                Core=Math.Max(0,Core-b.Power);
                FlashAt(Effect.Core,b.At,0,b.Power);
            }
            else FlashAt(Effect.Impact,b.At);
            return true;
        }
        var body=victim.Body;
        if(body.Mounted)
        {
            if(Hostile)DamageCraft(victim,b.Power,b.At);
            else FlashAt(Effect.Impact,b.At);
            return true;
        }
        var face=Point3.Aim(victim.Yaw,body.Pitch);
        if(body.Weapon==Armory.Blade && body.Focus && body.Shield>=7 &&
            body.NextShot<=Clock && face.Dot(b.Velocity.Unit())<-.5f)
        {
            body.Shield-=7;
            body.ShieldAt=Clock+2;
            b.Owner=victim.Id; b.Kind=Armory.Blade; b.Travel=0;
            b.Velocity=face*2300; b.Power*=2;
            b.At=new(victim.Pos,body.Eye);
            FlashAt(Effect.Deflect,b.At,victim.Id);
            return false;
        }
        if(Stage==Phase.Practice && b.Trainee>0)
        {
            FlashAt(Effect.Hurt,b.At,victim.Id,0);
            victim.Tell("Дроид попал • уйдите с линии огня");
            return true;
        }
        var zone=Wounds.Locate(victim.Pos,victim.Yaw,body.Eye+9,b.At);
        body.Hit(b.Power,Clock,Armory.Rigs[victim.Record.Rig],zone);
        FlashAt(body.Alive?Effect.Hurt:Effect.Down,b.At-b.Velocity.Unit()*180,victim.Id,b.Power);
        return true;
    }
}
