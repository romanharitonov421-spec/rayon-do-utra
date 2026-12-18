using System;
using System.Linq;

namespace Rayon;

public sealed partial class Terminal
{
    public bool FieldArmor {get;init;}
    internal bool ReviewOnly {get;init;}
    internal bool Studio {get;init;}
    int category,trial;
    string orderKey;
    DressOrder original;
    DressCode draft;
    void Rotate()
    {
        Button("Повернуть на 90°",_=>{angle=(angle+90)%360;return "@"+Section;});
    }
    void Mirror()
    {
        var s=p.Record;
        Page.Preview=game.UniformFor(s);
        Page.Angle=angle;
        if(ReviewOnly)Line((Studio?"Студия":"Venator")+"   •   F1 устав   F3 профессия   F4 часть\nR звание   K отделка   J награды   Home сброс"+(Studio?"":"   V площадка"));
        Line($"{Rules.Ranks[s.Rank()]}   /   {Rules.Jobs[s.Job]}   /   {Formation.Get(s.Formation).Name}");
    }
    void Fitting()
    {
        Page.Title="Примерочная   /   Феникс";
        Mirror();
        if(!FieldArmor)Line("C   /   Модели Workshop или форма «Феникса» с наградами");
        var order=game.Data.Order(p.Record.Formation);
        var look=Page.Preview.Look;
        if(order.Code!=default)Line($"Устав №{order.Revision} • личный комплект сохранён");
        if(Page.Preview.Stripe>=0)Line("Знак отряда • "+game.SquadOf(p.Id).Emblem());
        Go("Знаки службы, награды и поддержка","decorations");
        for(int i=0;i<Outfit.Groups.Length;i++)
        {
            string label=Outfit.Groups[i]+"   /   "+Outfit.Parts[i][look.Value(i)];
            if(order.Code.Pins(i))Line(label+"   •   по уставу");
            else Act(label+"   ›","look",i,look.Cycle(i,1));
        }
        Rotate();
        Go("Устав моего подразделения","myorder");
        if(ReviewOnly){Go("Учебный штаб","orders");return;}
        Go("Арсенал","armory");
        if(p.Body==null)Go("Личное дело","profile");
    }
    void Collection()
    {
        Page.Title="Знаки службы";
        Mirror();
        Line("Выберите раздел для примерки. Защиту и скорость задаёт комплект брони.");
        var gear=Page.Preview.Decor;
        foreach(int i in Enumerable.Range(0,Decorations.Titles.Length))
        {
            int value=gear.Value(i);
            string item=i==1&&value==0?Decorations.JobGear[p.Job]:Decorations.Parts[i][value];
            Button(Decorations.Titles[i]+"   /   "+item,_=>{
                category=i;
                trial=value;
                return "@tryon";
            });
        }
        Rotate();
        Go("Назад в примерочную","outfit");
    }
    void TryOn()
    {
        var s=p.Record;
        int slot=category,n=trial;
        var parts=Decorations.Parts[slot];
        Page.Title=Decorations.Titles[slot]+"   /   "+parts[n];
        Mirror();
        var actual=Page.Preview.Decor;
        var code=game.Data.Order(s.Formation).Code;
        string why=game.DecorationLock(s,slot,n,code);
        // Previews go to this connection only. They never touch the shared actor.
        Page.Preview=Page.Preview with {Decor=actual.Change(slot,n)};
        Line(Decorations.Detail(s,slot,n));
        if(slot==4)Line("Поддержка проекта • после подтверждения владельцем сервера, на весь аккаунт. Без бонусов.");
        if(why.Length!=0)Line("Только примерка • "+why);
        else if(n==s.Decor.Value(slot))Line("Надето");
        else Act(n==0?"Вернуть штатный вариант":"Надеть   /   "+parts[n],"decor",slot,n);
        foreach(int i in Enumerable.Range(0,parts.Length))
        {
            bool locked=game.DecorationLock(s,slot,i,code).Length>0;
            string state=locked?"   •   закрыто":i==actual.Value(slot)?"   •   надето":"";
            Button((i==n?"›   ":"")+parts[i]+state,_=>{trial=i;return "@tryon";});
        }
        Rotate();
        Go("Все знаки службы","decorations");
    }
    void OwnOrder()
    {
        var s=p.Record;
        var unit=Formation.Get(s.Formation);
        var order=game.Data.Order(unit.Key);
        Page.Title="Устав   /   "+unit.Name;
        Line(order.Code==default?"Свободная форма":$"Редакция {order.Revision} • личные настройки вернутся при отмене ограничений");
        for(int i=0;i<DressCode.Rows;i++)Line(DressCode.Label(i)+"   /   "+order.Code.Choice(i));
        Go("Примерочная","outfit");
        if(game.Officer(p)&&p.Body==null)Go("Уставы подразделений","orders");
    }
    void Orders()
    {
        Page.Title="Устав формы";
        Line("Выберите подразделение. Форма меняется сразу у всех бойцов части после подтверждения.");
        foreach(var unit in Formation.Catalog)
        {
            var order=game.Data.Order(unit.Key);
            Button(unit.Name+(order.Code==default?"   /   свободно":"   /   редакция "+order.Revision),_=>{
                orderKey=unit.Key;
                return LoadDraft();
            });
        }
        if(ReviewOnly){Go("Примерочная","outfit");return;}
        Go("Журнал изменений","rolelog");
        Go("Командование","officer");
    }
    string LoadDraft()
    {
        original=game.Data.Order(orderKey);
        draft=original.Code;
        return "@orderedit";
    }
    void OrderEditor()
    {
        Page.Title="Устав   /   "+Formation.Get(orderKey).Name;
        bool stale=game.Data.Order(orderKey)!=original;
        Line(stale?"Устав изменился. Загрузите действующий вариант.":"Черновик • нажмите на строку для смены правила.");
        if(!stale)Go("Предпросмотр устава","orderpreview");
        if(!stale && draft!=original.Code)
        {
            var change=draft;
            var key=orderKey;
            long revision=original.Revision;
            Button("Опубликовать для подразделения",_=>{
                string title=change==default?"Снять ограничения":"Ввести устав";
                Confirm(title+" • "+Formation.Get(key).Name+"?\n"+string.Join("\n",Enumerable.Range(0,DressCode.Rows)
                    .Where(i=>change.Choice(i)!=original.Code.Choice(i)).Select(i=>DressCode.Label(i)+"   /   "+change.Choice(i))),
                    ()=>{
                        p.Tell(game.PublishOrder(p,key,revision,change));
                        return "@orders";
                    });
                return null;
            });
        }
        if(!stale)
        {
            foreach(int i in Enumerable.Range(0,DressCode.Rows))
            {
                string marker=draft.Choice(i)==original.Code.Choice(i)?"":"   •";
                Button(DressCode.Label(i)+"   /   "+draft.Choice(i)+marker,_=>{
                    draft=draft.Cycle(i);
                    return "@orderedit";
                });
            }
            Button("Снять все ограничения в черновике",_=>{draft=default;return "@orderedit";});
        }
        Button("Загрузить действующий вариант",_=>LoadDraft());
        Go("Подразделения   /   Без публикации","orders");
    }
    void OrderPreview()
    {
        var unit=Formation.Get(orderKey);
        Page.Title="Черновик   /   "+unit.Name;
        Page.Preview=game.DressFor(p.Record,draft) with {Division=Formation.Index(orderKey)};
        Page.Angle=angle;
        Line("На вашем бойце показаны знаки выбранной части. Изменения ещё не опубликованы.");
        for(int i=0;i<DressCode.Rows;i++)
            if(draft.Choice(i)!=original.Code.Choice(i))
                Line(DressCode.Label(i)+"   /   "+draft.Choice(i));
        Rotate();
        Go("Назад к уставу","orderedit");
    }
    public void RefreshUniform()
    {
        if(Page!=null && Section is "outfit" or "decorations" or "tryon" or "myorder" or "shop")
            Show(Section);
    }
}
