using System;
using System.Collections.Generic;
using System.Linq;
using Sandbox;

namespace Rayon;

internal sealed partial class Client
{
    // One static deck per visit. Dynamic renderers are recycled across snapshots.
    sealed class Batch
    {
        readonly GameObject parent;
        readonly List<ModelRenderer> meshes=new();
        readonly List<MeshPart> current=new();
        readonly Material metal,light;
        int active;
        public Batch(GameObject parent,Material metal,Material light)
        {
            this.parent=parent;this.metal=metal;this.light=light;
        }
        public void Paint(List<MeshPart> parts)
        {
            for(int i=0;i<parts.Count;i++)
            {
                var part=parts[i];
                if(i==meshes.Count)
                {
                    var node=new GameObject(parent){NetworkMode=NetworkMode.Never};
                    var renderer=node.Components.Create<ModelRenderer>();
                    renderer.RenderType=ModelRenderer.ShadowRenderType.Off;
                    meshes.Add(renderer);
                    current.Add(default);
                }
                var r=meshes[i];
                if(i>=active)r.Enabled=true;
                var old=current[i];
                if(i<active && old==part)continue;
                current[i]=part;
                if(i>=active || old.Round!=part.Round || old.Size!=part.Size)
                {
                    var model=part.Round?Model.Sphere:Model.Cube;
                    r.Model=model;
                    var size=model.Bounds.Size;
                    r.WorldScale=new(part.Size.X/size.x,part.Size.Y/size.y,part.Size.Z/size.z);
                }
                if(i>=active || old.Round!=part.Round || old.Glow!=part.Glow)
                    r.MaterialOverride=part.Glow?light:metal;
                if(i>=active || old.Tint!=part.Tint)r.Tint=part.Tint;
                var pose=part.Pose;
                r.WorldRotation=Rotation.LookAt(Vec(pose.Forward),Vec(pose.Up));
                r.WorldPosition=Vec(pose.Origin)-r.WorldRotation*(r.Model.Bounds.Center*r.WorldScale);
            }
            for(int i=parts.Count;i<active;i++)meshes[i].Enabled=false;
            active=parts.Count;
        }
    }
    static Vector3 Vec(Point3 p)=>new(p.X,p.Y,p.Z);

    GameObject deckRoot;
    Batch machines,viewModel;
    readonly DeckArt art=new();
    readonly BattleSound sound=new();
    CombatFrame previous,fight;
    Trooper suit;
    int seen,weapon=-1;
    float received,zoom,recoil,stride,cutAt=-1;
    string warning="";
    float warningUntil;
    bool lockFire;
    Controls lastKeys;

