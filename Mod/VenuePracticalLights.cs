using System.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed class VenuePracticalLights
    {
        sealed class Flame
        {
            readonly Mesh mesh;
            readonly Vector3[] rest, vertices;
            readonly float[] weights;
            readonly float height, phase;
            readonly bool candle;
            public Flame(Transform transform,int index)
            {
                mesh=transform.GetComponent<MeshFilter>().sharedMesh;
                mesh.MarkDynamic();
                rest=mesh.vertices;vertices=new Vector3[rest.Length];
                height=mesh.bounds.size.y;phase=index*1.61f;
                weights=rest.Select(v=>Mathf.Clamp01((v.y-mesh.bounds.min.y)/height)).ToArray();
                candle=transform.name.StartsWith("Candle wick ");
                mesh.bounds=new Bounds(mesh.bounds.center,mesh.bounds.size+Vector3.one*height*.8f);
            }
            public void Update(float time)
            {
                float rate=candle?1.05f:1.72f;
                float clock=time*rate;
                float gust=.54f*Mathf.Sin(clock*2.4f+phase+.6f*Mathf.Sin(clock*.93f+phase))
                          +.29f*Mathf.Sin(clock*4.13f-phase)+.17f*Mathf.Sin(clock*.72f+phase*.6f);
                float drift=.62f*Mathf.Sin(clock*1.7f+phase)+.38f*Mathf.Sin(clock*3.13f+phase*.35f);
                float stretch=(candle?.065f:.25f)*gust;
                float span=height*(candle?.14f:.30f);
                float wave=Mathf.Sin(time*(candle?3.4f:5.1f)+phase);
                for(int i=0;i<rest.Length;i++)
                {
                    float w=weights[i], tip=w*w;
                    var p=rest[i];
                    p.x+=span*(gust*tip+wave*.32f*w*(1-w));
                    p.z+=span*drift*tip;
                    p.y+=height*stretch*tip;
                    vertices[i]=p;
                }
                mesh.vertices=vertices;
            }
        }
        readonly Flame[] flames;
        readonly Transform[] sparks;
        readonly Vector3[] starts;
        readonly Material[] banks;
        readonly Color[] emissions,tints;
        readonly Material[] stars;
        readonly Color[] starlight;
        readonly Light[] pools;
        readonly float[] intensities;
        readonly Light[] hallLamps;
        readonly float[] hallIntensities;
        readonly Transform moon,cirrus,aurora,starField;
        readonly Material[] veils;readonly Light[] candles;
        Mesh auroraMesh;Vector3[] auroraRest,auroraWave;
        float nextFrame,nextReflection;readonly ReflectionProbe reflection;int reflectionRender=-1;
        public VenuePracticalLights(GameObject root,Material[] materials)
        {
            reflection=root.GetComponentInChildren<ReflectionProbe>();
            var nodes=root.GetComponentsInChildren<Transform>(true);
            flames=nodes.Where(t=>t.name.Contains(" tongue ") || t.name.StartsWith("Candle wick ")).Select((t,i)=>new Flame(t,i)).ToArray();
            sparks=nodes.Where(t=>t.name.Contains(" spark ")).ToArray();
            starts=sparks.Select(t=>t.localPosition).ToArray();
            stars=materials.Where(m=>m.name.StartsWith("Stellar ")).ToArray();
            starlight=stars.Select(m=>m.color).ToArray();
            banks=materials.Where(m=>IsAnimatedBulb(m.name)).ToArray();
            emissions=banks.Select(m=>m.HasProperty("_EmissionColor")?m.GetColor("_EmissionColor"):Color.black).ToArray();
            tints=banks.Select(m=>m.color).ToArray();
            pools=root.GetComponentsInChildren<Light>(true).Where(l=>l.name=="Hearth fire" || l.name=="Courtyard fire" || l.name.StartsWith("Tree bough ")).ToArray();
            intensities=pools.Select(l=>l.intensity).ToArray();
            hallLamps=root.GetComponentsInChildren<Light>(true).Where(l=>l.name.StartsWith("Chandelier warm glass ") || l.name.StartsWith("Curtain wash ")).ToArray();
            hallIntensities=hallLamps.Select(l=>l.intensity).ToArray();
            veils=materials.Where(m=>m.name=="Sky cirrus"||m.name=="Sky aurora").ToArray();
            candles=root.GetComponentsInChildren<Light>(true).Where(l=>l.name.StartsWith("Table glow ")).ToArray();
            starField=root.transform.Find("Winter star field");moon=root.transform.Find("Lunar mare");cirrus=root.transform.Find("Passing cirrus");aurora=root.transform.Find("Auroral curtains");
            auroraMesh=aurora.GetComponent<MeshFilter>().sharedMesh;auroraMesh.MarkDynamic();auroraRest=auroraMesh.vertices;auroraWave=new Vector3[auroraRest.Length];
        }
        internal static bool IsAnimatedBulb(string name)=>name.StartsWith("Filament ") || name.StartsWith("Tree lamp ");
        static float Flutter(float t,float seed)=>Mathf.PerlinNoise(t*1.8f,seed*3.1f)*2-1;
        public static float Candle(float t,int i)=>1+.08f*Flutter(t,i+.31f);
        static float Chase(float t,float phase)=>.5f+.5f*Mathf.Cos(t*1.36f-phase);
        public void Tick(float t)
        {
            if(t<nextFrame)return;
            nextFrame=t+1/36f;
            moon.localRotation=VenueSky.MoonPose;
            // Capture only after the venue is visible, above its roof; amortize six faces.
            if(Time.unscaledTime>=nextReflection&&(reflectionRender<0||reflection.IsFinishedRendering(reflectionRender))){reflectionRender=reflection.RenderProbe();nextReflection=Time.unscaledTime+20f;}
            starField.localRotation=Quaternion.Euler(0,t*.035f,0);
            cirrus.localRotation=Quaternion.Euler(0,Mathf.Repeat(t*.40f,360),0);
            aurora.localRotation=Quaternion.Euler(2*Mathf.Sin(t*.064f),6*Mathf.Sin(t*.025f),1.65f*Mathf.Sin(t*.043f));
            foreach(var veil in veils){var offset=veil.name=="Sky cirrus"?new Vector2(t*.0018f,.006f*Mathf.Sin(t*.08f)):new Vector2(.018f*Mathf.Sin(t*.14f),.025f*Mathf.Sin(t*.23f));if(veil.HasProperty("_MainTex"))veil.SetTextureOffset("_MainTex",offset);if(veil.HasProperty("_BaseMap"))veil.SetTextureOffset("_BaseMap",offset);}
            for(int i=0;i<auroraRest.Length;i++){var v=auroraRest[i];float a=Mathf.Atan2(v.z,v.x);float curtain=Mathf.Sin(a*9+t*.65f)+.4f*Mathf.Sin(a*17-t*.43f);v.y+=curtain*7.5f*Mathf.Clamp01(v.y/25);auroraWave[i]=v;}auroraMesh.vertices=auroraWave;
            var cam=Camera.main;Light closest=null;float nearest=25;
            if(cam)foreach(var candle in candles){float d=(candle.transform.position-cam.transform.position).sqrMagnitude;if(d<nearest){nearest=d;closest=candle;}}
            foreach(var candle in candles){candle.shadows=candle==closest?LightShadows.Soft:LightShadows.None;candle.shadowStrength=.65f;candle.shadowBias=.035f;}
            for(int i=0;i<stars.Length;i++)
            {
                float glow=.72f+.48f*Mathf.Sin(t*(1.09f+.061f*i)+i*2.41f)+.16f*Mathf.Sin(t*2.41f+i*.71f);
                stars[i].color=starlight[i]*glow;
                if(stars[i].HasProperty("_EmissionColor"))stars[i].SetColor("_EmissionColor",starlight[i]*glow*1.8f);
            }
            foreach(var flame in flames)flame.Update(t);
            for(int i=0;i<sparks.Length;i++)
            {
                float phase=Mathf.Repeat(t*(.26f+.019f*(i%6))+i*.618f,1);
                float lift=Mathf.Min(1,phase*1.82f);
                sparks[i].localPosition=starts[i]+new Vector3(.12f*Mathf.Sin(5*lift+i)*lift,1.12f*lift,.15f*Mathf.Cos(lift*4+i)*lift);
                sparks[i].localScale=Vector3.one*(.75f*Mathf.Max(0,Mathf.Sin(lift*Mathf.PI)));
            }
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
            for(int i=0;i<pools.Length;i++)
                pools[i].intensity=intensities[i]*(pools[i].name.StartsWith("Tree bough ")? .90f+.10f*Chase(t*.25f,i*2.1f):1+.16f*Flutter(t,i+23));
            for(int i=0;i<hallLamps.Length;i++)
                hallLamps[i].intensity=hallIntensities[i]*(.88f+.12f*Chase(t*.20f,i*2.4f));
        }
    }
}
