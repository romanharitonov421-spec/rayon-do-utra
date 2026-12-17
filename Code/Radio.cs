using System;
using System.Collections.Generic;
using System.Linq;

namespace Rayon;

public sealed class Channel
{
    public int Id,Owner,Frequency,Unit;
    public double Expires;
    public string Label=>$"{Frequency/100:00}.{Frequency%100:00}"+(Unit>0?"   /   отряд":"   /   общий");
}

public sealed partial class Rules
{
    // One transmit slot and two passive receivers. Short messages go only through
    // the existing per-connection reply path. Neither the archive nor Frame carries text.
    public const int RadioLifetime=7200;
    public readonly List<Channel> Channels=new();
    int nextChannel;
    double sweepAt;
    public static bool Frequency(string input,out int value)
    {
        value=0;
        var parts=input.Trim().Replace(',','.').Split('.');
        if(parts.Length>2||parts[0].Length is 0 or >3 || parts.Length==2&&parts[1].Length is 0 or >2 ||
            !parts.All(x=>x.All(char.IsAsciiDigit)))return false;
        int decimals=parts.Length==2?int.Parse(parts[1].PadRight(2,'0')):0;
        value=int.Parse(parts[0])*100+decimals;
        return value<=10000;
    }
    public bool CanListen(Player p,Channel c)=>c!=null && c.Expires>Now && p.Id>0 &&
        (c.Unit==0||SquadOf(p.Id)?.Id==c.Unit);
    void RemoveRadio(Channel c)
    {
        foreach(var p in Crew)
            for(int i=0;i<3;i++)if(p.Radios[i]==c.Id)p.Radios[i]=0;
        Channels.Remove(c);
    }
    void SweepRadios()
    {
        if(Now<sweepAt)return;
        sweepAt=Now+1;
        for(int i=Channels.Count-1;i>=0;i--)
        {
            var c=Channels[i];
            if(c.Expires<=Now||c.Unit>0 && SquadOf(c.Owner)?.Id!=c.Unit)RemoveRadio(c);
        }
    }
    string Radio(Player p,string op,int id,int slot,string text)
    {
        if(op=="unslot")
        {
            if(slot is <0 or >2)return "Неверный приёмник";
            p.Radios[slot]=0;
            return "Приёмник отключён";
        }
        if(op=="channel")
        {
            if(!Frequency(text,out int frequency))return "Диапазон от 0.00 до 100.00";
            var team=SquadOf(p.Id);
            if(slot==1 && !(team?.Level>0))return "Закрытый эфир доступен зарегистрированным отрядам";
            if(Channels.Any(x=>x.Frequency==frequency && x.Expires>Now))return "Частота занята";
            if(Channels.Count>=64||Channels.Count(x=>x.Owner==p.Id)>=3)return "Достигнут лимит каналов";
            var added=new Channel{Id=++nextChannel,Owner=p.Id,Unit=slot==1?team.Id:0,
                Frequency=frequency,Expires=Now+RadioLifetime};
            Channels.Add(added);p.Radios[0]=added.Id;
            return "В эфире • "+added.Label;
        }
        if(op=="transmit")id=p.Radios[0];
        var c=Channels.Find(x=>x.Id==id);
        if(!CanListen(p,c))return "Частота недоступна";
        if(op=="removechannel")
        {
            if(c.Owner!=p.Id&&!Officer(p))return "Только владелец или командование";
            RemoveRadio(c);
            return "Канал закрыт";
        }
        if(op=="tune")
        {
            if(slot is <0 or >2)return "Неверный приёмник";
            for(int i=0;i<3;i++)if(p.Radios[i]==id)p.Radios[i]=0;
            p.Radios[slot]=id;
            return "Настроено • "+c.Label;
        }
        if(op!="transmit"||p.NextRadio>Now)return "Подождите перед передачей";
        text=text.Trim();
        if(text.Length==0 || text.Any(x=>char.IsControl(x)||x is '<' or '>'))return "Проверьте текст сообщения";
        string call=$"{c.Frequency/100:00}.{c.Frequency%100:00}  •  {p.Tag}  /  {text}";
        int heard=0;
        foreach(var recipient in Crew)
        {
            if(recipient==p || !recipient.Radios.Contains(c.Id) || !CanListen(recipient,c))continue;
            recipient.Listen(call);
            heard++;
        }
        p.Listen(call);
        p.NextRadio=Now+1.5;
        return "Передача • слушателей "+heard;
    }
}

public sealed partial class Terminal
{
    static readonly string[] Dial=["Передача","Приём I","Приём II"];
    void RadioMenu()
    {
        Page.Title="Комлинк   /   Эфир";
        Page.Input="Сообщение или частота 0.00–100.00";
        for(int i=0;i<3;i++)
        {
            var c=game.Channels.Find(x=>x.Id==p.Radios[i]);
            Line(Dial[i]+"   /   "+(game.CanListen(p,c)?c.Label:"выкл."));
        }
        foreach(var call in p.Messages)Line(call);
        if(p.Radios[0]!=0)Act("Передать текст","transmit");
        Go("Настроить приёмники","frequencies");
        Act("Открыть общую частоту","channel");
        if(game.SquadOf(p.Id)?.Level>0)Act("Открыть частоту для своего отряда","channel",0,1);
        Line("Текст до 80 символов. Канал работает два часа игровой смены. Y открывает рацию.");
        Go("Обновить","radio");
    }
    void Frequencies()
    {
        Page.Title="Комлинк   /   Каналы";
        Go("Вернуться в эфир","radio");
        foreach(int slot in Enumerable.Range(0,3))
            if(p.Radios[slot]!=0)Act("Отключить   /   "+Dial[slot],"unslot",0,slot);
        foreach(var c in game.Channels.Where(c=>game.CanListen(p,c)).OrderBy(c=>c.Frequency))
        {
            Button(c.Label+"   /   "+Math.Ceiling((c.Expires-game.Now)/60)+" мин",_=>{
                Close();
                Page=new(){Title=c.Label,Token=++serial,Info="Выберите приёмник"};
                for(int i=0;i<3;i++)Act(Dial[i],"tune",c.Id,i);
                if(c.Owner==p.Id || game.Officer(p))Button("Закрыть канал",_=>{
                    Confirm("Закрыть канал "+c.Label+"?",()=>game.Act(p,"removechannel",c.Id));
                    return null;
                });
                Go("Назад","frequencies");
                return null;
            });
        }
    }
}
