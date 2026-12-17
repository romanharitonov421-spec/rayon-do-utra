using System.Linq;

namespace Rayon;

public sealed partial class Terminal
{
    void Squads()
    {
        Page.Title="Феникс   /   Реестр отрядов";
        var team=game.SquadOf(p.Id);
        var all=game.Data.Squads;
        Line("Запись бесплатна. Нужны три выпускника «Искры» и согласование штаба.");
        Go("Обновить","squads");
        Go("Временные взводы","unit");
        if(team!=null)
        {
            bool leader=team.Members[0]==p.Id;
            Line($"{team.Name}   /   {Squad.Titles[team.Level]}   /   {team.Emblem()}");
            Line($"Операций {team.Operations}   •   Пламя {team.Flame}   •   бойцов {team.Members.Count}");
            if(leader && team.Level==0)
            {
                Act("Сменить цвет   /   "+Outfit.Parts[4][team.Color],"stripe",team.Id);
                Act("Сменить знак   /   "+Squad.Marks[team.Mark],"insignia",team.Id);
            }
            foreach(int id in team.Members)
            {
                string tag=game.ByNumber(id).Tag();
                Line((team.Members[0]==id?"★   ":"")+tag);
                if(leader&&p.Id!=id)Button("Передать командование   /   "+tag,_=>{
                    Confirm("Новый командир • "+tag,()=>game.Act(p,"transfer",team.Id,id));
                    return null;
                });
            }
            if(leader)foreach(int id in team.Applicants)
            {
                string tag=game.ByNumber(id).Tag();
                Act("Принять   /   "+tag,"accept",team.Id,id);
                Act("Отклонить   /   "+tag,"decline",team.Id,id);
            }
            Button("Вернуться в 1-ю роту",_=>{
                string detail=team.Members.Count==1?"Последний участник распускает отряд. ":leader?"Командование перейдёт следующему бойцу. ":"";
                Confirm(detail+"Покинуть «"+team.Name+"»?",()=>game.Act(p,"resign",team.Id));
                return null;
            });
        }
        else
        {
            var wait=all.FirstOrDefault(x=>x.Applicants.Contains(p.Id));
            if(wait!=null)Act("Отозвать запрос   /   "+wait.Name,"cancelapply",wait.Id);
            else if(p.Record.Iskra!=7)
            {
                Line(Course(p.Record.Iskra));
                Go("Пройти «Искру» в тире","armory");
            }
            else
            {
                Page.Input="Название отряда, 3–18 букв и цифр";
                Act("Создать заявку на отряд","found");
                foreach(var unit in all)Act($"Вступить   /   {unit.Name}   •   {unit.Members.Count} бойцов","apply",unit.Id);
            }
        }
        if(!game.Officer(p))return;
        foreach(var unit in all)
        {
            if(unit.Level!=4 && (unit.Level!=0 || unit.Members.Count<3))continue;
            bool honour=unit.Level==4;
            string detail=unit.Name+"   /   "+unit.Emblem()+"   /   "+unit.Members.Count+" бойцов";
            string emblem=unit.Emblem();
            var roster=unit.Members.ToArray();
            Button((honour?"Почётное пламя   /   ":"Регистрация   /   ")+detail,_=>{
                Confirm((honour?"Одобрить награду • ":"Утвердить отряд • ")+detail,()=>
                    emblem!=unit.Emblem()||!roster.SequenceEqual(unit.Members)?"Состав или символика изменились":game.Act(p,honour?"honour":"ratify",unit.Id));
                return null;
            });
        }
    }
}
