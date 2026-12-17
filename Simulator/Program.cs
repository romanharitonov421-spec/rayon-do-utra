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
var p=game.Join("local-test");
game.Act(p,"register",1,value:"Вега-7");
game.Act(p,"drill");
var b=game.Battle;
float yaw=0,pitch=0,stride=0;
double shotAt=-2,hitAt=-2,hurtAt=-2,msgAt=-3;
bool help=!smoke&&!capture;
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
void Paint()
{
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
    bool focus=f.Focus&&f.Weapon!=Armory.Blade;
    view.Begin(Pose.Facing(at,yaw,pitch),!focus?85:f.Weapon==1?35:62);
    view.Draw(terrain.Parts);
    units.BuildMachines(frame,null,1,p.Id);
    view.Draw(units.Parts);
    if(f.Alive && !b.Finished && !(focus && f.Weapon==1))
    {
        view.ClearDepth();
        float kick=Math.Max(0,1-7*(float)(b.Clock-shotAt));
        float load=f.ReloadUntil>b.Clock?(float)(f.ReloadUntil-b.Clock)/f.Gun.Reload:0;
        gun.BuildGun(f.Weapon,p.Record.Rig,at,yaw,pitch,focus?1:0,kick,load,stride,
            Math.Clamp((float)(b.Clock-shotAt)/.49f,0,1),f.Focus,f.LockedUntil>b.Clock);
        view.Draw(gun.Parts);
    }
    panel.Paint(p,b,frame,help,b.Clock-msgAt<2?toast:"",b.Clock-hitAt<.2,b.Clock-hurtAt<.22);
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
    return;
}
if(smoke)game.Act(p,"defend");
while(display.Poll())
{
    double now=timer.Elapsed.TotalSeconds;
    float dt=smoke?1/30f:(float)Math.Clamp(now-before,0,.1);
    before=now;
    if(display.Press(11))help=!help;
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
    else if(!display.Focused||help)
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
