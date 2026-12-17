using Sandbox.UI;

namespace Rayon;

public sealed partial class Display
{
    Panel scanner;
    Label bearing;
    readonly Panel[] blips=new Panel[Scanner.Limit];
    void CreateScanner()
    {
        scanner=combat.AddChild<Panel>();
        scanner.Style.Set("position: absolute; top: 11%; right: 2%; width: 184px; height: 208px; background-color: #091829e6; border-radius: 6px;");
        var disk=scanner.AddChild<Panel>();
        disk.Style.Set("position: absolute; left: 10px; top: 10px; width: 164px; height: 164px; border-radius: 82px; border: 1px solid #477783;");
        Text(scanner,"▲","position: absolute; left: 85px; top: 81px; font-size: 15px; color: #ebfdff;");
        bearing=Text(scanner,"","position: absolute; left: 16px; top: 178px; font-size: 15px; color: #7ef3e4;");
    }
    internal void UpdateScanner(Scanner map)
    {
        if(scanner==null)return;
        bearing.Text=map.Bearing;
        for(int i=0;i<blips.Length;i++)
        {
            if(i>=map.Blips.Count)
            {
                if(blips[i]==null)break;
                blips[i].Style.Set("display: none;");
                continue;
            }
            var b=map.Blips[i];
            var mark=blips[i]??=scanner.AddChild<Panel>();
            string color=b.Friendly?"#68daff":"#ff9348";
            int x=(int)(89+79*b.X),y=(int)(89+79*b.Y);
            mark.Style.Set($"display: flex; position: absolute; left: {x}px; top: {y}px; width: 7px; height: {(b.Elevated?11:7)}px; border-radius: 2px; background-color: {color};");
        }
    }
}
