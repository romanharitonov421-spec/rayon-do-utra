using System;

namespace Rayon;

public sealed record Emitter(string Name,string Class,int Power,int Capacity,int Reserve,
    float Interval,float Reload,float Speed,float Spread,int Rays,int Heat,string Color);
public sealed record Rig(string Name,int Plates,int Shield,float Speed,float Delay);

public static class Armory
{
    public const int Pistol=3,Blade=4;
    public static readonly Emitter[] Weapons=[
        new("Шквал","автокарабин",24,28,112,.13f,1.65f,2750,.85f,1,7,"#42EAFF"),
        new("Призма","лучевая винтовка",118,6,36,.79f,2.1f,5700,.26f,1,21,"#B09BFF"),
        new("Соты","плазменный веер",20,8,48,.58f,1.9f,2180,4.7f,7,18,"#FFAF42"),
        new("Искра","запасной бластер",23,12,0,.26f,1.1f,2240,1.25f,1,9,"#71FFC8"),
        new("Кромка","дуговой клинок",100,0,0,.52f,0,0,0,0,0,"#93FFE8")
    ];
    public static readonly Rig[] Rigs=[
        new("Контур",70,60,1,3.8f),
        new("Ветер",36,44,1.21f,2.1f),
        new("Оплот",140,34,.84f,4.6f)
    ];
    public static string Describe(int i)
    {
        var w=Weapons[i];
        return $"{w.Name}   /   {w.Class}   •   {w.Power}"+(w.Rays>1?" × "+w.Rays:"")+$" урона   •   {w.Capacity} зарядов";
    }
    public static string DescribeRig(int i)
    {
        var r=Rigs[i];
        return $"{r.Name}   /   броня {r.Plates}   •   щит {r.Shield}   •   ход {MathF.Round(r.Speed*100)}%";
    }
}

[Flags]
public enum Controls { None=0, Fire=1, Focus=2, Crouch=4 }

public sealed class Fighter
{
    public P Home,Spawn;
    public int HomeRoom;
    public int Weapon,Magazine,Reserve,Backup;
    public int Health,Plates,Kills,Damage,Revives,Repairs;
    public float Shield,Pitch,Heat,Progress;
    public double NextShot,ReloadUntil,LockedUntil,PulseAt,SupplyAt,ShieldAt,ImmuneUntil,DownAt;
    public int WorkingOn;
    public bool Recovery,Patch,Tap;
    public Controls Buttons;
    public bool Alive=>Health>0;
    public bool Focus=>(Buttons&Controls.Focus)!=0;
    public bool Crouch=>(Buttons&Controls.Crouch)!=0;
    public float Eye=>!Alive?20:Crouch?33:62;
    public Emitter Gun=>Armory.Weapons[Weapon];
    public int Ammo=>Weapon==Armory.Blade?0:Weapon==Armory.Pistol?Backup:Magazine;
    public void CancelInput()
    {
        Tap=false; Buttons=Controls.None; Progress=0; WorkingOn=0;
    }
    public Fighter(Soldier s)
    {
        Weapon=s.Primary;
        Fill(s);
        Recovery=Patch=true;
    }
    public void Fill(Soldier s)
    {
        var armor=Armory.Rigs[s.Rig];
        Health=100; Plates=armor.Plates; Shield=armor.Shield;
        Magazine=Armory.Weapons[s.Primary].Capacity;
        Reserve=Armory.Weapons[s.Primary].Reserve;
        Backup=Armory.Weapons[Armory.Pistol].Capacity;
        Heat=0; ReloadUntil=LockedUntil=0;
    }
    public bool Switch(int slot,Soldier s,double now)
    {
        if(!Alive||slot<1||slot>3)return false;
        int target=slot==1?s.Primary:slot==2?Armory.Pistol:Armory.Blade;
        if(Weapon==target)return false;
        Weapon=target;
        ReloadUntil=0;
        Tap=false;
        NextShot=Math.Max(NextShot,now+.24);
        return true;
    }
    public bool Reload(double now)
    {
        if(!Alive || Weapon==Armory.Blade || ReloadUntil>0 || Ammo>=Gun.Capacity ||
            (Weapon!=Armory.Pistol&&Reserve<=0))return false;
        ReloadUntil=now+Gun.Reload;
        return true;
    }
    public void Service(float dt,double now,Rig rig)
    {
        if(!Alive)return;
        if(now>=ShieldAt)Shield=Math.Min(rig.Shield,Shield+dt*14);
        if(now>=NextShot+.16)Heat=Math.Max(0,Heat-33*dt);
        if(LockedUntil>0&&now>=LockedUntil){Heat=0; LockedUntil=0;}
        if(ReloadUntil<=0||now<ReloadUntil)return;
        if(Weapon==Armory.Pistol)Backup=Gun.Capacity;
        else
        {
            int amount=Math.Min(Reserve,Gun.Capacity-Magazine);
            Magazine+=amount; Reserve-=amount;
        }
        ReloadUntil=0;
    }
    public bool SpendShot(double now)
    {
        if(!Alive || ReloadUntil>0 || now<NextShot || (LockedUntil>now && Weapon!=Armory.Blade))return false;
        if(Weapon!=Armory.Blade)
        {
            if(Ammo==0){Reload(now);return false;}
            if(Weapon==Armory.Pistol)Backup--;else Magazine--;
            Heat=Math.Min(100,Heat+Gun.Heat);
            if(Heat>=100)LockedUntil=now+1.6;
        }
        NextShot=now+Gun.Interval;
        return true;
    }
    public void Hit(int amount,double now,Rig armor)
    {
        if(!Alive||now<ImmuneUntil||amount<=0)return;
        int block=Math.Min((int)Shield,amount);
        Shield-=block; amount-=block; ShieldAt=now+armor.Delay;
        int plate=Math.Min(Plates,(amount*3+3)/4);
        Plates-=plate;
        Health=Math.Max(0,Health-amount+plate);
        if(Alive)return;
        DownAt=now; ReloadUntil=0;
        CancelInput();
    }
}
