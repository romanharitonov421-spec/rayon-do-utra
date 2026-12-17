using System;

namespace Rayon;

public static class CombatEffects
{
    public static int Key(Flash ev,int listener)
    {
        return ev.Kind switch {
            Effect.Fire=>ev.Value<0?5:ev.Value,
            Effect.Deflect=>6,Effect.Reload=>7,Effect.Kill=>8,Effect.Pulse=>9,
            Effect.Hurt or Effect.Down when ev.Owner==listener=>10,
            Effect.Lock=>11,Effect.Critical or Effect.Hit when ev.Owner==listener=>12,
            _=>-1
        };
    }
    public static short[] MakeNoise(int key)
    {
        int count=key switch {8 or 9=>8100,1 or 4=>5200,7 or 10=>3400,12=>900,_=>2350};
        var data=new short[count];
        var random=new Random(404+key);
        double filtered=0,phase=0;
        for(int i=0;i<count;i++)
        {
            double u=(double)i/count,raw=random.NextDouble()*2-1;
            filtered+=(raw-filtered)*(key==8?.09:.26);
            double impulse=Math.Min(1,u*42)*(1-u)*(1-u);
            double frequency=key switch {1=>3200,2=>690,3=>2110,5=>1170,6=>3680,9=>560,_=>1560};
            phase+=Math.PI*2/22050*(frequency*Math.Exp(-u*6)+120+raw*66);
            double s=key switch {
                4=>filtered*(1-Math.Abs(2*u-1))*2.4,
                7=>raw*(Math.Exp(-u*46)+Math.Exp(-Math.Abs(u-.51)*63)*2),
                8=>filtered*3.1+raw*.13,10=>filtered*2.35,
                11 or 12=>raw*.6+filtered*.42,
                _=>Math.Sin(phase)*.53+raw*.17+filtered*.7};
            data[i]=(short)(Math.Clamp(s*impulse,-1,1)*19000);
        }
        return data;
    }
}
