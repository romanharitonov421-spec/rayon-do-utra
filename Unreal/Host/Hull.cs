using System.Text.Json;

namespace Rayon;

// The deck plan is the single source for the renderer, the minimap and host collision.
// Ship coordinates are in 2.5 cm units. X is forward, Y port, Z up.
public sealed record Cabin(int Id, int Level, int X, int Y, int Width, int Depth, string Title,
                           string Kind, int Room = 0, int Lift = -1, int Shuttle = -1)
{
    public P Center => new(X,Y);
    public bool Contains(P p, float inset = 0) =>
        Math.Abs(p.X-X) <= Width*.5f-inset && Math.Abs(p.Y-Y) <= Depth*.5f-inset;
}

public sealed record Gate(int Id, int A, int B, int X, int Y, bool AcrossX, int Width, string Title)
{
    public P Center => new(X,Y);
    public int Other(int cell) => A == cell ? B : A;
    [System.Text.Json.Serialization.JsonIgnore] public int Room => Passage.Cells[B].Room;
    [System.Text.Json.Serialization.JsonIgnore] public Point3 Terminal => Passage.Floor(Passage.Cells[B],Passage.Desk(Passage.Cells[B]));
    public float Depth(P p) => AcrossX ? p.X-X : p.Y-Y;
    public float Lateral(P p) => AcrossX ? Math.Abs(p.Y-Y) : Math.Abs(p.X-X);
    public bool Occupied(P p) => Math.Abs(Depth(p)) < 25 && Lateral(p) < Width*.5f+14;
}

public sealed record Fixture(int Cell, string Model, int X, int Y, int Yaw, int W, int D, int Height)
{
    public bool Blocks(P p, float r) => W>0 && Math.Abs(X-p.X)<W*.5f+r && Math.Abs(Y-p.Y)<D*.5f+r;
}

public static class Passage
{
    public static readonly int[] Stops = [0,300,600,900,1200,1800];
    public static readonly string[] Titles = ["01 · Логистика","02 · Подготовка","03 · Транзит",
                                              "04 · Жилой модуль","05 · Штаб","06 · Мостик"];
    public static readonly Point3 Spawn = new(0,0,301);
    public static readonly List<Cabin> Cells = [];
    public static readonly List<Gate> Doors = [];
    public static readonly List<Fixture> Props = [];
    public static readonly List<Gate>[] Exits;
    public static readonly List<Fixture>[] Obstacles;
    public static readonly Cabin[] Rooms = new Cabin[13];
    public static readonly Cabin[,] Lifts = new Cabin[2,5];
    public static readonly Cabin[,] Shuttles = new Cabin[2,2];
    public static readonly Cabin DockCell, Range;
    public const float Radius = 14;
    public const int LiftCount = 2;

    public static bool Dock(Point3 p) => Math.Abs(p.Z-1)<3 && DockCell.Contains(p.Flat());
    public static P Local(Point3 p) => new(p.Y,-p.X-2730);
    public static P Arena(Point3 p) => new(5550+p.Y,2145-p.X);
    public static bool BattleEntry(Point3 p) =>
        Math.Abs(p.Z-301)<3 && Range.Contains(p.Flat(),24) && Deck.Free(Arena(p),24);
    public static int Channel(Gate door,P p) => Channel(Cells[door.B],p);
    public static int Channel(Cabin c,P p) => c.Room is 6 or 8 ? Math.Clamp((int)MathF.Round((p.X-c.X)/72)+1,0,2) : 0;
    public static P Desk(Cabin c,int channel=1) => new(c.X+(channel-1)*72,c.Y+Math.Sign(c.Y)*57);
    public static bool Allowed(Rules rules,Player p,Cabin c) =>
        c.Room!=0 ? rules.Access(p,c.Room) : c.Level < 4 || rules.Access(p,6);
    public static Cabin Find(Point3 p) => Cells.FirstOrDefault(c=>Math.Abs(Stops[c.Level]+1-p.Z)<2 && c.Contains(p.Flat()));
    public static Point3 Floor(Cabin c,P xy) => new(xy,Stops[c.Level]+1);
    public static int NearestLevel(float z) => Enumerable.Range(0,6).MinBy(i=>Math.Abs(Stops[i]+1-z));

    static Cabin Add(int level, int x, int y, string title, string kind, int room=0, int lift=-1, int shuttle=-1,
                     int width=400,int depth=400)
    {
        var c=new Cabin(Cells.Count,level,x,y,width,depth,title,kind,room,lift,shuttle);
        Cells.Add(c);
        if(room>0)Rooms[room]=c;
        if(lift>=0)Lifts[lift,level]=c;
        if(shuttle>=0)Shuttles[shuttle,level==3?0:1]=c;
        return c;
    }
    static void Door(Cabin a,Cabin b,int w,string name)
    {
        bool overX=a.X!=b.X && (Math.Abs(a.X-b.X)*2==a.Width+b.Width);
        int x=overX?a.X+Math.Sign(b.X-a.X)*a.Width/2:a.X;
        int y=overX?a.Y:a.Y+Math.Sign(b.Y-a.Y)*a.Depth/2;
        if(a.Level!=b.Level || !a.Contains(new(x,y)) || !b.Contains(new(x,y)))
            throw new InvalidOperationException($"Disjoint compartments {a.Id} and {b.Id}");
        Doors.Add(new Gate(Doors.Count,a.Id,b.Id,x,y,overX,w,name));
    }

