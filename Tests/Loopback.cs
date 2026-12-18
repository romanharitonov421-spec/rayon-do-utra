using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Rayon;

// Exercises the real Rules, Terminal and public frame types over loopback.
// This transport exists in Tests only. It does not imitate Steam latency or Source 2.
internal static class Loopback
{
    const long Utc=1801000000;
    sealed class Link : IDisposable
    {
        readonly TcpClient client=new(),server;
        readonly BinaryReader inbound;
        readonly BinaryWriter outgoing;
        readonly NetworkStream stream,remote;
        readonly byte[] received=new byte[65536];
        public readonly Player User;
        readonly Terminal menu;
        public Link(TcpListener host,Rules game,int slot)
        {
            client.Connect((IPEndPoint)host.LocalEndpoint);
            server=host.AcceptTcpClient();
            foreach(var peer in new[]{client,server})
            {
                peer.NoDelay=true;
                peer.ReceiveTimeout=peer.SendTimeout=5000;
            }
            stream=client.GetStream();
            remote=server.GetStream();
            inbound=new BinaryReader(remote);
            outgoing=new BinaryWriter(stream);
            User=game.Join("loop-private-"+slot,slot==Defense.Limit+1);
            menu=new Terminal(game,User);
            menu.Show("register");
            Click("Профиль","Тест-"+slot);
            if(User.Id==0)throw new Exception("Регистрация");
            menu.Show("profile");
            Click("Модель и бодигруппы","");
            Click("Шлем","");
            Click("Знаки службы","");
            Click("Подразделение","");
            Click("Перевязь","");
            Click("Надеть","");
            menu.Close();
            if(slot<=Defense.Limit)
            {
                User.Feet=ShipLayout.Cells[Deck.Room].World(Deck.Starts[slot-1])+new Point3(0,0,1);
                Transit.Locate(User);
                menu.Show("profile");
                Click("Арсенал","");
                Click(slot==1?"Начать оборону":"Вступить в текущий бой","");
                if(User.Body==null||menu.Page!=null)throw new Exception("Ошибка высадки");
            }
        }
        public void SetOrder(bool enabled)
        {
            menu.Show("profile");
            Click("Командование","");
            Click("Устав формы","");
            Click("Академия","");
            if(enabled){Click("Шлем","");Click("Отделка части","");}
            else Click("Снять все ограничения","");
            Click("Опубликовать","");
            Click("Подтвердить","");
            menu.Close();
        }
        void Click(string title,string text)
        {
            var bytes=JsonSerializer.SerializeToUtf8Bytes(menu.Page);
            var view=JsonSerializer.Deserialize<Screen>(Receive(bytes));
            int choice=view.Actions.FindIndex(line=>line.Contains(title));
            if(choice<0)throw new Exception(title);
            outgoing.Write(view.Token);outgoing.Write(choice);outgoing.Write(text);outgoing.Flush();
            menu.Click(inbound.ReadInt32(),inbound.ReadInt32(),inbound.ReadString());
        }
        public ReadOnlySpan<byte> Receive(byte[] bytes)
        {
            if(bytes.Length>received.Length)throw new Exception("Превышен размер кадра стенда");
            remote.Write(bytes);
            var result=received.AsSpan(0,bytes.Length);
            stream.ReadExactly(result);
            if(!result.SequenceEqual(bytes))throw new Exception("Искажение снимка");
            return result;
        }
        public void Input(Rules game,Frame frame)
        {
            var me=frame.Crew.Single(q=>q.Id==User.Id);
            var suit=frame.Combat.Team.Single(q=>q.Id==me.Id);
            var eye=new Point3(me.At,62);
            var enemy=frame.Combat.Drones.Where(d=>Deck.Sight(eye,d.At)).MinBy(d=>(d.At-eye).Length());
            var d=enemy==null?new Point3(1,0,0):enemy.At-eye;
            var fire=enemy!=null&&suit.Heat<82&&suit.Health>0;
            outgoing.Write(MathF.Atan2(d.Y,d.X)*180/MathF.PI);
            outgoing.Write(-MathF.Atan2(d.Z,d.Flat().Length())*180/MathF.PI);
            outgoing.Write(fire);outgoing.Flush();
            float yaw=inbound.ReadSingle(),pitch=inbound.ReadSingle();
            var keys=inbound.ReadBoolean()?Controls.Fire|Controls.Focus:Controls.None;
            game.InputState(User,0,0,yaw,false,false,pitch,keys);
            if(suit.Ammo==0&&suit.Reserve==0)game.Act(User,"slot",2);
        }
        public void Dispose()
        {
            client.Dispose();server.Dispose();
        }
    }

    public static void Run()
    {
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();
        var game=new Rules(new Archive(),Utc){OnShip=true,TravelDeck=new Transit()};
        var links=new List<Link>();
        try
        {
            for(int i=1;i<=24;i++)links.Add(new Link(listener,game,i));
            listener.Stop();
            int packets=0,large=0;
            long bytes=0;
            for(int i=0;i<2200 && game.Battle?.Finished==false;i++)
            {
                if(i==100||i==280)links[Defense.Limit].SetOrder(i==100);
                var deck=Frame.Capture(game,i,true);
                var home=Frame.Capture(game,i);
                var a=JsonSerializer.SerializeToUtf8Bytes(deck);
                var b=JsonSerializer.SerializeToUtf8Bytes(home);
                large=Math.Max(large,a.Length);
                if(deck.Crew.Length!=6||home.Crew.Length!=18||home.Combat!=null ||
                    deck.Crew.Any(q=>q.Room!=Deck.Room) ||home.Crew.Any(q=>q.Room==Deck.Room))
                    throw new Exception("Разделение зоны");
                foreach(var link in links)
                {
                    bool deployed=link.User.Body!=null;
                    var wire=link.Receive(deployed?a:b);
                    bytes+=wire.Length;
                    packets++;
                    if(!deployed && i is not (0 or 100 or 280))continue;
                    var frame=JsonSerializer.Deserialize<Frame>(wire);
                    int expected=i is >=100 and <280?0:1;
                    if(frame.Crew.Any(q=>q.Garb.Look.Helmet!=expected || q.Garb.Decor.Trim!=expected || q.Garb.FixedKit!=(expected==0)))
                        throw new Exception("На клиенте устарела форма");
                    if(deployed)link.Input(game,frame);
                    else if(frame.Combat!=null)throw new Exception("На базу попали данные боя");
                }
                for(int n=0;n<3;n++)game.Tick(1/30f,Utc+i/10);
            }
            if(game.Battle?.Stage!=Phase.Victory||game.Battle.Wave!=3||game.OnBase.Count()!=18||
                game.Data.Order("cadet").Revision!=2 || game.OnBase.Any(p=>p.Record.Defenses!=0))throw new Exception("Сеанс прервался");
            Console.WriteLine($"TCP loopback • peers {links.Count}, deck 6, base 18, frames {packets}, bytes {bytes}, peak deck JSON {large}, dress revisions 2, waves {game.Battle.Wave}, {game.Battle.Stage}");
        }
        finally
        {
            foreach(var link in links)
            {
                game.Leave(link.User);
                link.Dispose();
            }
        }
        if(game.Online.Count!=0||game.Battle!=null||!game.Data.Valid())throw new Exception("Завершение сеанса");
    }
}
