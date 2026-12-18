using Rayon;

internal static partial class Program
{
    // Samples go through normal controls. Snapshots can be inspected with the
    // renderer even when it runs much slower than the 40 Hz simulation clock.
    static void CaptureTour(string directory)
    {
        Directory.CreateDirectory(directory);
        var t=new Run();
        long serial=0;
        void Frame(string name,float yaw=90,float pitch=0,bool third=false)
        {
            t.Self.Accept(new Order{Op="move",Yaw=yaw,Pitch=pitch},t.Ms);
            t.Tick(6);
            var shot=Projection.Snapshot(t.Game,t.Self,++serial);
            File.WriteAllBytes(Path.Combine(directory,name+".json"),Wire.Encode(new{third,shot}));
        }
        void Mark()
        {
            t.Input("use");t.Tick(16);
        }
        t.Tick(12);
        Frame("gallery",20);
        t.Input("use");t.Tick(9);
        t.Move(90,0);
        t.Tick(9);Mark();t.Tick(10);
        Frame("doorway",76,1);
        t.Visit("round");
        Mark();
        t.Walk(25,-90);t.Walk(7,180);
        Frame("academy",70,3,true);
        t.Visit("round");
        Mark();
        t.Walk(22,-90);
        Frame("medical",46,6,true);
        t.Visit("round");
        Mark();
        Frame("hangar",-93,1);
        t.Visit("room5");
        t.Walk(26,-90);
        Frame("supplies",56,1);
        t.Visit("room4");
        t.Walk(19,-90);
        Frame("engineering",36,0);
        t.Visit("room9");
        Frame("bunks",43,3);
        t.Visit("bridge");
        t.Walk(18,-90);
        Frame("bridge",85,-3,true);
        t.Tick(100);
        Frame("command",89,-3);
        t.Visit("bridge");
        Mark();
        Check(t.Self.Menu.Page?.Title=="Командование","bridge command terminal");
        t.Input("close");
        t.Visit("launch");
        Frame("dock",90,5);
        t.Walk(35,-90);
        Frame("flight",160,-3,true);
        t.Visit("defense");
        t.Input("armory");Press(t,"Войти в общий тир");
        Check(t.P.Body!=null,"range menu");
        Frame("range");
        t.Input("spar");t.Tick(8);
        Frame("sentry",98,0);
        t.Self.Accept(new Order{Op="move",Keys=1,Yaw=90,Pitch=0},t.Ms);
        t.Tick(4);
        Frame("action",90,0,true);
        t.Self.Accept(new Order{Op="move",Keys=4,Yaw=90,Pitch=0},t.Ms);
        t.Tick(3);
        File.WriteAllBytes(Path.Combine(directory,"crouch.json"),Wire.Encode(new{third=true,shot=Projection.Snapshot(t.Game,t.Self,++serial)}));
        t.Input("slot",2);
        Frame("sidearm",90,0,true);
        t.Input("slot",3);
        Frame("blade",90,0,true);
        t.Input("slot",1);
        t.Input("armory");Press(t,"Вернуться на базу");
        t.Tick(15);
        t.Input("armory");Press(t,"Начать оборону");
        for(int i=0;i<800 && !t.Game.Battle.Hostile;i++)t.Tick();
        t.Tick(38);
        Check(t.Game.Battle.Enemies.Count>0 && t.Game.Battle.Hostile,"missing attackers");
        Frame("defense",86,-4);
        Console.WriteLine($"PASS recorded {serial} views · service route, bridge, firing range and assault");
    }
}
