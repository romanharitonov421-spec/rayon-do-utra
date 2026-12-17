using System;

namespace Rayon;

// The host sends only the resolved uniform. Workshop IDs, file paths and
// bodygroup indices come from this fixed local catalogue, never from an RPC.
public sealed class CloneKit
{
    const string Corps="2846668241",Regiment="3102090653",Shadow="1814727199",Line="2044717854";
    public string Pack {get;}
    public string Title {get;}
    public string Path {get;}
    CloneKit(string pack,string title,string model)
    {
        Pack=pack;
        Title=title;
        Path="mount://gmod/models/"+model+".mdl.vmdl";
    }
    static CloneKit Io(string title,string name)=>new(Regiment,title,"io/clone/"+name);
    static CloneKit Dark(string title,string name)=>new(Shadow,"Тень • "+title,$"cgi_ultimate/shadow/{name}/{name}");
    static CloneKit Ct(string title,string name)=>new(Line,title,"krristof/ct/"+name);

    static readonly CloneKit
        Infantry=new(Corps,"88-й • пехота","88th/trooper1"),
        Officer=new(Corps,"88-й • офицер","88th/officer1"),
        Cadet=Io("Кадет","nt/nt"),
        Instructor=Io("Инструктор","inc/inc"),
        Strike=Io("17-й • штурмовик","storm/ct"),
        Recon=Io("17-й • спецназ","ark/ark"),
        Medical=Io("17-й • медик","medic/medic"),
        Flight=Io("17-й • эскадрилья","pilot/pilot"),
        Command=Io("17-й • командование","comm/comm"),
        Staff=Io("Штаб • служебная форма","comm_p/comm_p"),
        ShadowTrooper=Dark("боец","trooper"),
        ShadowSergeant=Dark("сержант","sergeant"),
        ShadowOfficer=Dark("офицер","officer"),
        ShadowCommand=Dark("командование","commander"),
        ShadowMedical=Dark("медик","medic"),
        ShadowScout=Dark("разведка","arf"),
        ShadowTech=Dark("техник","barc"),
        ShadowCargo=Dark("десантный ранец","paratrooper"),
        ShadowPilot=Dark("пилот","pilot"),
        Trooper=Ct("Линейная броня","trooper/trooper"),
        FieldOfficer=Ct("Полевой офицер","officer/officer"),
        Commander=Ct("Командир","commander/commander"),
        Medic=Ct("Полевой медик","medic/medic"),
        Heavy=Ct("Тяжёлый ранец","heavy/heavy"),
        Pilot=Ct("Пилот","pilot/pilot"),
        Scout=Ct("Разведка ARF","arf/arftrooper"),
        Patrol=Ct("Патруль BARC","barc/barc"),
        Special=Ct("Штурмовая броня ARC","arc/arc");

    public static readonly CloneKit[] All=[
        Infantry,Officer,Cadet,Instructor,Strike,Recon,Medical,Flight,Command,Staff,
        ShadowTrooper,ShadowSergeant,ShadowOfficer,ShadowCommand,ShadowMedical,ShadowScout,
        ShadowTech,ShadowCargo,ShadowPilot,Trooper,FieldOfficer,Commander,Medic,Heavy,Pilot,Scout,Patrol,Special
    ];

    public static CloneKit For(Uniform u)
    {
        if(u==null||u.FixedKit||u.Rank<1||u.Rank>=Rules.Ranks.Length||u.Job<0||u.Job>=Rules.Jobs.Length||
            u.Division<0||u.Division>=Formation.Catalog.Length)return null;
        string unit=Formation.Catalog[u.Division].Key;
        int rank=u.Rank;
        if(unit=="shadow")return u.Job switch {
            1=>ShadowTech,2=>ShadowMedical,3=>ShadowScout,4=>ShadowCargo,5=>ShadowPilot,
            6 when rank>=6=>ShadowCommand,
            _=>rank>=6?ShadowOfficer:rank>=4?ShadowSergeant:ShadowTrooper
        };
        bool special=unit=="17st";
        return u.Job switch {
            1=>Flight, // The squadron shares a body. Engineers wear the spec helmet.
            2=>special||unit=="medic_test"?Medical:Medic,
            3=>special?Recon:Scout,
            4=>Heavy,
            5=>special?Flight:Pilot,
            6 when rank<6=>Patrol,
            6=>special?Command:unit=="1st"?Officer:Commander,
            _=>unit switch {
                "cadet"=>rank switch {1=>Cadet,2 or 3=>Trooper,4 or 5=>Instructor,6=>FieldOfficer,_=>Commander},
                "1st"=>rank>=6?Officer:Infantry,
                "17st"=>rank>=6?Command:rank>=4?Special:Strike,
                "medic_test"=>Medical,
                "VK"=>rank>=6?FieldOfficer:Staff,
                _=>null
            }
        };
    }

