using System;

namespace Rayon;

public enum Zone { Head,Chest,Stomach,LeftArm,RightArm,LeftLeg,RightLeg }

// Game-only injury model. Location is computed from the server's swept hit,
// after shield and plates. A training projectile never calls this path.
public sealed class Wounds
{
    static readonly string[] Names=["Голова","Грудь","Живот","Левая рука","Правая рука","Левая нога","Правая нога"];
    readonly int[] damage=new int[7];
    double nextLoss;
    public int Bleeding {get;private set;}
    public bool Limp=>damage[5]>=16||damage[6]>=16;
    public bool Shaking=>damage[3]>=16||damage[4]>=16;
    public int Level(Zone zone)=>damage[(int)zone];
    public string Summary()
    {
        int worst=0;
        for(int i=1;i<damage.Length;i++)if(damage[i]>damage[worst])worst=i;
        if(damage[worst]==0)return "";
        string text=Names[worst]+" −"+damage[worst];
        if(Bleeding>0)text+=" • кровотечение";
        if(Limp||Shaking)text+=" • перелом";
        return text;
    }
    public static Zone Locate(P centre,float yaw,float height,Point3 point)
    {
        float z=point.Z/height;
        var local=point.Flat()-centre;
        var front=P.Heading(yaw);
        float side=local.Y*front.X-local.X*front.Y;
        if(z>.8f)return Zone.Head;
        if(z<.38f)return side>=0?Zone.LeftLeg:Zone.RightLeg;
        if(Math.Abs(side)>10)return side>0?Zone.LeftArm:Zone.RightArm;
        return z<.55f?Zone.Stomach:Zone.Chest;
    }
    public void Add(Zone zone,int lost,double now)
    {
        if(lost<=0)return;
        damage[(int)zone]+=lost;
        if(lost<12)return;
        if(Bleeding==0)nextLoss=now+3;
        Bleeding=Math.Min(5,Bleeding+2);
    }
    public bool Tick(double now)
    {
        if(Bleeding==0||now<nextLoss)return false;
        nextLoss=now+3;Bleeding--;
        return true;
    }
    public void Clear()
    {
        Array.Clear(damage);
        Bleeding=0;
    }
}

public sealed partial class Defense
{
    public string TreatSelf(Player p)
    {
        var f=p.Body;
        if(!f.Alive||Finished||f.Mounted)return "Сейчас помощь недоступна";
        if(f.Health==100)return "Помощь не требуется";
        if(f.Kits==0)return "Пополните медпакеты у станции";
        f.Kits--;
        int healed=f.Treat(p.Trained(2)?48:28);
        FlashAt(Effect.Rescue,new(p.Pos,44),p.Id);
        return "Медпакет • +"+healed+" ОЗ";
    }
    Player Patient(Player helper)
    {
        if(!helper.Trained(2)||helper.Body.Kits<1)return null;
        foreach(var q in Team)
            if(q!=helper && q.Body.Alive && !q.Body.Mounted && q.Body.Health<100 &&
                helper.Pos.Distance(q.Pos)<=97 && Deck.Sight(new(helper.Pos,helper.Body.Eye),new(q.Pos,31)))return q;
        return null;
    }
    public string Jet(Player p)
    {
        var f=p.Body;
        if(!p.Record.Has(Patch.JET))return "Нет допуска JET";
        if(!f.Alive||Finished||f.Mounted||f.BurstAt>Clock)return "Ранец недоступен";
        f.BurstAt=Clock+10;
        f.BurstUntil=Clock+.32;
        f.BurstDirection=P.Heading(p.Yaw);
        FlashAt(Effect.Impact,new(p.Pos,43),p.Id);
        return "Рывок • восстановление 10 с";
    }
}
