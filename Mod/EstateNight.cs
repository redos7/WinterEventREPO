using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        // These lights have no other animation owners. Never take over a stage,
        // puzzle, fire, or railway signal. Capture levels after FestiveLights.Awake.
        sealed class NightLamp
        {
            readonly Light Lamp;
            internal readonly Vector3 At;
            readonly float level;
            readonly Color tint, glass, emission;
            readonly MeshRenderer pane;
            readonly MaterialPropertyBlock block;
            float previous = 1;

            internal NightLamp(Light light, bool post = false)
            {
                Lamp = light; At = light.transform.localPosition;
                level = light.intensity; tint = light.color;
                if (!post) return;
                pane = light.GetComponent<MeshRenderer>();
                if (!pane) return;
                var paint = pane.sharedMaterial;
                glass = paint.color;
                emission = paint.HasProperty("_EmissionColor") ? paint.GetColor("_EmissionColor") : Color.black;
                block = new MaterialPropertyBlock();
                pane.GetPropertyBlock(block);
            }
            internal void Set(float power, float frost = 0)
            {
                if (!Lamp || (power == previous && power == 1 && frost == 0)) return;
                previous = power;
                Lamp.intensity = level * power;
                Lamp.color = Color.Lerp(tint, Glacier, frost);
                if (!pane) return;
                Color c = Color.Lerp(new Color(.09f,.12f,.18f),glass,power);
                block.SetColor("_Color",c); block.SetColor("_BaseColor",c);
                block.SetColor("_EmissionColor",emission * power);
                pane.SetPropertyBlock(block);
            }
        }

        readonly List<NightLamp> shore = new List<NightLamp>(), paths = new List<NightLamp>(),
            wells = new List<NightLamp>(), shelves = new List<NightLamp>();
        static readonly Color Glacier = new Color(.46f,1,.91f), SnowLight = new Color(.67f,.88f,1), Candle = new Color(1,.74f,.32f);
        readonly Transform[] lanterns = new Transform[7];
        ParticleSystem glints;
        readonly ParticleSystem.Particle[] flecks = new ParticleSystem.Particle[640];
        int used;

        // (2.34.19) Behind the loading screen a section a step (HallStaging); otherwise all at once, as before.
        void Start() => HallStaging.Run(StartSteps(), "estate life");
        System.Collections.IEnumerator StartSteps()
        {
            if (hall == null) yield break;
            foreach (var light in GetComponentsInChildren<Light>(true))
            {
                if (light.name == "Grounds lamp")
                {
                    var lamp = new NightLamp(light,true);
                    var offset = lamp.At - PondCentre;
                    (Mathf.Abs(offset.x) < 10 && Mathf.Abs(offset.z) < 7 ? shore : paths).Add(lamp);
                }
                else if (light.name.StartsWith("Ice well ",StringComparison.Ordinal)) wells.Add(new NightLamp(light));
                else if (light.name.StartsWith("Archive shelf ",StringComparison.Ordinal)) shelves.Add(new NightLamp(light));
            }
            shore.Sort((a,b) => Bearing(a.At).CompareTo(Bearing(b.At)));
            using (LoadTrace.Mark("night MakeWinterScenes")) MakeWinterScenes();
            yield return null;
            using (LoadTrace.Mark("night BuildParlours")) BuildParlours();
            yield return null;
            using (LoadTrace.Mark("night BuildPhotoBooth")) BuildPhotoBooth();
            yield return null;
            using (LoadTrace.Mark("night MakeLanterns")) MakeLanterns();
            yield return null;
            var shader = Shader.Find("Sprites/Default");
            if (!shader || !shader.isSupported) yield break;
            var mask = new Texture2D(48,48,TextureFormat.RGBA32,false) { name = "Winter glint", wrapMode = TextureWrapMode.Clamp };
            owned.Add(mask);
            for (int y=0; y<48; y++) for (int x=0; x<48; x++)
            {
                float u = Mathf.Abs(x-23.5f)/23.5f, v = Mathf.Abs(y-23.5f)/23.5f, r = u*u+v*v;
                float a = Mathf.Exp(-27*r) + .32f*Mathf.Exp(-4*r) + Mathf.Exp(-22*Mathf.Min(u,v))*Mathf.Clamp01(1-r);
                mask.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(a)));
            }
            mask.Apply(false,true);
            var finish = new Material(shader) { name = "Winter glints", mainTexture = mask };
            owned.Add(finish);
            glints = MakeParticles("Estate night glints",finish,flecks.Length);
            MakeDrift(shader);
        }
        ParticleSystem MakeParticles(string name,Material finish,int capacity)
        {
            var system = Child(transform,name,O).gameObject.AddComponent<ParticleSystem>();
            system.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main; main.playOnAwake = false; main.maxParticles = capacity;
            var emission = system.emission; emission.enabled = false;
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = finish; renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            // Initialise the paused system before the first SetParticles. The
            // shared emitter stays at the hall while a burst can be 70 m away.
            system.Simulate(0,false,true,false);
            renderer.localBounds = new Bounds(V(0,10,-18),V(108,32,112));
            renderer.enabled = hall.Visible;
            return system;
        }
        static readonly Vector3 PondCentre = new Vector3(2,0,-49.8f);
        static float Bearing(Vector3 at) => Mathf.Atan2(at.z-PondCentre.z,at.x-PondCentre.x);
        static float Window(float age,float duration,float inTime,float outTime) =>
            Mathf.SmoothStep(0,1,age/inTime) * Mathf.SmoothStep(0,1,(duration-age)/outTime);

        void Update()
        {
            if (hall != null && hall.Visible) Night(WinterNight.Clock);
            else StopWinterSounds();
        }
        void Night(int clock)
        {
            int last = used; used = 0;
            if (PartyGame.PondPulse(out float power))
            {
                foreach (var lamp in shore) lamp.Set(power,.5f);
            }
            else PondDance(new WinterNight(clock,2));
            PathLights(new WinterNight(clock,3,WinterNight.Short));
            GardenFlight(new WinterNight(clock,4));
            IceWells(new WinterNight(clock,5));
            Ledger(new WinterNight(clock,6));
            WinterScenes(WinterNight.Outdoors(clock));
            FoyerFrost(new WinterNight(clock,8));
            FinishDrift();
            if (glints && (used > 0 || last > 0)) glints.SetParticles(flecks,used);
        }

        void Glint(Vector3 at,float size,Color c,float a)
        {
            if (a <= .01f || used >= flecks.Length) return;
            c.a = Mathf.Clamp01(a);
            flecks[used++] = new ParticleSystem.Particle { position = at, startColor = c, startSize = size * Mathf.Sqrt(a),
                startLifetime = 1, remainingLifetime = 1 };
        }

        // A single draught passes a path lamp. A weak first attempt to relight,
        // a pause, then a steady glow. The surrounding paths stay lit.
        void PathLights(WinterNight e)
        {
            int pick = (int)(e.Sample(1)*paths.Count);
            float t = e.Age, hold = 2.8f + 2*e.Sample(2);
            float dark = Window(t,hold,.34f,.75f) - .36f * Window(t-.48f,.48f,.23f,.25f);
            for (int i=0; i<paths.Count; i++) paths[i].Set(i == pick ? 1-dark : 1);
            if(pick<paths.Count)Puff(paths[pick].At,1.89f,Candle,.48f*Pulse(t-hold+.44f,.98f));
        }

        // A wave of darkness travels around the shore. The returning light runs out
        // onto the rink, sketching a six-armed frost flower before blowing away.
        void PondDance(WinterNight e)
        {
            float t = e.Age;
            int start = (int)(e.Sample(1)*shore.Count), sign = e.Sample(2) < .5f ? -1 : 1;
            for (int i=0; i<shore.Count; i++)
            {
                int rank = (shore.Count+sign*(i-start))%shore.Count;
                float age = t - rank*.69f;
                shore[i].Set(1-Window(age,1.65f,.35f,.51f)+.4f*Pulse(age-1.65f,1.4f));
            }
            if (t < 3 || t > 13) return;
            float turn = e.Sample(3)*Tau + .12f*sign*t;
            for (int arm=0; arm<6; arm++)
            {
                float angle = turn+arm*Tau/6;
                for (int twig=-1; twig<=1; twig++)
                {
                    int steps=twig==0 ? 12 : 5;
                    var ray=Orbit(angle+twig*.86f);
                    var branch=twig==0 ? O : Orbit(angle)*1.82f;
                    for (int k=0; k<=steps; k++)
                    {
                        float age=t-3-.19f*(twig==0 ? k : 7+k);
                        float rise=Mathf.Clamp01((age-4)*.48f);
                        var p=PondCentre+branch+ray*((twig==0?.26f:.24f)*k);
                        p+=V(1.2f*rise,.28f+rise*rise*2+.08f*Mathf.Sin(age*3+arm),0);
                        float glow=Window(age,6.3f,.5f,1.7f);
                        Ribbon(p,Vector3.Cross(ray,Y)*.115f,Glacier,glow*(1-rise),k/(float)steps);
                        if(k==0)continue;
                        Glint(p,.39f,k%3==0 ? Glacier : SnowLight,glow);
                        if(k==steps)Puff(p,1.15f,Glacier,.5f*glow);
                    }
                }
            }
        }

        void MakeLanterns()
        {
            // Curved silk panels, gold star inlays and three strands per tassel.
            var s = new Shape();
            Vector3 Rim(int i,int j)
            {
                float h=j/8f;
                return Orbit(i*Tau/20)*(.145f+.111f*Mathf.Sin(Mathf.PI*h))+Y*(h*.5f);
            }
            for(int i=0;i<20;i++)
            {
                for(int j=0;j<8;j++)
                {
                    var p=Rim(i,j); var q=Rim(i,j+1);
                    s.Quad(j==0||j==7?Red:Lit,p,q,Rim(i+1,j+1),Rim(i+1,j));
                    if(i%2==0)Rod(s,Gold,p,q,.007f,-1,4);
                }
                if(i%4==1)
                {
                    var at=Rim(i,4);
                    var axis=Orbit(i*Tau/20+Tau/4);
                    Sweep(s,Red,at-Y*.117f,O,at+Y*.117f,axis,.026f,.009f);
                    Sweep(s,Red,at-axis*.082f,O,at+axis*.082f,Y,.024f,.011f);
                    Gem(s,Gold,at,.022f);
                }
            }
            Rod(s,Gold,-Y*.024f,O,.159f,.15f,20);
            Rod(s,Gold,Y*.5f,Y*.526f,.15f,.159f,20);
            for(int j=-1;j<=1;j++)
                Rod(s,Red,V(j*.05f,-.2f+.036f*Mathf.Abs(j),0),O,.023f,.01f,7);
            Gem(s,Gold,-Y*.064f,.035f);
            lanterns[0]=Carve(transform,"Wishing lantern",O,s,-.24f,.4f);
            for(int i=1;i<lanterns.Length;i++)lanterns[i]=Instantiate(lanterns[0],transform,false);
            foreach(var lantern in lanterns)Show(lantern,false);
        }
        void GardenFlight(WinterNight e)
        {
            float wind = e.Sample(1)*2-1;
            for (int i=0; i<lanterns.Length; i++)
            {
                float age = e.Age-i*.68f, scale = Window(age,10,.9f,2.6f);
                var lamp = lanterns[i]; Show(lamp,scale>0);
                if (scale<=0) continue;
                float phase = i*2.4f+age*.74f;
                var at = V((i-3)*1.14f+Mathf.Sin(phase)*.46f+wind*age*.38f,
                    2.8f+age*(.54f+age*.096f),-20.4f+1.35f*Mathf.Cos(i*2.4f)+age*.34f);
                Puff(at+Y*.24f,1.4f,Candle,scale*(.19f+.045f*Mathf.Sin(age*9)));
                Glint(at-Y*.18f,.16f,Candle,scale*Wave(4*age+i));
                lamp.localPosition = at;
                lamp.localScale = Vector3.one * scale;
                lamp.localRotation = Quaternion.Euler(6*Mathf.Sin(phase),i*51+age*15,7*Mathf.Cos(phase));
                for (int k=0; k<6; k++)
                {
                    float f = Mathf.Repeat(age*.8f+k/6f,1);
                    Glint(at+Orbit(phase+k)*(.08f+f*.29f)-Y*(f*1.45f),.17f,Candle,scale*Pulse(f,1));
                }
            }
        }

        void IceWells(WinterNight e)
        {
            for (int i=0; i<wells.Count; i++)
            {
                var well = wells[i];
                float t = e.Age-(e.Sample(1)<.5f ? i : wells.Count-1-i)*1.14f;
                float glow = Window(t,5,1.6f,2);
                well.Set(1+glow*1.1f,glow);
                if (glow<=0) continue;
                Puff(well.At-Y*1.92f,2.5f,Glacier,glow*.22f);
                for(int j=0;j<2;j++)
                for(int k=0;k<=28;k++)
                {
                    float f=k/28f, a=Tau*1.5f*f+t+j*Mathf.PI;
                    var p=well.At+Orbit(a)*(.19f+.34f*f)-Y*(2.24f-2*f);
                    Ribbon(p,Orbit(a)*(.069f+.13f*f),Glacier,.48f*glow*Pulse(f,1),f);
                }
                for (int k=0; k<18; k++)
                {
                    float f = Mathf.Repeat(t*.34f+k/18f,1);
                    var spiral = Orbit(f*Tau*1.5f + t + (k%2)*Mathf.PI)*(.19f+.34f*f);
                    Glint(well.At+spiral-Y*(2.24f-2*f),.19f,k%2==0 ? Glacier : SnowLight,glow*Pulse(f,1));
                }
            }
        }

        // A line of gold ink lifts off the open ledger and winds back to a shelf.
        void Ledger(WinterNight e)
        {
            for (int i=0; i<shelves.Count; i++)
            {
                var shelf = shelves[i];
                float t = e.Age-i*2.1f;
                shelf.Set(1+.85f*Pulse(t-2.7f,3.7f));
                if (t < 0 || t > 6) continue;
                for (int k=0; k<28; k++)
                {
                    float f = Mathf.Clamp01((t-k*.07f)/4);
                    var p = Vector3.Lerp(V(-24.44f,1.88f,-12.8f),shelf.At,f);
                    p += Pulse(f,1)*(Y*.54f+Orbit(f*Tau*1.4f+e.Sample(1)*Tau)*.28f);
                    float writing=Pulse(f,1)*(1-k*.024f);
                    Ribbon(p,Y*.047f,Candle,writing,k/27f);
                    Glint(p,k==0?.27f:.12f,Candle,writing);
                    if(k==0)Puff(p,.56f,Candle,.4f*writing);
                }
            }
        }
    }
}
