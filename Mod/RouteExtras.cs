using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    // More of the Frost Line (2.25 route pass 2), on the stretches a passenger found empty, all driven by where the train is
    // (every client the same moment, nothing sent):
    // - The south yard (s 52): a level crossing (RouteCrossing.cs). As the engine comes near, its red lamps blink and its bell
    //   rings, its striped gates come down across the road; a horse sleigh going to and fro over the line waits at them, its
    //   driver waving, the horse tossing its head; they go up again behind the last coach.
    // - Under the western trestle (s 168), below the bank the village lies beyond: a frozen stream with lamps on its banks and
    //   skaters going round on the ice.
    // - Before the trestle (s 178-214): a fox runs beside the first coach, leaping through the snow, and dives into a drift.
    // Drawn only within 90 m of the eye; models from Grounds/RouteModels.glb where it has them, plain shapes otherwise.
    internal sealed partial class RouteExtras : MonoBehaviour
    {
        const float CrossingS = 52, StreamS = 168, FoxFrom = 180, FoxTo = 214, FoxSide = 4.6f;
        EstateLife craft; Action<float,float> stride; FoxRunner runner;
        RouteSights sights; ScenicTrack track; Transform root;
        GameObject crossing, stream, fox; readonly Transform[] arms = new Transform[2]; Light[] lamps; EstateLife.Team team;
        sealed class Skater
        {
            internal Transform body, left, right, sleeve, neck;
            internal float phase;
        }
        readonly List<Skater> skaters = new List<Skater>();
        AudioSource bell, jingle; AudioClip bellClip, jingleClip; float nextBell, foxSeen = -1; readonly float[] foxGround = new float[48];
        readonly RaycastHit[] foxHits = new RaycastHit[12];
        float nextSpray; ParticleSystem snow, breath; AudioSource yip; AudioClip yipClip; bool foxYipped;

        internal void Bind(RouteSights owner)
        {
            craft=owner.GetComponent<EstateLife>();
            sights = owner; track = owner.track; root = owner.root;
            HallStaging.Each("route extras", () => Guard(CrossingWay), () => Guard(CrossingRoad), () => Guard(Crossing), () => Guard(Stream), () => Guard(Fox), () => { if (!lost) Debug.Log("[Starlight Cabaret] Route: extras, level crossing at " + CrossingS + " m, frozen pond at " + StreamS + " m, with " + skaters.Count + " skaters, fox " + FoxFrom + "-" + FoxTo + " m"); });
        }
        // (one part failing leaves the rest of them out, as when they ran one after another in one go)
        bool lost;
        void Guard(Action part)
        {
            if (lost) return;
            try { part(); } catch (Exception e) { lost = true; Debug.LogWarning("[Starlight Cabaret] Route extras unavailable: " + e.GetType().Name + " " + e.Message); }
        }
        GameObject Holder(string name, float s)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false); go.transform.localPosition = track.At(s); go.transform.localRotation = track.Frame(s); return go;
        }
        Material Lamp(Color c, string name)
        {
            var m = new Material(WardrobeModels.LitShader()) { name = name }; sights.owned.Add(m);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c); if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            m.EnableKeyword("_EMISSION"); if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * 2.2f); return m;
        }

        // The pond is outside the playable paths. Its edge previously followed
        // ground rays into the valley, burying the western half under the snow.
        // Keep a single waterline and use the same frame for the skating path.
        const float PondX=6.40f, PondZ=2.75f;
        static Vector3 Circuit(float angle) =>
            new Vector3((PondX-1.33f)*Mathf.Cos(angle),0,(PondZ-.98f)*Mathf.Sin(angle));

        void Stream()
        {
            stream=Holder("Route frozen stream",StreamS);
            stream.transform.localPosition=new Vector3(-43.6f,-.205f,36.4f);
            stream.transform.localRotation=Quaternion.identity;
            var ice=new Material(WardrobeModels.LitShader()){ name="Route stream ice" };
            sights.owned.Add(ice);
            var tint=new Color(.11f,.30f,.40f);
            foreach(var key in new[]{"_BaseColor","_Color"})if(ice.HasProperty(key))ice.SetColor(key,tint);
            foreach(var key in new[]{"_Glossiness","_Smoothness"})if(ice.HasProperty(key))ice.SetFloat(key,.86f);
            if(ice.HasProperty("_EmissionColor")){
                ice.EnableKeyword("_EMISSION");ice.SetColor("_EmissionColor",new Color(.008f,.031f,.053f));
            }
            var sheet=new Shape();
            var bank=new Shape();
            const int count=80;
            Vector3 Edge(int i,float offset,float height){
                float a=(i%count)*Mathf.PI*2/count;
                float r=offset+.11f*Mathf.Sin(7*a)+.085f*Mathf.Sin(11*a);
                return new Vector3((PondX+r)*Mathf.Cos(a),height,(PondZ+r)*Mathf.Sin(a));
            }
            for(int i=0;i<count;i++){
                var l=Edge(i,0,0);var r=Edge(i+1,0,0);
                var x=Edge(i,.29f,.13f+.055f*Mathf.Sin(i*Mathf.PI/5));
                var y=Edge(i+1,.29f,.13f+.055f*Mathf.Sin((i+1)*Mathf.PI/5));
                sheet.Tri("Ice",Vector3.zero,r,l);
                bank.Quad("Fresh snow",l,r,y,x);
                bank.Quad("Fresh snow",x,y,Edge(i+1,1.17f,-.65f),Edge(i,1.17f,-.65f));
            }
            var lake=sights.Show("Route stream ice",sheet,stream.transform,Vector3.zero,Quaternion.identity);
            lake.GetComponent<MeshRenderer>().sharedMaterial=ice;
            sights.Show("Route stream banks",bank,stream.transform,Vector3.zero,Quaternion.identity)
                .GetComponent<MeshRenderer>().sharedMaterial=craft.PackedSnow;
            craft.Rink(stream.transform,Circuit);
            var glow=new GameObject("Route stream light").AddComponent<Light>();
            glow.transform.SetParent(stream.transform,false);glow.transform.localPosition=new Vector3(0,4,0);
            glow.type=LightType.Point;glow.range=12;glow.intensity=1.35f;
            glow.color=new Color(.78f,.9f,1);glow.shadows=LightShadows.None;
            for(int k=0;k<3;k++){
                GameObject skater;
                float phase=k*2*Mathf.PI/3;
                var pos=Circuit(phase);
                if(sights.models!=null && sights.models.Has("route_villager"))
                    skater=sights.models.Place("route_villager",stream.transform,pos,Quaternion.identity,Vector3.one*(.85f+k*.06f));
                else{
                    var sh=new Shape();
                    sh.Block("Iron",Vector3.zero,new Vector2(.4f,.3f),new Vector2(.28f,.22f),0,1.2f);
                    sh.Block("Cranberry",Vector3.zero,new Vector2(.24f,.24f),new Vector2(.04f,.04f),1.2f,1.6f);
                    skater=sights.Show("Route skater",sh,stream.transform,pos,Quaternion.identity);
                }
                var person=skater.transform;
                var sk=new Skater{body=person,phase=phase,left=person.Find("Left boot"),right=person.Find("Right boot"),neck=person.Find("Neck")};
                if(sk.neck)sk.sleeve=craft.Sleeve(person,k+3,true,k!=1);
                skaters.Add(sk);
            }
        }

        void Fox()
        {
            var at = Holder("Route fox", FoxFrom); fox = at; fox.transform.SetParent(transform, false);
            for (int i = 0; i < foxGround.Length; i++) { float s = FoxFrom - 4 + i; var w = sights.Beside(s, FoxSide, 0); foxGround[i] = sights.Ground(w, w.y - 1); }
            // The fox of the estate herself; where she cannot be made, the old runner.
            try{runner=new FoxRunner(fox.transform,sights.owned);}catch(Exception e){Debug.LogWarning("[Starlight Cabaret] The fox beside the train: "+e.Message);runner=null;stride=craft.Runner(fox.transform);}
            fox.SetActive(false);
            var shader = new[] { "Sprites/Default", "Particles/Standard Unlit", "Universal Render Pipeline/Particles/Unlit" }.Select(Shader.Find).FirstOrDefault(x => x && x.isSupported);
            if (shader)
            {
                var dot = new Texture2D(8, 8, TextureFormat.RGBA32, false) { name = "Route fox snow", wrapMode = TextureWrapMode.Clamp }; sights.owned.Add(dot);
                for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++) { float d = Mathf.Clamp01(1 - new Vector2(x - 3.5f, y - 3.5f).magnitude / 3.5f); dot.SetPixel(x, y, new Color(1, 1, 1, d)); }
                dot.Apply(false, true); snow = sights.Particles("Route fox snow", dot, shader, 80, transform); var main = snow.main; main.gravityModifier = .7f;
                breath = sights.Particles("Route horse breath", dot, shader, 16, transform); main = breath.main; main.gravityModifier = -.02f;
                var grow = breath.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .5f, 1, 1.9f));
                var fade = breath.colorOverLifetime; fade.enabled = true; var thin = new Gradient(); thin.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .15f), new GradientAlphaKey(0, 1) }); fade.color = thin;
            }
        }
        float FoxGround(float s) { float i = Mathf.Clamp(s - (FoxFrom - 4), 0, foxGround.Length - 1.001f); int a = (int)i; return Mathf.Lerp(foxGround[a], foxGround[a + 1], i - a); }

        // The run weaves 60 cm to either side of the sampled line. Match the
        // actual bank under the paws. The cached line bridges gaps in collision.
        void PlaceFox(float s, float side)
        {
            var at = sights.Beside(s, side, 0);
            at.y = FoxGround(s);
            var up = Vector3.up;
            int count = Physics.RaycastNonAlloc(root.TransformPoint(at) + Vector3.up, Vector3.down, foxHits,
                2, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = 2;
            for (int i=0; i<count; i++)
            {
                var hit = foxHits[i];
                if (hit.distance >= best || hit.normal.y < .75f || hit.rigidbody) continue;
                best = hit.distance;
                at.y = root.InverseTransformPoint(hit.point).y;
                up = root.InverseTransformDirection(hit.normal);
            }
            fox.transform.localPosition = at;
            fox.transform.localRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(track.Heading(s), up), up);
        }

        static void Skate(Transform boot,float side,float stroke)
        {
            float kick=Mathf.Max(0,side*stroke);
            boot.localRotation=Quaternion.Euler(-5+23*kick,side*(6+14*kick),side*12*kick);
            boot.localPosition=new Vector3(side*.061f,.42f+.024f*kick,-.047f+.038f*side*stroke);
        }

        void Update()
        {
            if (!sights || sights.train == null || crossing == null) return;
            var cam = Camera.main;
            var eye = cam ? root.InverseTransformPoint(cam.transform.position) : Vector3.zero;
            float v = sights.Speed, t = Time.time;
            bool nearX = RouteSights.ProbeShowAll || (eye - crossing.transform.localPosition).sqrMagnitude < 90 * 90;
            bool nearS = RouteSights.ProbeShowAll || (eye - stream.transform.localPosition).sqrMagnitude < 90 * 90;
            if (crossing.activeSelf != nearX)
            {
                crossing.SetActive(nearX);
                armPhase = -1;
                sleighPlaced = false;
                lastS = float.NaN;
            }
            if (nearX) CrossingUpdate(t, Time.deltaTime);
            if (stream.activeSelf != nearS) stream.SetActive(nearS);
            if (nearS)
                foreach(var sk in skaters)
                {
                    float clock=t*.64f+sk.phase;
                    // Spend less time rounding the tight ends of the ellipse.
                    float a=clock+.155f*Mathf.Sin(2*clock);
                    var at=Circuit(a);
                    var tangent=Circuit(a+.01f)-Circuit(a-.01f);
                    float stroke=Mathf.Sin(8*clock);
                    at.y=.029f*sk.body.localScale.y;
                    sk.body.localPosition=at;
                    sk.body.localRotation=Quaternion.LookRotation(tangent)*Quaternion.Euler(5,0,5+4*stroke);
                    if(sk.left && sk.right){
                        Skate(sk.left,-1,stroke);Skate(sk.right,1,stroke);
                        sk.sleeve.localRotation=Quaternion.Euler(-8+11*stroke,0,16+5*stroke);
                        sk.neck.localRotation=Quaternion.Euler(-6,16+8*stroke,-4);
                    }
                }
            // The fox: alongside the first coach while the train runs between FoxFrom and FoxTo, then into a drift.
            float cs = sights.CoachS(0) + 1.5f; bool runs = v > .8f && track.Delta(FoxFrom, cs) > 0 && track.Delta(cs, FoxTo) > 0;
            bool preview=RouteSights.ProbeShowAll && !runs;
            if (preview) { cs = FoxFrom + 12; runs = true; }
            if (runs != fox.activeSelf)
            {
                fox.SetActive(runs);
                if (!runs && snow && foxSeen > 0) for (int q = 0; q < 30; q++) snow.Emit(new ParticleSystem.EmitParams { position = fox.transform.position + Vector3.up * .3f, velocity = Vector3.up * 2 + UnityEngine.Random.insideUnitSphere * 1.5f, startSize = .18f, startLifetime = 1f, startColor = new Color(.93f, .96f, 1f, .9f) }, 1);
                if (runs && yip && yipClip) { yip.transform.position = root.TransformPoint(sights.Beside(sights.CoachS(0), FoxSide, 0)); yip.PlayOneShot(yipClip); }
                foxSeen = runs ? t : -1; if (runs) runner?.Reset();
            }
            if (runs && foxSeen > 0 && !foxYipped && t - foxSeen > 3.2f && yip && yipClip) { foxYipped = true; yip.transform.position = fox.transform.position; yip.PlayOneShot(yipClip); }
            if (!runs) foxYipped = false;
            if (runs)
            {
                // Keep each bound tied to metres covered, so both the paws and
                // the glances at the coach survive bends and a mid-run join.
                float distance=track.Delta(FoxFrom,cs);
                float phase=preview ? (t-foxSeen)*15 : distance*(2*Mathf.PI/1.92f);
                float Glance(float centre,float width)=>Mathf.SmoothStep(1,0,Mathf.Abs(distance-centre)/width);
                float watch=Glance(5,3.1f)+Glance(16,4.2f)+Glance(29,2.6f);
                if(runner!=null)runner.Step(preview ? (t-foxSeen)*5 : distance,preview ? 5 : v,watch,Mathf.Sign(-FoxSide),t,Time.deltaTime,Vector3.Distance(eye,fox.transform.localPosition));else stride(phase,watch);
                PlaceFox(cs,FoxSide+.52f*Mathf.Sin(distance*.37f)-.08f*watch);
                float hop = Mathf.Pow(Mathf.Sin(phase),2);
                if (snow && hop < .15f && t>=nextSpray) { nextSpray=t+.13f; snow.Emit(new ParticleSystem.EmitParams { position = fox.transform.position, velocity = Vector3.up * .6f + UnityEngine.Random.insideUnitSphere * .4f, startSize = .1f, startLifetime = .6f, startColor = new Color(.93f, .96f, 1f, .8f) }, 3); }
            }
        }

        static RouteExtras instance; void Awake() { instance = this; }
        internal static List<(string, Vector3, Vector3)> ProbeViews()
        {
            var list = new List<(string, Vector3, Vector3)>(); var me = instance; if (!me || me.crossing == null) return list;
            Vector3 W(float s, float side, float up) => me.root.TransformPoint(me.sights.Beside(s, side, up));
            var c = me.crossing.transform; list.Add(("crossing", c.TransformPoint(new Vector3(7, 3.2f, 9)), c.TransformPoint(new Vector3(1, .8f, 0))));
            var sleigh = c.Find("Route sleigh"); if (sleigh) list.Add(("sleigh", sleigh.TransformPoint(new Vector3(3.2f, 2.0f, 3.2f)), sleigh.TransformPoint(new Vector3(0, .9f, 0))));
            var st = me.stream.transform; var ice = st.Find("Route stream ice"); float iy = ice ? ice.GetComponent<MeshFilter>().sharedMesh.bounds.center.y : 0;
            list.Add(("stream-from-coach", W(StreamS - 10, -.6f, 3.4f), st.TransformPoint(new Vector3(0, iy, 0))));
            list.Add(("stream-top", st.TransformPoint(new Vector3(0, iy + 14f, -10)), st.TransformPoint(new Vector3(0, iy, 0)))); list.Add(("stream", st.TransformPoint(new Vector3(-16, iy + 5f, 9)), st.TransformPoint(new Vector3(-2, iy + .5f, 0)))); list.Add(("stream-skater", st.TransformPoint(new Vector3(-4, iy + 2.6f, 7)), st.TransformPoint(new Vector3(-3, iy + .8f, 0))));
            // On foot, at a person's eye over the ground (1.65 m): the crossing from the road both ways, the stream from its
            // banks and under the trestle, the fox's run beside the line.
            Vector3 Foot(Transform t, float x, float z) { var p = t.TransformPoint(new Vector3(x, 0, z)); var l = me.root.InverseTransformPoint(p); return me.root.TransformPoint(new Vector3(l.x, me.sights.Ground(l, l.y) + 1.65f, l.z)); }
            list.Add(("foot-crossing-road-west", Foot(c, 10, 0), Foot(c, 0, 0) - Vector3.up * 1.2f)); list.Add(("foot-crossing-road-east", Foot(c, -10, .5f), Foot(c, 0, 0) - Vector3.up * 1.2f));
            list.Add(("foot-crossing-edge", Foot(c, 6, 3.5f), Foot(c, 6, 0) - Vector3.up * 1.6f));
            list.Add(("foot-stream-bank", Foot(st, -8, 5), Foot(st, -2, 0) - Vector3.up * 1.4f)); list.Add(("foot-stream-under-trestle", Foot(st, 3, -4), Foot(st, -3, 2) - Vector3.up * 1.2f));
            list.Add(("foot-stream-east-end", Foot(st, -20, 4), Foot(st, -14, 0) - Vector3.up * 1.4f));
            list.Add(("foot-fox-path", W(FoxFrom + 6, FoxSide + 3, 0) + Vector3.up * 1.65f, W(FoxFrom + 16, FoxSide, 0)));
            var f = me.fox.transform; list.Add(("fox", f.position + me.root.TransformDirection(me.track.Frame(FoxFrom + 12) * new Vector3(-2.2f, 1.0f, 1.2f)), f.position + Vector3.up * .3f));
            return list;
        }

    }
}
