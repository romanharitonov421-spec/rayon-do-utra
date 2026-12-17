using System;
using System.Linq;

namespace Rayon;

public enum Drone { Target,Wasp,Lancer,Bulwark,Warden,Sentry }
public sealed record Chassis(string Name,int Life,int Shield,float Radius,float Height,
    float Speed,float Reach,float Windup,float Pause,int Damage,float BoltSpeed,int Salvo,string Tint);
public sealed class Raider
{
    public static readonly Chassis[] Types=[
        new("Мишень",250,0,34,62,0,0,0,0,0,0,0,"#5ADECD"),
        new("Оса",78,0,29,69,229,430,.64f,1.3f,16,560,1,"#FF8D40"),
        new("Пика",104,18,33,111,125,1550,1.32f,2.1f,38,1360,1,"#E383FF"),
        new("Заслон",198,99,45,77,97,830,.94f,1.7f,15,645,3,"#FB565C"),
        new("Страж",650,185,69,109,91,1110,1.1f,1.55f,19,710,5,"#FF4871"),
        new("Дозор",125,25,26,51,108,1190,.87f,1.45f,18,900,1,"#FFC056")
    ];
    public Drone Type;
    public Chassis Spec=>Types[(int)Type];
    public int Id,Health,MaxHealth,Shield,Waypoint,Trainee;
    public P At;
    public float Z,Yaw=180;
    public double Stunned,Ready,FireAt;
    public Point3 Aim;
    public Point3 Center=>new(At,Z);
    public float Radius=>Spec.Radius;
    public bool Charging=>FireAt>0;
    public int Flank;
    public float Lane;
}

public sealed partial class Defense
{
    int nextRaider;
    Raider Spawn(Drone type,P at)
    {
        var spec=Raider.Types[(int)type];
        int i=++nextRaider;
        int n=type==Drone.Target?0:Math.Max(0,Team.Count-1);
        int hp=spec.Life+n*(type==Drone.Warden?210:spec.Life/6);
        var raider=new Raider{
            Id=i, Type=type, At=at, Health=hp, MaxHealth=hp, Shield=spec.Shield, Z=spec.Height,
            Flank=at.Y==0?(i%2==0?1:-1):Math.Sign(at.Y), Lane=40+19*(i%3),
            Ready=Clock+.8+.13*(i%4)
        };
        Enemies.Add(raider);
        return raider;
    }

    // Flight corridors go around the high pylons. Low cover can be crossed by airborne units.
    static P Route(Raider e)
    {
        int side=e.Flank;
        if(e.Type==Drone.Sentry)return e.Waypoint switch {
            0=>new(6300,side*58),1=>new(6140,side*223),2=>new(5860,side*223),
            3=>new(5860,side*72),4=>new(5650,side*72),_=>new(5580,side*58)
        };
        return e.Waypoint switch {
            0=>new(6690,side*e.Lane),
            1=>new(6310,side*e.Lane),
            2 when e.Type==Drone.Wasp=>new(6110,side*369),
            2=>new(5970,side*e.Lane),
            3 when e.Type==Drone.Wasp=>new(5870,side*369),
            3=>new(5650,side*e.Lane),
            4=>new(5870,side*76),
            _=>new(5550,side*(e.Lane+16))
        };
    }
    void Advance(Raider e,float dt)
    {
        var dest=Route(e);
        if(e.At.Distance(dest)<3&&e.Waypoint<5)
        {
            e.Waypoint++;
            dest=Route(e);
        }
        var next=e.At.Towards(dest,e.Spec.Speed*dt);
        e.At=e.Type==Drone.Sentry?Deck.Move(e.At,next-e.At,20):next;
    }
    Point3 Target(Raider e,out float distance)
    {
        var goal=Deck.Reactor;
        float range=float.MaxValue;
        foreach(var q in Team)
        {
            if(!q.Body.Alive||q.Body.ImmuneUntil>Clock)continue;
            var center=new Point3(q.Pos,q.Body.Eye*.72f);
            float d=(e.Center-center).Length();
            if(d>=range||!Deck.Sight(e.Center,center))continue;
            range=d; goal=center;
        }
        float coreRange=(Deck.Reactor-e.Center).Length();
        if((e.Type==Drone.Wasp || range==float.MaxValue || coreRange<range*.65f)
           && Deck.Sight(e.Center,Deck.Reactor))
        {
            goal=Deck.Reactor;
            range=coreRange;
        }
        distance=range;
        return goal;
    }
    void Think(float dt)
    {
        var boss=Enemies.FirstOrDefault(e=>e.Type==Drone.Warden);
        if(!Reinforced && boss!=null && boss.Health*2<=boss.MaxHealth)
        {
            Reinforced=true;
            boss.Shield+=125;
            Spawn(Drone.Wasp,new(6680,435));
            Spawn(Drone.Wasp,new(6680,-435));
            FlashAt(Effect.Pulse,boss.Center);
            foreach(var p in Team)p.Tell("Страж восстановил щит • две Осы на флангах");
        }
        foreach(var e in Enemies)
        {
            if(e.Stunned>Clock)continue;
            if(e.Charging)
            {
                if(e.FireAt>Clock)continue;
                FireSalvo(e);
                e.FireAt=0;
                e.Ready=Clock+e.Spec.Pause*(e.Type==Drone.Warden&&Reinforced?.61:1);
                continue;
            }
            if(e.Type!=Drone.Sentry)e.Z=e.Spec.Height+MathF.Sin((float)Clock*2.7f+e.Id)*5;
            var target=Target(e,out float distance);
            var heading=target-e.Center;
            e.Yaw=MathF.Atan2(heading.Y,heading.X)*180/MathF.PI;
            if(distance>e.Spec.Reach || (e.Type==Drone.Wasp && e.Waypoint<5))
            {
                Advance(e,dt);
                continue;
            }
            if(e.Ready>Clock)
            {
                if(distance>e.Spec.Reach*.7f)Advance(e,dt*.65f);
                continue;
            }
            // Lock in world space so the target can dodge or duck after seeing the warning.
            e.Aim=target;
            e.FireAt=Clock+e.Spec.Windup;
        }
    }
    void FireSalvo(Raider e)
    {
        var aim=(e.Aim-e.Center).Unit();
        var side=new Point3(-aim.Y,aim.X,0);
        int width=e.Spec.Salvo/2;
        for(int i=-width;i<=width;i++)
        {
            var direction=(aim+side*(i*.105f)).Unit();
            Launch(0,-(int)e.Type,e.Center,direction*e.Spec.BoltSpeed,e.Spec.Damage,e.Trainee);
        }
        FlashAt(Effect.Fire,e.Center,0,-(int)e.Type);
    }
}
