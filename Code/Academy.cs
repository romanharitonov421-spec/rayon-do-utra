using System;
using System.Linq;

namespace Rayon;

public sealed class Quiz
{
    public int Number, Answer, Step, Count;
    public double End;
    public bool Exam;
    public string Prompt;
    public string[] Choices;
}

public sealed partial class Rules
{
    public static readonly string[] Jobs=["Штурмовик","Инженер","Медик","Разведчик","Снабженец","Пилот","Командир"];
    public static readonly string[] Grades=["Стажёр","Специалист","Эксперт","Мастер"];
    public static readonly int[] Goals=[2,5,9];
    static readonly string[] Tasks=["","Баланс сети","Очередь эвакуации","Чужой маяк","Комплектация заказа","Курс шаттла","Распределение постов"];
    static readonly string[][] Cases=[
        [],
        ["Чем запустить аварийную линию?|Пультами по порядку|Маяком|Транспортом|Складом","Что тратит ручной запуск?|Запчасть|Ячейку|Кредиты|Ничего","Энергия в норме, нет ячеек и генератора. Время платформы?|12 с|9 с|6 с|15 с"],
        ["Куда нести разведчика?|На станцию возврата|В ангар|В казарму|В штаб","Сколько разведчиков нести за раз?|1|2|3|4","Где искать разведчика после выхода носильщика?|В секторе|В доке|На складе|В каюте"],
        ["Время калибровки маяка?|8 с|10 с|5 с|12 с","Все отошли от маяка. Что дальше?|Пауза|Сброс|Провал|Победа","Разведка в резерве, нет запчастей. Время отвлечения?|25 с|10 с|20 с|30 с"],
        ["Как доставить запчасти?|Коридор|Платформа|Академия|Полигон","Сколько будет ячеек после доставки трёх к пяти?|6|7|8|5","Одна деталь, идёт ремонт. Что сделает склад?|Сохранит для задания|Выдаст в долг|Спишет ячейку|Отменит ремонт"],
        ["Сколько ящиков нужно?|2|1|3|4","Как подать питание?|Shift + E|Только E|R|F4","Изменится ли длительность уже начатого рейса платформы?|Нет|Она ускорится|Она замедлится|Она вернётся"],
        ["Последнее автоматическое звание?|Сержант|Капрал|Старшина|Капитан","Пустой склад и авария. Что первым?|Поставка|Обзор|Ремонт|Сопровождение","Суточный лимит премий от одного офицера?|300|100|150|500"]
    ];
    int question;
    void Earn(Player p,int job,int n)
    {
        var s=p.Record;
        if(job==0 || s.Skill[job]>=3) return;
        s.Practice[job]=Math.Min(s.Practice[job]+n,Goals[s.Skill[job]]);
        Dirty=true;
    }
    void Ask(Player p)
    {
        var t=p.Test; int j=p.Job,k=p.Record.Skill[j];
        t.Number=++question; t.Step++;
        int a=Dice.Next(4,13), b=Dice.Next(3,9), c=Dice.Next(1,4+k);
        string[] options;
        if(t.Exam && t.Step==t.Count)
        {
            var parts=Cases[j][k].Split('|');
            t.Prompt=parts[0]; options=parts.Skip(1).ToArray();
        }
        else switch(j)
        {
            case 1:
                t.Prompt=$"В сети {a}. Расход {c}. Нужен итог {a+b-c}. Выберите модуль.";
                options=[$"+{b}",$"+{b+1}",$"+{b-2}",$"+{b+3}"];break;
            case 2:
                t.Prompt="Какая капсула после доставки будет иметь наименьший запас? Запас / время пути.";
                options=Enumerable.Range(0,4).Select(i=>{int d=Dice.Next(4,16);return $"{d+a+i*2} с / {d} с";}).ToArray();break;
            case 3:
                t.Prompt="Найдите изменившийся сигнал.";
                options=Enumerable.Range(0,4).Select(i=>{int n=Dice.Next(1100,9980);return $"{n}   /   {n+(i==0?10:0)}";}).ToArray();break;
            case 4:
                t.Prompt=$"{b} комплектов по {a} ячеек и {c} деталей. Уже собрано 2 ячейки. Остаток заказа?";
                int x=a*b-2,y=b*c;
                options=[$"{x} / {y}",$"{x+2} / {y}",$"{x} / {y-1}",$"{x-1} / {y+1}"];break;
            case 5:
                t.Prompt=$"Старт ({a},{b}). Вправо {c}, вверх {a}, влево {b}. Вправо растёт X, вверх Y.";
                int u=a+c-b,v=b+a;
                options=[$"{u}, {v}",$"{u+2}, {v}",$"{u}, {v-1}",$"{u-1}, {v+1}"];break;
            default:
                var posts=new[]{"","электрощит","эвакуация","поиск маяка","поставки","посадка"};
                var ids=Enumerable.Range(1,5).OrderBy(i=>Dice.Next()).ToArray();
                t.Prompt=$"Назначьте ответственных по порядку. {posts[ids[0]]}, {posts[ids[1]]}, {posts[ids[2]]}.";
                options=new[]{"012","102","031","412"}.Select(z=>string.Join(" / ",z.Select(h=>Jobs[ids[h-'0']]))).ToArray();break;
        }
        var answer=options[0]; t.Choices=options.OrderBy(s=>Dice.Next()).ToArray(); t.Answer=Array.IndexOf(t.Choices,answer);
    }

    public string Academy(Player p,string verb,int a,int b)
    {
        int j=p.Job;
        var s=p.Record;
        if(verb=="cancel"){p.Test=null;return "Попытка завершена";}
        if(p.Test!=null)
        {
            var t=p.Test;
            if(Now>=t.End){p.Test=null;return "Время вышло";}
            if(verb!="answer" || t.Number!=a) return "Завершите текущую попытку";
            if(t.Answer!=b){p.Test=null;return "Верно · "+t.Choices[t.Answer];}
            if(t.Step<t.Count){Ask(p);return "Верно";}
            p.Test=null;
            bool master=t.Exam && s.Skill[j]==2 && !Decorations.Earned(s,4);
            if(t.Exam) s.Skill[j]++; else Earn(p,j,1);
            Dirty=true;
            return t.Exam?"Новая квалификация · "+Grades[s.Skill[j]]+(master?Decorations.Unlocked(4):""):"Практика завершена";
        }
        if(verb=="job" && a is >=0 and <=6)
        {
            if(!CanChoose(s,a))return "Должность по списку • обратитесь к командованию";
            if(p.Tool!=0 || Carrying(p)) return "Завершите работу с инструментом или грузом";
            p.Hits=p.Target=0; s.Job=a; Dirty=true; return Jobs[a];
        }
        if(verb!="study" || j==0 || s.Skill[j]==3) return "Выберите доступную профессию";
        bool exam=s.Practice[j]>=Goals[s.Skill[j]];
        p.Test=new Quiz{Count=exam?3+s.Skill[j]:2,Exam=exam,End=Now+(exam?60:90)};
        Ask(p);
        return Tasks[j];
    }
}
