namespace Rayon;

public sealed class Order
{
    public string Op { get; set; }="";
    public int Token { get; set; }
    public int Index { get; set; }
    public string Value { get; set; }="";
    public string Invite { get; set; }="";
    public float F { get; set; }
    public float R { get; set; }
    public float Yaw { get; set; }
    public float Pitch { get; set; }
    public int Keys { get; set; }
}

public sealed class Connection
{
    readonly Rules game;
    public Player User { get; }
    public Terminal Menu { get; }
    public bool Map { get; private set; }
    public int Revision { get; private set; }
    public string Target { get; private set; }
    public bool Guide { get; private set; }=true;
    public string Toast { get; private set; }="";
    public float Pitch { get; private set; }
    double expires;
    int previousId;
    bool lastFight;
    int moves,commands;
    long window;

    public Connection(Rules game, string account,bool admin)
    {
        this.game=game;
        User=game.Join(account,admin);
        Menu=new Terminal(game,User){FieldArmor=true};
        Menu.Show(User.Id==0?"register":"tasks");
        previousId=User.Id;
        Revision=1;
    }

    public void Observe()
    {
        var p=User;
        if(p.Id!=previousId || lastFight!=(p.Body!=null))
        {
            Pitch=0;
            if(p.Id!=previousId)Target=null;
            previousId=p.Id;
            lastFight=p.Body!=null;
            Map=false;
            Revision++;
        }
        if(p.Notice.Length>0)
        {
            Toast=p.Notice;
            expires=game.Now+4;
            p.Notice="";
            if(Menu.Page?.Preview!=null)Menu.RefreshUniform();
        }
        if(game.Now>expires)Toast="";
    }

    public void Accept(Order cmd,long uptimeMs)
    {
        if(cmd?.Op==null || cmd.Value==null || cmd.Value.Length>80 || cmd.Op.Length>16 ||
            cmd.Value.Any(char.IsControl))return;
        if(uptimeMs-window>=1000){window=uptimeMs;moves=commands=0;}
        var p=User;
        if(cmd.Op=="move")
        {
            if(++moves>55 || p.Id==0 || Menu.Page!=null || Map || p.Pod!=null)return;
            if(!float.IsFinite(cmd.Yaw) || !float.IsFinite(cmd.Pitch) ||
               !float.IsFinite(cmd.F) || !float.IsFinite(cmd.R))return;
            Pitch=Math.Clamp(cmd.Pitch,-78,78);
            game.InputState(p,cmd.F,cmd.R,cmd.Yaw-(p.Body!=null?90:0),
                (cmd.Keys&8)!=0,(cmd.Keys&16)!=0,Pitch,(Controls)(cmd.Keys&7));
            return;
        }
        if(++commands>18)return;
        switch(cmd.Op)
        {
            case "profile":case "unit":case "tasks":case "supply":case "armory":case "radio":
                if(p.Pod!=null)return;
                Map=false;
                Rules.StopInput(p);
                Menu.Show(cmd.Op);
                break;
            case "click":
                if(Menu.Page?.Token!=cmd.Token)return;
                Menu.Click(cmd.Token,cmd.Index,cmd.Value);
                break;
            case "close":
                if(p.Id==0)return;
                Map=false;
                Menu.Close();
                break;
            case "map":
                if(p.Id==0 || p.Pod!=null || p.Body!=null || Menu.Page!=null)return;
                Rules.StopInput(p);
                Map=!Map;
                break;
            case "goal":case "cycle":case "guide":
                if(p.Id==0 || p.Pod!=null || p.Body!=null || Menu.Page!=null)return;
                var goals=Routes.Targets(game,p,game.Outdoor().ToArray()).ToList();
                if(cmd.Op=="guide")
                {
                    Guide=!Guide;
                    if(Guide && goals.Any(t=>t.Key=="round"))Target="round";
                    p.Tell(Guide?"Р-8 · веду к цели":"Проводник отключён");
                }
                else if(cmd.Op=="cycle")
                {
                    int n=goals.FindIndex(t=>t.Key==Target);
                    Target=goals[(Math.Max(0,n)+goals.Count+(cmd.Index<0?-1:1))%goals.Count].Key;
                }
                else if(Map && goals.Any(t=>t.Key==cmd.Value))Target=cmd.Value;
                break;
            case "use":case "drop":
                if(p.Id==0 || Menu.Page!=null || Map || p.Body!=null || p.Pod!=null || game.Now<p.NextUse)return;
                p.NextUse=game.Now+.15;
                int room=p.Room;
                var result=game.Act(p,cmd.Op,cmd.Index==1?1:0);
                if(cmd.Op=="use" && (room>0 || Passage.Dock(p.Feet)))p.ScanUntil=game.Now+2.6;
                if(result.StartsWith('@'))
                {
                    Rules.StopInput(p);
                    Menu.Show(result.Substring(1));
                }
                else p.Tell(result);
                break;
            case "slot":case "reload":case "pulse":case "treat":case "jet":case "board":case "spar":
                if(Menu.Page!=null || p.Body==null)return;
                var note=game.Act(p,cmd.Op,cmd.Index);
                if(note.Length>0)p.Tell(note);
                break;
            default:return;
        }
        Observe();
    }

    public Goal Select(List<Goal> goals)
    {
        var selected=goals.Find(t=>t.Key==Target) ?? goals.FirstOrDefault(t=>t.Job && t.Access) ?? goals[0];
        Target=selected.Key;
        return selected;
    }
}
