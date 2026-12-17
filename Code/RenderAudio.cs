using Sandbox;
using System;
using System.Collections.Generic;

namespace Rayon;

// Short non-musical mechanical impacts and discharge noises. No external sound pack.
internal sealed class BattleSound
{
    readonly Dictionary<int,short[]> samples=new();
    readonly List<SoundHandle> voices=new();
    float nextImpact;
    public void Stop()
    {
        foreach(var handle in voices)if(handle.IsValid)handle.Stop();
        voices.Clear();
    }
    public void Play(Flash ev,int listener,P at)
    {
        int key=CombatEffects.Key(ev,listener);
        if(key<0 || (key==12&&Time.Now<nextImpact))return;
        if(key==12)nextImpact=Time.Now+.08f;
        voices.RemoveAll(h=>!h.IsValid||!h.IsPlaying);
        if(voices.Count>=10)return;
        if(!samples.TryGetValue(key,out var data))
        {
            data=CombatEffects.MakeNoise(key);
            samples.Add(key,data);
        }
        bool local=listener==ev.Owner;
        float volume=local?.38f:Math.Clamp(215/(at.Distance(ev.At.Flat())+500),.05f,.28f);
        using var stream=new SoundStream(22050,1);
        stream.WriteData(data.AsSpan());
        var voice=stream.Play(volume);
        stream.Close();
        if(voice==null)return;
        voice.ListenLocal=true;
        voice.DistanceAttenuation=false;
        voice.Position=Vector3.Zero;
        voices.Add(voice);
    }
}
