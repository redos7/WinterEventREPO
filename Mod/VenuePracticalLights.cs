using System.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed class VenuePracticalLights
    {
        static float Noise(float time, float seed) => 2f * Mathf.PerlinNoise(time, seed) - 1f;

        // A fire's slow fluctuations drive both its light pool and the height of all its tongues.
        static float Burn(float t, float seed) =>
            .68f * Noise(t * 1.65f, seed) + .32f * Noise(t * 4.2f, seed + 5.3f);

        const float HearthSeed = 4.37f, BrazierSeed = 29.61f;

        sealed class Flame
        {
            readonly Mesh mesh;
            readonly Vector3[] rest, vertices;
            readonly (float Level, Vector3 Center, int[] Indices)[] rings;
            readonly float height, seed, travelTime;
            readonly Quaternion toFlame;
            readonly bool candle, courtyard;
            readonly int candleIndex;
            readonly FlameSurface.Flipbook film;
            internal readonly Renderer Drawn; // (FireWorld hides the tongues it redraws: those are not animated.)

            public Flame(Transform transform, int index, Material animatedFire)
            {
                Drawn = transform.GetComponent<Renderer>();
                mesh = transform.GetComponent<MeshFilter>().sharedMesh;
                mesh.MarkDynamic();
                rest = mesh.vertices;
                vertices = new Vector3[rest.Length];
                var bounds = mesh.bounds;
                height = bounds.size.y;
                candle = transform.name.StartsWith("Candle wick ");
                courtyard = transform.name.StartsWith("Brazier ");
                if (candle) candleIndex = int.Parse(transform.name.Substring("Candle wick ".Length)) - 1;
                else if (animatedFire && transform.GetComponent<MeshRenderer>().sharedMaterial == animatedFire)
                    film = new FlameSurface.Flipbook(mesh, index, animatedFire.mainTexture);
                seed = 2.73f + index * 1.87f;
                travelTime = candle ? .082f : .15f + height * .32f;
                // The authored tongues have different yaw angles. A gust should still
                // bend neighbouring tongues in the same direction across the fire bed.
                toFlame = Quaternion.Inverse(transform.localRotation);
                rings = Enumerable.Range(0, rest.Length).GroupBy(i => rest[i].y).Select(ring =>
                {
                    var indices = ring.ToArray();
                    var ringBounds = new Bounds(rest[indices[0]], Vector3.zero);
                    foreach (int i in indices) ringBounds.Encapsulate(rest[i]);
                    return ((ring.Key - bounds.min.y) / height, ringBounds.center, indices);
                }).ToArray();
                bounds.Expand(Vector3.one * height * 1.25f);
                mesh.bounds = bounds;
            }

            public void Update(float time, float hearthBurn, float brazierBurn, Vector3 outdoorWind)
            {
                float burn = candle ? Candle(time, candleIndex) - 1f : courtyard ? brazierBurn : hearthBurn;
                float stretch = candle ? 1.15f * burn : .34f * burn + .27f * Noise(time * 2.53f, seed);
                foreach (var ring in rings)
                {
                    float w = ring.Level;
                    float strength = w * (.28f + .72f * w);
                    // Sample the same disturbance progressively later towards the tip:
                    // the belly swells first, then the hot gas carries the curl upwards.
                    float rising = (time - w * travelTime) * (candle ? 4.3f : 3.4f);
                    float curl = Noise(rising, seed + 3.3f);
                    float cross = Noise(rising * 1.31f, seed + 7.7f);
                    float expansion = Noise(rising * 1.17f, seed + 12.6f);
                    float span = height * strength * (candle ? .14f : .39f);
                    var bend = new Vector3(curl * span, height * strength * stretch, cross * span * .74f);
                    if (courtyard) bend += (toFlame * outdoorWind) * (height * strength * .35f);
                    float width = 1f + w * ((candle ? .105f : .35f) * expansion - .40f * stretch);
                    foreach (int i in ring.Indices)
                    {
                        Vector3 v = rest[i];
                        v.x = ring.Center.x + (v.x - ring.Center.x) * width + bend.x;
                        v.z = ring.Center.z + (v.z - ring.Center.z) * width + bend.z;
                        v.y += bend.y;
                        vertices[i] = v;
                    }
                }
                mesh.SetVertices(vertices, 0, vertices.Length, UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
                film?.Animate(time);
            }
        }

        sealed class Spark
        {
            internal readonly Transform ember;
            readonly Vector3 origin, scale;
            readonly bool courtyard;
            readonly float seed, period;
            int cycle = -1;
            float duration, rise;
            Vector3 drift;

            public Spark(Transform transform, int index)
            {
                ember = transform;
                origin = ember.localPosition;
                scale = ember.localScale;
                courtyard = ember.name.StartsWith("Brazier ");
                seed = 2.41f + index * 1.618f;
                period = 2.35f + .29f * (index % 7);
            }

            public void Update(float time, Vector3 outdoorWind)
            {
                float clock = time / period + seed;
                int next = Mathf.FloorToInt(clock);
                if (next != cycle)
                {
                    cycle = next;
                    // Each fresh coal has its own mass, lifetime and escape angle.
                    float sample = next * 1.83f + .27f;
                    duration = .65f + .75f * Mathf.PerlinNoise(sample, seed);
                    rise = (courtyard ? 1.24f : .61f) * (.63f + .62f * Mathf.PerlinNoise(sample, seed + 3.9f));
                    drift = new Vector3(Noise(sample, seed + 7.1f), 0f, Noise(sample, seed + 9.8f)) * .34f;
                }
                float age = (clock - next) * period / duration;
                if (age >= 1f) { ember.localScale = Vector3.zero; return; }
                float lift = age * (1.4f - .4f * age);
                float bend = age * age;
                float swirl = Mathf.Sin(6f * age + seed + cycle);
                Vector3 offset = drift * age + new Vector3(swirl * .10f, 0f, Mathf.Cos(seed + 5f * age) * .09f) * age;
                if (courtyard) offset += outdoorWind * (.42f * bend);
                offset.y = rise * lift;
                ember.localPosition = origin + offset;
                ember.localRotation = Quaternion.Euler(24f * swirl, 0f, 35f * Mathf.Sin(seed + 4f * age));
                float fade = Mathf.Clamp01(age * 13f) * (1f - Mathf.SmoothStep(0f, 1f, age));
                ember.localScale = scale * (.84f * fade);
            }
        }

        readonly Flame[] flames;
        readonly Spark[] sparks;
        readonly Material[] banks;
        readonly Color[] emissions,tints;
        readonly Material[] stars;
        readonly Color[] starlight;
        readonly (Light Lamp, float Intensity, Color Tint, bool Tree, bool Hearth)[] pools;
        readonly Light[] hallLamps;
        readonly float[] hallIntensities;
        readonly Transform moon,cirrus,aurora,starField;
        readonly Material[] veils;readonly Light[] candles;
        Mesh auroraMesh;Vector3[] auroraRest,auroraWave;
        float nextFrame;readonly ReflectionProbe reflection;int reflectionRender=-1;bool reflected;
        public VenuePracticalLights(GameObject root, Material[] materials, Material animatedFire)
        {
            reflection=root.GetComponentInChildren<ReflectionProbe>();
            var nodes=root.GetComponentsInChildren<Transform>(true);
            flames=nodes.Where(t=>t.name.Contains(" tongue ") || t.name.StartsWith("Candle wick ")).Select((t,i)=>new Flame(t, i, animatedFire)).ToArray();
            sparks=nodes.Where(t=>t.name.Contains(" spark ")).Select((t,i)=>new Spark(t,i)).ToArray();
            stars=materials.Where(m=>m.name.StartsWith("Stellar ")).ToArray();
            starlight=stars.Select(m=>m.color).ToArray();
            banks=materials.Where(m=>IsAnimatedBulb(m.name)).ToArray();
            emissions=banks.Select(m=>m.HasProperty("_EmissionColor")?m.GetColor("_EmissionColor"):Color.black).ToArray();
            tints=banks.Select(m=>m.color).ToArray();
            pools=root.GetComponentsInChildren<Light>(true).Where(l=>l.name=="Hearth fire" || l.name=="Courtyard fire" || l.name.StartsWith("Tree bough "))
                .Select(l => (l, l.intensity, l.color, l.name.StartsWith("Tree bough "), l.name == "Hearth fire")).ToArray();
            hallLamps=root.GetComponentsInChildren<Light>(true).Where(l=>l.name.StartsWith("Chandelier warm glass ") || l.name.StartsWith("Curtain wash ")).ToArray();
            hallIntensities=hallLamps.Select(l=>l.intensity).ToArray();
            veils=materials.Where(m=>m.name=="Sky cirrus"||m.name=="Sky aurora").ToArray();
            candles=root.GetComponentsInChildren<Light>(true).Where(l=>l.name.StartsWith("Table glow ")).ToArray();
            starField=root.transform.Find("Winter star field");moon=root.transform.Find("Lunar mare");cirrus=root.transform.Find("Passing cirrus");aurora=root.transform.Find("Auroral curtains");
            FireWorld.Install(root); // 2.25: the fires drawn and following the world (FireFx)
            auroraMesh=aurora.GetComponent<MeshFilter>().sharedMesh;auroraMesh.MarkDynamic();auroraRest=auroraMesh.vertices;auroraWave=new Vector3[auroraRest.Length];
        }
        internal static bool IsAnimatedBulb(string name)=>name.StartsWith("Filament ") || name.StartsWith("Tree lamp ");
        public static float Candle(float t, int i)
        {
            float seed = i * 2.17f + .93f;
            return 1f + .125f * Noise(t * 2.7f, seed) + .045f * Noise(t * 6.15f, seed + 7.3f);
        }
        static float Chase(float t,float phase)=>.5f+.5f*Mathf.Cos(t*1.36f-phase);
        // What the whole estate reflects is one picture of its yard, sky and moon, taken from above the roofs. Unity does take it
        // a side a frame, yet one frame of every such picture lasts 50 to 500 ms, whatever is left out of it; up to 2.38.0 it was
        // taken anew every twenty seconds, all evening. Now it is taken only where nobody sees that frame, behind the loading
        // picture: as soon as the venue is drawn, and once more when the hall is whole. After that it stays.
        static readonly HarmonyLib.AccessTools.FieldRef<LoadingUI,bool> Arrived=HarmonyLib.AccessTools.FieldRefAccess<LoadingUI,bool>("levelAnimationCompleted");
        static bool Loading{get{var picture=LoadingUI.instance;return picture&&picture.gameObject.activeInHierarchy&&!Arrived(picture);}}
        void Reflect()
        {
            if(reflectionRender>=0)
            {
                if(!Loading){reflected=true;return;}
                if(HallStaging.Loading||!reflection.IsFinishedRendering(reflectionRender))return;
                reflected=true;
            }
            reflectionRender=reflection.RenderProbe();
            Debug.Log("[Starlight Cabaret] The estate's reflections are taken "+(Loading?"behind the loading picture":"in sight")+(reflected?", the hall is whole":""));
        }
        public void Tick(float t)
        {
            if(t<nextFrame)return;
            nextFrame=t+1/36f;
            // Keep scheduling local so a clock reset never stalls updates.
            if(CabaretNetwork.Online)t=EstateCue.LightSeconds;
            moon.localRotation=VenueSky.MoonPose;
            if(!reflected)Reflect();
            // The stars stand still: NightSky sets the constellations where the painted Milky Way expects them.
            cirrus.localRotation=Quaternion.Euler(0,Mathf.Repeat(t*.40f,360),0);
            aurora.localRotation=Quaternion.Euler(2*Mathf.Sin(t*.064f),6*Mathf.Sin(t*.025f),1.65f*Mathf.Sin(t*.043f));
            foreach(var veil in veils){var offset=veil.name=="Sky cirrus"?new Vector2(t*.0018f,.006f*Mathf.Sin(t*.08f)):new Vector2(.018f*Mathf.Sin(t*.14f),.025f*Mathf.Sin(t*.23f));if(veil.HasProperty("_MainTex"))veil.SetTextureOffset("_MainTex",offset);if(veil.HasProperty("_BaseMap"))veil.SetTextureOffset("_BaseMap",offset);}
            for(int i=0;i<auroraRest.Length;i++){var v=auroraRest[i];float a=Mathf.Atan2(v.z,v.x);float curtain=Mathf.Sin(a*5+t*.31f+1.3f*Mathf.Sin(a*2+t*.07f))+.45f*Mathf.Sin(a*11-t*.43f);v.y+=curtain*4.5f*Mathf.Clamp01(v.y/25);auroraWave[i]=v;}auroraMesh.vertices=auroraWave;
            var cam=Camera.main;Light closest=null;float nearest=25;
            if(cam)foreach(var candle in candles){float d=(candle.transform.position-cam.transform.position).sqrMagnitude;if(d<nearest){nearest=d;closest=candle;}}
            foreach(var candle in candles){candle.shadows=candle==closest?LightShadows.Soft:LightShadows.None;candle.shadowStrength=.65f;candle.shadowBias=.035f;}
            for(int i=0;i<stars.Length;i++)
            {
                float glow=.72f+.48f*Mathf.Sin(t*(1.09f+.061f*i)+i*2.41f)+.16f*Mathf.Sin(t*2.41f+i*.71f);
                stars[i].color=starlight[i]*glow;
                if(stars[i].HasProperty("_EmissionColor"))stars[i].SetColor("_EmissionColor",starlight[i]*glow*1.8f);
            }
            float hearthBurn = Burn(t, HearthSeed), brazierBurn = Burn(t, BrazierSeed);
            var outdoorWind = Grounds.Wind.Local * .75f;
            foreach (var flame in flames) if (!flame.Drawn || flame.Drawn.enabled) flame.Update(t, hearthBurn, brazierBurn, outdoorWind);
            foreach (var spark in sparks) { var r = spark.ember.GetComponent<Renderer>(); if (!r || r.enabled) spark.Update(t, outdoorWind); }
            for(int i=0;i<banks.Length;i++)
            {
                bool tree=banks[i].name.StartsWith("Tree lamp ");
                float phase=tree?(banks[i].name[banks[i].name.Length-1]-'0')*Mathf.PI/4:i*Mathf.PI/2;
                float band=.80f+.20f*Chase(t*.22f,phase);
                float pulse=band*band;
                if(banks[i].HasProperty("_EmissionColor"))banks[i].SetColor("_EmissionColor",emissions[i]*(.8f+.35f*pulse));
                var tint=tints[i];
                var color=Color.Lerp(new Color(.06f,.035f,.02f),tint*1.15f,pulse);
                color.a=tint.a;
                banks[i].color=color;
            }
            for (int i = 0; i < pools.Length; i++)
            {
                var pool = pools[i];
                if (pool.Tree)
                {
                    pool.Lamp.intensity = pool.Intensity * (.90f + .10f * Chase(t * .25f, i * 2.1f));
                    continue;
                }
                float burn = pool.Hearth ? hearthBurn : brazierBurn;
                // As strongly as the fire burns now (2.25: damped by snow, fed with logs).
                pool.Lamp.intensity = pool.Intensity * (1f + .30f * burn) * FireWorld.LevelNear(pool.Lamp.transform.position);
                Color color = pool.Tint;
                color.g *= 1f + .18f * burn;
                color.b *= 1f + .28f * burn;
                pool.Lamp.color = color;
            }
            for(int i=0;i<hallLamps.Length;i++)
                hallLamps[i].intensity=hallIntensities[i]*(.88f+.12f*Chase(t*.20f,i*2.4f));
        }
    }
}
