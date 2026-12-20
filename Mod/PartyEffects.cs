using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Object=UnityEngine.Object;

namespace StarlightCabaret
{
    // Room-local and collider-free. Each group shares its mesh and material
    // across actors. Markers are reused as roles change during the round.
    internal sealed class PartyEffects
    {
        sealed class Pool
        {
            readonly GameObject model;
            readonly List<GameObject> copies=new List<GameObject>();
            int used;
            internal Pool(GameObject template)
            {
                model=template;
                copies.Add(model);
                model.SetActive(false);
            }
            internal void Place(Vector3 at,Quaternion rotation,float height=1f)
            {
                if (used==copies.Count) copies.Add(Object.Instantiate(model,model.transform.parent));
                var go=copies[used++];
                if (!go.activeSelf) go.SetActive(true);
                go.transform.SetPositionAndRotation(at,rotation);
                go.transform.localScale=new Vector3(1,height,1);
            }
            internal void Finish()
            {
                for (int i=used;i<copies.Count;i++) if (copies[i].activeSelf) copies[i].SetActive(false);
                used=0;
            }
        }

        readonly Transform root;
        readonly List<Object> owned=new List<Object>();
        readonly AudioSource[] voices=new AudioSource[12];
        readonly Pool star;
        readonly ParticleSystem sparks;
        Pool frozen,safe,runners;
        readonly HashSet<int> marked=new HashSet<int>();
        int lastBell;
        string phase,rinkMode;
        GameObject rink;
        static readonly Quaternion Flat=Quaternion.Euler(90,0,0);

