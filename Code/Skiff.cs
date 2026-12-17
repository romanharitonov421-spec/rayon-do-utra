using System;

namespace Rayon;

public sealed class Skiff
{
    public const int MaxHull=280;
    public const float Radius=54;
    public P At=new(5640,-86),Velocity;
    public float Yaw,Heat;
    public int Pilot,Hull=MaxHull;
    public double NextShot,LockedUntil;
    public bool Near(P at)=>at.Distance(At)<=145 && Deck.Sight(new(at,43),new(At,43));
}

public sealed partial class Defense
{
    public Skiff Craft {get;private set;}=new();
    public string Board(Player p)
    {
        var f=p.Body;
        if(!f.Alive||Finished)return "Посадка недоступна";
        if(f.Mounted)
        {
            Disembark(p);
            return "Покинули «Вихрь»";
        }
        if(Craft.Hull==0)return "Машина выведена из строя";
        if(Craft.Pilot!=0)return "Место пилота занято";
        if(!Craft.Near(p.Pos))return "Подойдите к «Вихрю»";
        if(Running&&!p.Trained(5))return "Нужен пилот или лётный курс и допуск";
        Craft.Pilot=p.Id;
        Craft.Yaw=p.Yaw;
        f.Mounted=true;
        f.ReloadUntil=0;
        p.Pos=Craft.At;
        Rules.StopInput(p);
        return "Вихрь • WASD движение, мышь разворот, ЛКМ огонь, F выход";
    }
    public void Disembark(Player p)
    {
        if(Craft.Pilot!=p.Id)return;
        Craft.Pilot=0;
        Craft.Velocity=default;
        p.Body.Mounted=false;
        Rules.StopInput(p);
        // Fall back to the craft centre only if every side is obstructed.
        foreach(int degrees in new[]{90,-90,180,0})
        {
            var outAt=Craft.At+P.Heading(Craft.Yaw+degrees)*82;
            if(!Deck.Free(outAt,16)||!Deck.Sight(new(Craft.At,20),new(outAt,20)))continue;
            p.Pos=outAt;
            break;
        }
    }
    void DriveCraft(Player p,float dt)
    {
        var c=Craft;
        var f=p.Body;
        c.Yaw=p.Yaw;
        var dir=P.Heading(p.Yaw);
        var demand=dir*(p.Forward*(p.Forward<0?.58f:1))+new P(dir.Y,-dir.X)*(p.Strafe*.68f);
        c.Velocity=c.Velocity.Towards(demand.Unit()*(p.Sprint?488:360),dt*890);
        var delta=c.Velocity*dt;
        var at=Deck.Move(c.At,delta,Skiff.Radius);
        foreach(var q in Team)
            if(q!=p && at.Distance(q.Pos)<Skiff.Radius+16 && at.Distance(q.Pos)<c.At.Distance(q.Pos))
                {at=c.At;break;}
        if(at.X==c.At.X)c.Velocity=new(0,c.Velocity.Y);
        if(at.Y==c.At.Y)c.Velocity=new(c.Velocity.X,0);
        p.Pos=c.At=at;
        // A lost input stream brakes the carrier instead of leaving cruise control on.
        if(Clock>c.NextShot+.05)c.Heat=Math.Max(0,c.Heat-42*dt);
        if(c.LockedUntil>0 && Clock>=c.LockedUntil){c.Heat=0;c.LockedUntil=0;}
        bool fire=(f.Buttons&Controls.Fire)!=0||f.Tap;
        f.Tap=false;
        if(!fire||c.NextShot>Clock||c.LockedUntil>Clock)return;
        var gun=Armory.Weapons[Armory.Cannon];
        var atEye=new Point3(p.Pos,f.Eye);
        var aim=Point3.Aim(c.Yaw,f.Pitch);
        // Start inside the vehicle footprint so neither barrel can shoot through a wall.
        foreach(int sign in new[]{1,-1})
        {
            var offset=new Point3(-dir.Y*sign*22,dir.X*sign*22,0);
            Launch(p.Id,Armory.Cannon,atEye+offset,(aim*620-offset).Unit()*gun.Speed,gun.Power);
        }
        c.NextShot=Clock+gun.Interval;
        c.Heat=Math.Min(100,c.Heat+gun.Heat);
        FlashAt(Effect.Fire,atEye,p.Id,Armory.Cannon);
        if(c.Heat>=100)
        {
            c.LockedUntil=Clock+2;
            FlashAt(Effect.Lock,atEye,p.Id);
        }
    }
    void DamageCraft(Player p,int power,Point3 point)
    {
        Craft.Hull=Math.Max(0,Craft.Hull-power);
        FlashAt(Effect.Hurt,point,p.Id,power);
        if(Craft.Hull>0)return;
        Disembark(p);
        FlashAt(Effect.Pulse,point);
        p.Tell("Вихрь подбит • аварийная высадка");
    }
}