    void BuildRoom()
    {
        deckRoot=Node();
        var metal=Material.Load("materials/dev/primary_white.vmat");
        var light=Material.Load("materials/dev/primary_white_emissive.vmat");
        var terrain=new Batch(deckRoot,metal,light);
        machines=new Batch(deckRoot,metal,light);
        viewModel=new Batch(deckRoot,metal,light);
        art.BuildDeck();
        terrain.Paint(art.Parts);
        foreach(var x in new[]{5540,6530,7170})
        {
            var n=new GameObject(deckRoot){NetworkMode=NetworkMode.Never};
            n.WorldPosition=new(x,0,254);
            var l=n.Components.Create<PointLight>();
            l.Radius=800;
            l.LightColor=x==7170?"#FF966A":"#8AD8FF";
            l.Shadows=false;
        }
    }
    void ClearBattle()
    {
        if(deckRoot!=null)deckRoot.Destroy();
        deckRoot=null; machines=viewModel=null;
        previous=fight=null;
        suit=hud.Suit=null;
        zoom=recoil=stride=0;seen=0;weapon=-1;eye.FieldOfView=85;
        warning="";lastKeys=Controls.None;
        hud.ClearFeedback();
        sound.Stop();
    }
    void ReadBattle(CombatFrame frame,Trooper state)
    {
        if(fight!=null && frame.Clock<fight.Clock)ClearBattle();
        if(deckRoot==null)BuildRoom();
        previous=fight;
        fight=frame;
        suit=hud.Suit=state;
        received=Time.Now;
        if(weapon!=suit.Weapon){weapon=suit.Weapon;cutAt=-1;recoil=0;}
        if(previous==null || previous.Stage==Phase.Practice && frame.Stage!=Phase.Practice)
        {
            yaw=me.Yaw;pitch=0;camera=me.At;
            lockFire=true;
        }
        foreach(var ev in frame.Events)
        {
            if(ev.Id<=seen)continue;
            seen=ev.Id;
            sound.Play(ev,id,me.At);
            if(ev.Owner!=id)continue;
            switch(ev.Kind)
            {
                case Effect.Fire:
                    recoil=1;
                    if(ev.Value==Armory.Blade)cutAt=Time.Now;
                    break;
                case Effect.Critical:case Effect.Hit:case Effect.Kill:
                    hud.ConfirmHit(ev.Kind,ev.Value);break;
                case Effect.Deflect: hud.ConfirmHit(Effect.Deflect,0);break;
                case Effect.Hurt:case Effect.Down:
                    var d=ev.At.Flat()-me.At;
                    float a=AngleTo(d);
                    warning=(Math.Abs(a)<40?"Спереди":Math.Abs(a)>140?"Сзади":a>0?"Слева":"Справа")+"   −"+ev.Value;
                    warningUntil=Time.Now+.72f;
                    hud.HurtUntil=Time.Now+.24f;
                    break;
            }
        }
        sun.SkyColor="#93A7CB";
        sun.LightColor="#FFE3CF";
        eye.BackgroundColor="#0A132B";
        foreach(var q in world.Crew)
        {
            if(q.Id==id)continue;
            var ally=frame.Team.FirstOrDefault(x=>x.Id==q.Id);
            if(ally==null)continue;
            if(ally.Health==0)
            {
                Box(q.At,10,57,23,20,"#5E7690",q.Yaw);
                Label(q.At,42,"+  "+q.Tag,Orange);
                continue;
            }
            var tint=ally.Rig==2?"#50607A":ally.Rig==1?"#4199AC":"#9AB8D5";
            float z=ally.Crouch?33:62;
            if(!ally.Crouch)Person(q.At,q.Yaw,q.Face,q.Suit,q.Badge);
            else Box(q.At,z,18,18,16,White,q.Yaw,true);
            Box(q.At,z-19,21,32,27,tint,q.Yaw);
            Box(q.At,z-11,23,34,3,Aqua,q.Yaw);
            var front=P.Heading(q.Yaw);
            if(ally.Weapon==Armory.Blade)
                Box(q.At+front*25,z+5,4,4,62,Aqua,q.Yaw);
            else
                Box(q.At+front*19,z-9,38,5,6,Dark,q.Yaw);
            if(Deck.Sight(new(me.At,62),new(q.At,z)))Label(q.At,z+27,q.Tag+"  "+ally.Health,Aqua);
        }
        foreach(var e in frame.Drones)
        {
            if(!Deck.Sight(new(me.At,suit.Crouch?33:62),e.At))continue;
            var spec=Raider.Types[(int)e.Type];
            var title=spec.Name+(e.Shield>0?"  ◇"+e.Shield:"")+"  "+e.Life+"%";
            if(e.Stunned)title="ЭМИ   "+title;
            Label(e.At.Flat(),e.At.Z+spec.Radius+19,title,e.Charge>0?Orange:White);
        }
        foreach(var station in Deck.Stations)Label(station,54,"+   Снабжение",Aqua);
        Label(Deck.Reactor.Flat(),161,"РЕАКТОР   "+frame.Core,frame.Core<140?Orange:Aqua);
        var nearest=frame.Drones.OrderBy(e=>me.At.Distance(e.At.Flat())).FirstOrDefault();
        hud.Guide=nearest==null?"":Direction(new Port("enemy",nearest.At.Flat(),Raider.Types[(int)nearest.Type].Name));
        hud.Status="Нулевой шлюз   /   "+frame.Team.Length+" в отряде";
        hud.Events=CombatStatus(frame);
    }
    static string CombatStatus(CombatFrame frame)
    {
        var time=frame.Seconds+" с";
        string text=frame.Stage switch {
            Phase.Practice=>"Тир   /   B начать оборону",
            Phase.Countdown=>"Высадка через "+time,
            Phase.Respite=>"Передышка   /   "+time,
            Phase.Victory=>"ПОБЕДА   /   возврат через "+time,
            Phase.Defeat=>"ШЛЮЗ ПОТЕРЯН   /   возврат через "+time,
            _=>$"Волна {frame.Wave} / 3    •    целей {frame.Drones.Length}    •    {time}"
        };
        return text+$"\nРеактор    {frame.Core} / {frame.Capacity}";
    }
    string CombatHint()
    {
        if(fight.Stage is Phase.Victory or Phase.Defeat)return $"Урон {suit.Damage}    •    целей {suit.Kills}    •    спасено {suit.Revives}    /    B на базу";
        if(suit.Health<=0)return suit.Respawn>0?$"Ранение   /   возврат через {Math.Ceiling(suit.Respawn)} с":"Ждите медика   •   B эвакуация";
        if(suit.Support!=0)
        {
            if(suit.Support==-1 && suit.Supply>0)return $"Снабжение через {Math.Ceiling(suit.Supply)} с";
            return "Удерживайте E   /   "+(suit.Support switch {-1=>"Снабжение",-2=>"Ремонт реактора",_=>"Поднять союзника"})+$"   {suit.Progress*100:0}%";
        }
        if(suit.Guard)return suit.Shield>=7?"Отражение   /   7 щита за выстрел":"Щит разряжен";
        if(suit.Weapon==Armory.Blade)return "ЛКМ   Удар    /    ПКМ   Отражение    /    1   Основное";
        if(suit.Lock>0)return $"Перегрев   /   {suit.Lock:0.0} с";
        if(suit.Reload>0)return $"Замена батареи   /   {suit.Reload:0.0} с";
        if(suit.Ammo==0 && suit.Reserve==0 && suit.Weapon<3)return "Нет батарей    /    2   Запасной бластер";
        return "1–3   Оружие     R   Батарея     Q   Импульс     B   Арсенал";
    }
    void BattleCamera(bool aiming,bool moving)
    {
        float dt=Time.Delta;
        var eyes=new Point3(camera,suit.Health<=0?20:suit.Crouch?33:62);
        eye.WorldPosition=Vec(eyes);
        zoom=Math.Clamp(zoom+dt*(aiming&&suit.Weapon!=Armory.Blade&&suit.Health>0?7:-9),0,1);
        eye.FieldOfView=85-zoom*(suit.Weapon==1?50:23);
        if(moving)stride+=dt*11;
        recoil=Math.Max(0,recoil-dt*7);
        float spacing=previous==null?0:(float)(fight.Clock-previous.Clock);
        float blend=spacing<=0?1:Math.Clamp((Time.Now-received)/spacing,0,1);
        art.BuildMachines(fight,previous,blend,id);
        machines.Paint(art.Parts);
        art.Parts.Clear();
        if(suit.Health>0 && fight.Stage is not (Phase.Victory or Phase.Defeat) && !(suit.Weapon==1&&zoom>.78f))
        {
            float reload=suit.Reload>0?suit.Reload/Armory.Weapons[suit.Weapon].Reload:0;
            art.BuildGun(suit.Weapon,suit.Rig,eyes,yaw,pitch,zoom,recoil,reload,stride,
                Math.Clamp((Time.Now-cutAt)/.49f,0,1),suit.Guard,suit.Lock>0);
        }
        viewModel.Paint(art.Parts);
        hud.Hint=CombatHint();
        hud.Scoped=suit.Weapon==1&&zoom>.78f;
        hud.Warning=Time.Now<warningUntil?warning:"";
    }
}
