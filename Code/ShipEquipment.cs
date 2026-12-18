using System;

namespace Rayon;

public enum Fixture { Door,Academy,Medical,Engineering,Command,Projector,Galaxy,Cargo,Supply,Power,Storage }

public static class ShipEquipment
{
    // Workshop paths are local constants. Neither the network nor the archive supplies a path.
    const string Misc="kingpommes/starwars/misc/",Rogue="lordtrilobite/starwars/props/";
    static readonly string[] Names=[
        Misc+"blastdoor01b",Misc+"bridge_console1",Misc+"bridge_console2",Misc+"bridge_console3",
        Misc+"bridge_console4",Misc+"conference_table_emitter","kingpommes/starwars/venator/galaxy_holo_1",
        Misc+"imp_crate_single_closed",Rogue+"crate_yavin01_phys",Rogue+"kyber_canister_phys",Rogue+"kyber_crate_phys"
    ];
    public static string Path(Fixture f)=>"mount://gmod/models/"+Names[(int)f]+".mdl.vmdl";
    public static Fixture Console(int room)=>room switch {
        2=>Fixture.Academy,3=>Fixture.Medical,4=>Fixture.Engineering,6 or 8=>Fixture.Academy,
        5=>Fixture.Storage,1 or 7=>Fixture.Projector,_=>Fixture.Command
    };
    public static Fixture? Dock(Port port)=>port.Shape switch {
        "crate" or "held"=>port.Id==0?Fixture.Cargo:Fixture.Supply,
        "armory"=>Fixture.Storage,"cadet"=>Fixture.Academy,"wardrobe"=>Fixture.Command,
        "beacon"=>Fixture.Power,"console"=>port.Key switch {
            "desk" or "launch"=>Fixture.Projector,"radio"=>Fixture.Command,"store"=>Fixture.Storage,
            "power" or "node"=>Fixture.Engineering,_=>Fixture.Academy
        },
        _=>null
    };

    // Cut the camera boom before it crosses a closed door. Imported door
    // brushes are disabled, so the BSP trace alone cannot protect the sightline.
    public static float Boom(Point3 start,Point3 end,float[] openings)
    {
        if(openings==null || openings.Length!=Passage.Doors.Length)return 0;
        float limit=1;
        for(int i=0;i<openings.Length;i++)
        {
            var h=Passage.Doors[i];
            float bottom=h.Z+h.H*openings[i];
            if(openings[i]>=1||Math.Max(start.Z,end.Z)<bottom-6 || Math.Min(start.Z,end.Z)>h.Z+h.H+6)continue;
            var wall=new Barrier(h.At,h.W,h.D,h.H*(1-openings[i]));
            float t=wall.Hit(start-new Point3(0,0,bottom),end-start,6);
            limit=Math.Min(limit,t);
        }
        return Math.Clamp(limit,0,1);
    }
}
