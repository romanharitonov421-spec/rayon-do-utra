using System;
using System.Linq;
using Sandbox;

namespace Rayon;

internal sealed partial class Client
{
    float cameraZ,fixtureZ;
    bool enclosed;
    Itinerary nav;
    float refreshAt;
    internal void SetMapFlags(int flags)
    {
        if(nav!=null){nav.Flags=flags;refreshAt=0;}
    }
    string WalkGuide()
    {
        if(Input.Keyboard.Pressed("g"))nav.Cycle(Input.Keyboard.Down("shift"));
        if(nav.Target==null || nav.Steps.Count==0)return nav.Hint()+"   /   M   Карта";
        var next=nav.Next();
        if(next.Action!="" && (next.At-me.Feet).Length()<80 || (nav.Target.At-me.Feet).Length()<38)
            return nav.Target.Name+"   /   "+nav.Hint()+"   /   M";
        var action=next.Action!=""?next.Action:nav.Target.Name;
        return Direction(new Port("guide",next.At.Flat(),action))+"\n"+nav.Hint()+"    /    M   Карта";
    }
    void CabinView(Point3 feet)
    {
        int first=modelCount;
        var center=feet.Flat();
        foreach(int sign in new[]{-1,1})
        {
            Box(center+new P(sign*44,0),feet.Z+47,5,92,98,Dark);
            Box(center+new P(0,sign*44),feet.Z+47,92,5,98,Dark);
            Box(center+new P(sign*41,0),feet.Z+73,2,86,3,Aqua);
            Box(center+new P(0,sign*41),feet.Z+73,86,2,3,Aqua);
            Box(center,feet.Z+47+sign*48,92,92,4,"#415F75");
        }
        for(int i=first;i<modelCount;i++)models[i].GameObject.Tags.Add("express");
        hud.Status="VENATOR   /   Экспресс";
        hud.Events="Высота   "+Passage.DeckName(feet.Z);
        hud.Hint="Ожидайте остановки";
        hud.Guide="";
    }

    // Imported Source 1 brushes may be separate objects or omitted. Replace
    // only individual leaves and platforms matching the surveyed bounds.
    void PrepareWalk()
    {
        foreach(var obj in host.Scene.GetAllObjects(true).ToArray())
        {
            if(!obj.Enabled || obj==root || obj==host.GameObject || obj.Children.Count!=0)continue;
            var bounds=obj.GetBounds();
            var size=bounds.Size;
            var c=bounds.Center;
            if(size.z<69 || size.z>150 || size.x>330 || size.y>330)continue;
            bool platform=Passage.Shafts.Any(s=>s.Distance(new P(c.x,c.y))<4 && Math.Abs(c.z+3911)<6 &&
                Math.Abs(size.x-256)<6 && Math.Abs(size.y-256)<6);
            if(platform || Passage.Doors.Any(h=>Math.Abs(c.z-h.Z-h.H*.5f)<4 &&
                Math.Abs(size.z-h.H)<6 && Math.Abs(Math.Min(size.x,size.y)-Math.Min(h.W,h.D))<6 &&
                Math.Abs(h.Depth(new(c.x,c.y)))<5 && h.Across(new(c.x,c.y))<Math.Max(h.W,h.D)/2 &&
                size.x<=h.W+6 && size.y<=h.D+6))obj.Enabled=false;
        }
        var start=Passage.Spawn;
        if(Sweep(start,start.Flat())==null)throw new InvalidOperationException("Нет пола в точке появления");
        if(host.Navigation is Transit nav)
        {
            nav.Sweep=Sweep;
            nav.Sight=(a,b)=>!host.Scene.Trace.Ray(Vec(a)+Vector3.Up*52,Vec(b)+Vector3.Up*52).Run().Hit;
        }
        camera=start.Flat();cameraZ=start.Z;
        GarrisonHost.TraceStage("walk.ready");
    }

