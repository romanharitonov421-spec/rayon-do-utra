using System;
using Sandbox;
using Sandbox.UI;
using static Sandbox.Internal.GlobalGameNamespace;

namespace Rayon;

public sealed partial class Display
{
    internal Itinerary Chart;
    internal float Facing;
    Panel atlas,chartList,chartMarks,deckTabs;
    Label chartTitle,chartHint;
    Texture terrain;
    DeckPlot plot;
    float paintAt;
    int seenRevision=-1,seenDeck=-1,seenFlags=-1;
    bool visibleChart;
    internal void ReleaseChart(){terrain?.Dispose();terrain=null;}

    static void Chip(Panel row,string title,Action click,bool active=false)
    {
        var label=Text(row,title,"padding: 9px 13px; margin-right: 5px; font-size: 15px; border-radius: 4px; cursor: pointer; pointer-events: all;"+
            (active?"background-color: #67ebd6; color: #0c202a;":"background-color: #20394c; color: #c4dbe8;"));
        label.AddEventListener("onclick",click);
    }
    void StartChart()
    {
        atlas=Panel.AddChild<Panel>();
        atlas.Style.Set("position: absolute; width: 1020px; height: 696px; padding: 22px; background-color: #0c1c2b; border: 1px solid #456679; border-radius: 12px; pointer-events: all; flex-direction: column;");
        var top=atlas.AddChild<Panel>();
        Text(top,"VENATOR    /    НАВИГАЦИЯ","width: 350px; font-size: 21px; font-weight: 700; color: #80ebdd; padding-top: 6px;");
        Chip(top,"Где я",()=>{Chart.Center();Chart.Zoom=1;});
        Chip(top,"Обзор",()=>{Chart.Zoom=0;Chart.Revision++;});
        Chip(top,"−",()=>{Chart.Zoom=Math.Max(0,Chart.Zoom-1);Chart.Revision++;});
        Chip(top,"+",()=>{Chart.Zoom=Math.Min(2,Chart.Zoom+1);Chart.Revision++;});
        Chip(top,"Сбросить путь",()=>Chart.Select(null));
        Chip(top,"M   Закрыть",()=>Chart.Open=false);
        deckTabs=atlas.AddChild<Panel>();
        deckTabs.Style.Set("margin: 12px 0px;");
        var body=atlas.AddChild<Panel>();
        var canvas=body.AddChild<Panel>();
        canvas.Style.Set("width: 640px; height: 510px; overflow: hidden; flex-shrink: 0;");
        plot=new DeckPlot();
        terrain=Texture.Create(DeckPlot.Width,DeckPlot.Height,ImageFormat.RGBA8888).WithDynamicUsage().WithData(plot.Pixels).Finish();
        var image=canvas.AddChild<Image>();
        image.Texture=terrain;
        image.Style.Set("width: 640px; height: 510px;");
        chartMarks=canvas.AddChild<Panel>();
        chartMarks.Style.Set("position: absolute; width: 100%; height: 100%;");
        chartList=body.AddChild<Panel>();
        chartList.Style.Set("margin-left: 14px; width: 318px; height: 510px; flex-direction: column; overflow-y: scroll; pointer-events: all;");
        chartTitle=Text(atlas,"","margin-top: 10px; color: #ffd28b; font-size: 17px;");
        chartHint=Text(atlas,"","margin-top: 4px; color: #a4c5d5; font-size: 14px;");
    }
    void FillChart()
    {
        deckTabs.DeleteChildren(true);
        Text(deckTabs,"ПАЛУБЫ","padding: 8px; color: #8db4c5; font-size: 15px;");
        for(int i=0;i<Navigator.Names.Length;i++)
        {
            int level=i;
            Chip(deckTabs,Navigator.Names[i],()=>{Chart.ShowDeck(level);Chart.Zoom=0;},Chart.Deck==level);
        }
        chartList.DeleteChildren(true);
        foreach(bool task in new[]{true,false})
        {
            Text(chartList,task?"ЗАДАНИЯ":"ОТСЕКИ И ТРАНСПОРТ","color: #79e7dc; margin: 8px 0px; font-size: 14px; letter-spacing: 2px;");
            foreach(var g in Chart.Goals)
            {
                if(g.Task!=task)continue;
                bool allowed=Navigator.Allowed(Chart.Flags,g.Room);
                string tint=!allowed?"#ff939d":g==Chart.Target?"#ffc25a":"#dcecf2";
                var b=Text(chartList,Navigator.Names[Navigator.Level(g.At.Z)]+"   "+g.Name+(allowed?"":"  ×"),
                    $"font-size: 15px; color: {tint}; padding: 9px; margin-bottom: 3px; background-color: #182f41; cursor: pointer; pointer-events: all;");
                b.AddEventListener("onclick",()=>{Chart.Select(g.Key);Chart.Zoom=1;});
            }
        }
    }
    void PaintChart()
    {
        if(Chart==null)return;
        if(!Chart.Open || Menu!=null)
        {
            if(visibleChart)atlas.Style.Set("display: none;");
            visibleChart=false;return;
        }
        if(atlas==null)StartChart();
        bool changed=!visibleChart || seenRevision!=Chart.Revision || seenDeck!=Chart.Deck || seenFlags!=Chart.Flags;
        if(!changed && Time.Now<paintAt)return;
        if(changed)
        {
            seenRevision=Chart.Revision;seenDeck=Chart.Deck;seenFlags=Chart.Flags;
            visibleChart=true;atlas.Style.Set("display: flex;");
            FillChart();
        }
        paintAt=Time.Now+.2f;
        plot.Draw(Chart,Facing);
        terrain.Update(plot.Pixels,0,0,DeckPlot.Width,DeckPlot.Height);
        chartMarks.DeleteChildren(true);
        foreach(var g in Chart.Goals)
        {
            if(Navigator.Level(g.At.Z)!=Chart.Deck)continue;
            var p=plot.Pixel(g.At);
            if(p.X<0||p.X>640||p.Y<0||p.Y>510)continue;
            if(g.Task && g!=Chart.Target)
            {
                var point=chartMarks.AddChild<Panel>();
                point.Style.Set($"position: absolute; left: {(int)p.X-6}px; top: {(int)p.Y-6}px; width: 13px; height: 13px; cursor: pointer; pointer-events: all;");
                point.AddEventListener("onclick",()=>Chart.Select(g.Key));
                continue;
            }
            if(g.Room!=0 && Chart.Target?.Room==g.Room && g!=Chart.Target)continue;
            int x=(int)Math.Clamp(p.X+7,2,520),y=(int)Math.Clamp(p.Y-9,1,486);
            var mark=Text(chartMarks,g.Name,$"position: absolute; left: {x}px; top: {y}px; font-size: 13px; color: #e7fbff; background-color: #091626d9; padding: 3px; cursor: pointer; pointer-events: all;");
            mark.AddEventListener("onclick",()=>Chart.Select(g.Key));
        }
        chartTitle.Text=(Chart.Target?.Name??"Навигация")+"    /    "+Chart.Hint();
        chartHint.Text="Вы • "+Navigator.Floor(Chart.Feet.Z)+"     Белый — вы     Бирюзовый — отсек     Жёлтый — задача и путь     Сиреневый — лифт     Красный — нет доступа";
    }
}
