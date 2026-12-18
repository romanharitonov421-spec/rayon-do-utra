using System;
using System.Linq;
using System.Collections.Generic;
using Sandbox;

namespace Rayon;

internal sealed partial class Client
{
    readonly GameObject root=new("08 • Локальная сцена"){NetworkMode=NetworkMode.Never};
    readonly CameraComponent eye;
    readonly DirectionalLight sun;
    readonly GarrisonHost host;
    readonly Display hud;
    readonly List<ModelRenderer> models=new();
    readonly List<TextRenderer> words=new();
    int modelCount,wordCount,fixedCount,id;
    float yaw,pitch,nextInput,noticeUntil;
    string notice="";
    readonly List<Port> points=new();
    static readonly string[][] Groups=[["node","collect","beacon","reboot","deposit"],["launch","power","crate"],["base"],["desk"]];
    Frame world;
    Actor me;
    Screen page;
    P camera=new(420,170);
    GameObject Node()=>new(root){NetworkMode=NetworkMode.Never};

    public Client(GarrisonHost link)
    {
        host=link;
        eye=Node().Components.Create<CameraComponent>();
        eye.IsMainCamera=true;eye.ZNear=1;eye.ZFar=11000;eye.FieldOfView=85;
        sun=Node().Components.Create<DirectionalLight>();
        sun.LocalRotation=new Angles(54,35,0).ToRotation();
        var gui=Node();
        gui.Components.Create<ScreenPanel>();
        hud=gui.Components.Create<Display>();
        hud.Send=host.Send;
        if(host.FreeWalk)hud.Chart=nav=new Itinerary();
        if(!host.Venator)foreach(var b in Station.Blocks)Box(b.At,b.Z,b.W,b.D,b.H,"#"+b.Color);
        fixedCount=modelCount;
        SetupUniforms();
        if(host.Venator)PrepareShip();
    }
    public void Dispose(){hud.ReleaseChart();sound.Stop();root.Destroy();Mouse.Visibility=MouseVisibility.Auto;}
    public void Open(int player,Screen menu,string message)
    {
        if(page!=null && menu==null)lockFire=true;
        id=player;page=menu;
        if(!string.IsNullOrEmpty(message)){notice=message;noticeUntil=Time.Now+4;}
        if(host.Venator && !Ready)return;
        hud.Menu=menu;
        Fit(menu);
    }
    void Box(P at,float height,float w,float d,float h,Color color,float heading=0,bool round=false)
    {
        height+=fixtureZ;
        if(modelCount==models.Count)models.Add(Node().Components.Create<ModelRenderer>());
        var r=models[modelCount++]; r.Enabled=true;
        var model=round?Model.Sphere:Model.Cube;
        r.Model=model;r.Tint=color;
        var size=model.Bounds.Size;
        r.LocalScale=new Vector3(w/size.x,d/size.y,h/size.z);
        r.LocalRotation=new Angles(0,heading,0).ToRotation();
        r.LocalPosition=new Vector3(at.X,at.Y,height)-r.LocalRotation*(model.Bounds.Center*r.LocalScale);
    }
    void Label(P at,float z,string txt,Color tint)
    {
        if(string.IsNullOrEmpty(txt))return;
        if(wordCount==words.Count)
        {
            var label=Node().Components.Create<TextRenderer>();
            label.Billboard=TextRenderer.BillboardMode.Always;label.FontSize=32;
            words.Add(label);
        }
        var t=words[wordCount++];t.Enabled=true;t.Text=txt;t.Color=tint;
        t.Scale=Math.Clamp(at.Distance(camera)*.0007f,.16f,.39f);
        t.LocalPosition=new(at.X,at.Y,z+fixtureZ);
    }
    const string Aqua="#79F7FC",Orange="#FFAD52",Dark="#152334",White="#EAF4FF";
    void Person(P pos,float angle,int face,int suit,int badge)
    {
        string fabric=suit==1?"#AA8497":suit==2?"#BFEDEA":"#64839D";
        var f=P.Heading(angle);var side=new P(-f.Y,f.X);
        foreach(int sign in new[]{-1,1})
        {
            Box(pos+side*(sign*5),14,11,8,28,Dark,angle);
            Box(pos+side*(sign*13),39,10,7,26,fabric,angle);
        }
        Box(pos,39,16,20,28,fabric,angle);
        Box(pos,31,17,21,4,Dark,angle);
        Box(pos,61,18,18,18,new[]{"",White,"#D49A71","#785443","#A86C4D"}[face],angle,true);
        Box(pos+f*7,62,6,17,6,Dark,angle);
        Box(pos+f*10,62,1,12,2,Aqua,angle);
        if(badge>0)Box(pos+f*9+side*5,46,2,5,5,badge==3?Aqua:badge==4?Orange:"#C894FF",angle);
    }
    void Draw(Port t,P at)
    {
        var a=t.At;
        float distance=at.Distance(a),z=75;
        string accent=t.Key is "patrol" or "jam"?"#FF576D":t.Key is "post" or "desk" or "antenna"?Orange:Aqua;
        switch(t.Shape)
        {
            case "wardrobe":
                Box(a,49,26,70,98,Dark);
                Box(a,85,27,71,5,Aqua);
                Box(a,5,40,74,8,"#476887");
                Box(a,53,28,30,27,White);
                Box(a,70,29,25,11,Orange);
                z=122;break;
            case "cadet":
                Box(a,29,36,47,58,Dark);
                Box(a,52,37,48,4,Aqua);
                Box(a,69,32,39,22,"#44627D");
                Box(a,68,33,30,6,Orange);
                z=103;break;
            case "armory":
                Box(a,29,39,39,58,Dark);
                Box(a,49,41,41,4,Orange);
                Box(a,67,26,26,15,Aqua);
                z=94;break;
            case "door":case "panel":
                a+=new P(0,(t.Key=="exit"?8:-8)*Math.Sign(a.Y));
                z=t.Key=="panel"?67:86;
                Box(a,z-12,43,2,3,accent);break;
            case "sign":z=138;break;
            case "pad":Box(a,2,92,92,3,accent);z=35;break;
            case "held":case "crate":
                float h=t.Shape=="held"?80:19;
                Box(a,h,37,37,37,"#AE7048");Box(a,h,38,38,6,Orange);z=48;break;
            case "drone":
                Box(a,52,34,34,32,Dark,0,true);Box(a,52,38,38,5,accent);
                Box(a,37,16,16,8,accent);break;
            case "helper":case "human":Person(a,0,1,2,3);z=85;break;
            case "cart":Box(a,12,58,48,18,Dark);Box(a,33,49,43,27,Orange);break;
            case "ship":
                Box(a,39,112,48,14,Dark);Box(a,45,52,105,32,White);
                Box(a+new P(0,22),65,42,48,20,"#23899B");z=92;break;
            case "beacon":Box(a,44,8,8,88,Dark);Box(a,88,23,23,24,Orange,0,true);z=122;break;
            default:
                Box(a,21,23,23,42,Dark);Box(a,48,32,32,16,"#416380");
                Box(a,56,33,33,4,accent);break;
        }
        if(distance<(t.Shape=="door"?290:t.Shape=="sign"?1200:610))Label(a,z,t.Name,White);
    }
    public void Receive(Frame f)
    {
        if(host.Venator && !Ready)return;
        if(f==null||world!=null&&world.Number>=f.Number)return;
        world=f;
        points.Clear();points.AddRange(Station.Ports);points.AddRange(f.Points);
        var next=f.Crew.FirstOrDefault(q=>q.Id==id);
        if(host.FreeWalk && f.Combat==null)
        {
            if(next!=null && (me==null || fight!=null))
            {camera=next.Feet.Flat();cameraZ=next.Feet.Z;yaw=next.Yaw;pitch=0;}
            me=next;
            if(me!=null && (Time.Now>=refreshAt || (nav.Open && Time.Now+.15f>=refreshAt)))
            {
                refreshAt=Time.Now+.25f;
                hud.Facing=yaw;
                nav.Refresh(me,f);
            }
            DrawWalk(f);
            return;
        }
        if(next!=null && (me==null || next.Room!=me.Room || next.At.Distance(camera)>120))
        {yaw=next.Yaw;pitch=0;camera=next.At;}
        me=next;
        hud.Ship=me?.Tool==5?f.Points.FirstOrDefault(t=>t.Key=="ship")?.At:null;
        P at=me?.At??camera;
        int room=me?.Room??0;
        if(host.Venator)PlaceCell(ShipLayout.Cell(room,at));
        modelCount=fixedCount;wordCount=0;
        uniforms.Parts.Clear();
        nativeCount=cloneCount=0;
        var deployed=f.Combat?.Team.FirstOrDefault(x=>x.Id==id);
        if(deployed!=null && me!=null)
        {
            ReadBattle(f.Combat,deployed);
            EndUniforms();
            HideUnused();
            return;
        }
        if(fight!=null)ClearBattle();
        eye.BackgroundColor=f.Shift==2?"#12203C":f.Shift==0?"#C78F89":"#739BB5";
        sun.SkyColor=f.Dark?"#9A5764":f.Shift==2?"#7284AE":"#C1DBED";
        sun.LightColor=f.Shift==2?"#6177BA":"#FFE8D1";
        if(host.Venator && cell==0 && at.Distance(new(1200,0))<550)
            Label(new(1190,0),87,me.Tool>0?"Сначала освободите руки":"ГАЛЕРЕЯ   •   проход прямо",Aqua);
        foreach(var t in points)
            if(Rules.Visible(room,at,t))Draw(t,at);
        foreach(var q in f.Crew)
        {
            if(q.Id==id||q.Room!=room || host.Venator && ShipLayout.Cell(room,q.At)!=cell)continue;
            DrawUniform(q,false);
            if(at.Distance(q.At)<500)Label(q.At,87,DisplayTag(q)+" · "+Rules.Jobs[q.Job],Aqua);
        }
        EndUniforms();
        if(room>=9)
            Box(new(Station.X(room),Station.Side(room)*454),120,136,4,10,me.Light==1?Orange:me.Light==2?"#D49BFF":Aqua);
        if(!host.Venator || cell is 0 or 5)for(int k=0;k<2;k++)for(int i=0;i<f.Stock[k];i++)
        {
            var pos=room==5?new P(Station.X(5)+(k*2-1)*122,204+i%3*64):new P(-946,k*125-62+i%3*38);
            float z=room==5?35:18;
            Box(pos,z+38*(i/3),35,35,35,k==0?Aqua:Orange);
        }
        HideUnused();
        hud.Status=(host.Venator?"VENATOR   /   ":"")+f.Status+"    /    "+(host.Venator && cell==0?"Док":Station.Rooms[room]);
        hud.Events=string.Join("\n",new[]{f.Duty,f.Sortie,f.Posts,f.Latest}.Where(s=>s.Length>0));
    }
    void HideUnused()
    {
        for(int i=modelCount;i<models.Count;i++)models[i].Enabled=false;
        for(int i=wordCount;i<words.Count;i++)words[i].Enabled=false;
    }
    float AngleTo(P d)=>(MathF.Atan2(d.Y,d.X)*180/MathF.PI-yaw+900)%360-180;
    string Direction(Port t)
    {
        var d=t.At-(host.FreeWalk && fight==null?me.Feet.Flat():me.At);
        float angle=AngleTo(d);
        return $"{(Math.Abs(angle)<14?"↑":angle>0?"←":"→")}  {t.Name}   {Math.Ceiling(d.Length()/40)} м";
    }
    public void Update()
    {
        if(host.Venator && !Ready){WaitForShip();return;}
        if(nav!=null)
        {
            if(page!=null || me==null || fight!=null || enclosed)nav.Open=false;
            else if(Input.Keyboard.Pressed("m") || nav.Open && Input.Keyboard.Pressed("tab"))
            {
                nav.Open=!nav.Open;
                if(nav.Open)
                {
                    nav.Center();
                    host.Move(0,0,yaw,false,false,pitch,0);
                    GarrisonHost.TraceStage("map.open");
                }
            }
        }
        bool mapping=nav?.Open==true;
        Mouse.Visibility=page!=null || mapping?MouseVisibility.Visible:MouseVisibility.Hidden;
        hud.Toast=Time.Now<noticeUntil?notice:"";
        bool aiming=false,moving=false;
        if(!mapping && page==null && Input.Keyboard.Pressed("y"))host.Send("radio");
        if(!mapping && page==null && Input.Keyboard.Pressed("b"))host.Send("armory");
        if(Input.Keyboard.Pressed("f1"))host.Send("unit");
        if(Input.Keyboard.Pressed("f2"))host.Send("profile");
        if(Input.Keyboard.Pressed("f3"))host.Send("tasks");
        if(Input.Keyboard.Pressed("f4"))host.Send("supply");
        if(page!=null&&Input.Keyboard.Pressed("tab"))host.Send("close");
        if(page?.Preview!=null)
        {
            if(Input.Keyboard.Pressed("c"))_=SwitchClones();
            if(previewRevision!=clones.Revision)Fit(page);
        }
        if(!mapping && page==null && me!=null)
        {
            if(!Input.Keyboard.Down("mouse1"))lockFire=false;
            aiming=fight!=null && Input.Keyboard.Down("mouse2");
            float sensitivity=.115f*eye.FieldOfView/85f;
            yaw=(yaw-Input.MouseDelta.x*sensitivity)%360;
            pitch=Math.Clamp(pitch+Input.MouseDelta.y*sensitivity,-78,78);
            bool shift=Input.Keyboard.Down("shift"),use=Input.Keyboard.Pressed("e");
            int Key(string k)=>Input.Keyboard.Down(k)?1:0;
            int forward=Key("w")-Key("s"),right=Key("d")-Key("a");
            moving=forward!=0||right!=0;
            Controls keys=Controls.None;
            if(fight!=null)
            {
                if(!lockFire && Input.Keyboard.Down("mouse1"))keys|=Controls.Fire;
                if(aiming)keys|=Controls.Focus;
                if(Input.Keyboard.Down("ctrl"))keys|=Controls.Crouch;
                if(Input.Keyboard.Pressed("1"))host.Send("slot",1);
                if(Input.Keyboard.Pressed("2"))host.Send("slot",2);
                if(Input.Keyboard.Pressed("3"))host.Send("slot",3);
                if(Input.Keyboard.Pressed("r"))host.Send("reload");
                if(Input.Keyboard.Pressed("q"))host.Send("pulse");
                if(Input.Keyboard.Pressed("f"))host.Send("board");
                if(Input.Keyboard.Pressed("n"))host.Send("spar");
                if(Input.Keyboard.Pressed("x"))tactical.Adjust(shift);
                if(Input.Keyboard.Pressed("u"))external=!external;
                if(Input.Keyboard.Pressed("z"))host.Send("treat");
                if(Input.Keyboard.Pressed("space"))host.Send("jet");
            }
            if(nextInput<=Time.Now||use||lastKeys!=keys)
            {
                host.Move(forward,right,yaw,shift,Input.Keyboard.Down("e"),pitch,(int)keys);
                lastKeys=keys;
                nextInput=Time.Now+.04f;
            }
            if(fight==null && host.FreeWalk)WalkControls(use,shift);
            else if(fight==null)StationControls(use,shift);
        }
        if(page?.Preview!=null)
        {
            FittingCamera();
            return;
        }
        if(host.FreeWalk && fight==null)
        {
            var target=me?.Feet??Passage.Spawn;
            camera=camera.Towards(target.Flat(),Time.Delta*340);
            cameraZ+=Math.Clamp(target.Z-cameraZ,-320*Time.Delta,320*Time.Delta);
            eye.LocalPosition=new(camera.X,camera.Y,cameraZ+62);
            eye.LocalRotation=new Angles(pitch,yaw,0).ToRotation();
            return;
        }
        camera=camera.Towards(me?.At??camera,Time.Delta*(fight==null?305:570));
        eye.LocalRotation=new Angles(pitch,yaw,0).ToRotation();
        if(fight!=null)BattleCamera(aiming,moving);
        else eye.LocalPosition=new(camera.X,camera.Y,62);
    }
    void StationControls(bool use,bool shift)
    {
        if(use)host.Send("use",shift?1:0);
        if(Input.Keyboard.Pressed("r"))host.Send("drop");
        var near=Rules.Nearest(me.At,yaw,me.Room,points);
        hud.Hint=near==null?"B   Арсенал     F1   Взвод     F2   Дело     F3   Задачи     F4   Склад":"[ E ]   "+near.Name+"     /     Shift + E";
        if(me.Room==0)
        {

            if(host.Venator && cell==ShipLayout.Gallery)
            {
                hud.Guide="01 Ангар   03 Медблок   05 Склад   07 Казармы   09–12 Каюты\n02 Академия   04 Инженеры   06 Штаб   08 Полигон\n"+Direction(new Port("return",new(1160,0),"К доку и заданиям"));
                return;
            }
            var targets=new List<string>();
            foreach(var keys in Groups)
            {
                var t=points.Where(t=>keys.Contains(t.Key)).OrderBy(t=>me.At.Distance(t.At)).FirstOrDefault();
                if(t!=null)targets.Add(Direction(t));
            }
            if(me.Signal>=0)targets.Add($"Сканер    {me.Signal}%");
            var post=points.FirstOrDefault(t=>t.Key=="post"&&t.Id==me.Job);
            if(post!=null)targets.Add(Direction(post));
            if(me.Tool==4)targets.Add(Direction(new Port("bay",Rules.Bay,"Выгрузка")));
            if(me.Tool==2)targets.Add(Direction(new Port("clinic",Rules.Clinic,"Медпункт")));
            hud.Guide=string.Join("\n",targets);
            if(me.Tool==5)
            {
                var ship=world.Points.FirstOrDefault(x=>x.Key=="ship");
                if(ship!=null)hud.Hint=$"К площадке   D {320-ship.At.X:0}    W {2200-ship.At.Y:0}   •   минус — A / S";
            }
        }
        else hud.Guide=host.Venator?Direction(points.First(t=>t.Key=="exit"&&t.Id==me.Room)):"";
    }
}
