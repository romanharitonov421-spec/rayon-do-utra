using System;

namespace Rayon;

public static class Exhibits
{
    public static readonly string[] Titles=["Р-8   /   Проводник","Контур   /   Пехота","Вихрь   /   Техника","Шквал   /   Арсенал","Оплот   /   Командование"];
    public static readonly string[] Details=[
        "Академия → Медблок → Ангар   •   25 кредитов за первый обход",
        "70 брони   •   60 щита   •   полевой медик",
        "280 прочности   •   спаренная установка   •   место пилота",
        "Карабин   •   прицел и радиатор   •   28 зарядов",
        "140 брони   •   34 щита   •   командование"
    ];
    public static Uniform Armor(int index)=>index switch {
        1=>new(new(0,0,2,1,1),1,0,0,0,-1,0,4,2,3,new(0,0,0,0,0)),
        4=>new(new(2,2,1,2,0),2,0,1,2,-1,0,6,6,5,new(2,0,1,0,1)),
        _=>null
    };
    public static void Build(DeckArt art,int index,float time)
    {
        art.Parts.Clear();
        switch(index)
        {
            case 0:art.AddBeacon(new(0,0,1.2f*MathF.Sin(time*2)),0,time);break;
            case 2:art.AddSkiff(new(default,0,0,Skiff.MaxHull,0,0),time,false);break;
            case 3:art.BuildGun(0,1,default,0,0,0,0,0,0,0,false,false,Mods.Scope|Mods.Cooler,true);break;
            default:art.AddUniform(Armor(index),default,0);break;
        }
    }
}

public sealed partial class DeckArt
{
    public void AddShuttle(Point3 at)
    {
        pose=Pose.Facing(at);
        Box(0,0,36,116,35,38,Plate,shape:Form.Pod);
        Box(16,0,47,63,29,25,Ice,shape:Form.Pod);
        Box(30,0,50,43,26,17,Black,shape:Form.Visor);
        Box(-26,0,48,42,30,17,Ice,shape:Form.Wing);
        for(int s=-1;s<=1;s+=2)
        {
            var body=pose;
            pose=pose.Bank(s*19);
            Box(-7,s*37,18,53,60,6,Ice,shape:Form.Wing);
            Box(-11,s*53,22,44,7,3,Plate);
            Box(-7,s*65,19,51,6,7,Black,shape:Form.Tube);
            Box(18,s*65,19,4,4,4,Amber,true,shape:Form.Tube);
            pose=body;
            Box(-27,s*25,33,45,17,17,Hull,shape:Form.Pod);
            Box(-44,s*25,33,21,15,15,Plate,shape:Form.Tube);
            Box(-55,s*25,33,1,12,12,Teal,true,shape:Form.Tube);
            Ray(pose.At(-18,s*9,28),pose.At(-22,s*14,5),4,Rim,false);
            Box(-22,s*14,3,17,8,4,Black);
        }
        Ray(pose.At(33,0,25),pose.At(38,0,5),4,Rim,false);
        Box(38,0,3,17,8,4,Black);
    }
}