    // Each bay is a functional compartment, lounge, observation station or support room.
    // Codes 1..12 are the department IDs used by the shared garrison.
    static readonly string[][] Banks =
    [
        ["Грузовой пост","5","Лифт","1","Лифт","4","Турбинный зал"],
        ["Шлюз техников","Сортировочная","Резерв","7","Секция связи","Охрана","Вахта"],
        ["Телеметрия","Разбор вылета","Лифт","2","Лифт","8","Судейская"],
        ["Оружейная","Раздевалка","Караул","Музей корпуса","Тренажёры","Диспетчер","Предбанник"],
        ["Гидропоника","Пост наблюдения","Лифт","Трансфер","Лифт","Астрометрия","Картография"],
        ["Фильтры","Теплообмен","Связисты","Резервный узел","Центр связи","Дальняя связь","Шлюз антенн"],
        ["Экспресс","Лаборатория","Лифт","3","Лифт","Реабилитация","Экспресс"],
        ["Изолятор","9","10","Тихая зона","11","12","Камбуз"],
        ["Совещания","Флагманская","Лифт","6","Лифт","Стратегия","Оперативная"],
        ["Архив","Архив данных","Перехват","Узел командования","Шифровальная","Координация","Офицерская"]
    ];
    static readonly string[] ServiceTypes=["","hangar","academy","med","engine","stores","command","bunks",
                                           "training","quarters","quarters","quarters","quarters"];
    static readonly string[] AuxTypes=["instruments","relay","lounge","archive","observer","machines"];

    static Passage()
    {
        for(int level=0;level<Stops.Length;level++)
        {
            Cabin prev=null;
            var flank=new Cabin[2,7];
            for(int col=0;col<7;col++)
            {
                int x=(col-3)*400;
                string sector=col switch { <2=>"Корма",>4=>"Нос",_=>"Галерея" };
                var hall=Add(level,x,0,level==5?"Капитанский мостик":sector+" "+(col+1),
                             level==5?"bridge":"walk",depth:240);
                if(prev!=null)Door(prev,hall,152,$"Шлюз {level+1:00}–{col:00}");
                prev=hall;
                for(int side=0;side<2;side++)
                {
                    if(level==5 && !(col==3 || side==0 && col is 0 or 6))continue;
                    int y=side==0?320:-320;
                    string tag=level<5?Banks[2*level+side][col]:col==3?(side==0?"Капитанская рубка":"Штурманская"):"Экспресс";
                    int.TryParse(tag,out int id);
                    int lift=tag=="Лифт"?(x<0?0:1):-1;
                    int pod=tag=="Экспресс"?(x<0?0:1):-1;
                    string title=id>0?Station.Rooms[id]:lift>=0?"Лифт "+(lift+1):
                        pod>=0?(level==3?"Экспресс на мостик":"Экспресс на палубу 04")+(pod==0?" Л":" П"):tag;
                    string kind=id>0?ServiceTypes[id]:lift>=0?"lift":pod>=0?"pod":level==5 && x==0 && y>0?"flagship":level==5?"observer":
                        AuxTypes[(level*2+col+side*3)%AuxTypes.Length];
                    var bay=Add(level,x,y,title,kind,id,lift,pod);
                    Door(hall,bay,lift>=0?148:id>=9?86:116,title);
                    flank[side,col]=bay;
                }
            }
            if(level<5)
            {
                // A lateral crossover lets a runner bypass the main spine.
                var (side,col)=level switch {0=>(1,0),1=>(1,4),2=>(1,2),3=>(1,2),_=>(1,1)};
                var left=flank[side,col];
                var right=flank[side,col+1];
                if(left.Room!=0 || right.Room!=0)
                {
                    // The residential gallery is entered from the shared lounge only.
                    var gallery=Add(level,0,-620,"Галерея кают","observer",width:400,depth:200);
                    Door(flank[1,3],gallery,114,"Галерея кают");
                }
                else Door(left,right,100,"Поперечный переход");
            }
        }
        DockCell=Add(0,-3410,0,"Док · Рейс 17","dock",width:4020,depth:2300);
        Range=Add(1,2145,760,"Нулевой шлюз","arena",width:1490,depth:2220);
        Door(Cells.First(c=>c.Level==0 && c.X==-1200 && c.Y==0),DockCell,164,"Док · задания");
        Door(Cells.First(c=>c.Level==1 && c.X==1200 && c.Y==0),Range,164,"Шлюз 6 · оборона");
        Exits=Cells.Select(_=>new List<Gate>()).ToArray();
        foreach(var h in Doors){ Exits[h.A].Add(h); Exits[h.B].Add(h); }
        foreach(var c in Cells)Furnish(c);
        Obstacles=Cells.Select(c=>Props.Where(p=>p.Cell==c.Id && p.W>0).ToList()).ToArray();
    }

