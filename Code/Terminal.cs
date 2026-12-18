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
    public Uniform Preview {get;set;}
    public int Angle {get;set;}
    public List<string> Actions {get;set;}=new();
}

public sealed partial class Terminal
{
    readonly Rules game;
    readonly Player p;
    readonly List<Func<string,string>> buttons=new();
    public Screen Page {get;private set;}
    int serial,angle=24,selectedRole=1;
    public string Section {get;private set;}
    public Terminal(Rules rules,Player user){game=rules;p=user;}
    public void Close(){Page=null; buttons.Clear();}
    void Line(string line)=>Page.Info+=line+"\n";
    void Button(string title,Func<string,string> action){Page.Actions.Add(title);buttons.Add(action);}
    void Go(string name,string tab)=>Button(name,_=>"@"+tab);
    void Act(string name,string verb,int a=0,int b=0,int c=0)
    {
        long rev=p.Record?.LedgerVersion??0;
        Button(name,v=>game.Act(p,verb,a,b,c,v,rev));
    }
    void Confirm(string question,Func<string> apply)
    {
        Close();Page=new(){Title="Подтверждение",Info=question,Token=++serial};
        Button("Подтвердить",_=>apply());Go("Назад",Section);
    }
    public void Show(string key)
    {
        Close();
        var s=p.Record;
        if(s==null)key="register";
        else if(p.Test!=null)key="academy";
        else if(key=="register")key="profile";
        else if(p.Body!=null && key is not ("kit" or "outfit" or "decorations" or "tryon" or "myorder" or "mods" or "radio" or "frequencies"))key="armory";
        Section=key;
        Page=new(){Token=++serial,Title=p.Tag,Info=""};
        long revision=s?.LedgerVersion??0;
        var data=game.Data;
        bool officer=game.Officer(p);
        switch(key)
        {
            case "radio":RadioMenu();break;
            case "frequencies":Frequencies();break;
            case "armory":
                var battle=game.Battle;
                Page.Title="Нулевой шлюз   /   Арсенал";
                Line(Armory.Describe(s.Primary,s.Attachments));
                Line(Armory.DescribeRig(s.Rig));
                Line("1 основное   2 Искра   3 Кромка   R батарея   Ctrl присесть");
                Line("ЛКМ огонь или удар   ПКМ прицел или отражение   Q импульс");
                Line("Удерживайте E у станции, реактора или раненого союзника.");
                Line("Защитите реактор от трёх волн. B открывает это меню.");
                Line("F — сесть в «Вихрь» рядом со стартом. В бою нужен допуск пилота.");
                Line("Искра   /   "+Course(s.Iskra));
                if(p.Body!=null && battle.Stage==Phase.Practice)
                    Button(battle.Enemies.Any(e=>e.Trainee==p.Id)?"Остановить спарринг":"N   /   Спарринг с дроидом",_=>{
                        p.Tell(game.Act(p,"spar"));return "@close";
                    });
                if(data.Lines[0]<0 || data.Stock[0]==0)Line("Проверьте питание перед высадкой.");
                if(battle!=null)Line($"{battle.Status}   •   на палубе {battle.Team.Count} / {Defense.Limit}");
                if(p.Body==null && battle?.Running!=true)Act("Войти в общий тир","drill");
                if(game.Now<game.RaidAt)Line($"Новая оборона через {Math.Ceiling(game.RaidAt-game.Now)} с");
                else if(battle==null || battle.Stage==Phase.Practice)Act("Начать оборону для всей палубы","defend");
                else if(p.Body==null&&battle.Running&&battle.Wave<3)Act("Вступить в текущий бой","defend");
                if(game.Editable(p)&&p.Body?.Mounted!=true)
                {
                    Go("Выбрать оружие и броню","kit");
                    Go("Модель и бодигруппы","outfit");
                    if(s.Primary==0)Go("Модули «Шквала»","mods");
                }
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
                foreach(int i in Enumerable.Range(0,3))Act((s.Primary==i?"✓   ":"")+Armory.Describe(i,s.Attachments),"primary",i);
                foreach(int i in Enumerable.Range(0,3))Act((s.Rig==i?"✓   ":"")+Armory.DescribeRig(i),"rig",i);
                if(s.Primary==0)Go("Модули «Шквала»","mods");
                Go("Модель и бодигруппы","outfit");
                Go("К высадке","armory");break;
            case "outfit":Fitting();break;
            case "decorations":Collection();break;
            case "tryon":TryOn();break;
            case "myorder":OwnOrder();break;
            case "orders" when officer:Orders();break;
            case "orderedit" when officer&&orderKey!=null:OrderEditor();break;
            case "orderpreview" when officer&&orderKey!=null:OrderPreview();break;
            case "mods":
                Page.Title="Шквал   /   Модули";
                Line(Armory.Describe(0,s.Attachments));
                for(int i=0;i<4;i++)
                {
                    bool installed=(s.Attachments&(Mods)(1<<i))!=0;
                    Act((installed?"✓   ":"")+Armory.Modules[i]+"   /   "+Armory.Tradeoffs[i],"mod",i,installed?0:1);
                }
                Go("К высадке","armory");break;
            case "characters":CharacterPage();break;
            case "register":
                Page.Title="01   /   Заступить на смену";
                if(game.TravelDeck!=null)
                {
                    Page.Title="Феникс   /   Первая смена";
                    Line("Экипаж ждёт аптечку в ангаре. Сначала получите маршрутный лист в Академии.");
                    Line("M   Карта     U   Камера     F6   Дрон-проводник");
                }
                Line("Введите позывной и выберите внешность. 3–18 букв или цифр.");
                Page.Input="Позывной";
                foreach(int i in Enumerable.Range(1,4))Act("Профиль  0"+i,"register",i);
                break;
            case "unit":
                Page.Title="Взвод   /   "+p.Unit;
                Go("88-й корпус   /   Реестр отрядов","squads");
                foreach(var q in game.Crew)Line($"{q.Unit}   {(q.Leader?"★":"")} {q.Tag}   {Rules.Ranks[q.Record.Rank()]}   {Rules.Jobs[q.Job]}");
                Page.Input="Код взвода · до 10 латинских букв или цифр";
                Act("Создать · мобильный","create",1);Act("Создать · грузовой","create",2);
                Act("Вступить по коду","join");Act("Вернуться в основной","leave");
                if(officer)Go("Командование","officer");
                break;
            case "squads":Squads();break;
            case "servicecard" when officer:ServiceCard();break;
            case "officer" when officer:
                Page.Title="Командование";
                Go("Вайтлист профессий","roles");
                Go("Регистрация отрядов","squads");
                Go("Устав формы","orders");
                Line($"Бюджет на сегодня   {300-game.UsedBonus(p)} кр.");
                foreach(var q in game.Crew)
                {
                    var candidate=q.Record;
                    int grade=candidate.Grade;
                    Button("Профиль и флаги   /   "+q.Tag,_=>{serviceTarget=q.Id;return "@servicecard";});
                    int slots=data.Capacity(q.Account);
                    if(slots<Archive.MaxCharacters && (q!=p||p.Admin))
                        Button("Место для персонажа   /   "+q.Tag+"   •   "+slots+" → "+(slots+1),_=>{
                            Confirm("Выдать дополнительное место • "+q.Tag+"?",()=>game.Act(p,"slots",q.Id,slots+1));
                            return null;
                        });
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
            case "roles" when officer:
                Page.Title="Командование   /   Допуски";
                Line("Выберите профессию для выдачи или отзыва. Доступ к управлению определяется отдельно.");
                foreach(int i in Enumerable.Range(1,Rules.Jobs.Length-1))
                    Button(Rules.Jobs[i]+"   /   "+(data.Service.Closed.Contains(i)?"по списку":"свободно"),
                        _=>{selectedRole=i;return "@role";});
                Go("Журнал изменений","rolelog");
                Go("Командование","officer");break;
            case "rolelog" when officer:
                Page.Title="Командование   /   Журнал";
                foreach(var row in data.Service.History)Line(row);
                Go("К профессиям","roles");Go("Устав формы","orders");break;
            case "role" when officer:
                int role=selectedRole;
                bool closed=data.Service.Closed.Contains(role);
                string name=Rules.Jobs[role];
                Page.Title=name+"   /   "+(closed?"по списку":"открыто всем");
                Line("Допуск разрешает выбрать должность. Для совмещения сдайте первый экзамен.");
                Line("При открытом наборе можно заранее составить список.");
                string ask=closed?"Открыть свободный выбор":"Включить вайтлист";
                Button(ask,_=>{
                    Confirm(name+" • "+ask+"?"+(closed?"":" Бойцы без допуска уйдут в резерв."),()=>game.Act(p,closed?"open":"restrict",role));
                    return null;
                });
                Page.Input="Полный личный номер, например 06-0001 или RG-0001";
                void Change(int id,bool give)
                {
                    var target=game.ByNumber(id);
                    if(target==null){p.Tell("Личный номер не найден");return;}
                    Confirm((give?"Выдать":"Отозвать")+" • "+name+" • "+target.Tag()+"?",
                        ()=>game.Act(p,give?"grant":"revoke",role,id));
                }
                foreach(bool give in new[]{true,false})
                    Button(give?"Выдать по номеру":"Отозвать по номеру",v=>{
                        var recipient=game.Resolve(v);
                        if(recipient==null)return "Укажите личный номер";
                        Change(recipient.Id,give);return null;
                    });
                Go("Назад к списку","roles");
                foreach(var q in game.Crew)
                {
                    bool give=!q.Record.Grants.Contains(role);
                    Button((give?"Выдать   ":"Отозвать   ")+q.Tag,_=>{Change(q.Id,give);return null;});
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
                Go("Знаки службы, награды и поддержка","decorations");
                if(data.Order(s.Formation).Code.Restricts(DressCode.Store))
                {
                    Line("Гардероб закрыт уставом. Все покупки сохранены.");
                    Go("Модель и бодигруппы","outfit");Go("Банк","bank");break;
                }
                Line(Rules.Items[s.Suit]+"   •   "+Rules.Items[s.Badge]);
                foreach(int i in Enumerable.Range(1,5))
                {
                    if(s.Owned.Contains(i))Act((s.Suit==i||s.Badge==i?"Снять   ":"Надеть   ")+Rules.Items[i],"wear",i);
                    else Button($"{Rules.Items[i]}   •   {Rules.Prices[i]} кр.",_=>{
                        Confirm($"Купить «{Rules.Items[i]}» за {Rules.Prices[i]} кр.?",()=>game.Act(p,"buy",i,0,0,"",revision));return null;
                    });
                }
                Go("Модель и бодигруппы","outfit");Go("Банк","bank");break;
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
                    string access=!game.CanChoose(s,i)?"Закрыто":s.Grants.Contains(i)?"Допуск":"Открыто";
                    Act($"{Rules.Jobs[i]}   /   {access}   /   {Rules.Grades[k]}   {(k==3?"":s.Practice[i]+"/"+Rules.Goals[k])}   +{Rules.Bonuses[k]} кр.","job",i);
                }
                Line(Rules.Tools[p.Job]);
                Line("Курс даёт вторую специальность после первого экзамена. Основная определяет надбавку.");
                Act("Вернуться в штурмовую пехоту","job",0);
                if(officer)Go("Вайтлист профессий","roles");break;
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
                if(game.OnShip)Line(game.RoundInfo(p));
                if(game.TravelDeck!=null)Line("M   Карта    U   Камера    F6   Проводник    E   Подъём    Shift + E   Спуск");
                else Line($"Ангар {game.Travel} с   •   связь {game.Delay} с   •   отвлечение {game.Distract} с");
                Line("F1 взвод   F2 дело   F3 задачи   F4 склад   R отпустить");
                Line("Вылет • Shift+E на старте отдаёт груз Миро. E переключает линию на щитке, Shift+E подаёт питание.");
                Line("Коридор • несите ящики через середину голубой полосы в док. Платформа • два ящика на погрузку и пуск.");
                Line("Рейс 17 • выберите профессию и активируйте штаб. "+Rules.Tools[p.Job]);
                foreach(var row in data.Log)Line(row);
                Go("B   /   Оборона реактора","armory");Go("Обновить","tasks");Go("Академия","academy");break;
            default:
                Section="profile";
                var squad=game.SquadOf(p.Id);
                Line("88-й корпус «Феникс»   /   "+(squad?.Level>0?"отряд «"+squad.Name+"»":"1-я штурмовая рота"));
                Line("Искра   /   "+Course(s.Iskra));
                Line("Профиль • "+Formation.Get(s.Formation).Name+(s.Patches==Patch.None?"":"   /   "+s.Patches));
                Line($"{Rules.Ranks[s.Rank()]}   •   {s.Flights} вылетов   •   уровень {1+s.Xp()/100}   •   {s.Xp()} XP");
                Line($"{Rules.Jobs[p.Job]}   /   {Rules.Grades[s.Skill[p.Job]]}   •   {s.Salary()} кр. за 15 мин активности");
                Line($"Баланс   {s.Balance} кр.   •   до оклада {Math.Ceiling(900-s.Seconds)} с");
                if(s.Review())Line("Можно пройти аттестацию у командования");
                Go("B   /   Арсенал и оборона реактора","armory");Go("Академия и профессии","academy");Go("Y   /   Комлинк","radio");Go("Личные дела и позывной","characters");Go("Банк и переводы","bank");Go("Модель и бодигруппы","outfit");Go("Гардероб и магазин","shop");Go("Взвод","unit");
                if(officer)Go("Командование","officer");break;
        }
    }
    public static string Course(int mask)
    {
        if(mask==7)return "Курс пройден";
        string Mark(int bit)=>(mask&bit)!=0?"✓":"○";
        return $"{Mark(1)} мишень   {Mark(2)} замена батареи   {Mark(4)} спарринг N";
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
