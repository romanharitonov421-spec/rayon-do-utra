using Rayon;

// All unlock and equipment decisions are made by Rules, just as on the host.
// A trial is drawn on the pedestal only, until Enter is accepted.
sealed class Fitting(Rules game,Player player)
{
    public int Row=1;
    public bool Service;
    public int Trial;
    public string Message="";
    Soldier Soldier=>player.Record;
    public void Focus(int row)
    {
        Row=(row+5)%5;
        Trial=game.UniformFor(Soldier).Decor.Value(Row);
        Message="";
    }
    public void Switch()
    {
        Service=!Service;
        Focus(0);
    }
    public void Cycle(int step)
    {
        if(Service)
        {
            int n=Decorations.Parts[Row].Length;
            Trial=(Trial+step+n)%n;
            Message="";
        }
        else Message=game.Act(player,"look",Row,Soldier.Look.Cycle(Row,step));
    }
    public void Equip()
    {
        if(Service)Message=game.Act(player,"decor",Row,Trial);
    }
    public Uniform Preview()
    {
        var gear=game.UniformFor(Soldier);
        return Service?gear with {Decor=gear.Decor.Change(Row,Trial)}:gear;
    }
    public void Control(Desktop input)
    {
        if(input.Press(43))Switch();
        if(input.Press(82))Focus(Row-1);
        if(input.Press(81))Focus(Row+1);
        if(input.Press(79))Cycle(1);
        if(input.Press(80))Cycle(-1);
        if(input.Press(40))Equip();
    }
}

sealed partial class Overlay
{
    static int Hex(string color)=>Convert.ToInt32(color.Substring(1),16);

    public void Fitting(Rules game,Player p,Fitting fitting,Uniform gear)
    {
        cairo_surface_mark_dirty(surface);
        var s=p.Record;
        var unit=Formation.Catalog[gear.Division];
        var order=game.Data.Order(unit.Key);
        bool service=fitting.Service;
        int row=fitting.Row;
        int accent=Hex(unit.Color);
        int paint=Hex(Outfit.Colors[gear.Look.Paint]);
        Rect(0,0,490,576,Dark,.99);
        Rect(30,26,34,4,accent);
        Text(30,54,"88-Й КОРПУС    /    "+unit.Name.ToUpperInvariant(),accent,13,true);
        Text(30,94,service?"Знаки службы":"Примерочная",Light,29,true);
        Text(30,122,s.Tag()+"   /   "+Rules.Ranks[gear.Rank]+"   /   "+Rules.Jobs[gear.Job],Gray,14);
        Text(31,157,"01   Комплект",service?Gray:Teal,14,true);
        Text(223,157,"02   Знаки и отделка",service?Teal:Gray,14,true);
        Rect(30,166,427,1,0x324760);
        Rect(service?223:30,165,service?173:120,3,Teal);
        for(int i=0;i<5;i++)
        {
            int y=179+i*45;
            bool pinned=service?order.Code.Restricts(i):order.Code.Pins(i);
            string value=service?Decorations.Parts[i][gear.Decor.Value(i)]:Outfit.Parts[i][gear.Look.Value(i)];
            if(service&&i==1&&gear.Decor.Kit==0)value=Decorations.JobGear[gear.Job];
            Rect(30,y,427,40,row==i?0x204461:0x12263a);
            if(row==i)Rect(30,y,4,40,Teal);
            Text(44,y+26,service?Decorations.Titles[i]:Outfit.Groups[i],Gray,14);
            Text(202,y+26,value,Light,15,true);
            if(pinned)Text(403,y+25,"Устав",Orange,12,true);
            else if(row==i)Text(414,y+26,"‹  ›",Teal,18,true);
        }
        if(service)
        {
            int trial=fitting.Trial;
            string reason=game.DecorationLock(s,row,trial,order.Code);
            string detail=Decorations.Detail(s,row,trial);
            bool on=game.UniformFor(s).Decor.Value(row)==trial;
            Text(30,428,detail,Teal,14,true);
            string state=reason.Length!=0?"Примерка   /   "+reason:on?"Надето":"Enter   /   Надеть";
            Text(30,453,state,reason.Length!=0?Orange:Light,14,true);
        }
        else
        {
            for(int i=0;i<5;i++)
            {
                int x=33+i*32;
                if(i==gear.Look.Paint)Rect(x-3,416,28,17,Light);
                Rect(x,419,22,11,Hex(Outfit.Colors[i]));
            }
            Text(219,430,order.Code==default?"Свободная форма":"Устав №"+order.Revision,Gray,14,true);
            Text(30,457,fitting.Message.Length==0?"Цвет брони не влияет на защиту":fitting.Message,Light,14);
        }
        Rect(30,478,427,1,0x324760);
        Text(30,505,"↑ ↓   Раздел      ← →   Деталь      A / D   Поворот",Gray,14);
        Text(30,540,"Tab   Сменить вкладку       C   В тир",Teal,15,true);
        Rect(805,24,195,37,Dark,.86);
        Rect(805,24,4,37,paint);
        Text(821,48,"ТИР    /    0.9.2    /    "+(service?"02":"01"),Light,13,true);
        cairo_surface_flush(surface);
    }
}
