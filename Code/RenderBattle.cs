using System;
using System.Collections.Generic;
using System.Linq;
using Sandbox;

namespace Rayon;

internal sealed partial class Client
{
    // One static deck per visit. Dynamic renderers are recycled across snapshots.
    internal sealed class Batch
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
                    r.LocalScale=new(part.Size.X/size.x,part.Size.Y/size.y,part.Size.Z/size.z);
                }
                if(i>=active || old.Round!=part.Round || old.Glow!=part.Glow)
                    r.MaterialOverride=part.Glow?light:metal;
                if(i>=active || old.Tint!=part.Tint)r.Tint=part.Tint;
                var pose=part.Pose;
                r.LocalRotation=Rotation.LookAt(Vec(pose.Forward),Vec(pose.Up));
                r.LocalPosition=Vec(pose.Origin)-r.LocalRotation*(r.Model.Bounds.Center*r.LocalScale);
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
    readonly Scanner tactical=new();
    bool external,lockFire;
    Controls lastKeys;

    void BuildRoom()
    {
        deckRoot=Node();
        var metal=Material.Load("materials/dev/primary_white.vmat");
        var light=Material.Load("materials/dev/primary_white_emissive.vmat");
        var terrain=new Batch(deckRoot,metal,light);
        machines=new Batch(deckRoot,metal,light);
        viewModel=new Batch(deckRoot,metal,light);
        art.BuildDeck(host.Venator);
        terrain.Paint(art.Parts);
        foreach(var x in new[]{5540,6530,7170})
        {
            var n=new GameObject(deckRoot){NetworkMode=NetworkMode.Never};
            n.LocalPosition=new(x,0,254);
            var l=n.Components.Create<PointLight>();
            l.Radius=800;
            l.LightColor=x==7170?"#FF966A":"#8AD8FF";
            l.Shadows=false;
        }
    }
    void ClearBattle()
    {
        cloneSelf.Hide();
        if(deckRoot!=null)deckRoot.Destroy();
        deckRoot=null; machines=viewModel=null;
        previous=fight=null;
        suit=hud.Suit=null;
        hud.Vehicle=null;
        zoom=recoil=stride=0;seen=0;weapon=-1;eye.FieldOfView=85;
        warning="";lastKeys=Controls.None;
        hud.ClearFeedback();
        sound.Stop();
    }
    void ReadBattle(CombatFrame frame,Trooper state)
    {
        if(fight!=null && frame.Clock<fight.Clock)ClearBattle();
        if(deckRoot==null)BuildRoom();
        tactical.Scan(frame,world.Crew,id,me.At,yaw);
        hud.UpdateScanner(tactical);
        previous=fight;
        fight=frame;
        suit=hud.Suit=state;
        hud.Vehicle=frame.Craft.Driver==id?frame.Craft:null;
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
            if(q.Id==frame.Craft.Driver)
            {
                Label(q.At,103,q.Tag+"  /  Вихрь",Aqua);
                continue;
            }
            float z=ally.Crouch?33:62;
            DrawUniform(q,ally.Crouch);
            var front=P.Heading(q.Yaw);
            if(ally.Weapon==Armory.Blade)
                Box(q.At+front*25,z+5,4,4,62,Aqua,q.Yaw);
            else
                Box(q.At+front*19,z-9,38,5,6,Dark,q.Yaw);
            if(Deck.Sight(new(me.At,62),new(q.At,z)))Label(q.At,z+27,DisplayTag(q)+"  "+ally.Health,Aqua);
        }
        if(frame.Craft.Driver==0)
            Label(frame.Craft.At,102,frame.Craft.Hull==0?"ПОДБИТ":"F   ВИХРЬ   "+frame.Craft.Hull,Orange);
        foreach(var e in frame.Drones)
        {
            if(e.Trainee>0 && e.Trainee!=id)continue;
            if(!Deck.Sight(new(me.At,suit.Crouch?33:62),e.At))continue;
            var spec=Raider.Types[(int)e.Type];
            var title=spec.Name+(e.Shield>0?"  ◇"+e.Shield:"")+"  "+e.Life+"%";
            if(e.Stunned)title="ЭМИ   "+title;
            Label(e.At.Flat(),e.At.Z+spec.Radius+19,title,e.Charge>0?Orange:White);
        }
        foreach(var station in Deck.Stations)Label(station,54,"+   Снабжение",Aqua);
        Label(Deck.Reactor.Flat(),161,"РЕАКТОР   "+frame.Core,frame.Core<140?Orange:Aqua);
        var nearest=frame.Drones.Where(e=>e.Trainee==0||e.Trainee==id).OrderBy(e=>me.At.Distance(e.At.Flat())).FirstOrDefault();
        hud.Guide=nearest==null?"":Direction(new Port("enemy",nearest.At.Flat(),Raider.Types[(int)nearest.Type].Name));
        hud.Status="Нулевой шлюз   /   "+frame.Team.Length+" в отряде";
        hud.Events=CombatStatus(frame)+(frame.Stage==Phase.Practice?"\nИскра  /  "+Terminal.Course(state.Iskra):"");
        if(state.Injury.Length>0)hud.Events+="\n"+state.Injury+"   /   Z медпакет ×"+state.Kits;
        if(state.Jet>=0)hud.Events+=state.Jet>0?$"\nРанец   /   {state.Jet:0.0} с":"\nПробел   /   Рывок";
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
        if(fight.Craft.Driver==id)
            return fight.Craft.Lock>0?$"Охлаждение   /   {fight.Craft.Lock:0.0} с":"Вихрь   /   ЛКМ огонь   Shift форсаж   F выйти";
        if(suit.Support!=0)
        {
            if(suit.Support==-1 && suit.Supply>0)return $"Снабжение через {Math.Ceiling(suit.Supply)} с";
            return "Удерживайте E   /   "+(suit.Support switch {-1=>"Снабжение",-2=>"Ремонт реактора",_=>fight.Team.Any(x=>x.Id==suit.Support&&x.Health>0)?"Лечение союзника":"Поднять союзника"})+$"   {suit.Progress*100:0}%";
        }
        if(suit.Guard)return suit.Shield>=7?"Отражение   /   7 щита за выстрел":"Щит разряжен";
        if(suit.Weapon==Armory.Blade)return "ЛКМ   Удар    /    ПКМ   Отражение    /    1   Основное";
        if(suit.Lock>0)return $"Перегрев   /   {suit.Lock:0.0} с";
        if(suit.Reload>0)return $"Замена батареи   /   {suit.Reload:0.0} с";
        if(suit.Ammo==0 && suit.Reserve==0 && suit.Weapon<3)return "Нет батарей    /    2   Запасной бластер";
        if(fight.Craft.Driver==0 && fight.Craft.Hull>0 && me.At.Distance(fight.Craft.At)<=145)
            return "F   Вихрь    /    R   Батарея    /    B   Арсенал";
        return "1–3   Оружие     R   Батарея     Q   Импульс     B   Арсенал";
    }
    void BattleCamera(bool aiming,bool moving)
    {
        float dt=Time.Delta;
        bool driving=fight.Craft.Driver==id;
        var eyes=new Point3(camera,suit.Health<=0?20:driving?78:suit.Crouch?33:62);
        eye.LocalPosition=Vec(eyes);
        zoom=Math.Clamp(zoom+dt*(aiming&&(driving||suit.Weapon!=Armory.Blade)&&suit.Health>0?7:-9),0,1);
        float fov=driving?62:Armory.AimFov(suit.Weapon,suit.Installed);
        eye.FieldOfView=85-zoom*(85-fov);
        bool scope=fov<=40&&zoom>.78f;
        if(moving)stride+=dt*11;
        recoil=Math.Max(0,recoil-dt*7);
        float spacing=previous==null?0:(float)(fight.Clock-previous.Clock);
        float blend=spacing<=0?1:Math.Clamp((Time.Now-received)/spacing,0,1);
        bool outside=external&&!aiming&&zoom<.05f&&suit.Health>0;
        if(outside)
        {
            var rig=Scanner.Shoulder(eyes,yaw,pitch,driving);
            if((rig.Origin-eyes).Length()>44)
            {
                eye.LocalPosition=Vec(rig.Origin);
                eye.LocalRotation=Rotation.LookAt(Vec(rig.Forward),Vec(rig.Up));
            }
            else outside=false;
        }
        art.BuildMachines(fight,previous,blend,id,outside);
        if(outside&&!driving)
        {
            string pose=suit.Crouch?"cidle_ar2":moving?"run_all_01":"idle_ar2";
            if(!cloneSelf.Draw(clones,root,me.Garb,new(camera.X,camera.Y,0),yaw,pose))
                art.AddUniform(me.Garb,new(camera,0),yaw,suit.Crouch,moving?MathF.Sin(stride):0);
            art.AddHeldWeapon(eyes,yaw,pitch,suit.Weapon);
        }
        else cloneSelf.Hide();
        machines.Paint(art.Parts);
        art.Parts.Clear();
        if(!outside&&driving)art.BuildCockpit(eyes,yaw,pitch,fight.Craft.Heat,recoil);
        else if(!outside&&suit.Health>0 && fight.Stage is not (Phase.Victory or Phase.Defeat) && !scope)
        {
            float reload=suit.Reload>0?suit.Reload/Armory.Configure(suit.Weapon,suit.Installed).Reload:0;
            art.BuildGun(suit.Weapon,suit.Rig,eyes,yaw,pitch,zoom,recoil,reload,stride,
                Math.Clamp((Time.Now-cutAt)/.49f,0,1),suit.Guard,suit.Lock>0,suit.Installed);
        }
        viewModel.Paint(art.Parts);
        hud.Hint=CombatHint();
        hud.Scoped=scope;
        hud.Warning=Time.Now<warningUntil?warning:"";
    }
}
