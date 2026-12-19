using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    // More of the Frost Line (2.25 route pass 2), on the stretches a passenger found empty, all driven by where the train is
    // (every client the same moment, nothing sent):
    // - The south yard (s 52): a level crossing. As the engine comes near, its striped gates come down, its bell rings and
    //   its red lamps blink; a horse sleigh waits on the road, its driver waving, the horse tossing its head; they go up again
    //   behind the last coach.
    // - Under the western trestle (s 168), below the bank the village lies beyond: a frozen stream with lamps on its banks and
    //   skaters going round on the ice.
    // - Before the trestle (s 178-214): a fox runs beside the first coach, leaping through the snow, and dives into a drift.
    // Drawn only within 90 m of the eye; models from Grounds/RouteModels.glb where it has them, plain shapes otherwise.
    internal sealed class RouteExtras : MonoBehaviour
    {
        const float CrossingS = 52, StreamS = 168, FoxFrom = 180, FoxTo = 214, FoxSide = 4.6f;
        const float RoadHalfWidth = 1.6f, GateOffset = RoadHalfWidth + .6f, GateOpen = 84;
        EstateLife craft; Action<float> stride;
        RouteSights sights; ScenicTrack track; Transform root;
        GameObject crossing, stream, fox; readonly Transform[] arms = new Transform[2]; Light[] lamps; Transform horseHead, driverArm, driverNeck;
        sealed class Skater
        {
            internal Transform body, left, right, sleeve, neck;
            internal float phase;
        }
        readonly List<Skater> skaters = new List<Skater>();
        AudioSource bell, jingle; AudioClip bellClip, jingleClip; float nextBell, armAngle = GateOpen, foxSeen = -1; readonly float[] foxGround = new float[48];
        readonly RaycastHit[] foxHits = new RaycastHit[12];
        float nextSpray; ParticleSystem snow; AudioSource yip; AudioClip yipClip; bool foxYipped;

        internal void Bind(RouteSights owner)
        {
            craft=owner.GetComponent<EstateLife>();
            sights = owner; track = owner.track; root = owner.root;
            try { Crossing(); Stream(); Fox(); Debug.Log("[Starlight Cabaret] Route: extras, level crossing at " + CrossingS + " m, frozen pond at " + StreamS + " m, with " + skaters.Count + " skaters, fox " + FoxFrom + "-" + FoxTo + " m"); }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Route extras unavailable: " + e.GetType().Name + " " + e.Message + " " + e.StackTrace); }
        }
        GameObject Holder(string name, float s)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false); go.transform.localPosition = track.At(s); go.transform.localRotation = track.Frame(s); return go;
        }
        // A point at `side` (+ right of travel) and `along` (+ ahead) from where the holder stands on the line, on the ground.
        Vector3 Spot(GameObject holder, float side, float along, float lift = 0)
        {
            var local = new Vector3(-side, 0, -along); var world = holder.transform.localPosition + holder.transform.localRotation * local;
            float g = sights.Ground(world, world.y - .5f); return new Vector3(local.x, g - holder.transform.localPosition.y + lift, local.z);
        }
        Material Lamp(Color c, string name)
        {
            var m = new Material(WardrobeModels.LitShader()) { name = name }; sights.owned.Add(m);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c); if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            m.EnableKeyword("_EMISSION"); if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * 2.2f); return m;
        }

        void Crossing()
        {
            crossing = Holder("Route level crossing", CrossingS);
            // The road across the line: packed snow, with sleigh tracks.
            // Follow the crest of each embankment closely enough that the snowbank
            // cannot cut a hole through the road on the approach to the gates.
            const float Step = .25f;
            const int N = (int)(22 / Step);
            var road = new Shape(); var g = new float[N + 1, 3];
            for (int i = 0; i <= N; i++) for (int j = 0; j < 3; j++) g[i, j] = Spot(crossing, -(i - N / 2f) * Step, -(j - 1) * RoadHalfWidth).y + .045f;
            float roadLow = float.MaxValue, roadHigh = float.MinValue;
            for (int i = 0; i < N; i++)
            {
                float x0 = (i - N / 2f) * Step, x1 = x0 + Step;
                for (int j = 0; j < 2; j++)
                {
                    float z0 = (j - 1) * RoadHalfWidth, z1 = z0 + RoadHalfWidth;
                    road.Quad("Fresh snow", new Vector3(x0, g[i, j], z0), new Vector3(x0, g[i, j + 1], z1), new Vector3(x1, g[i + 1, j + 1], z1), new Vector3(x1, g[i + 1, j], z0));
                }
                road.Quad("Fresh snow", new Vector3(x0, g[i, 0] - .25f, -RoadHalfWidth), new Vector3(x0, g[i, 0], -RoadHalfWidth), new Vector3(x1, g[i + 1, 0], -RoadHalfWidth), new Vector3(x1, g[i + 1, 0] - .25f, -RoadHalfWidth));
                road.Quad("Fresh snow", new Vector3(x1, g[i + 1, 2] - .25f, RoadHalfWidth), new Vector3(x1, g[i + 1, 2], RoadHalfWidth), new Vector3(x0, g[i, 2], RoadHalfWidth), new Vector3(x0, g[i, 2] - .25f, RoadHalfWidth));
                for (int j = 0; j < 3; j++) { roadLow = Mathf.Min(roadLow, g[i, j]); roadHigh = Mathf.Max(roadHigh, g[i, j]); }
            }
            sights.Show("Route crossing road", road, crossing.transform, Vector3.zero, Quaternion.identity)
                .GetComponent<MeshRenderer>().sharedMaterial=craft.PackedSnow;
            Debug.Log("[Starlight Cabaret] Route: extras, crossing road laid on the ground from " + roadLow.ToString("F2") + " to " + roadHigh.ToString("F2") + " m over the rail");
            var red = Lamp(new Color(1f, .16f, .1f), "Route crossing lamp"); var lampList = new List<Light>();
            for (int k = 0; k < 2; k++)
            {
                // Road traffic approaches along X. The two arms reach inward along ±Z.
                float dir = k == 0 ? 1 : -1;
                var at = Spot(crossing, -3f * dir, GateOffset * dir);
                var post = new Shape();
                post.Box("Iron", new Vector3(0, 1.06f, 0), new Vector3(.14f, 2.12f, .14f));
                post.Box("Cranberry", new Vector3(0, 1.95f, 0), new Vector3(.05f, .16f, .62f)); post.Box("Fresh snow", new Vector3(0, 1.95f, 0), new Vector3(.055f, .06f, .66f));
                post.Box("Iron", new Vector3(0, 1.55f, 0), new Vector3(.05f, .05f, .5f));
                post.Box("Brass", new Vector3(-dir * .1f, 1, 0), new Vector3(.12f, .14f, .14f));
                post.Block("Brass", new Vector3(0, 0, 0), new Vector2(.2f, .2f), new Vector2(.06f, .06f), 2.1f, 2.28f);
                post.Box("Iron", new Vector3(0, 2.5f, 0), new Vector3(.05f, .5f, .05f));
                var p = sights.Show("Route crossing post", post, crossing.transform, at, Quaternion.identity);
                // «БЕРЕГИСЬ ПОЕЗДА» facing the road traffic coming at the line, in the estate's enamel lettering (2.25 signs).
                try { FestiveLettering.Plaque(p.transform, "crossing sign " + k, Treatment.Enamel, new Vector3(dir * .025f, 2.55f, 0), new Vector3(dir, 0, 0), new Vector2(1.05f, .3f), L.T("БЕРЕГИСЬ ПОЕЗДА"), "Route crossing sign lettering"); }
                catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Route: crossing lettering unavailable: " + e.Message); }
                foreach (float z in new[] { -.23f, .23f })
                {
                    var lampGo = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(lampGo.GetComponent<Collider>()); lampGo.name = "Route crossing lamp";
                    lampGo.transform.SetParent(p.transform, false); lampGo.transform.localPosition = new Vector3(dir * .05f, 1.55f, z); lampGo.transform.localScale = Vector3.one * .13f;
                    lampGo.GetComponent<MeshRenderer>().sharedMaterial = red; lampGo.SetActive(false);
                    var l = lampGo.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, .2f, .12f); l.range = 5; l.intensity = 1.6f; l.shadows = LightShadows.None; lampList.Add(l);
                }
                // The gate: a striped arm over the road, pivoting at the post.
                var pivot = new GameObject("Route crossing gate pivot").transform; pivot.SetParent(p.transform, false); pivot.localPosition = new Vector3(-dir * .12f, 1, 0);
                pivot.localRotation = Quaternion.Euler(-dir * GateOpen, 0, 0);
                var arm = new Shape();
                const int Stripes = 8;
                const float Stripe = (GateOffset + RoadHalfWidth + .2f) / Stripes;
                for (int seg = 0; seg < Stripes; seg++) arm.Box(seg % 2 == 0 ? "Cranberry" : "Fresh snow", new Vector3(0, 0, dir * (seg + .5f) * Stripe), new Vector3(.08f, .1f, Stripe));
                sights.Show("Route crossing gate", arm, pivot, Vector3.zero, Quaternion.identity);
                arms[k] = pivot;
            }
            lamps = lampList.ToArray();
            // The sleigh waiting on the road to the left, its horse toward the line.
            var sleighAt = Spot(crossing, -8.5f, 0);
            var waits = new GameObject("Route sleigh"); waits.transform.SetParent(crossing.transform, false); waits.transform.localPosition = sleighAt; waits.transform.localRotation = Quaternion.Euler(0, -90, 0);
            waits.transform.localPosition+=Vector3.up*.04f;
            horseHead=craft.Sleigh(waits.transform);
            var lantern=new GameObject("Sleigh lantern light").AddComponent<Light>();
            lantern.transform.SetParent(waits.transform,false);
            lantern.transform.localPosition=new Vector3(.95f,1.92f,-.25f);
            lantern.type=LightType.Point;lantern.color=new Color(1,.74f,.45f);
            lantern.intensity=2.5f;lantern.range=4.4f;lantern.shadows=LightShadows.None;
            if(sights.models!=null && sights.models.Has("route_villager")){
                var driver=sights.models.Place("route_villager",waits.transform,new Vector3(0,.59f,-1.2f),Quaternion.identity,Vector3.one*.95f);
                driverArm=craft.Sleeve(driver.transform,2);driverNeck=driver.transform.Find("Neck");
            }
            // A warm lamp on a post by the waiting sleigh, and its light on the snow of the road (and the sleigh's lantern's).
            {
                var lampAt = Spot(crossing, -5.2f, 2.4f); var lp = new Shape(); lp.Box("Iron", new Vector3(0, 1.3f, 0), new Vector3(.1f, 2.6f, .1f)); lp.Box("Iron", new Vector3(0, 2.62f, 0), new Vector3(.3f, .05f, .3f));
                var post = sights.Show("Route crossing lamp post", lp, crossing.transform, lampAt, Quaternion.identity);
                var bulb = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(bulb.GetComponent<Collider>()); bulb.name = "Route crossing warm lamp"; bulb.transform.SetParent(post.transform, false);
                bulb.transform.localPosition = new Vector3(0, 2.45f, 0); bulb.transform.localScale = new Vector3(.22f, .3f, .22f); bulb.GetComponent<MeshRenderer>().sharedMaterial = sights.Warm();
                sights.Pools(crossing.transform, "Route crossing light on the snow", new List<(Vector3, float, float)> { (new Vector3(lampAt.x, 0, lampAt.z), 3.6f, .42f), (new Vector3(sleighAt.x, 0, sleighAt.z), 2.2f, .25f), (new Vector3(0, 0, 0), 2.6f, .18f) });
            }
            // The estate's own crossing bell (Audio/crossing.wav, as at the station), and the sleigh's bells (Unity AI).
            bell = sights.Voice(crossing.transform, Vector3.up * 2, 4, 60, .5f); bellClip = sights.Clip("crossing"); if (!bellClip) { bellClip = CrossingBell(); sights.owned.Add(bellClip); }
            jingle = sights.Voice(waits.transform, Vector3.up * 1.5f, 3, 35, .45f); jingleClip = sights.Clip("route-sleigh-bells"); if (!jingleClip) { jingleClip = Jingle(); sights.owned.Add(jingleClip); }
            yip = sights.Voice(transform, Vector3.zero, 3, 40, .5f); yipClip = sights.Clip("route-fox-bark");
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
            stride=craft.Runner(fox.transform);
            fox.SetActive(false);
            var shader = new[] { "Sprites/Default", "Particles/Standard Unlit", "Universal Render Pipeline/Particles/Unlit" }.Select(Shader.Find).FirstOrDefault(x => x && x.isSupported);
            if (shader)
            {
                var dot = new Texture2D(8, 8, TextureFormat.RGBA32, false) { name = "Route fox snow", wrapMode = TextureWrapMode.Clamp }; sights.owned.Add(dot);
                for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++) { float d = Mathf.Clamp01(1 - new Vector2(x - 3.5f, y - 3.5f).magnitude / 3.5f); dot.SetPixel(x, y, new Color(1, 1, 1, d)); }
                dot.Apply(false, true); snow = sights.Particles("Route fox snow", dot, shader, 80, transform); var main = snow.main; main.gravityModifier = .7f;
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
            var cam = Camera.main; var eye = cam ? root.InverseTransformPoint(cam.transform.position) : Vector3.zero; float s = sights.train.TravelDistance, v = sights.Speed, t = Time.time;
            bool nearX = RouteSights.ProbeShowAll || (eye - crossing.transform.localPosition).sqrMagnitude < 90 * 90, nearS = RouteSights.ProbeShowAll || (eye - stream.transform.localPosition).sqrMagnitude < 90 * 90;
            // Start after Frost Halt. Keep the gate moving off camera, and hold it through a stop
            // until the last carriage clears the road. A mid-crossing join must start fully down.
            float toCrossing = track.Delta(s, CrossingS);
            bool moving = v > .05f;
            bool closed = toCrossing <= (moving ? 20f : 8f) && toCrossing >= -sights.train.TailDistance - RoadHalfWidth - .9f;
            armAngle = closed && toCrossing <= 5f ? 0 : Mathf.MoveTowards(armAngle, closed ? 0 : GateOpen, Time.deltaTime * 55);
            if (crossing.activeSelf != nearX) crossing.SetActive(nearX); if (stream.activeSelf != nearS) stream.SetActive(nearS);
            if (nearX)
            {
                for (int k = 0; k < 2; k++) if (arms[k]) arms[k].localRotation = Quaternion.Euler(k == 0 ? -armAngle : armAngle, 0, 0);
                bool warning = closed || armAngle < GateOpen;
                for (int i = 0; i < lamps.Length; i++) { bool lit = warning && ((int)(t * 2.2f) + i / 2) % 2 == i % 2; if (lamps[i].gameObject.activeSelf != lit) lamps[i].gameObject.SetActive(lit); }
                bool passing = closed && moving;
                if (passing && t >= nextBell && bell && bellClip) { nextBell = t + (bellClip.length > 1 ? bellClip.length - .05f : .55f); bell.PlayOneShot(bellClip); }
                if (driverNeck) driverNeck.localRotation=Quaternion.Euler(2*Mathf.Sin(t*1.52f),passing ? 29 : 9*Mathf.Sin(t*.74f),0);
                if (horseHead) horseHead.localRotation = Quaternion.Euler(passing ? -18 + 14 * Mathf.Sin(t * 5) : 4 * Mathf.Sin(t * .8f), 0, 0);
                if (driverArm) { float z = passing ? 132 + 24 * Mathf.Sin(t * 7) : 8; var e = driverArm.localEulerAngles; driverArm.localRotation = Quaternion.Euler(0, 0, Mathf.LerpAngle(e.z, z, 1 - Mathf.Exp(-6 * Time.deltaTime))); }
                if (passing && jingle && !jingle.isPlaying) jingle.PlayOneShot(jingleClip);
            }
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
            if (RouteSights.ProbeShowAll && !runs) { cs = FoxFrom + 12; runs = true; }
            if (runs != fox.activeSelf)
            {
                fox.SetActive(runs);
                if (!runs && snow && foxSeen > 0) for (int q = 0; q < 30; q++) snow.Emit(new ParticleSystem.EmitParams { position = fox.transform.position + Vector3.up * .3f, velocity = Vector3.up * 2 + UnityEngine.Random.insideUnitSphere * 1.5f, startSize = .18f, startLifetime = 1f, startColor = new Color(.93f, .96f, 1f, .9f) }, 1);
                if (runs && yip && yipClip) { yip.transform.position = root.TransformPoint(sights.Beside(sights.CoachS(0), FoxSide, 0)); yip.PlayOneShot(yipClip); }
                foxSeen = runs ? t : -1;
            }
            if (runs && foxSeen > 0 && !foxYipped && t - foxSeen > 3.2f && yip && yipClip) { foxYipped = true; yip.transform.position = fox.transform.position; yip.PlayOneShot(yipClip); }
            if (!runs) foxYipped = false;
            if (runs)
            {
                float phase=(t-foxSeen)*15;
                stride(phase);
                PlaceFox(cs, FoxSide + Mathf.Sin(t * .9f) * .6f);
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

        // The crossing's bell: a bright strike with a long brass tail; the sleigh's bells: a jingle of small ones.
        static AudioClip CrossingBell()
        {
            const int hz = 22050; int n = hz / 2; var x = new float[n];
            for (int i = 0; i < n; i++) { float t = (float)i / hz; x[i] = (.5f * Mathf.Sin(2 * Mathf.PI * 1180 * t) + .3f * Mathf.Sin(2 * Mathf.PI * 2710 * t) + .12f * Mathf.Sin(2 * Mathf.PI * 4430 * t)) * Mathf.Exp(-t * 7f) * Mathf.Min(1, t * 3000); }
            var clip = AudioClip.Create("Route crossing bell", n, 1, hz, false); clip.SetData(x, 0); return clip;
        }
        static AudioClip Jingle()
        {
            const int hz = 22050; int n = hz * 2; var x = new float[n]; var rnd = new System.Random(77);
            for (int k = 0; k < 18; k++)
            {
                int at = (int)(rnd.NextDouble() * (n - hz / 3)); float f = 2400 + (float)rnd.NextDouble() * 1800;
                for (int i = 0; i < hz / 3; i++) { float t = (float)i / hz; x[at + i] += .18f * Mathf.Sin(2 * Mathf.PI * f * t) * Mathf.Exp(-t * 14) * Mathf.Min(1, t * 4000); }
            }
            var clip = AudioClip.Create("Route sleigh bells", n, 1, hz, false); clip.SetData(x, 0); return clip;
        }
    }
}
