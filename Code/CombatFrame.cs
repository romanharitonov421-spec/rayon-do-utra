using System;
using System.Linq;

namespace Rayon;

public sealed record Trooper(int Id,int Weapon,int Rig,int Health,int Plates,int MaxPlates,int Shield,
    int Ammo,int Reserve,int Heat,float Reload,float Lock,float Pulse,float Safety,
    float Respawn,int Support,float Progress,float Supply,bool Patch,bool Recovery,
    int Kills,int Damage,int Revives,float Pitch,bool Crouch,bool Guard,Mods Installed,int Iskra,string Injury,int Kits,float Jet);
public sealed record Contact(int Id,Drone Type,Point3 At,float Yaw,int Life,int Shield,
    Point3 Lock,float Charge,bool Stunned,int Trainee);
public sealed record VehicleState(P At,float Yaw,int Driver,int Hull,int Heat,float Lock);
public sealed record Tracer(int Id,int Kind,Point3 At,Point3 Velocity,int Trainee);
public sealed class CombatFrame
{
    public Phase Stage {get;set;}
    public int Wave {get;set;}
    public int Seconds {get;set;}
    public int Core {get;set;}
    public int Capacity {get;set;}
    public VehicleState Craft {get;set;}
    public bool Reinforced {get;set;}
    public double Clock {get;set;}
    public Trooper[] Team {get;set;}
    public Contact[] Drones {get;set;}
    public Tracer[] Shots {get;set;}
    public Flash[] Events {get;set;}

    public static CombatFrame Capture(Defense b)
    {
        float Left(double end)=>(float)Math.Max(0,end-b.Clock);
        Trooper Read(Player p)
        {
            var f=p.Body;
            return new(p.Id,f.Weapon,p.Record.Rig,f.Health,f.Plates,f.MaxPlates,(int)f.Shield,
                f.Ammo,f.Reserve,(int)f.Heat,Left(f.ReloadUntil),Left(f.LockedUntil),Left(f.PulseAt),
                Left(f.ImmuneUntil),f.Alive||!f.Recovery?0:Left(f.DownAt+8),b.SupportTarget(p),
                f.Progress,Left(f.SupplyAt),f.Patch,f.Recovery,f.Kills,f.Damage,f.Revives,
                f.Pitch,f.Crouch&&!f.Mounted,f.Focus&&!f.Mounted&&f.Weapon==Armory.Blade,f.Installed,p.Record.Iskra,f.Injury.Summary(),f.Kits,
                p.Record.Has(Patch.JET)?Left(f.BurstAt):-1);
        }
        return new(){
            Craft=new(b.Craft.At,b.Craft.Yaw,b.Craft.Pilot,b.Craft.Hull,(int)b.Craft.Heat,Left(b.Craft.LockedUntil)),
            Stage=b.Stage,Wave=b.Wave,Seconds=(int)Math.Ceiling(Left(b.Hostile?b.Deadline:b.Until)),
            Core=b.Core,Capacity=b.Capacity,Reinforced=b.Reinforced,Clock=b.Clock,
            Team=b.Team.Select(Read).ToArray(),
            Drones=b.Enemies.Select(e=>new Contact(e.Id,e.Type,e.Center,e.Yaw,
                (int)Math.Ceiling(100f*e.Health/e.MaxHealth),e.Shield,e.Aim,Left(e.FireAt),e.Stunned>b.Clock,e.Trainee)).ToArray(),
            Shots=b.Shots.Select(s=>new Tracer(s.Id,s.Kind,s.At,s.Velocity,s.Trainee)).ToArray(),
            Events=b.Events.ToArray()
        };
    }
}