        internal PartyEffects(Transform venue)
        {
            root=new GameObject("Estate game effects").transform;
            root.SetParent(venue,false);
            var red=Glow(new Color(1,.044f,.028f));
            var shape=new QuestKit();
            var outline=new Vector3[11];
            for (int i=0;i<outline.Length;i++)
            {
                float a=i*Mathf.PI/5;
                outline[i]=new Vector3(Mathf.Sin(a),Mathf.Cos(a),0)*(i%2==0?.265f:.114f);
                if (i%2==0 && i<10) shape.Tube(new[]{Vector3.zero,outline[i]*.87f},.036f);
            }
            shape.Tube(outline,.028f);
            shape.Cylinder(Vector3.zero,Quaternion.identity,.095f,.064f);
            star=new Pool(shape.Make(root,red,"Chaser star",owned));
            var shader=Shader.Find("Sprites/Default");
            if (shader && shader.isSupported)
            {
                var mat=new Material(shader){name="Tag sparks"};
                owned.Add(mat);
                var burst=new GameObject("Tag sparks");
                burst.transform.SetParent(root,false);
                sparks=burst.AddComponent<ParticleSystem>();
                sparks.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=sparks.main;
                main.simulationSpace=ParticleSystemSimulationSpace.World;
                main.playOnAwake=false; main.maxParticles=128; main.gravityModifier=.32f;
                var emission=sparks.emission; emission.enabled=false;
                var size=sparks.sizeOverLifetime; size.enabled=true;
                size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,1,1,0));
                var renderer=burst.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial=mat; renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                sparks.Play();
            }
        }
        Material Glow(Color colour) => QuestReplaceKit.Lit(colour,.15f,.4f,colour*1.75f,owned);

        void Rink()
        {
            rink=new GameObject("Tag rink");
            rink.transform.SetParent(root,false);
            var amber=Glow(new Color(1,.60f,.16f));
            var aqua=Glow(new Color(.20f,.85f,1));
            var r=PartyGame.Pond;
            var edge=new QuestKit();
            void Run(Vector3 start,Vector3 end)
            {
                int n=Mathf.CeilToInt(Vector3.Distance(start,end)*2);
                for (int i=0;i<n;i++)
                {
                    var p=Vector3.Lerp(start,end,i/(float)n);
                    Grounds.SnowTop(root.TransformPoint(p),out float top);
                    if (!float.IsNaN(top)) p.y=top-root.position.y;
                    edge.Box(p+Vector3.up*.12f,new Vector3(.10f,.10f,.10f),Quaternion.Euler(45,45,0));
                    if (i%6==0) edge.Box(p+Vector3.up*.30f,new Vector3(.033f,.40f,.033f));
                }
            }
            var a=new Vector3(r.xMin,0,r.yMin);
            var b=new Vector3(r.xMax,0,r.yMin);
            var c=new Vector3(r.xMax,0,r.yMax);
            var d=new Vector3(r.xMin,0,r.yMax);
            Run(a,b); Run(b,c); Run(c,d); Run(d,a);
            edge.Make(rink.transform,amber,"Pond boundary",owned);

            var ring=new QuestKit();
            ring.Ring(Vector3.up*.1f,Flat,.34f,.017f);
            runners=new Pool(ring.Make(rink.transform,aqua,"Runner",owned));
            ring.Ring(Vector3.up*.2f,Flat,.36f,.023f);
            safe=new Pool(ring.Make(rink.transform,amber,"Tag protection",owned));
        }

        void Ice()
        {
            var aqua=Glow(new Color(.20f,.85f,1));
            // Eight facets and ice needles around a frozen player. The translucent
            // centre leaves their face and costume visible to rescuers.
            var rim=new QuestKit();
            for (int i=0;i<8;i++)
            {
                var q=Quaternion.Euler(0,45*i,0);
                var foot=q*Vector3.forward*.53f;
                float height=1.62f+.22f*(i%3);
                rim.Box(foot+Vector3.up*(height/2),new Vector3(.033f,height,.033f),q);
                rim.Box(foot+Vector3.up*height,new Vector3(.10f,.10f,.10f),q*Quaternion.Euler(0,0,45));
                rim.Box(foot+Vector3.up*.26f,new Vector3(.14f,.52f,.14f),q*Quaternion.Euler(17,0,0));
            }
            rim.Ring(Vector3.up*.12f,Flat,.53f,.044f,8);
            rim.Ring(Vector3.up*1.6f,Flat,.53f,.022f,8);
            var cage=rim.Make(rink.transform,aqua,"Frozen guest",owned);
            var shader=Shader.Find("Sprites/Default");
            if (shader && shader.isSupported)
            {
                var sheet=new QuestKit();
                sheet.Cylinder(Vector3.up*.81f,Flat,.53f,1.6f,8);
                var mat=new Material(shader){name="Rink ice",color=new Color(.24f,.72f,1,.32f)};
                owned.Add(mat);
                sheet.Make(cage.transform,mat,"Frost",owned);
            }
            frozen=new Pool(cage);
        }

        void Chime(string name,float volume,Vector3 at)
        {
            var camera=Camera.main;
            if (camera && (at-camera.transform.position).sqrMagnitude>21*21) return;
            var clip=CabaretPlugin.Active?.Foley?.WinterCue(name);
            if (!clip) return;
            for (int i=0;i<voices.Length;i++)
            {
                var voice=voices[i];
                if (voice && voice.isPlaying) continue;
                if (!voice)
                {
                    var go=new GameObject("Game bell");
                    go.transform.SetParent(root,false);
                    voice=go.AddMapSound();
                    voice.playOnAwake=false; voice.spatialBlend=1;
                    voice.minDistance=2; voice.maxDistance=21;
                    voice.rolloffMode=AudioRolloffMode.Linear; voice.dopplerLevel=0;
                    voices[i]=voice;
                }
                voice.transform.position=at;
                voice.clip=clip; voice.volume=volume; voice.Play();
                break;
            }
        }

        void Burst(Vector3 at,Color tint)
        {
            if (!sparks) return;
            sparks.transform.position=at;
            for (int i=0;i<20;i++)
            {
                float angle=i*Mathf.PI*.1f;
                var v=new Vector3(Mathf.Cos(angle),.13f+.34f*(i%4),Mathf.Sin(angle));
                sparks.Emit(new ParticleSystem.EmitParams {
                    position=at+v*.2f, velocity=v*1.9f, startLifetime=.48f+.07f*(i%3),
                    startColor=i%3==0?Color.white:tint, startSize=.062f, rotation=i*27
                },1);
            }
        }
        internal void Frame(JObject p,int me,int seconds)
        {
            string mode=(string)p["mode"];
            bool hide=mode=="hide",freeze=mode=="freeze";
            // Several snapshots may be received between renders, skipping
            // the idle frame which normally releases the preceding rink.
            if (mode!=rinkMode)
            {
                rinkMode=mode;
                phase=null;
                marked.Clear();
                if (!hide && runners==null) Rink();
                if (freeze && frozen==null) Ice();
                if (rink) rink.SetActive(!hide);
            }
            var clock=(string)p["phase"];
            bool playing=phase=="play" && clock=="play";
            if (phase!=clock)
            {
                if (clock=="play") CabaretPlugin.Active?.Foley?.PlayNote(3,.65f);
                phase=clock;
                lastBell=int.MaxValue;
            }
            // One slot per quarter-second. Even a full 30-player group can
            // hear every nearby hider once per cycle without stacking attacks.
            int slot=Mathf.CeilToInt(PartyGame.TimeLeft(p)*4);
            bool bells=hide && clock=="play" && seconds<=30 && slot<lastBell;
            if (bells) lastBell=slot;
            var camera=Camera.main;
            var facing=camera ? camera.transform.rotation : Quaternion.identity;
            if (!(p["players"] is JArray players)) return;
            for (int i=0;i<players.Count;i++)
            {
                int actor=(int)players[i];
                bool chaser=PartyGame.Has(p,"chasers",actor);
                // Several freezes, rescues or catches can share a tick. The
                // snapshot has only one last target, so compare each role.
                bool icy=freeze && PartyGame.Has(p,"frozen",actor);
                bool changed=(freeze?icy:chaser) ? marked.Add(actor) : marked.Remove(actor);
                if (playing && changed && (freeze || chaser) &&
                    NativeCabaretClient.PlayerRow(actor)?["position"] is JArray position)
                {
                    var centre=StageRoles.V(position);
                    Burst(centre,icy?DeskKit.Cold:DeskKit.Gold);
                    Chime("stall-bell-ring",.6f,centre);
                }
                // Stagger the hiders' bells. They are emitted at the last known
                // position with normal distance falloff, never as a direction pin.
                if (bells && !chaser && (slot+i*13)%32==0 &&
                    NativeCabaretClient.PlayerRow(actor)?["position"] is JArray at)
                    Chime("route-sleigh-bells",.34f,StageRoles.V(at));
                if (actor==me || hide && !chaser) continue;
                var view=NativeCabaretClient.FindGuest(actor);
                if (!view || !view.gameObject.activeInHierarchy) continue;
                bool low=(bool?)NativeCabaretClient.PlayerRow(actor)?["crouched"]==true;
                if (chaser)
                {
                    float bob=.06f*Mathf.Sin(4*Time.unscaledTime+actor);
                    star.Place(view.position+Vector3.up*((low?1.72f:2.38f)+bob),facing);
                }
                else if (icy) frozen.Place(view.position,Quaternion.identity,low?.7f:1);
                else if (PartyGame.Has(p,"immune",actor)) safe.Place(view.position,Quaternion.identity);
                else runners.Place(view.position,Quaternion.identity);
            }
            star.Finish(); safe?.Finish(); runners?.Finish(); frozen?.Finish();
        }

        internal void Dispose()
        {
            if (root) Object.Destroy(root.gameObject);
            foreach (var asset in owned) if (asset) Object.Destroy(asset);
            owned.Clear();
        }
    }
}
