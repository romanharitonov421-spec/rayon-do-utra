using System.Diagnostics;
using Rayon;

bool smoke=args.Contains("--smoke"),capture=args.Contains("--capture");
if(capture && (args.Length!=2 || args[0]!="--capture"))
    throw new ArgumentException("Укажите --capture и каталог кадров");
int width=capture?1536:args.Contains("--low")?640:832;
var view=new Viewport(width,width*9/16);
using var panel=new Overlay(view);
using var display=capture?null:new Desktop(view,panel.Pixels);
var terrain=new DeckArt();
terrain.BuildDeck();
var units=new DeckArt();
var gun=new DeckArt();
var timer=Stopwatch.StartNew();
var game=new Rules(new Archive(),DateTimeOffset.UtcNow.ToUnixTimeSeconds());
// Synthetic local account for exercising the same entitlement validation as the server.
var p=game.Join("76561197960265729");
game.Act(p,"register",1,value:"Вега-7");
// The offline pilot exists only in this throwaway save.
var instructor=game.Join("local-instructor",true);
game.Act(instructor,"register",1,value:"Тренер");
game.Act(instructor,"grant",5,p.Id);
game.Leave(instructor);
game.Act(p,"job",5);
p.Notice="";
game.Act(p,"drill");
var b=game.Battle;
float yaw=0,pitch=0,stride=0;
double shotAt=-2,hitAt=-2,hurtAt=-2,msgAt=-3;
bool help=!smoke&&!capture, fitting=false, mods=false;
var locker=new Fitting(game,p);
float rotation=24;
var mannequin=new DeckArt();
var tactical=new Scanner();
bool external=false;
Desk desk=null;
void BackToRange()
{
    desk.Return();
    desk=null;
    NewRange();
}
int frames=0,seen=0;
double before=timer.Elapsed.TotalSeconds;
string toast="";
void NewRange()
{
    if(p.Body!=null)game.Act(p,"extract");
    game.Act(p,"drill");
    b=game.Battle;
    seen=0;pitch=yaw=0;
    shotAt=hitAt=hurtAt=-2;
    msgAt=-3;
    toast="";
}
void TrackTarget(bool fire,bool focused=false)
{
    var at=new Point3(p.Pos,p.Body.Eye);
    var drone=b.Enemies.Where(e=>Deck.Sight(at,e.Center)).OrderBy(e=>e.At.Distance(p.Pos)).FirstOrDefault();
    if(drone==null || focused && p.Body.Heat>80)return;
    if(focused && drone.Shield>0 && drone.At.Distance(p.Pos)<480)game.Act(p,"pulse");
    if(drone!=null)
    {
        var d=drone.Center-new Point3(p.Pos,p.Body.Eye);
        yaw=MathF.Atan2(d.Y,d.X)*180/MathF.PI;
        pitch=-MathF.Atan2(d.Z,d.Flat().Length())*180/MathF.PI;
    }
    game.InputState(p,0,0,yaw,false,false,pitch,
        (fire?Controls.Fire:Controls.None)|(focused?Controls.Focus:Controls.None));
}
void Preview(Uniform gear)
{
    view.Begin(Pose.Facing(new(-145,40,37)),62);
    mannequin.Parts.Clear();
    mannequin.AddPlinth(default);
    mannequin.AddUniform(gear,new(0,0,1),180+rotation);
    view.Draw(mannequin.Parts);
}
void Paint()
{
    if(desk!=null)
    {
        if(desk.Orders)
        {
            Preview(game.DressFor(p.Record,desk.Draft));
            panel.Editor(desk,game,p);
        }
        else panel.Personnel(desk,game,p);
        display?.Present();
        frames++;
        return;
    }
    if(fitting)
    {
        var gear=locker.Preview();
        Preview(gear);
        panel.Fitting(game,p,locker,gear);
        display?.Present();
        frames++;
        return;
    }
    var frame=CombatFrame.Capture(b);
    var f=p.Body;
    foreach(var ev in b.Events)
    {
        if(ev.Id<=seen)continue;
        seen=ev.Id;
        display?.Play(ev,p.Id);
        if(ev.Owner!=p.Id)continue;
        if(ev.Kind==Effect.Fire)shotAt=b.Clock;
        if(ev.Kind is Effect.Hit or Effect.Kill or Effect.Critical)hitAt=b.Clock;
        if(ev.Kind is Effect.Hurt or Effect.Down)hurtAt=b.Clock;
    }
    if(p.Notice.Length!=0){toast=p.Notice;p.Notice="";msgAt=b.Clock;}
    var at=new Point3(p.Pos,f.Eye);
    bool focus=f.Focus&&(f.Mounted||f.Weapon!=Armory.Blade);
    float fov=!focus?85:f.Mounted?62:Armory.AimFov(f.Weapon,f.Installed);
    bool outside=external&&!focus&&f.Alive;
    var eye=outside?Scanner.Shoulder(at,yaw,pitch,f.Mounted):Pose.Facing(at,yaw,pitch);
    if(outside&&(eye.Origin-at).Length()<44){outside=false;eye=Pose.Facing(at,yaw,pitch);}
    view.Begin(eye,fov);
    tactical.Scan(frame,Array.Empty<Actor>(),p.Id,p.Pos,yaw);
    view.Draw(terrain.Parts);
    units.BuildMachines(frame,null,1,p.Id,outside);
    if(outside&&!f.Mounted)
    {
        units.AddUniform(game.UniformFor(p.Record),new(p.Pos,0),yaw,f.Crouch,MathF.Sin(stride));
        units.AddHeldWeapon(at,yaw,pitch,f.Weapon);
    }
    view.Draw(units.Parts);
    if(!outside && f.Alive && !b.Finished && fov>40)
    {
        view.ClearDepth();
        float kick=Math.Max(0,1-7*(float)(b.Clock-shotAt));
        float load=f.ReloadUntil>b.Clock?(float)(f.ReloadUntil-b.Clock)/f.Gun.Reload:0;
        if(f.Mounted)gun.BuildCockpit(at,yaw,pitch,(int)b.Craft.Heat,kick);
        else gun.BuildGun(f.Weapon,p.Record.Rig,at,yaw,pitch,focus?1:0,kick,load,stride,
            Math.Clamp((float)(b.Clock-shotAt)/.49f,0,1),f.Focus,f.LockedUntil>b.Clock,f.Installed);
        view.Draw(gun.Parts);
    }
    panel.Paint(p,b,frame,tactical,help,mods,b.Clock-msgAt<2?toast:"",b.Clock-hitAt<.2,b.Clock-hurtAt<.22);
    display?.Present();
    frames++;
}
if(capture)
{
    Directory.CreateDirectory(args[1]);
    void Shot(string name)
    {
        Paint();
        panel.Save(Path.Combine(args[1],name+".png"));
    }
    Shot("practice");
    desk=new Desk(game,p);
    Shot("office");
    desk.Issue();desk.Select();
    if(p.Job!=0)throw new Exception("Отзыв допуска в штабе");
    desk.Issue();desk.Select();
    if(p.Job!=5)throw new Exception("Выбор пилота");
    desk.NextTab();desk.Transfer();desk.Selection=1;desk.Issue();
    Shot("flags");
    desk.Issue();
    BackToRange();
    fitting=true;
    for(int model=0;model<3;model++)
    {
        for(int i=0;i<5;i++)game.Act(p,"look",i,i==4?model*2:model);
        locker.Focus(model);
        Shot("kit"+model);
    }
    rotation=155;locker.Focus(3);Shot("pack");
    fitting=false;
    for(int i=0;i<4;i++)game.Act(p,"mod",i,1);
    mods=true;Shot("mods");mods=false;
    p.Tell(game.Act(p,"spar"));
    for(int i=0;i<35;i++)game.Tick(1/30f,0);
    var sentry=b.Enemies.First(e=>e.Trainee==p.Id);
    var diff=sentry.Center-new Point3(p.Pos,p.Body.Eye);
    yaw=MathF.Atan2(diff.Y,diff.X)*180/MathF.PI;
    pitch=-MathF.Atan2(diff.Z,diff.Flat().Length())*180/MathF.PI;
    Shot("sentry");
    external=true;Shot("shoulder");external=false;
    p.Pos=b.Craft.At-new P(139,91);
    yaw=31;pitch=6;
    Shot("vehicle");
    p.Pos=Deck.Starts[0];
    yaw=pitch=0;
    p.Tell(game.Act(p,"board"));
    if(!p.Body.Mounted)throw new Exception("Посадка не удалась");
    game.InputState(p,1,0,0,false,false,-1,Controls.Fire);
    game.Tick(1/30f,0);
    Shot("cockpit");
    external=true;Shot("driver");
    external=false;
    game.Act(p,"board");
    for(int i=0;i<4;i++)game.Act(p,"mod",i,0);
    for(int i=0;i<5;i++)game.Act(p,"look",i,0);
    NewRange();
    game.Act(p,"defend");
    for(int i=0;i<300;i++)
    {
        TrackTarget(i>=247 && i<257);
        game.Tick(1/30f,0);
        if(i==248)Shot("wave");
        if(i==285){game.Act(p,"slot",3);Shot("blade");}
    }
    game.Act(p,"slot",1);
    bool boss=false;
    for(int i=0;i<6300 && !b.Finished;i++)
    {
        TrackTarget(true,true);
        game.Tick(1/30f,0);
        if(!boss && b.Wave==3 && b.Enemies.Any(e=>e.Type==Drone.Warden && e.Charging))
        {
            var w=b.Enemies.First(e=>e.Type==Drone.Warden);
            var d=w.Center-new Point3(p.Pos,p.Body.Eye);
            yaw=MathF.Atan2(d.Y,d.X)*180/MathF.PI;
            pitch=-MathF.Atan2(d.Z,d.Flat().Length())*180/MathF.PI;
            Shot("warden");
            boss=true;
        }
    }
    Console.WriteLine($"Captured range. Final wave={b.Wave} boss={boss} {b.Stage}");
    if(b.Stage!=Phase.Victory || p.Record.Defenses!=1)throw new Exception("Пропущена награда за оборону");
    desk=new Desk(game,p);
    desk.NextTab();desk.NextTab();
    while(p.Record.Rank()<7)desk.Promote();
    desk.Support();
    game.Act(p,"job",2);
    game.Act(p,"look",0,2);
    game.Act(p,"look",2,1);
    game.Act(p,"look",4,3);
    rotation=3;
    game.Act(p,"decor",0,4);
    game.Act(p,"decor",2,2);
    game.Act(p,"decor",3,2);
    game.Act(p,"decor",4,1);
    var saved=game.UniformFor(p.Record);
    if(saved.Decor!=new Decorations(4,0,2,2,1))throw new Exception("Не надеты знаки службы");
    desk.Selection=9;
    desk.Draft=desk.Draft.Cycle(0).Cycle(1,-1).Cycle(4).Cycle(9);
    Shot("orders");
    desk.Publish();
    if(game.UniformFor(p.Record).Decor.Finish!=0)throw new Exception("Устав не применился");
    desk.Draft=default;desk.Publish();
    if(game.UniformFor(p.Record)!=saved)throw new Exception("Личная форма потеряна");
    BackToRange();
    fitting=true;
    locker.Switch();locker.Focus(3);
    Shot("captain");
    locker.Focus(4);locker.Cycle(1);locker.Equip();
    Shot("aurora");
    locker.Cycle(1);locker.Equip();
    Shot("pulsar");
    locker.Focus(3);locker.Cycle(-1);locker.Equip();
    if(p.Record.Decor.Medal!=2)throw new Exception("Закрытая награда доступна");
    Shot("trial");
    Console.WriteLine("Captured the dress code, medals and all three supported finishes.");
    return;
}
if(!smoke&&args.Contains("--uniform"))
{
    help=false;
    fitting=true;
    locker.Switch();
}
if(smoke)game.Act(p,"defend");
while(display.Poll())
{
    double now=timer.Elapsed.TotalSeconds;
    float dt=smoke?1/30f:(float)Math.Clamp(now-before,0,.1);
    before=now;
    if(!smoke&&display.Focused&&display.Press(58)&&!mods&&!fitting)
    {
        if(desk!=null)BackToRange();
        else if(b.Stage==Phase.Practice&&!p.Body.Mounted)
        {
            help=false;
            desk=new Desk(game,p);
        }
        else p.Tell("Штаб доступен пешком в тире");
    }
    if(desk!=null)
    {
        if(display.Focused)
        {
            desk.Handle(display);
            if(desk.Orders)rotation=(rotation+display.MouseX*.29f)%360;
        }
        Paint();
        Thread.Sleep(45);
        continue;
    }
    if(display.Press(11)&&!fitting&&!mods)help=!help;
    if(!smoke&&display.Focused&&!help&&b.Stage==Phase.Practice&&!p.Body.Mounted)
    {
        if(display.Press(6)&&!mods)
        {
            fitting=!fitting;
            if(fitting)locker.Focus(locker.Row);
        }
        if(display.Press(16)&&!fitting)
        {
            if(p.Record.Primary==0)mods=!mods;
            else p.Tell("Сначала выберите «Шквал» на G");
        }
        if(fitting)
        {
            locker.Control(display);
            rotation=(rotation+display.MouseX*.29f+dt*105*((display.Down(7)?1:0)-(display.Down(4)?1:0)))%360;
        }
        if(mods)
        {
            for(int i=0;i<4;i++)
                if(display.Press(30+i))
                    game.Act(p,"mod",i,((int)p.Record.Attachments&(1<<i))==0?1:0);
        }
    }
    if(smoke)
    {
        if(b.Finished || frames>6700)
        {
            if(b.Stage!=Phase.Victory || p.Record.Defenses!=1 || p.Record.Balance!=40 || p.Body.Damage<=0)
                throw new Exception($"Бой оборвался. {b.Stage}, волна {b.Wave}");
            Console.WriteLine($"SDL2 • {frames} frames in {now:F2}s, damage {p.Body.Damage}, waves {b.Wave}, {width} px, {b.Stage}");
            break;
        }
        TrackTarget(true,true);
    }
    else if(!display.Focused||help||fitting||mods)
    {
        Rules.StopInput(p);
        Paint();
        Thread.Sleep(45);
        continue;
    }
    else
    {
        bool held(int scan)=>display.Down(scan);
        int Axis(int a,int d)=>(held(a)?1:0)-(held(d)?1:0);
        if(display.Press(40))
        {
            if(b.Finished)NewRange();
            else if(b.Stage==Phase.Practice)
            {
                if(game.Now<game.RaidAt)p.Tell($"Оборона через {Math.Ceiling(game.RaidAt-game.Now)} с");
                else {game.Act(p,"defend");yaw=pitch=0;}
            }
        }
        if(display.Press(27))tactical.Adjust(held(225));
        if(display.Press(24))external=!external;
        if(display.Press(44)&&p.Record.Has(Patch.JET))p.Tell(game.Act(p,"jet"));
        if(display.Press(29))p.Tell(game.Act(p,"treat"));
        if(display.Press(9))p.Tell(game.Act(p,"board"));
        if(display.Press(17))p.Tell(game.Act(p,"spar"));
        if(display.Press(10))game.Act(p,"primary",(p.Record.Primary+1)%3);
        if(display.Press(25))game.Act(p,"rig",(p.Record.Rig+1)%3);
        for(int i=1;i<=3;i++)if(display.Press(i+29))game.Act(p,"slot",i);
        if(display.Press(21))game.Act(p,"reload");
        if(display.Press(20))game.Act(p,"pulse");
        Controls buttons=held(224)?Controls.Crouch:Controls.None;
        if((display.Mouse&1)!=0)buttons|=Controls.Fire;
        if((display.Mouse&4)!=0)buttons|=Controls.Focus;
        float rate=p.Body.Focus?.073f:.136f;
        yaw=(yaw-rate*display.MouseX)%360;
        pitch=Math.Clamp(pitch+rate*display.MouseY,-78,78);
        int forward=Axis(26,22),side=Axis(7,4);
        if(forward!=0||side!=0)stride+=dt*11;
        game.InputState(p,forward,side,yaw,held(225),held(8),pitch,buttons);
    }
    game.Tick(dt,DateTimeOffset.UtcNow.ToUnixTimeSeconds());
    if(p.Body==null)NewRange();
    Paint();
    if(!smoke)
    {
        int pause=(int)(33-1000*(timer.Elapsed.TotalSeconds-now));
        if(pause>0)Thread.Sleep(pause);
    }
}