    // Only the named optional pieces are switched. Index zero is not always
    // "off": the artist ships some models with a pack or a kama already on.
    public void Dress(Uniform u,Action<string,int> set)
    {
        bool equipment=u.Decor.Kit==0;
        bool pack=u.Look.Pack!=0 || (equipment && u.Job is 1 or 2 or 4);
        bool shoulder=u.Look.Shoulder!=0||u.Decor.Regalia is 1 or 3 or 4;
        bool kama=u.Decor.Regalia is 2 or 4;
        bool pouches=equipment&&(u.Rank>=3||u.Job==4);
        bool optic=u.Look.Helmet==1||equipment&&u.Job==3;
        void Flag(string name,bool on)=>set(name,on?1:0);
        if(Pack==Corps)
        {
            if(this==Officer)
            {
                Flag("kama",!kama);
                Flag("antenna",u.Rank<7&&!optic);
            }
            return;
        }
        if(Pack==Regiment)
        {
            if(this==Staff){Flag("Pistol_Right",!pouches);return;}
            if(this==Flight)
            {
                Flag("helmet",u.Job==1);
                Flag("pauldron",shoulder);
                Flag("kama",kama);
            }
            else
            {
                if(this!=Recon)Flag("pauldron",!shoulder);
                if(this!=Cadet)Flag("kama",!kama);
                if(this==Recon)set("helmet",u.Rank>=7?2:u.Rank==6?1:0);
                if(this==Command||this==Instructor)
                {
                    Flag("helmet attachments",!optic&&u.Rank<5);
                    Flag("Backpack",!pack);
                    if(this==Instructor)Flag("holsters",!pouches);
                    return;
                }
                Flag("rangefinder",optic);
                Flag("helmet attachments",u.Look.Helmet==2);
            }
            if(this!=Cadet)Flag("holsters",pouches);
            Flag("Arm Antenna",equipment&&u.Rank>=4);
            bool jetpack=u.Look.Pack==2&&(this==Medical||this==Strike);
            set("Backpack",jetpack?2:pack?1:0);
            return;
        }
        if(Pack==Shadow)
        {
            if(this!=ShadowTech&&this!=ShadowTrooper)
            {
                bool worn=this==ShadowCommand||this==ShadowOfficer||this==ShadowSergeant||this==ShadowCargo;
                Flag("Kama",worn?!kama:kama);
            }
            if(this==ShadowCommand){Flag("Gun Pouches",!pouches);return;}
            if(this==ShadowPilot){Flag("Strap",equipment);return;}
            if(this==ShadowOfficer)Flag("Pauldron",!shoulder);
            if(this!=ShadowTrooper)Flag("Pouches",this==ShadowOfficer?!pouches:pouches);
            Flag("Backpack",this==ShadowMedical?!pack:pack);
            if(this==ShadowTrooper||this==ShadowOfficer||this==ShadowSergeant||this==ShadowMedical)
                set("Visor",optic?2:u.Rank>=3?1:0);
            return;
        }
        bool senior=this==Commander||this==FieldOfficer||this==Special;
        Flag(this==Pilot?"vpauldron":"pauldron",senior?!shoulder:shoulder);
        Flag("cama",senior?!kama:kama);
        Flag("backpack",this==Heavy||this==Medic||this==Special?!pack:pack);
        Flag("gunpouches",this==Commander||this==FieldOfficer?!pouches:pouches);
    }
}
