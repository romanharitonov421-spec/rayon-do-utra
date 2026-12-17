using System;
using System.Collections.Generic;
using System.Linq;

namespace Rayon;

public sealed class Screen
{
    public string Title {get;set;}
    public string Info {get;set;}
    public string Input {get;set;}
    public int Token {get;set;}
    public List<string> Actions {get;set;}=new();
}

public sealed class Terminal
{
    readonly Rules game;
    readonly Player p;
    readonly List<Func<string,string>> buttons=new();
    public Screen Page {get;private set;}
    int serial;
    public string Section {get;private set;}
    public Terminal(Rules rules,Player user){game=rules;p=user;}
    public void Close(){Page=null; buttons.Clear();}
    public void Show(string key)
    {
        Close();
        var s=p.Record;
        if(s==null)key="register";
        else if(p.Test!=null)key="academy";
        else if(p.Body!=null && key!="kit")key="armory";
        Section=key;
        Page=new(){Token=++serial,Title=p.Tag,Info=""};
        void Line(string line)=>Page.Info+=line+"\n";
        void Button(string title,Func<string,string> action){Page.Actions.Add(title);buttons.Add(action);}
        void Go(string name,string tab)=>Button(name,_=>"@"+tab);
        long revision=s?.LedgerVersion??0;
        void Act(string name,string verb,int a=0,int b=0,int c=0)=>Button(name,v=>game.Act(p,verb,a,b,c,v,revision));
        void Confirm(string question,Func<string> apply)
        {
            Close();Page=new(){Title="Подтверждение",Info=question,Token=++serial};
            Button("Подтвердить",_=>apply());Go("Назад",Section);
        }
        var data=game.Data;
        bool officer=game.Officer(p);
        switch(key)
        {
            case "armory":
                var battle=game.Battle;
                Page.Title="Нулевой шлюз   /   Арсенал";
                Line(Armory.Describe(s.Primary));
                Line(Armory.DescribeRig(s.Rig));
                Line("1 основное   2 Искра   3 Кромка   R батарея   Ctrl присесть");
                Line("ЛКМ огонь или удар   ПКМ прицел или отражение   Q импульс");
                Line("Удерживайте E у станции, реактора или раненого союзника.");
                Line("Защитите реактор от трёх волн. B открывает это меню.");
                Line("Блок стоит 7 щита. В тире есть подвижная мишень.");
                if(data.Lines[0]<0 || data.Stock[0]==0)Line("Проверьте питание перед высадкой.");
                if(battle!=null)Line($"{battle.Status}   •   на палубе {battle.Team.Count} / {Defense.Limit}");
                if(p.Body==null && battle?.Running!=true)Act("Войти в общий тир","drill");
                if(game.Now<game.RaidAt)Line($"Новая оборона через {Math.Ceiling(game.RaidAt-game.Now)} с");
                else if(battle==null || battle.Stage==Phase.Practice)Act("Начать оборону для всей палубы","defend");
                else if(p.Body==null&&battle.Running&&battle.Wave<3)Act("Вступить в текущий бой","defend");
                if(game.Editable(p))Go("Выбрать оружие и броню","kit");
                if(p.Body!=null)
                {
                    if(battle.Running)
                        Button("Покинуть бой",_=>{
                            Confirm("Выйти без награды? До конца атаки вернуться нельзя.",()=>game.Act(p,"extract"));return null;
                        });
                    else Act("Вернуться на базу","extract");
                }
                Line($"Побед   {s.Defenses}");
                if(s.LastDefense.Length>0)Line(s.LastDefense);
                break;
            case "kit":
                Page.Title="Снаряжение   /   "+Armory.Weapons[s.Primary].Name+" + "+Armory.Rigs[s.Rig].Name;
                Line("Бесплатная выдача. В бою комплект заблокирован.");
                foreach(int i in Enumerable.Range(0,3))Act((s.Primary==i?"✓   ":"")+Armory.Describe(i),"primary",i);
                foreach(int i in Enumerable.Range(0,3))Act((s.Rig==i?"✓   ":"")+Armory.DescribeRig(i),"rig",i);
                Go("К высадке","armory");break;
            case "register":
                Page.Title="01   /   Заступить на смену";
                Line("Введите позывной и выберите внешность. 3–18 букв или цифр.");
                Page.Input="Позывной";
                foreach(int i in Enumerable.Range(1,4))Act("Профиль  0"+i,"register",i);
                break;
            case "unit":
                Page.Title="Взвод   /   "+p.Unit;
                foreach(var q in game.Crew)Line($"{q.Unit}   {(q.Leader?"★":"")} {q.Tag}   {Rules.Ranks[q.Record.Rank()]}   {Rules.Jobs[q.Job]}");
                Page.Input="Код взвода · до 10 латинских букв или цифр";
                Act("Создать · мобильный","create",1);Act("Создать · грузовой","create",2);
                Act("Вступить по коду","join");Act("Вернуться в основной","leave");
                if(officer)Go("Командование","officer");
                break;
            case "officer" when officer:
                Page.Title="Командование";
                Line($"Бюджет на сегодня   {300-(s.Day==game.Utc/86400?s.Spent:0)} кр.");
                foreach(var q in game.Crew)
                {
                    var candidate=q.Record;
                    int grade=candidate.Grade;
                    Act(q.Tag+(q.Quartermaster?"  •  снять со склада":"  •  назначить на склад"),"appoint",q.Id);
                    if(q==p)continue;
                    if(candidate.Review())
                    {
                        Act($"{q.Tag}   {candidate.Flights} вылетов   →   {Rules.Ranks[grade+1]}","promote",q.Id,grade);
                        Act(q.Tag+"   •   отложить","defer",q.Id,grade);
                    }
                    Button("Премировать   "+q.Tag,_=>{
                        Close();Page=new(){Token=++serial,Title=q.Tag,Info="Премия из бюджета командования"};
                        foreach(int amount in new[]{25,50,100})foreach(int i in Enumerable.Range(0,3))
                            Act($"{amount} кр.   •   {Rules.Reasons[i]}","bonus",q.Id,amount,i);
                        Go("Назад","officer");return null;
                    });
                }
                break;
            case "bank":
                Page.Title=$"Банк   /   {s.Balance} кр.";
                foreach(var row in s.Ledger)Line(row);
                Page.Input="Сумма перевода · 1–10 000 кр.";
                foreach(var target in game.Crew.Where(q=>q!=p))
                    Button("Перевести   →   "+target.Tag,v=>{
                        if(!int.TryParse(v,out int amount)||amount<1||amount>10000)return "Проверьте сумму";
                        Confirm($"{amount} кр.   →   {target.Tag}",()=>game.Act(p,"send",target.Id,amount,0,"",revision));
                        return null;
                    });
                Go("Гарнизонный магазин","shop");break;
            case "shop":
                Page.Title=$"Гардероб   /   {s.Balance} кр.";
                Line(Rules.Items[s.Suit]+"   •   "+Rules.Items[s.Badge]);
                foreach(int i in Enumerable.Range(1,5))
                {
                    if(s.Owned.Contains(i))Act((s.Suit==i||s.Badge==i?"Снять   ":"Надеть   ")+Rules.Items[i],"wear",i);
                    else Button($"{Rules.Items[i]}   •   {Rules.Prices[i]} кр.",_=>{
                        Confirm($"Купить «{Rules.Items[i]}» за {Rules.Prices[i]} кр.?",()=>game.Act(p,"buy",i,0,0,"",revision));return null;
                    });
                }
                Go("Банк","bank");break;
            case "academy":
                Page.Title="Академия   /   "+Rules.Jobs[p.Job];
                if(p.Test is Quiz t)
                {
                    Line($"{t.Step} / {t.Count}   •   {Math.Ceiling(t.End-game.Now)} с на момент открытия");
                    Line(t.Prompt);
                    foreach(int i in Enumerable.Range(0,t.Choices.Length))Act(t.Choices[i],"answer",t.Number,i);
                    Act("Прервать","cancel");break;
                }
                if(p.Job>0 && s.Skill[p.Job]<3)Act(s.Practice[p.Job]>=Rules.Goals[s.Skill[p.Job]]?"Сдать экзамен":"Практика","study");
                foreach(int i in Enumerable.Range(1,6))
                {
                    int k=s.Skill[i];
                    Act($"{Rules.Jobs[i]}   /   {Rules.Grades[k]}   {(k==3?"":s.Practice[i]+"/"+Rules.Goals[k])}   +{Rules.Bonuses[k]} кр.","job",i);
                }
                Line(Rules.Tools[p.Job]);break;
            case "supply":
                Page.Title="Снабжение   /   "+game.Alert;
                foreach(int i in Enumerable.Range(0,2))Line($"{Rules.Resources[i]}   {data.Stock[i]}/6   •   бронь {game.Reserved(i)}");
                foreach(int i in Enumerable.Range(0,3))
                {
                    Line(Rules.Names[i]+"   •   "+Rules.Tiers[data.Lines[i]+1]);
                    if(data.Lines[i]==0)Act("Запросить резерв   /   "+Rules.Names[i],"ask",i);
                }
                foreach(var r in game.Requests)
                {
                    string desc=r.Unit+"   •   "+Rules.Names[r.Line];
                    Line(desc+(r.ApprovedBy>0?"   /   к выдаче":"   /   на рассмотрении"));
                    if(r.Owner==p.Id)Act("Отозвать","withdraw",r.Id);
                    else if(officer||p.Quartermaster)
                    {
                        if(r.ApprovedBy==0)Act("Одобрить   "+desc,"approve",r.Id);
                        Act("Отклонить   "+desc,"reject",r.Id);
                    }
                }
                foreach(var row in data.Issues)Line(row);
                Go("Обновить","supply");break;
            case "tasks":
                Page.Title=Rules.Shifts[game.Shift]+"   /   "+game.Alert;
                Line($"Ангар {game.Travel} с   •   связь {game.Delay} с   •   отвлечение {game.Distract} с");
                Line("F1 взвод   F2 дело   F3 задачи   F4 склад   R отпустить");
                Line("Вылет • Shift+E на старте отдаёт груз Миро. E переключает линию на щитке, Shift+E подаёт питание.");
                Line("Коридор • несите ящики через середину голубой полосы в док. Платформа • два ящика на погрузку и пуск.");
                Line("Рейс 17 • выберите профессию и активируйте штаб. "+Rules.Tools[p.Job]);
                foreach(var row in data.Log)Line(row);
                Go("B   /   Оборона реактора","armory");Go("Обновить","tasks");Go("Академия","academy");break;
            default:
                Section="profile";
                Line($"{Rules.Ranks[s.Rank()]}   •   {s.Flights} вылетов   •   уровень {1+s.Xp()/100}   •   {s.Xp()} XP");
                Line($"{Rules.Jobs[p.Job]}   /   {Rules.Grades[s.Skill[p.Job]]}   •   {s.Salary()} кр. за 15 мин активности");
                Line($"Баланс   {s.Balance} кр.   •   до оклада {Math.Ceiling(900-s.Seconds)} с");
                if(s.Review())Line("Можно пройти аттестацию у командования");
                Go("B   /   Арсенал и оборона реактора","armory");Go("Академия и профессии","academy");Go("Банк и переводы","bank");Go("Гардероб и магазин","shop");Go("Взвод","unit");
                if(officer)Go("Командование","officer");break;
        }
    }
    public void Click(int token,int i,string value)
    {
        if(Page==null||token!=Page.Token||i<0||i>=buttons.Count||value==null||value.Length>80)return;
        var result=buttons[i](value);
        if(result==null)return;
        if(result=="@close"){Close();return;}
        if(result.StartsWith('@'))Show(result.Substring(1));
        else {p.Tell(result);Show(Section);}
    }
}