    // Keep an interaction pad on the walkable side of each dock terminal.
    public static Fixture DockTerminal(Port port)
    {
        if(port.Shape=="pad")return null;
        var position=ShipLayout.Cells[0].World(port.At);
        bool tall=port.Shape is "armory" or "wardrobe";
        int side=port.At.X>0?1:-1;
        return new(DockCell.Id,tall?"locker":"panel",(int)position.X,(int)position.Y+side*64,
            -side*90,tall?58:44,tall?31:27,tall?96:66);
    }

    static void Furnish(Cabin c)
    {
        if(c.Kind is "walk" or "bridge" or "lift" or "pod" or "arena")return;
        if(c==DockCell)
        {
            foreach(var t in Routes.DockPorts)
                if(DockTerminal(t) is Fixture fixture)Props.Add(fixture);
            for(int i=0;i<6;i++)
            foreach(int side in new[]{-1,1})
            {
                Props.Add(new(c.Id,"cargo",-1600-i*640,1080*side,90,68,76,54));
                Props.Add(new(c.Id,"engine",-1730-i*640,1096*side,0,74,74,132));
            }
            return;
        }
        int s=Math.Sign(c.Y);
        void Place(string model,int dx,int dy,int w,int d,int height,int turn=0)
        {
            Props.Add(new(c.Id,model,c.X+dx,c.Y+s*dy,turn-s*90,w,d,height));
        }
        if(c.Depth<300)return;
        if(c.Kind=="flagship")
        {
            Place("tactical",0,119,119,75,47);
            foreach(int x in new[]{-1,1})
            {
                Place("desk",x*134,116,82,41,62);
                Place("chair",x*134,47,37,43,51,180);
                Place("pillar",x*164,-112,41,41,105);
            }
            return;
        }
        if(c.Room>0)
        {
            int n=c.Room is 6 or 8?1:0;
            for(int i=-n;i<=n;i++)Place("panel",72*i,107,48,30,57);
        }
        for(int sign=-1;sign<=1;sign+=2)
        {
            if(Exits[c.Id].Any(g=>g.AcrossX && (g.X-c.X)*sign>0))continue;
            int x=sign*132;
            switch(c.Kind)
            {
                case "med":case "quarters":case "bunks":
                    Place(c.Kind=="med"?"bed":"bunk",x,-10,62,148,c.Kind=="med"?38:85);
                    Place("locker",x,145,66,34,101);break;
                case "engine":case "machines":
                    Place("turbine",x,46,74,74,132);
                    Place("battery",x,-102,50,54,76);break;
                case "stores":case "hangar":
                    Place("cargo",x,-62,68,76,54);
                    Place(c.Kind=="stores"?"shelf":"engine",x,99,82,108,116);break;
                case "academy":case "command":case "relay":case "instruments":
                    Place("desk",x,94,83,45,56);
                    Place("chair",x,29,39,39,52);
                    Place("pillar",x,-118,50,50,105);break;
                case "training":
                    Place("target",x,72,48,34,80);
                    Place("locker",x,-106,59,38,86);break;
                case "lounge":case "observer":
                    Place("chair",x,-58,39,39,52);
                    Place("desk",x,70,89,44,55);break;
                default:
                    Place("shelf",x,71,82,108,116);
                    Place("cargo",x,-102,68,76,54);break;
            }
        }
        if(c.Room==0 && Exits[c.Id].Count==1)Place("panel",0,108,48,30,57);
    }
}

// Combat and cargo activities use a local 2D coordinate frame turned 90 degrees on the ship.
public readonly record struct Berth(Point3 Floor,P Center)
{
    public Point3 World(P p)=>Floor+new Point3(Center.Y-p.Y,p.X-Center.X,0);
}
public static class ShipLayout
{
    public const int Gallery=14;
    public static readonly Berth[] Cells=Build();
    static Berth[] Build()
    {
        var cells=new Berth[15];
        cells[0]=new(new(-2730,0,0),default);
        cells[Deck.Room]=new(new(2145,0,300),new(5550,0));
        return cells;
    }
    public static bool Contains(int room,P p)=>room==0 ? Passage.Dock(Cells[0].World(p)+new Point3(0,0,1)) :
        room==Deck.Room && Deck.Free(p,Passage.Radius);
}
