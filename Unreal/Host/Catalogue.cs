using System.Text.Json;

namespace Rayon;

public sealed partial class DeckArt
{
    internal void StationaryDrone(Drone type) =>
        DroneModel(new(1,type,default,0,100,Raider.Types[(int)type].Shield,default,0,false,0),default,0);
}

static class Catalogue
{
    public static void Write(string file)
    {
        Dictionary<string,MeshPart[]> models=new();
        var art=new DeckArt();
        void Add(string name,Action populate)
        {
            art.Parts.Clear();
            populate();
            models.Add(name,art.Parts.ToArray());
        }
        Add("guide",()=>art.AddBeacon(default,0,0));
        Add("skiff",()=>art.AddSkiff(new(default,0,0,Skiff.MaxHull,0,0),0,false));
        Add("shuttle",()=>art.AddShuttle(default));
        foreach(var type in Enum.GetValues<Drone>())Add("bot"+(int)type,()=>art.StationaryDrone(type));
        for(int weapon=0;weapon<5;weapon++)
        {
            Add("gun"+weapon,()=>art.BuildGun(weapon,0,default,0,0,0,0,0,0,0,false,false));
            Point3 socket=weapon==Armory.Blade?new(-2,0,-1):new(-6,3,-2);
            Add("held"+weapon,()=>art.BuildGun(weapon,0,socket,0,0,0,0,0,0,0,false,false,display:true));
        }
        Add("scope",()=>art.BuildGun(0,0,default,0,0,0,0,0,0,0,false,false,Mods.Scope|Mods.Laser));
        Add("guard",()=>art.BuildGun(4,0,default,0,0,0,0,0,0,0,true,false));
        var profiles=Enum.GetValues<Form>().Select(key=>Surface.Build(key)).ToArray();
        File.WriteAllBytes(file,JsonSerializer.SerializeToUtf8Bytes(new {models,profiles},Wire.Json));
        Console.WriteLine($"art · {models.Count} types · {models.Values.Sum(t=>t.Length)} parts");
    }
}
