using System;
using System.Collections.Generic;
using System.Linq;

namespace Rayon;

public sealed partial class Rules
{
    public int Shift => (int)(Data.ShiftTime/600)%3;
    public static readonly string[] Shifts=["Рассвет","Дневная смена","Ночная смена"];
    public string Alert => Blackout?"Авария питания":Data.Stock.Contains(0)?"Требуется поставка":Data.Lines.Min()<0?"Техническая тревога":"Штатный режим";
    public void Tick(float dt,long utc)
    {
        Utc=utc;
        if(!Crew.Any())return;
        dt=Math.Clamp(dt,0,0.1f);
        int shift=Shift;
        Now+=dt;Data.ShiftTime+=dt;
        if(shift!=Shift)Announce(Shifts[Shift]+" • "+Alert);
        Requests.RemoveAll(r=>r.Until<=Now);
        foreach(var p in Crew)
        {
            if(p.Test!=null && Now>=p.Test.End){p.Test=null;p.Tell("Время экзамена вышло");}
            if(Now-p.InputAt>.45){p.Held=false;p.Forward=p.Strafe=0;}
            Pay(p,dt);Walk(p,dt);
        }
        DutyTick(dt);FlightTick(dt);FieldTick(dt);
    }
    public void InputState(Player p,float f,float r,float yaw,bool sprint,bool held)
    {
        if(!float.IsFinite(f)||!float.IsFinite(r)||!float.IsFinite(yaw))return;
        p.Forward=Math.Clamp(f,-1,1);p.Strafe=Math.Clamp(r,-1,1);p.Yaw=yaw%360;
        p.Sprint=sprint;p.Held=held;p.InputAt=Now;
        if(f!=0 || r!=0 || held)p.Active=Now+60;
    }
    public IEnumerable<Port> Outdoor()
    {
        foreach(var t in DutyPorts())yield return t;
        foreach(var t in FlightPorts())yield return t;
        foreach(var t in FieldPorts())yield return t;
    }
    public static bool Visible(int room,P pos,Port t)
    {
        if(room==0)
        {
            if(t.Key=="door") return Station.Inside(pos);
            return t.Key is not ("panel" or "exit") && !Station.Inside(pos);
        }
        return t.Key is "exit" or "panel" && Math.Abs(t.At.X-Station.X(room))<(room<9?180:89) && Math.Sign(t.At.Y)==Station.Side(room);
    }
    public static Port Nearest(P pos,float yaw,int room,IEnumerable<Port> ports)
    {
        var f=P.Heading(yaw);
        Port best=null;float max=-100;
        foreach(var t in ports)
        {
            if(t.Key is "base" or "ship" or "helper" or "freight" or "miro" or "clinic" or "bay" || !Visible(room,pos,t))continue;
            var d=t.At-pos;float dist=d.Length();
            if(dist>132)continue;
            var unit=d.Unit();float dot=unit.X*f.X+unit.Y*f.Y;
            if(dot<.68f && dist>28)continue;
            float score=dist<28?2:dot-dist*.001f;
            if(score>max){best=t;max=score;}
        }
        return best;
    }
    public string Use(Player p,bool alt)
    {
        if(p.Id==0)return "Откройте F2 для регистрации";
        if(p.Tool==5){Release(Field.Posts[4]);return "Пульт свободен";}
        var t=Nearest(p.Pos,p.Yaw,p.Room,Station.Ports.Concat(Outdoor()));
        if(t==null)return "Подойдите ближе и посмотрите на объект";
        switch(t.Key)
        {
            case "door":
                if(!Access(p,t.Id)||Carrying(p)||p.Tool>0)return "Нет допуска, каюта занята или руки заняты";
                Enter(p,t.Id);return Station.Rooms[t.Id];
            case "exit":Exit(p);return "Галерея";
            case "panel":return PanelUse(p,t.Id,alt);
            case "store":return Issue(p);
            case "post":case "desk":case "antenna":return FieldAction(p,t,alt);
            case "node":case "collect":case "deposit":case "jam":case "reboot":case "beacon":return UseDuty(p,t);
            default:return UseFlight(p,t,alt);
        }
    }

    public string Act(Player p,string verb,int a=0,int b=0,int c=0,string value="",long revision=0)
    {
        if(!Online.TryGetValue(p.Account,out var who)||who!=p||value==null||value.Length>80)return "";
        if(verb=="register")return Register(p,value.Trim(),a);
        if(p.Id==0)return "Сначала зарегистрируйтесь";
        p.Active=Now+60;
        switch(verb)
        {
            case "use":return Use(p,a==1);
            case "drop":Drop(p);return "Груз или инструмент отпущен";
            case "job":case "study":case "answer":case "cancel":return Academy(p,verb,a,b);
            case "ask":case "approve":case "reject":case "withdraw":return Supply(p,verb,a);
            case "appoint":case "promote":case "defer":return Personnel(p,verb,a,b);
            case "create":case "join":case "leave":return Platoon(p,verb,value,a);
            case "send":case "bonus":case "wear":case "buy":return Money(p,verb,a,b,c,revision);
            default:return "Неизвестное действие";
        }
    }
}