    Point3? Sweep(Point3 from,P target)
    {
        Vector3 start=Vec(from),end=new(target.X,target.Y,from.Z);
        bool Clear(Vector3 a,Vector3 b)
        {
            var hit=host.Scene.Trace.Ray(a,b).Size(new Vector3(-14,-14,0),new Vector3(14,14,70)).Run();
            return !hit.Hit && !hit.StartedSolid;
        }
        var up=Vector3.Up*18;
        if(!Clear(start,end))
        {
            if(!Clear(start,start+up) || !Clear(start+up,end+up))return null;
            end+=up;
        }
        var floor=host.Scene.Trace.Ray(end,end-Vector3.Up*58)
            .Size(new Vector3(-14,-14,0),new Vector3(14,14,70)).Run();
        if(floor.StartedSolid || !floor.Hit || floor.Normal.z<.67f)return null;
        return new(target,floor.EndPosition.z+1);
    }
    void DrawWalk(Frame f)
    {
        if(fight!=null)ClearBattle();
        if(cell!=-2)
        {
            root.WorldPosition=Vector3.Zero;
            root.WorldScale=Vector3.One;
            root.WorldRotation=Rotation.Identity;
            cell=-2;
        }
        modelCount=fixedCount=wordCount=0;
        uniforms.Parts.Clear();
        nativeCount=cloneCount=0;
        var feet=me?.Feet??Passage.Spawn;
        var at=feet.Flat();
        if(enclosed!=(me?.InPod==true))
        {
            enclosed=!enclosed;
            if(enclosed)eye.RenderTags.Add("express");
            else eye.RenderTags.Remove("express");
        }
        if(enclosed)
        {
            CabinView(feet);
            EndUniforms();HideUnused();
            return;
        }
        foreach(var pad in Express.Pads)
        {
            if((pad-feet).Length()>480)continue;
            Box(pad.Flat(),pad.Z+1,60,60,2,Orange);
            Label(pad.Flat(),pad.Z+72,pad.Z<0?"Экспресс • мостик":"Экспресс • палуба 4",White);
        }
        for(int i=0;i<Passage.Doors.Length;i++)
        {
            var h=Passage.Doors[i];
            if(Math.Abs(feet.Z-h.Z)>350 || at.Distance(h.At)>1600)continue;
            float height=h.H*(1-f.Hatches[i]);
            if(height>1)
            {
                DrawHatch(h,height,Navigator.Allowed(nav.Flags,h.Room));
            }
            if(h.Level(feet) && at.Distance(h.At)<290)
                Label(h.At+h.Axis*(Math.Sign(h.Depth(at))*(h.Service<0?-1:1)*(Math.Min(h.W,h.D)/2+2)),h.Z+87,h.Title,White);
            if(h.Room>0 && at.Distance(h.At)<920)
            {
                var t=h.Terminal.Flat();
                if(h.Room is 6 or 8)
                {
                    for(int j=0;j<3;j++)
                    {
                        var station=t+new P((j-1)*40,0);
                        StationProp(h,station,Passage.Channel(h,at)!=j);
                        if(h.Level(feet) && at.Distance(station)<180)
                            Label(station,h.Z+63,h.Room==6?Rules.Names[j]:"Узел "+(j+1),White);
                    }
                    continue;
                }
                StationProp(h,t,Navigator.Allowed(nav.Flags,h.Room));
                if(at.Distance(t)<200 && h.Level(feet))Label(t,h.Terminal.Z+70,h.Room==1?"Ангар":h.Room==7?"Место появления":h.Room<9?Station.Functions[h.Room]:"Каюта",White);
            }
        }
        for(int i=0;i<f.Elevators.Length;i++)
        {
            var center=Passage.Shafts[i];
            float z=f.Elevators[i];
            Box(center,z-7,256,256,14,"#384C5F");
            foreach(int sign in new[]{-1,1})
                Box(center+new P(118*sign,0),z+1,5,238,2,Aqua);
        }
        if(Math.Abs(feet.Z+3408)<260 && at.Distance(new(-6112,-576))<2200)
        {
            fixtureZ=-3407;
            foreach(var t in points)
            {
                if(t.Key is "door" or "exit" or "panel" or "base" or "round")continue;
                Draw(t with { At=ShipLayout.Cells[0].World(t.At).Flat() },at);
            }
            fixtureZ=0;
        }
        foreach(var q in f.Crew)
        {
            if(q.InPod || q.Id==id || Math.Abs(q.Feet.Z-feet.Z)>350)continue;
            DrawUniform(q with { At=q.Feet.Flat() },false,q.Feet.Z);
            if(q.Feet.Flat().Distance(at)<420)Label(q.Feet.Flat(),q.Feet.Z+86,DisplayTag(q),Aqua);
        }
        DrawGuide(feet);
        EndUniforms();HideUnused();
        hud.Status="VENATOR   /   "+(me?.Room>0?Station.Rooms[me.Room]:"Коридоры")+"   /   "+Passage.DeckName(feet.Z);
        hud.Events=string.Join("\n",new[]{beacon?Briefing.Assignment(nav.Flags):"",f.Duty,f.Sortie,f.Posts}.Where(x=>x.Length>0));
    }
    void WalkControls(bool use,bool shift)
    {
        if(enclosed)return;
        if(Input.Keyboard.Pressed("f6"))
        {
            beacon=!beacon;
            if(beacon && nav.Goals.Any(g=>g.Key=="round"))nav.Select("round");
            GarrisonHost.TraceStage(beacon?"guide.on":"guide.off");
        }
        if(use)host.Send("use",shift?1:0);
        if(Input.Keyboard.Pressed("r"))host.Send("drop");
        int door=Passage.Call(me.Feet,yaw);
        int car=Passage.Riding(me.Feet);
        hud.Hint=Express.Nearby(me.Feet)>=0?"E   •   Экспресс":car>=0?"Лифт   •   E вверх   /   Shift + E вниз":
            door>=0?"E   •   "+Passage.Doors[door].Title:
            me.Room>0?"E   •   Терминал   /   Shift + E":
            Passage.BattleEntry(me.Feet)?"B   •   Боевой отсек":
            "M   Карта     U   Камера     F6   Проводник     F3   Задания";
        hud.Guide=car>=0 && nav.Target==null?"1 Склад   2 Академия   3 Переход   4 Медблок   5 Штаб":
            WalkGuide();
    }
}
