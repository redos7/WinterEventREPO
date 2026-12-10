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
    // - Under the western trestle (s 122), below the bank the village lies beyond: a frozen stream with lamps on its banks and
    //   skaters going round on the ice.
    // - Before the trestle (s 178-214): a fox runs beside the first coach, leaping through the snow, and dives into a drift.
    // Drawn only within 90 m of the eye; models from Grounds/RouteModels.glb where it has them, plain shapes otherwise.
    internal sealed class RouteExtras : MonoBehaviour
    {
        const float CrossingS = 52, StreamS = 168, StreamSide = -28, FoxFrom = 180, FoxTo = 214, FoxSide = 4.6f;
        RouteSights sights; ScenicTrack track; Transform root;
        GameObject crossing, stream, fox; readonly Transform[] arms = new Transform[2]; Light[] lamps; Transform horseHead, driverArm;
        readonly List<(Transform t, float r, float phase, Vector3 c)> skaters = new List<(Transform, float, float, Vector3)>();
        AudioSource bell, jingle; AudioClip bellClip, jingleClip; float nextBell, armAngle = 88, foxSeen = -1; readonly float[] foxGround = new float[48];
        ParticleSystem snow; AudioSource yip; AudioClip yipClip; bool foxYipped;

        internal void Bind(RouteSights owner)
        {
            sights = owner; track = owner.track; root = owner.root;
            try { Crossing(); Stream(); Fox(); Debug.Log("[Starlight Cabaret] Route: extras, level crossing at " + CrossingS + " m, frozen pond at " + StreamS + " m, " + (-StreamSide) + " m left of the line, with " + skaters.Count + " skaters, fox " + FoxFrom + "-" + FoxTo + " m"); }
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
        // The ground under a point beside the line, under the trestle's own deck if it stands on one (holder's measure).
        float Under(GameObject holder, float side, float along)
        {
            var local = new Vector3(-side, 0, -along); var at = holder.transform.localPosition + holder.transform.localRotation * local; var world = root.TransformPoint(at);
            // The highest surface more than 0.6 m under the rail (the deck and its beams are thinner than that): the snow below.
            float best = float.NaN; string what = "";
            foreach (var hit in Physics.RaycastAll(world + Vector3.up * 30, Vector3.down, 80, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            { if (hit.collider.GetComponentInParent<Rigidbody>()) continue; float y = root.InverseTransformPoint(hit.point).y; if (y < at.y - .6f && y > at.y - 14f) { best = y; what = hit.collider.name; break; } }
            if (float.IsNaN(best)) best = sights.Ground(at, at.y - 3f);
            if (Mathf.Abs(side) < .1f) Debug.Log("[Starlight Cabaret] Route: extras, under the line at " + at.ToString("F1") + " the ground is " + (at.y - best).ToString("F2") + " m down (" + what + ")");
            return best - holder.transform.localPosition.y;
        }
        // The ground under a point given in the holder's own frame (x, z), in that frame's height.
        float UnderLocal(GameObject holder, float x, float z)
        {
            var local = holder.transform.localPosition + holder.transform.localRotation * new Vector3(x, 0, z); var world = root.TransformPoint(local);
            float rail = local.y, best = float.NaN;
            foreach (var hit in Physics.RaycastAll(world + Vector3.up * 30, Vector3.down, 80, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            {
                if (hit.collider.GetComponentInParent<Rigidbody>() || hit.collider.transform.IsChildOf(transform)) continue;
                // The ground's top (its drifts included, what one sees): the highest surface in reach that is not the
                // trestle's timber or a tree (the lowest was a hidden floor under the drifts: the ice was drawn under the snow).
                var n = hit.collider.name; if (n.Contains("Trestle") || n.Contains("Timber") || n.Contains("Tree") || n.Contains("rail") || n.Contains("Rail") || n.Contains("Bridge")) continue;
                float y = root.InverseTransformPoint(hit.point).y; if (y < rail - .6f && y > rail - 14f) { best = y; break; }
            }
            if (float.IsNaN(best)) best = sights.Ground(local, rail - 3f);
            return (holder.transform.localRotation * Vector3.zero).y + best - holder.transform.localPosition.y;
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
            // Laid on the ground metre by metre across (3 rows along), a hand's breadth of packed snow, with a skirt down
            // its edges: where the ground falls away from the line it follows it down instead of floating over it.
            var road = new Shape(); const int N = 22; var g = new float[N + 1, 3];
            for (int i = 0; i <= N; i++) for (int j = 0; j < 3; j++) g[i, j] = Spot(crossing, -(i - N / 2f), -(j - 1) * 1.6f).y + .035f;
            float roadLow = float.MaxValue, roadHigh = float.MinValue;
            for (int i = 0; i < N; i++)
            {
                float x0 = i - N / 2f, x1 = x0 + 1;
                for (int j = 0; j < 2; j++)
                {
                    float z0 = (j - 1) * 1.6f, z1 = z0 + 1.6f;
                    road.Quad("Fresh snow", new Vector3(x0, g[i, j], z0), new Vector3(x0, g[i, j + 1], z1), new Vector3(x1, g[i + 1, j + 1], z1), new Vector3(x1, g[i + 1, j], z0));
                }
                road.Quad("Fresh snow", new Vector3(x0, g[i, 0] - .25f, -1.6f), new Vector3(x0, g[i, 0], -1.6f), new Vector3(x1, g[i + 1, 0], -1.6f), new Vector3(x1, g[i + 1, 0] - .25f, -1.6f));
                road.Quad("Fresh snow", new Vector3(x1, g[i + 1, 2] - .25f, 1.6f), new Vector3(x1, g[i + 1, 2], 1.6f), new Vector3(x0, g[i, 2], 1.6f), new Vector3(x0, g[i, 2] - .25f, 1.6f));
                for (int j = 0; j < 3; j++) { roadLow = Mathf.Min(roadLow, g[i, j]); roadHigh = Mathf.Max(roadHigh, g[i, j]); }
            }
            sights.Show("Route crossing road", road, crossing.transform, Vector3.zero, Quaternion.identity);
            Debug.Log("[Starlight Cabaret] Route: extras, crossing road laid on the ground from " + roadLow.ToString("F2") + " to " + roadHigh.ToString("F2") + " m over the rail");
            var red = Lamp(new Color(1f, .16f, .1f), "Route crossing lamp"); var lampList = new List<Light>();
            for (int k = 0; k < 2; k++)
            {
                float side = k == 0 ? -3.0f : 3.0f; var at = Spot(crossing, side, k == 0 ? 2.2f : -2.2f);
                var post = new Shape();
                post.Box("Iron", new Vector3(0, .9f, 0), new Vector3(.14f, 1.8f, .14f));
                post.Box("Cranberry", new Vector3(0, 1.95f, 0), new Vector3(.62f, .16f, .05f)); post.Box("Fresh snow", new Vector3(0, 1.95f, 0), new Vector3(.66f, .06f, .055f));
                post.Box("Iron", new Vector3(0, 1.55f, 0), new Vector3(.5f, .05f, .05f));
                post.Block("Brass", new Vector3(0, 0, 0), new Vector2(.2f, .2f), new Vector2(.06f, .06f), 2.1f, 2.28f);
                post.Box("Iron", new Vector3(0, 2.5f, 0), new Vector3(.05f, .5f, .05f));
                var p = sights.Show("Route crossing post", post, crossing.transform, at, Quaternion.identity);
                // «БЕРЕГИСЬ ПОЕЗДА» facing the road traffic coming at the line, in the estate's enamel lettering (2.25 signs).
                try { float face = k == 0 ? 1 : -1; FestiveLettering.Plaque(p.transform, "crossing sign " + k, Treatment.Enamel, new Vector3(face * .03f, 2.55f, 0), new Vector3(face, 0, 0), new Vector2(1.05f, .3f), "БЕРЕГИСЬ ПОЕЗДА", "Route crossing sign lettering"); }
                catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Route: crossing lettering unavailable: " + e.Message); }
                foreach (float x in new[] { -.23f, .23f })
                {
                    var lampGo = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(lampGo.GetComponent<Collider>()); lampGo.name = "Route crossing lamp";
                    lampGo.transform.SetParent(p.transform, false); lampGo.transform.localPosition = new Vector3(x, 1.55f, k == 0 ? .05f : -.05f); lampGo.transform.localScale = Vector3.one * .13f;
                    lampGo.GetComponent<MeshRenderer>().sharedMaterial = red; lampGo.SetActive(false);
                    var l = lampGo.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, .2f, .12f); l.range = 5; l.intensity = 1.6f; l.shadows = LightShadows.None; lampList.Add(l);
                }
                // The gate: a striped arm over the road, pivoting at the post.
                var pivot = new GameObject("Route crossing gate pivot").transform; pivot.SetParent(p.transform, false); pivot.localPosition = new Vector3(0, 1.0f, 0);
                pivot.localRotation = Quaternion.Euler(0, 0, 0);
                var arm = new Shape(); float dir = k == 0 ? 1 : -1;
                for (int seg = 0; seg < 6; seg++) arm.Box(seg % 2 == 0 ? "Cranberry" : "Fresh snow", new Vector3(0, 0, dir * (.25f + seg * .5f) * -1), new Vector3(.08f, .1f, .5f));
                sights.Show("Route crossing gate", arm, pivot, Vector3.zero, Quaternion.identity);
                arms[k] = pivot;
            }
            lamps = lampList.ToArray();
            // The sleigh waiting on the road to the left, its horse toward the line.
            var sleighAt = Spot(crossing, -8.5f, 0);
            var waits = new GameObject("Route sleigh"); waits.transform.SetParent(crossing.transform, false); waits.transform.localPosition = sleighAt; waits.transform.localRotation = Quaternion.Euler(0, -90, 0);
            if (sights.models != null && sights.models.Has("route_sleigh")) sights.models.Place("route_sleigh", waits.transform, Vector3.zero, Quaternion.identity, Vector3.one, true);
            else
            {
                var sl = new Shape(); sl.Box("Cranberry", new Vector3(0, .55f, -1.2f), new Vector3(1.1f, .5f, 1.6f)); sl.Box("Brass", new Vector3(-.45f, .12f, -1.2f), new Vector3(.05f, .06f, 2.0f)); sl.Box("Brass", new Vector3(.45f, .12f, -1.2f), new Vector3(.05f, .06f, 2.0f));
                sl.Box("Oak", new Vector3(0, 1.05f, .9f), new Vector3(.5f, .7f, 1.7f)); sl.Box("Oak", new Vector3(0, .45f, .5f), new Vector3(.12f, .9f, .12f)); sl.Box("Oak", new Vector3(0, .45f, 1.4f), new Vector3(.12f, .9f, .12f));
                sights.Show("Route sleigh simple", sl, waits.transform, Vector3.zero, Quaternion.identity);
                var head = new Shape(); head.Box("Oak", new Vector3(0, .1f, .3f), new Vector3(.25f, .3f, .6f));
                horseHead = sights.Show("Route horse head", head, waits.transform, new Vector3(0, 1.35f, 1.7f), Quaternion.identity).transform;
            }
            if (sights.models != null && sights.models.Has("route_villager"))
            {
                // The driver stands in the sleigh (its seat top from RouteModels.json), waving with his right arm.
                var driver = sights.models.Place("route_villager", waits.transform, new Vector3(0, .62f, -1.2f), Quaternion.identity, Vector3.one * .95f);
                var armShape = new Shape(); armShape.Box("Iron", new Vector3(0, .26f, 0), new Vector3(.1f, .52f, .1f)); armShape.Box("Cranberry", new Vector3(0, .54f, 0), new Vector3(.12f, .1f, .12f));
                driverArm = sights.Show("Route driver arm", armShape, driver.transform, new Vector3(.17f, 1.30f, -.07f), Quaternion.Euler(0, 0, -12)).transform;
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

        // The ice's height along the ribbon (its own u, every 2 m from -22 to 22) and where it begins (trimmed short of the village).
        readonly float[] iceY = new float[23]; float iceFrom = -22, iceTo = 22;
        float IceAt(float u) { float k = Mathf.Clamp((u + 22) / 2, 0, 21.999f); int i = (int)k; return Mathf.Lerp(iceY[i], iceY[i + 1], k - i); }
        // A point of the stream: `u` m along the line from StreamS, `q` m to the right of the ribbon's middle (which runs
        // StreamSide m beside the line, bending with it), `y` its height; in the holder's own frame.
        Vector3 L(float u, float q, float y)
        {
            var l = Quaternion.Inverse(stream.transform.localRotation) * (sights.Beside(StreamS + u, StreamSide + q, 0) - stream.transform.localPosition); l.y = y; return l;
        }
        float UnderAt(float u, float q) { var l = L(u, q, 0); return UnderLocal(stream, l.x, l.z); }
        void Stream()
        {
            // A frozen stretch of the brook in the open hollow 28 m left of the line at s 168 (route_tests.rs
            // measure_stream_crossings_clear_of_trees, POND): no trunk within 18 m of its middle, the ground flat to 2 cm,
            // 3.7 m under the rail, 55 m from the village. (A stream across the line cannot be: from s 96 to 170 it runs on a
            // shelf, solid at rail level on its right; and the low ground 16 m left of it at s 98-126 is the village.)
            stream = Holder("Route frozen stream", StreamS); stream.transform.localPosition = sights.Beside(StreamS, StreamSide, 0); stream.transform.localRotation *= Quaternion.Euler(0, -90, 0);
            // Short of the village's houses: its western arm ends 4 m before the nearest of them.
            var houses = sights.village ? sights.village.GetComponentsInChildren<MeshRenderer>().Where(m => m.name.StartsWith("Route model route_house") || m.name.StartsWith("Route model route_chapel") || m.name.StartsWith("Route village house") || m.name.StartsWith("Route village chapel")).Select(m => m.bounds).ToList() : new List<Bounds>();
            Vector3 Point(float u) => stream.transform.parent.TransformPoint(stream.transform.localPosition + stream.transform.localRotation * L(u, Mathf.Sin(u * .12f) * 1.6f, 0));
            for (iceFrom = -9; iceFrom < 0; iceFrom += 1) { var w = Point(iceFrom); if (houses.All(b => Vector2.Distance(new Vector2(w.x, w.z), new Vector2(Mathf.Clamp(w.x, b.min.x, b.max.x), Mathf.Clamp(w.z, b.min.z, b.max.z))) > 4f + 2.9f)) break; }
            // The ice lies on the ground of the hollow, cross-section by cross-section: at the lower of its two banks, so that
            // nowhere does it float over ground that falls away (the higher bank's snow covers its edge instead).
            {
                var w = root.TransformPoint(stream.transform.localPosition + stream.transform.localRotation * L(8, 0, 0));
                Debug.Log("[Starlight Cabaret] Route: extras, under the stream at u 8: " + string.Join(", ", Physics.RaycastAll(w + Vector3.up * 30, Vector3.down, 80, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).Take(6).Select(h => h.collider.name + " " + root.InverseTransformPoint(h.point).y.ToString("F2"))));
            }
            for (int i = 0; i <= 22; i++)
            {
                float u = -22 + i * 2, bend = Mathf.Sin(u * .12f) * 1.6f, half = 2.4f + Mathf.Sin(u * .3f) * .5f;
                iceY[i] = Mathf.Min(Mathf.Min(UnderAt(u, bend - half), UnderAt(u, bend + half)), UnderAt(u, bend)) + .04f;
            }
            // Only on the hollow's floor: from the line out each way while the ground stays within 1.2 m of its lowest
            // (it runs down the valley along the line, 1.8 m over its 28 m; beyond that the ground climbs to the bank).
            { float floor = iceY.Min(); int mid = 11; int lo = mid, hi = mid; while (lo > 0 && iceY[lo - 1] < floor + 2.5f) lo--; while (hi < 22 && iceY[hi + 1] < floor + 2.5f) hi++;
              iceFrom = Mathf.Max(iceFrom, -22 + lo * 2); iceTo = Mathf.Min(9, -22 + hi * 2); }
            var ice = new Material(WardrobeModels.LitShader()) { name = "Route stream ice" }; sights.owned.Add(ice);
            // Dark clear ice (it reads as snow when pale at night), glossy, the lamps shining in it.
            var c = new Color(.16f, .25f, .34f); if (ice.HasProperty("_Color")) ice.SetColor("_Color", c); if (ice.HasProperty("_BaseColor")) ice.SetColor("_BaseColor", c);
            if (ice.HasProperty("_Glossiness")) ice.SetFloat("_Glossiness", .92f); if (ice.HasProperty("_Smoothness")) ice.SetFloat("_Smoothness", .92f); if (ice.HasProperty("_Metallic")) ice.SetFloat("_Metallic", .1f);
            // The ribbon of ice bending a little across the line, and a low snow bank along each edge hiding where it meets the ground.
            var mesh = new Mesh { name = "Route stream ice" }; sights.owned.Add(mesh); var v = new List<Vector3>(); var t = new List<int>();
            var bankMesh = new Mesh { name = "Route stream banks" }; sights.owned.Add(bankMesh); var bv = new List<Vector3>(); var bt = new List<int>();
            for (float u = iceFrom; u <= iceTo + .01f; u += 1f)
            {
                float bend = Mathf.Sin(u * .12f) * 1.6f, half = 2.4f + Mathf.Sin(u * .3f) * .5f, y = IceAt(u);
                v.Add(L(u, bend - half, y)); v.Add(L(u, bend + half, y));
                if (v.Count > 2) { int b = v.Count - 4; t.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 }); }
                foreach (float side in new[] { -1f, 1f })
                {
                    float gIn = y, gOut = UnderAt(u, bend + side * (half + .9f));
                    bv.Add(L(u, bend + side * (half - .15f), gIn - .02f)); bv.Add(L(u, bend + side * (half + .25f), Mathf.Max(gIn, gOut) + .14f)); bv.Add(L(u, bend + side * (half + .9f), gOut - .03f));
                }
                if (bv.Count > 6) { int b = bv.Count - 12; for (int k = 0; k < 2; k++) for (int q = 0; q < 2; q++) { int a0 = b + k * 3 + q, a1 = a0 + 6; bt.AddRange(new[] { a0, a1, a0 + 1, a1, a1 + 1, a0 + 1 }); } }
            }
            mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject("Route stream ice"); go.transform.SetParent(stream.transform, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = ice; r.shadowCastingMode = ShadowCastingMode.Off;
            if (Vector3.Dot(stream.transform.TransformDirection(mesh.normals[0]), Vector3.up) < 0) { t.Reverse(); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); }
            bankMesh.SetVertices(bv); bankMesh.SetTriangles(bt, 0); bankMesh.RecalculateNormals(); bankMesh.RecalculateBounds();
            var banks = new GameObject("Route stream banks"); banks.transform.SetParent(stream.transform, false); banks.AddComponent<MeshFilter>().sharedMesh = bankMesh;
            var bankR = banks.AddComponent<MeshRenderer>(); bankR.sharedMaterial = sights.Snow(); bankR.shadowCastingMode = ShadowCastingMode.Off;
            if (bankMesh.normals.Length > 0 && bankMesh.normals.Average(n => n.y) < 0) { bt.Reverse(); bankMesh.SetTriangles(bt, 0); bankMesh.RecalculateNormals(); }
            {
                var mid = go.transform.TransformPoint(mesh.bounds.center);
                Debug.Log("[Starlight Cabaret] Route: extras, stream ice at " + mid.ToString("F1") + " (world), from u " + iceFrom.ToString("F0") + " to " + iceTo.ToString("F0") + " (village houses " + houses.Count + "), ice heights " + iceY.Min().ToString("F2") + ".." + iceY.Max().ToString("F2") + " over the holder");
            }
            // Lamps on posts along both banks, warm.
            var honey = Lamp(new Color(1f, .78f, .42f), "Route stream lamp");
            foreach (var (u, side) in new[] { (-14f, -1), (-4f, 1), (7f, -1), (16f, 1) })
            {
                if (u < iceFrom + 1 || u > iceTo - 1) continue;
                float bend = Mathf.Sin(u * .12f) * 1.6f; var at = L(u, bend + side * 3.4f, 0); at.y = UnderLocal(stream, at.x, at.z) - .05f;
                var post = new Shape(); post.Box("Iron", new Vector3(0, .9f, 0), new Vector3(.1f, 1.8f, .1f)); post.Box("Iron", new Vector3(0, 1.85f, 0), new Vector3(.28f, .05f, .28f));
                var p = sights.Show("Route stream lamp post", post, stream.transform, at, Quaternion.identity);
                var bulb = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(bulb.GetComponent<Collider>()); bulb.name = "Route stream lamp"; bulb.transform.SetParent(p.transform, false);
                bulb.transform.localPosition = new Vector3(0, 1.68f, 0); bulb.transform.localScale = new Vector3(.2f, .26f, .2f); bulb.GetComponent<MeshRenderer>().sharedMaterial = honey;
            }
            sights.Pools(stream.transform, "Route stream light on the snow", new[] { (-14f, -1), (-4f, 1), (7f, -1), (16f, 1) }.Where(l => l.Item1 >= iceFrom + 1 && l.Item1 <= iceTo - 1)
                .Select(l => (L(l.Item1, Mathf.Sin(l.Item1 * .12f) * 1.6f + l.Item2 * 3.4f, 0), 3.2f, .36f)).ToList());
            var glow = new GameObject("Route stream light").AddComponent<Light>(); glow.transform.SetParent(stream.transform, false); glow.transform.localPosition = new Vector3(0, IceAt(0) + 3.5f, 0);
            glow.type = LightType.Point; glow.range = 24; glow.intensity = 2.2f; glow.color = new Color(1f, .8f, .55f); glow.shadows = LightShadows.None;
            // Skaters going round, each on his own loop.
            for (int k = 0; k < 3; k++)
            {
                float su = Mathf.Lerp(iceFrom + 3, iceTo - 3, (k + .5f) / 3); var centre = L(su, Mathf.Sin(su * .12f) * 1.6f, IceAt(su) + .02f); GameObject skater;
                if (sights.models != null && sights.models.Has("route_villager")) skater = sights.models.Place("route_villager", stream.transform, centre, Quaternion.identity, Vector3.one * (.85f + k * .06f));
                else { var sh = new Shape(); sh.Block("Iron", Vector3.zero, new Vector2(.4f, .3f), new Vector2(.28f, .22f), 0, 1.2f); sh.Block("Cranberry", Vector3.zero, new Vector2(.24f, .24f), new Vector2(.04f, .04f), 1.2f, 1.6f); skater = sights.Show("Route skater", sh, stream.transform, centre, Quaternion.identity); }
                skaters.Add((skater.transform, 2.2f + k * .4f, k * 2.1f, centre));
                // Two of them carry a lantern on a short pole: a warm point going round on the dark ice, seen from the coach.
                if (k != 1)
                {
                    var pole = new Shape(); pole.Box("Iron", new Vector3(.28f, 1.25f, .1f), new Vector3(.03f, .7f, .03f)); sights.Show("Route skater lantern pole", pole, skater.transform, Vector3.zero, Quaternion.identity);
                    var lantern = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(lantern.GetComponent<Collider>()); lantern.name = "Route skater lantern"; lantern.transform.SetParent(skater.transform, false);
                    lantern.transform.localPosition = new Vector3(.28f, 1.62f, .1f); lantern.transform.localScale = new Vector3(.14f, .18f, .14f); lantern.GetComponent<MeshRenderer>().sharedMaterial = sights.Warm();
                }
            }
        }

        void Fox()
        {
            var at = Holder("Route fox", FoxFrom); fox = at; fox.transform.SetParent(transform, false);
            for (int i = 0; i < foxGround.Length; i++) { float s = FoxFrom - 4 + i; var w = sights.Beside(s, FoxSide, 0); foxGround[i] = sights.Ground(w, w.y - 1); }
            if (sights.models != null && sights.models.Has("route_fox")) sights.models.Place("route_fox", fox.transform, Vector3.zero, Quaternion.identity, Vector3.one * 1.35f);
            else
            {
                var f = new Shape(); f.Box("Cranberry", new Vector3(0, .32f, 0), new Vector3(.22f, .24f, .62f)); f.Box("Cranberry", new Vector3(0, .42f, .38f), new Vector3(.18f, .18f, .2f));
                f.Block("Cranberry", new Vector3(0, 0, -.5f), new Vector2(.14f, .3f), new Vector2(.08f, .3f), .26f, .4f); f.Box("Fresh snow", new Vector3(0, .33f, -.72f), new Vector3(.09f, .09f, .1f));
                foreach (float x in new[] { -.07f, .07f }) foreach (float z in new[] { -.22f, .22f }) f.Box("Iron", new Vector3(x, .1f, z), new Vector3(.05f, .22f, .05f));
                sights.Show("Route fox simple", f, fox.transform, Vector3.zero, Quaternion.identity);
            }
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

        void Update()
        {
            if (!sights || sights.train == null || crossing == null) return;
            var cam = Camera.main; var eye = cam ? root.InverseTransformPoint(cam.transform.position) : Vector3.zero; float s = sights.train.TravelDistance, v = sights.Speed, t = Time.time;
            bool nearX = RouteSights.ProbeShowAll || (eye - crossing.transform.localPosition).sqrMagnitude < 90 * 90, nearS = RouteSights.ProbeShowAll || (eye - stream.transform.localPosition).sqrMagnitude < 90 * 90;
            if (crossing.activeSelf != nearX) crossing.SetActive(nearX); if (stream.activeSelf != nearS) stream.SetActive(nearS);
            if (nearX)
            {
                // Down from when the engine is 35 m off until the last coach (25 m behind it) is 6 m past.
                float toEngine = track.Delta(s, CrossingS); bool closed = Mathf.Abs(v) > .05f && toEngine < 35 && toEngine > -31;
                armAngle = Mathf.MoveTowards(armAngle, closed ? 0 : 84, Time.deltaTime * 55);
                for (int k = 0; k < 2; k++) if (arms[k]) arms[k].localRotation = Quaternion.Euler(k == 0 ? -armAngle : armAngle, 0, 0);
                bool on = closed && (int)(t * 2.2f) % 2 == 0;
                for (int i = 0; i < lamps.Length; i++) { bool lit = closed && ((int)(t * 2.2f) + i / 2) % 2 == i % 2; if (lamps[i].gameObject.activeSelf != lit) lamps[i].gameObject.SetActive(lit); }
                if (closed && t >= nextBell && bell) { nextBell = t + (bellClip.length > 1 ? bellClip.length - .05f : .55f); bell.PlayOneShot(bellClip); }
                bool passing = closed && Mathf.Abs(toEngine) < 30;
                if (horseHead) horseHead.localRotation = Quaternion.Euler(passing ? -18 + 14 * Mathf.Sin(t * 5) : 4 * Mathf.Sin(t * .8f), 0, 0);
                if (driverArm) { float z = passing ? -160 + 30 * Mathf.Sin(t * 7) : -12; var e = driverArm.localEulerAngles; driverArm.localRotation = Quaternion.Euler(0, 0, Mathf.LerpAngle(e.z, z, 1 - Mathf.Exp(-6 * Time.deltaTime))); }
                if (passing && jingle && !jingle.isPlaying) jingle.PlayOneShot(jingleClip);
            }
            if (nearS)
                foreach (var (sk, r, phase, c) in skaters)
                {
                    float a = t * .55f * (3.2f / r) + phase; var at = c + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r * .55f);
                    var tangent = new Vector3(-Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r * .55f);
                    at.y = IceAt(-at.x) + .02f; sk.localPosition = at; sk.localRotation = Quaternion.LookRotation(tangent) * Quaternion.Euler(0, 0, -9 + 4 * Mathf.Sin(a * 2)) * Quaternion.Euler(8, 0, 0);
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
                float weave = Mathf.Sin(t * .9f) * .6f, hop = Mathf.Abs(Mathf.Sin(t * 9.5f)); var at = sights.Beside(cs, FoxSide + weave, 0); at.y = FoxGround(cs) + hop * .32f;
                fox.transform.localPosition = at; fox.transform.localRotation = Quaternion.LookRotation(-(track.Frame(cs) * Vector3.forward), Vector3.up) * Quaternion.Euler(-14 * Mathf.Cos(t * 9.5f), 0, 0);
                if (snow && Time.frameCount % 6 == 0 && hop < .15f) snow.Emit(new ParticleSystem.EmitParams { position = fox.transform.position, velocity = Vector3.up * .6f + UnityEngine.Random.insideUnitSphere * .4f, startSize = .1f, startLifetime = .6f, startColor = new Color(.93f, .96f, 1f, .8f) }, 3);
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
            list.Add(("stream-top", st.TransformPoint(new Vector3(0, iy + 14f, -10)), st.TransformPoint(new Vector3(0, iy, 0)))); list.Add(("stream", st.TransformPoint(new Vector3(-16, iy + 5f, 9)), st.TransformPoint(new Vector3(-2, iy + .5f, 0)))); list.Add(("stream-skater", st.TransformPoint(new Vector3(-8, iy + 2.6f, 9)), st.TransformPoint(new Vector3(-8, iy + .8f, 0))));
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
