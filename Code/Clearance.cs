using System;
using System.Collections.Generic;
using System.Linq;

namespace Rayon;

// Stable job numbers are shared with the existing Academy and save files.
// A course, a post and the right to administer the list are separate things.
public sealed class ServiceBook
{
    public List<int> Closed {get;set;}=[5,6];
    public List<string> History {get;set;}=new();
    public static bool ValidJobs(List<int> ids)=>ids!=null && ids.Count<=6 &&
        ids.All(i=>i>=1 && i<Rules.Jobs.Length) && ids.Distinct().Count()==ids.Count;
    public bool Valid()=>ValidJobs(Closed) && History!=null && History.Count<=16;
}

public sealed partial class Rules
{
    void StartService()
    {
        if(Data.Service==null)
        {
            // Carry forward existing pilots and commanders exactly once on an 0.8/0.9 import.
            Data.Service=new ServiceBook();
            foreach(var s in Data.AllSoldiers())
                foreach(int j in Data.Service.Closed)
                    if((s.Job==j||s.Skill[j]>0)&&!s.Grants.Contains(j))s.Grants.Add(j);
            Dirty=true;
        }
        foreach(var s in Data.AllSoldiers())
            if(!CanChoose(s,s.Job)){s.Job=0;Dirty=true;}
    }
    public bool CanChoose(Soldier s,int job)=>job==0 ||
        job>0 && job<Jobs.Length && (!Data.Service.Closed.Contains(job) || s.Grants.Contains(job));

    void Enforce(Player q)
    {
        if(!CanChoose(q.Record,q.Job))
        {
            if(q.Tool!=0)Drop(q);
            q.Test=null;
            q.Hits=q.Target=0;
            q.Record.Job=0;
            StopInput(q);
        }
        if(q.Tool>0&&!q.Trained(q.Tool))Drop(q);
        if(!q.Trained(2))q.Prepared=false;
        if(q.Body?.Mounted==true && Battle.Running && !q.Trained(5))Battle.Disembark(q);
        if(q.Body==null && q.Room>0 && !Access(q,q.Room))Exit(q);
    }
    string ManageRole(Player actor,string op,int role,int id)
    {
        if(!Officer(actor) || role<1 || role>=Jobs.Length)return "Требуются полномочия командования";
        var book=Data.Service;
        string change;
        if(op is "restrict" or "open")
        {
            if(op=="restrict")
            {
                if(book.Closed.Contains(role))return "На должности уже действует вайтлист";
                book.Closed.Add(role);
                change="Только по списку";
            }
            else
            {
                if(!book.Closed.Remove(role))return "Свободный выбор уже открыт";
                change="Свободный выбор";
            }
            foreach(var s in Data.AllSoldiers())
            {
                if(s.Job!=role || CanChoose(s,role))continue;
                if(Find(s.Id)==null)s.Job=0;
            }
            foreach(var q in Crew)
            {
                var old=q.Job;
                Enforce(q);
                if(old!=q.Job)q.Tell("Введён вайтлист • вы в резерве роты");
            }
        }
        else
        {
            var s=ByNumber(id);
            if(s==null)return "Личный номер не найден";
            if(!actor.Admin && Data.Profiles(actor.Account).Contains(s))return "Свой допуск выдаёт другой офицер";
            if(op=="grant")
            {
                if(s.Grants.Contains(role))return "Допуск уже выдан";
                s.Grants.Add(role);
                change="Допуск выдан";
            }
            else
            {
                if(!s.Grants.Remove(role))return "Личный допуск отсутствует";
                change=book.Closed.Contains(role)?"Допуск отозван":"Запись снята, выбор открыт";
            }
            var user=Find(id);
            if(user!=null)
            {
                Enforce(user);
                user.Tell(change+" • "+Jobs[role]);
            }
            else if(!CanChoose(s,s.Job))s.Job=0;
            change+=" • "+s.Tag();
        }
        string msg=Jobs[role]+" • "+change;
        Audit(actor,msg);
        return msg;
    }
    void Audit(Player actor,string msg)
    {
        var book=Data.Service;
        book.History.Insert(0,$"{DateTimeOffset.FromUnixTimeSeconds(Utc):dd.MM HH:mm}  {actor.Tag}  /  {msg}");
        if(book.History.Count>16)book.History.RemoveAt(16);
        Dirty=true;
    }
}
