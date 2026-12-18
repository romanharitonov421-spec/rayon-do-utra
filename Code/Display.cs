using System;
using Sandbox;
using Sandbox.UI;

namespace Rayon;

public sealed partial class Display : PanelComponent
{
    internal Action<string,int,int,string> Send;
    internal string Toast="",Hint="",Status="",Events="",Guide="",PreviewSource="";
    internal bool HideCross;
    internal Screen Menu;
    Screen shown;
    Label cross,status,events,guide,hint,toast,previewSource;
    Panel sheet,radar,dot;
    internal P? Ship;
    const string Type="font-family: Roboto; font-size: 18px; color: #edf6ff; flex-shrink: 0;";
    static Label Text(Panel parent,string text,string css)
    {
        var l=parent.AddChild<Label>();l.Text=text;l.Style.Set(Type+css);return l;
    }
    static void Button(Panel parent,string label,Action action)
    {
        var button=Text(parent,label,"background-color: #172f40; border-left: 2px solid #3c6677; margin-top: 6px; padding: 12px 18px; cursor: pointer; pointer-events: all; border-radius: 5px;");
        button.AddEventListener("onclick",action);
        button.AddEventListener("onmouseover",()=>button.Style.Set("background-color: #326072;"));
        button.AddEventListener("onmouseout",()=>button.Style.Set("background-color: #172f40;"));
    }
    protected override void OnUpdate()
    {
        if(Panel==null)return;
        if(status==null)
        {
            GarrisonHost.TraceStage("hud.created");
            Panel.Style.Set("position: absolute; width: 100%; height: 100%; align-items: center; justify-content: center; pointer-events: none;");
            const string tile="position: absolute; padding: 12px 18px; background-color: #101c2beb; border-radius: 6px; white-space: pre;";
            status=Text(Panel,"",tile+"top: 3%; left: 2%; color: #7ef3e4; font-weight: 700;");
            events=Text(Panel,"",tile+"top: 10%; left: 2%;");
            guide=Text(Panel,"",tile+"top: 3%; right: 2%; color: #ffd397;");
            hint=Text(Panel,"",tile+"bottom: 4%;");
            previewSource=Text(Panel,"",tile+"right: 3%; bottom: 4%; color: #7ef3e4; font-weight: 700;");
            cross=Text(Panel,"+","font-size: 22px;");
            toast=Text(Panel,"","position: absolute; bottom: 12%; color: #ffcb8c; font-size: 22px; font-weight: 700;");
            radar=Panel.AddChild<Panel>();
            radar.Style.Set("position: absolute; bottom: 20%; width: 300px; height: 230px; background-color: #0a172bef; border: 2px solid #7be4ea;");
            var pad=radar.AddChild<Panel>();
            pad.Style.Set("position: absolute; left: 204px; top: 61px; width: 30px; height: 30px; border-radius: 15px; background-color: #57dbc4;");
            dot=radar.AddChild<Panel>();
            dot.Style.Set("position: absolute; width: 12px; height: 12px; border-radius: 6px; background-color: #ff944a;");
            StartBattleHud();
            sheet=Panel.AddChild<Panel>();
            sheet.Style.Set("position: absolute; width: 660px; max-height: 72%; flex-direction: column; background-color: #091924fa; padding: 26px; border-top: 3px solid #76efdd; overflow-y: scroll; pointer-events: all; border-radius: 12px; display: none;");
        }
        bool preview=Menu?.Preview!=null;
        string mode=preview?"display: none;":"display: flex;";
        previewSource.Style.Set(preview&&PreviewSource.Length>0?"display: flex;":"display: none;");
        previewSource.Text=PreviewSource;
        cross.Style.Set(HideCross?"display: none;":mode);status.Style.Set(mode);events.Style.Set(mode);guide.Style.Set(mode);hint.Style.Set(mode);
        status.Text="1.0 RC1    /    "+Status;events.Text=Events;guide.Text=Guide;hint.Text=Hint;toast.Text=Toast;
        radar.Style.Set(Ship==null?"display: none;":"display: flex;");
        if(Ship is P ship)
        {
            int x=(int)(144+ship.X*.215f),y=(int)(109-(ship.Y-2020)*.215f);
            dot.Style.Set($"left: {x}px; top: {y}px;");
        }
        PaintBattleHud();
        PaintChart();
        if(Menu==shown)return;
        shown=Menu;
        sheet.DeleteChildren(true);
        sheet.Style.Set(Menu==null?"display: none;":"display: flex;");
        if(Menu==null)return;
        sheet.Style.Set(preview?"left: 3%; width: 43%; max-height: 92%;":"left: auto; width: 660px; max-height: 72%;");
        var page=Menu;
        if(shown.Token==1)GarrisonHost.TraceStage("menu.opened");
        Text(sheet,"ФЕНИКС     •     88-Й КОРПУС","font-size: 14px; letter-spacing: 2px; color: #77ebe4;");
        Text(sheet,page.Title,"font-size: 28px; font-weight: 700; margin: 10px 0px;");
        Text(sheet,page.Info,"white-space: pre-wrap; color: #c2d2e6; margin-bottom: 12px;");
        TextEntry entry=null;
        if(!string.IsNullOrEmpty(page.Input))
        {
            entry=sheet.AddChild<TextEntry>();entry.Placeholder=page.Input;
            entry.Style.Set(Type+"pointer-events: all; height: 52px; padding: 12px; background-color: #314b62; border: 1px solid #7ce1e2;");
        }
        for(int i=0;i<page.Actions.Count;i++)
        {
            int index=i;
            Button(sheet,page.Actions[i],()=>Send("click",page.Token,index,entry?.Text??""));
        }
        Button(sheet,"TAB    /    Вернуться",()=>Send("close",0,0,""));
    }
}
