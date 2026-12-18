using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    // (2.30.3, owner 18 Dec: «почини переезд повозки через дорогу (шлагбаумы, анимация и расположение неверные)») The level
    // crossing at s 52, redone. In the crossing's frame x runs along the road (+x west, toward the open field) and z along
    // the rail.
    // - The road is one ribbon of packed snow along the sleigh's own way, laid on the very snow players walk on (Grounds'
    //   drifts and embankment, else the plain): a straight stretch over the line, with a turning loop at each end (the east
    //   one between the yard's lamp post and the gate, the west one out in the field).
    // - Two gate posts, one on each side of the line, on the right of the road for the traffic coming at it, their arms
    //   across the road when down (parallel to the rail, never over it), pivoting at the post, swinging in 2.3 s, eased.
    //   Lamps blink and the estate's crossing bell rings from 14 s before the engine reaches the road; the arms start down
    //   8.5 s before it and go up when the last coach is clear. From the cabaret's platform, 26 m short of the road, the
    //   timetable's departure notice shuts the road ahead of it; a train sent off by hand gets them down ~3 s before.
    // - The horse sleigh drives that way round and round, on a timetable of the room's own clock (every client the same),
    //   stops at the line while the gates warn or are down, then goes on, catching up its timetable by resting less at the
    //   loops; it faces where it goes, follows the road's rise and fall, and the horse trots with its speed. It stops for
    //   anybody standing in its way. Nothing of it collides: it is drawn, as the rest of the route's sights.
    internal sealed partial class RouteExtras
    {
        const float RoadHalf = 1.4f, GateX = 3.2f, GateZ = 2.3f, ArmLength = 4.15f, NoseAhead = 2.15f, TailBehind = 2.3f;
        const float SleighCycle = 65.536f, Cruise = 2.6f, Accel = .7f;
        // The train along the line around its engine's distance s: the engine's nose 3 m ahead, the last coach's end 36 m behind.
        const float TrainHead = 3f, TrainTail = 36f, WarnEta = 14f, LowerEta = 8.5f, ArmSeconds = 2.3f;
        Transform sleighT, sleighHorse; Mesh sleighMesh; Vector3[] legBase, legNow, legNormBase, legNorm; readonly List<EstateLife.HorseLeg> legs = new List<EstateLife.HorseLeg>();
        float[] pathX, pathZ, pathY; float pathStep, pathLen, holdE, holdW, exitE, exitW, parkW, parkE, driveA, driveB, rest, timeA, timeB;
        double sleighU, clockOffset = double.NaN; float standSince = -1, sleighV, committed = -1, armPhase = -1, gait, lastS = float.NaN, trainDir = 1, nextPeople, nextFleck; bool sleighPlaced, wasShut;
        readonly List<Vector3> people = new List<Vector3>();
        internal static string CrossingState = "";

        float Top(GameObject holder, float x, float z) => Walked(holder, x, z);
        // The snow one walks on there (Grounds' drifts and embankment, else the plain), in the holder's frame.
        float Walked(GameObject holder, float x, float z)
        {
            var world = holder.transform.TransformPoint(new Vector3(x, 0, z));
            if (Grounds.SnowTop(world, out float top) || !float.IsNaN(top))
            {
                // The map's own snowy mounds with colliders of their own (the creek's moraine runs up to the embankment's foot
                // west of the line, up to 0.2 m over the plain there): the road goes over them too, not under.
                foreach (var hit in Physics.RaycastAll(new Vector3(world.x, top + 2f, world.z), Vector3.down, 2.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    if (hit.point.y <= top || hit.point.y > top + .6f || !(hit.collider is MeshCollider) || hit.collider.GetComponentInParent<Rigidbody>()) continue;
                    var r = hit.collider.GetComponent<MeshRenderer>(); bool snowy = false;
                    if (r) foreach (var m in r.sharedMaterials) if (m && m.name.IndexOf("snow", StringComparison.OrdinalIgnoreCase) >= 0) snowy = true;
                    if (snowy) top = hit.point.y;
                }
                return holder.transform.InverseTransformPoint(new Vector3(world.x, top, world.z)).y;
            }
            var local = root.InverseTransformPoint(world); float g = sights.Ground(local, local.y - .5f);
            return holder.transform.InverseTransformPoint(root.TransformPoint(new Vector3(local.x, g, local.z))).y;
        }

        // The sleigh's way: a closed spline through these points (x, z), sampled every 0.2 m: the field loop, over the line
        // eastward, the yard loop, back over the line.
        static readonly Vector2[] Way =
        {
            new Vector2(14, 0), new Vector2(10, 0), new Vector2(6, 0), new Vector2(3, 0), new Vector2(0, 0), new Vector2(-3.2f, 0),
            new Vector2(-5.0f, .9f), new Vector2(-6.6f, 2.6f), new Vector2(-8.3f, 2.9f), new Vector2(-9.6f, 1.5f), new Vector2(-9.5f, -.5f),
            new Vector2(-8.1f, -1.9f), new Vector2(-6.2f, -1.6f), new Vector2(-4.8f, -.6f),
            new Vector2(-3.2f, 0), new Vector2(0, 0), new Vector2(3, 0), new Vector2(6, 0), new Vector2(10, 0), new Vector2(14, 0),
            new Vector2(15.8f, -.7f), new Vector2(17.5f, -2.5f), new Vector2(19.8f, -2.9f), new Vector2(21.4f, -1.4f), new Vector2(21.4f, .8f),
            new Vector2(19.9f, 2.5f), new Vector2(17.6f, 2.5f), new Vector2(15.8f, .7f),
        };
        static Vector2 CatmullRom(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t) =>
            .5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t);

        void BuildWay(GameObject holder)
        {
            var dense = new List<Vector2>(); int n = Way.Length;
            for (int i = 0; i < n; i++) for (int k = 0; k < 24; k++) dense.Add(CatmullRom(Way[(i - 1 + n) % n], Way[i], Way[(i + 1) % n], Way[(i + 2) % n], k / 24f));
            dense.Add(dense[0]);
            float total = 0; var cum = new float[dense.Count]; for (int i = 1; i < dense.Count; i++) cum[i] = total += Vector2.Distance(dense[i - 1], dense[i]);
            int m = Mathf.CeilToInt(total / .2f); pathStep = total / m; pathLen = total; pathX = new float[m]; pathZ = new float[m]; pathY = new float[m];
            for (int i = 0, j = 0; i < m; i++)
            {
                float u = i * pathStep; while (j < cum.Length - 2 && cum[j + 1] < u) j++;
                var p = Vector2.Lerp(dense[j], dense[j + 1], Mathf.InverseLerp(cum[j], cum[j + 1], u)); pathX[i] = p.x; pathZ[i] = p.y;
            }
            // The road's top along the way: the snow there, a hand's breadth over it, lifted to the rail's level between the rails.
            // (Measured every third sample, 0.6 m, and drawn straight between: some 120 rays instead of 360.)
            for (int i = 0; i < m; i += 3) pathY[i] = RoadAt(holder, pathX[i], pathZ[i]);
            for (int i = 0; i < m; i++) if (i % 3 != 0) { int a = i - i % 3, b = a + 3; pathY[i] = b < m ? Mathf.Lerp(pathY[a], pathY[b], (i - a) / 3f) : Mathf.Lerp(pathY[a], pathY[0], (i - a) / (float)(m - a)); }
            // Where the sleigh waits for the gates and where it is clear of them, each way; where it rests at the loops.
            holdE = holdW = exitE = exitW = parkW = parkE = -1; float most = float.MinValue, least = float.MaxValue;
            for (int i = 0; i < m; i++)
            {
                float u = i * pathStep; var at = Pos(u); var head = Heading(u);
                float nose = at.x + head.x * NoseAhead, tail = at.x - head.x * TailBehind;
                if (head.x < -.9f && Mathf.Abs(at.z) < .3f) { if (holdE < 0 && nose < GateX + .6f) holdE = Wrap(u - pathStep); }
                if (at.x > most) { most = at.x; parkW = u; }
                if (at.x < least) { least = at.x; parkE = u; }
            }
            // Walk on from each hold to where the sleigh's tail is past the far gate; the westward hold is the first place after the
            // yard loop's far end where the nose reaches the east gate.
            exitE = Walk(holdE, u => { var a = Pos(u); var h = Heading(u); return a.x - h.x * TailBehind < -GateX - .5f; });
            holdW = Walk(parkE, u => { var a = Pos(u); var h = Heading(u); return h.x > .3f && a.x + h.x * NoseAhead > -GateX - .6f; });
            holdW = Wrap(holdW - pathStep);
            exitW = Walk(holdW, u => { var a = Pos(u); var h = Heading(u); return a.x - h.x * TailBehind > GateX + .5f; });
            driveA = Wrap(parkE - parkW); driveB = pathLen - driveA;
            timeA = DriveTime(driveA); timeB = DriveTime(driveB); rest = Mathf.Max(2, (SleighCycle - timeA - timeB) / 2);
        }
        float Walk(float from, Func<float, bool> until) { for (float d = 0; d < pathLen; d += pathStep) if (until(Wrap(from + d))) return Wrap(from + d); return from; }
        float Wrap(float u) => Mathf.Repeat(u, pathLen);
        float Ahead(float from, float to) => Mathf.Repeat(to - from, pathLen);
        Vector3 Pos(float u)
        {
            u = Wrap(u); float f = u / pathStep; int i = (int)f % pathX.Length, j = (i + 1) % pathX.Length; f -= (int)f;
            return new Vector3(Mathf.Lerp(pathX[i], pathX[j], f), Mathf.Lerp(pathY[i], pathY[j], f), Mathf.Lerp(pathZ[i], pathZ[j], f));
        }
        Vector3 Heading(float u) { var d = Pos(u + .3f) - Pos(u - .3f); d.y = 0; return d.normalized; }
        static float DriveTime(float d) { float ta = Cruise / Accel, da = Cruise * ta; return d >= da ? d / Cruise + ta : 2 * Mathf.Sqrt(d / Accel); }
        static float Driven(float d, float t, out float v)
        {
            // Trapezoid: speed up at Accel, run at Cruise, slow down at Accel (a triangle when short).
            float ta = Cruise / Accel, da = Cruise * ta; float top = Cruise;
            if (d < da) { ta = Mathf.Sqrt(d / Accel); top = Accel * ta; }
            float total = d >= da ? d / Cruise + ta : 2 * ta, cruise = total - 2 * ta;
            if (t <= 0) { v = 0; return 0; }
            if (t >= total) { v = 0; return d; }
            if (t < ta) { v = Accel * t; return .5f * Accel * t * t; }
            if (t < ta + cruise) { v = top; return .5f * Accel * ta * ta + top * (t - ta); }
            float r = total - t; v = Accel * r; return d - .5f * Accel * r * r;
        }
        // Where the timetable has the sleigh at room time `now` (s), unwrapped along the way, and how fast.
        double Timetable(double now, out float v)
        {
            double cycles = Math.Floor(now / SleighCycle); float t = (float)(now - cycles * SleighCycle); double baseU = cycles * pathLen + parkW; v = 0;
            if (t < rest) return baseU;
            t -= rest; if (t < timeA) return baseU + Driven(driveA, t, out v);
            t -= timeA; if (t < rest) return baseU + driveA;
            t -= rest; return baseU + driveA + Driven(driveB, t, out v);
        }

        float RoadAt(GameObject holder, float x, float z)
        {
            float y = Top(holder, x, z) + .035f;
            // Between and beside the rails the road is the crossing's planking, at the line's own level (the rails show).
            if (Mathf.Abs(x) < 1.9f) y = Mathf.Lerp(Mathf.Max(y, .01f), y, Mathf.InverseLerp(1.2f, 1.9f, Mathf.Abs(x)));
            return y;
        }

        void Crossing()
        {
            crossing = Holder("Route level crossing", CrossingS);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            BuildWay(crossing);
            // The road: a ribbon of packed snow along the way, its middle and edges each on the ground, a skirt down its edges.
            var road = new Shape(); float roadLow = float.MaxValue, roadHigh = float.MinValue; int every = 3;
            for (int i = 0; i < pathX.Length; i += every)
            {
                float u0 = i * pathStep, u1 = Mathf.Min(i + every, pathX.Length) * pathStep;
                Vector3 a = Pos(u0), b = Pos(u1), ha = Heading(u0), hb = Heading(u1); Vector3 na = new Vector3(-ha.z, 0, ha.x) * RoadHalf, nb = new Vector3(-hb.z, 0, hb.x) * RoadHalf;
                Vector3 E(Vector3 c, Vector3 n, float side) { var p = c + n * side; p.y = Mathf.Max(RoadAt(crossing, p.x, p.z), side == 0 ? c.y : float.MinValue); return p; }
                var al = E(a, na, -1); var am = E(a, na, 0); var ar = E(a, na, 1); var bl = E(b, nb, -1); var bm = E(b, nb, 0); var br = E(b, nb, 1);
                // (Wound so that the faces look up and out: the Shape takes a quad's front from its first three corners.)
                road.Quad("Fresh snow", am, bm, bl, al); road.Quad("Fresh snow", ar, br, bm, am);
                road.Quad("Fresh snow", al, bl, bl + Vector3.down * .25f, al + Vector3.down * .25f); road.Quad("Fresh snow", ar + Vector3.down * .25f, br + Vector3.down * .25f, br, ar);
                roadLow = Mathf.Min(roadLow, Mathf.Min(al.y, ar.y)); roadHigh = Mathf.Max(roadHigh, Mathf.Max(al.y, ar.y));
            }
            sights.Show("Route crossing road", road, crossing.transform, Vector3.zero, Quaternion.identity).GetComponent<MeshRenderer>().sharedMaterial = craft.PackedSnow;
            var red = Lamp(new Color(1f, .16f, .1f), "Route crossing lamp"); var lampList = new List<Light>();
            for (int k = 0; k < 2; k++)
            {
                // k 0: the west post (traffic from the field, going -x: its right is +z); k 1: the east post. `face` is toward the traffic.
                float face = k == 0 ? 1 : -1; var at = new Vector3(face * GateX, 0, face * GateZ); at.y = Top(crossing, at.x, at.z);
                var post = new Shape();
                post.Box("Iron", new Vector3(0, 1.21f, 0), new Vector3(.14f, 2.42f, .14f));
                post.Block("Brass", new Vector3(0, 0, 0), new Vector2(.24f, .24f), new Vector2(.08f, .08f), 0, .22f);
                // The lamp board across the post, facing the road; the post's warning cross over it.
                post.Box("Iron", new Vector3(face * .05f, 1.55f, 0), new Vector3(.04f, .2f, .62f));
                post.Box("Cranberry", new Vector3(face * .07f, 2.05f, 0), new Vector3(.04f, .16f, .66f)); post.Box("Fresh snow", new Vector3(face * .08f, 2.05f, 0), new Vector3(.03f, .06f, .7f));
                // The gate's housing and counterweight on the post at the arm's pivot.
                post.Box("Iron", new Vector3(0, 1.0f, 0), new Vector3(.26f, .3f, .26f));
                var p = sights.Show("Route crossing post", post, crossing.transform, at, Quaternion.identity);
                try { FestiveLettering.Plaque(p.transform, "crossing sign " + k, Treatment.Enamel, new Vector3(face * .1f, 2.5f, 0), new Vector3(face, 0, 0), new Vector2(1.05f, .3f), L.T("БЕРЕГИСЬ ПОЕЗДА"), "Route crossing sign lettering"); }
                catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Route: crossing lettering unavailable: " + e.Message); }
                foreach (float z in new[] { -.21f, .21f })
                {
                    var lampGo = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(lampGo.GetComponent<Collider>()); lampGo.name = "Route crossing lamp";
                    lampGo.transform.SetParent(p.transform, false); lampGo.transform.localPosition = new Vector3(face * .1f, 1.55f, z); lampGo.transform.localScale = Vector3.one * .13f;
                    lampGo.GetComponent<MeshRenderer>().sharedMaterial = red; lampGo.SetActive(false);
                    var l = lampGo.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, .2f, .12f); l.range = 5; l.intensity = 1.6f; l.shadows = LightShadows.None; lampList.Add(l);
                }
                // The arm: from the post across the road (toward -face z), striped, with a counterweight behind the pivot.
                var pivot = new GameObject("Route crossing gate pivot").transform; pivot.SetParent(p.transform, false); pivot.localPosition = new Vector3(face * .2f, 1.0f, 0);
                var arm = new Shape(); int segs = 8; float seg = ArmLength / segs;
                for (int i = 0; i < segs; i++) arm.Box(i % 2 == 0 ? "Cranberry" : "Fresh snow", new Vector3(0, 0, -face * (seg * (i + .5f))), new Vector3(.07f, .09f, seg));
                arm.Box("Iron", new Vector3(0, 0, face * .35f), new Vector3(.12f, .16f, .5f));
                sights.Show("Route crossing gate", arm, pivot, Vector3.zero, Quaternion.identity);
                arms[k] = pivot;
            }
            lamps = lampList.ToArray();
            // The sleigh, on its way; its lantern's light goes with it.
            var waits = new GameObject("Route sleigh"); waits.transform.SetParent(crossing.transform, false); sleighT = waits.transform;
            horseHead = craft.Sleigh(waits.transform, legs, out sleighMesh);
            legBase = sleighMesh.vertices; legNow = (Vector3[])legBase.Clone(); legNormBase = sleighMesh.normals; legNorm = (Vector3[])legNormBase.Clone();
            var lantern = new GameObject("Sleigh lantern light").AddComponent<Light>();
            lantern.transform.SetParent(waits.transform, false); lantern.transform.localPosition = new Vector3(.95f, 1.92f, -.25f);
            lantern.type = LightType.Point; lantern.color = new Color(1, .74f, .45f); lantern.intensity = 2.5f; lantern.range = 4.4f; lantern.shadows = LightShadows.None;
            if (sights.models != null && sights.models.Has("route_villager"))
            {
                var driver = sights.models.Place("route_villager", waits.transform, new Vector3(0, .59f, -1.2f), Quaternion.identity, Vector3.one * .95f);
                driverArm = craft.Sleeve(driver.transform, 2); driverNeck = driver.transform.Find("Neck");
            }
            PlaceSleigh(Wrap(parkW), 0);
            // A warm lamp on a post by the road, west of the line, and its light on the snow of the road.
            {
                var lampAt = new Vector3(5.2f, 0, -2.6f); lampAt.y = Top(crossing, lampAt.x, lampAt.z); var lp = new Shape(); lp.Box("Iron", new Vector3(0, 1.3f, 0), new Vector3(.1f, 2.6f, .1f)); lp.Box("Iron", new Vector3(0, 2.62f, 0), new Vector3(.3f, .05f, .3f));
                var post = sights.Show("Route crossing lamp post", lp, crossing.transform, lampAt, Quaternion.identity);
                var bulb = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(bulb.GetComponent<Collider>()); bulb.name = "Route crossing warm lamp"; bulb.transform.SetParent(post.transform, false);
                bulb.transform.localPosition = new Vector3(0, 2.45f, 0); bulb.transform.localScale = new Vector3(.22f, .3f, .22f); bulb.GetComponent<MeshRenderer>().sharedMaterial = sights.Warm();
                sights.Pools(crossing.transform, "Route crossing light on the snow", new List<(Vector3, float, float)> { (new Vector3(lampAt.x, 0, lampAt.z), 2.8f, .36f), (new Vector3(0, 0, 0), 2.6f, .18f) });
            }
            Debug.Log("[Starlight Cabaret] Route: crossing road along the sleigh's way, " + pathLen.ToString("F1") + " m round, " + roadLow.ToString("F2") + " to " + roadHigh.ToString("F2") + " m over the rail; holds at " + holdE.ToString("F1") + "/" + holdW.ToString("F1") + ", clear at " + exitE.ToString("F1") + "/" + exitW.ToString("F1") + ", rests " + rest.ToString("F1") + " s at each loop; ground " + string.Join(" ", new[] { -9f, -6, -3, 0, 3, 6, 9, 14, 20 }.Select(q => q + ":" + Top(crossing, q, 0).ToString("F2"))) + "; laid in " + clock.ElapsedMilliseconds + " ms; the carriage's mesh " + (sleighMesh ? sleighMesh.vertexCount : 0) + " vertices, " + legs.Count + " legs");
            // The estate's own crossing bell (Audio/crossing.wav, as at the station), and the sleigh's bells (Unity AI).
            bell = sights.Voice(crossing.transform, Vector3.up * 2, 4, 60, .5f); bellClip = sights.Clip("crossing"); if (!bellClip) { bellClip = CrossingBell(); sights.owned.Add(bellClip); }
            jingle = sights.Voice(waits.transform, Vector3.up * 1.5f, 3, 35, .45f); jingleClip = sights.Clip("route-sleigh-bells"); if (!jingleClip) { jingleClip = Jingle(); sights.owned.Add(jingleClip); }
            yip = sights.Voice(transform, Vector3.zero, 3, 40, .5f); yipClip = sights.Clip("route-fox-bark");
        }

        void PlaceSleigh(float u, float speed)
        {
            var at = Pos(u); var head = Heading(u);
            float front = Pos(u + 1.1f).y, back = Pos(u - 1.2f).y, pitch = Mathf.Atan2(front - back, 2.3f) * Mathf.Rad2Deg;
            sleighT.localPosition = at + Vector3.up * .005f;
            sleighT.localRotation = Quaternion.LookRotation(head, Vector3.up) * Quaternion.Euler(-pitch, 0, 0);
        }

        // The road is shut to the sleigh: the lamps are warning or an arm is not up.
        bool warning;
        void CrossingUpdate(float t, float dt)
        {
            // The train: which way it goes (from how its distance moves), when its nose reaches the road, whether it is on it.
            float s = sights.train.TravelDistance, v = sights.Speed;
            if (!float.IsNaN(lastS)) { float ds = track.Delta(lastS, s); if (Mathf.Abs(ds) > .001f && Mathf.Abs(ds) < 5) trainDir = Mathf.Sign(ds); }
            lastS = s;
            float d = track.Delta(s, CrossingS); // the crossing's distance ahead of the engine along the line
            bool onRoad = d < TrainHead + RoadHalf + .6f && d > -TrainTail - RoadHalf - .6f;
            float eta = float.PositiveInfinity;
            if (!onRoad && v > .05f)
            {
                float gap = trainDir > 0 ? d - TrainHead - RoadHalf : -TrainTail - RoadHalf - d;
                // (It leaves the cabaret's platform 52 m before the road, still gathering speed: the distance counts too.)
                if (gap > 0 && gap < 150) eta = Mathf.Min(gap / v, gap / 5.5f);
            }
            // Standing at the cabaret's platform, 26 m short of the road, with the timetable about to send it off: the road shuts
            // as if it were coming (a train sent off by hand there gets the gates down some 3 s before it reaches the road).
            if (!onRoad && v <= .05f && sights.train.DepartureLeft > 0 && d - TrainHead - RoadHalf > 0 && d - TrainHead - RoadHalf < 40)
                eta = Mathf.Min(eta, sights.train.DepartureLeft + Mathf.Sqrt(2 * (d - TrainHead - RoadHalf) / .9f));
            // A round stops at the platform for a few seconds and goes on over the road: gates that came down for it stay down
            // while it stands there up to 8 s (no down-up-down), then go up if it stays.
            float shortOf = d - TrainHead - RoadHalf; bool standsShort = !onRoad && v <= .05f && shortOf > 0 && shortOf < 40;
            if (!standsShort) standSince = -1; else if (standSince < 0) standSince = t;
            if (standsShort && armPhase > .5f && t - standSince < 8) eta = Mathf.Min(eta, LowerEta - .1f);
            warning = onRoad || eta < WarnEta;
            float sleighAt = (float)(sleighU % pathLen); if (sleighAt < 0) sleighAt += pathLen;
            bool sleighIn = sleighPlaced && (Ahead(holdE, sleighAt) < Ahead(holdE, exitE) || Ahead(holdW, sleighAt) < Ahead(holdW, exitW));
            bool down = onRoad || eta < LowerEta && (!sleighIn || eta < 4.5f);
            if (armPhase < 0) armPhase = down ? 1 : 0;
            armPhase = Mathf.MoveTowards(armPhase, down ? 1 : 0, dt / ArmSeconds);
            float eased = armPhase * armPhase * (3 - 2 * armPhase), up = 84 * (1 - eased);
            // Arm k points toward -face z; a turn about x lifts it: +angle for the west arm (pointing -z), -angle for the east one.
            for (int k = 0; k < 2; k++) if (arms[k]) arms[k].localRotation = Quaternion.Euler(k == 0 ? up : -up, 0, 0);
            bool blink = warning || armPhase > .01f;
            for (int i = 0; i < lamps.Length; i++) { bool lit = blink && ((int)(t * 2.2f) + i) % 2 == 0; if (lamps[i].gameObject.activeSelf != lit) lamps[i].gameObject.SetActive(lit); }
            if (warning && t >= nextBell && bell) { nextBell = t + (bellClip.length > 1 ? bellClip.length - .05f : .55f); bell.PlayOneShot(bellClip); }
            Sleigh(t, dt, warning || armPhase > .001f);
            bool passing = onRoad || eta < 4;
            if (driverNeck) driverNeck.localRotation = Quaternion.Euler(2 * Mathf.Sin(t * 1.52f), passing ? 29 : 9 * Mathf.Sin(t * .74f), 0);
            if (driverArm) { float z = passing && sleighV < .2f ? 132 + 24 * Mathf.Sin(t * 7) : 8; var e = driverArm.localEulerAngles; driverArm.localRotation = Quaternion.Euler(0, 0, Mathf.LerpAngle(e.z, z, 1 - Mathf.Exp(-6 * dt))); }
            if (horseHead) horseHead.localRotation = Quaternion.Euler(passing && sleighV < .2f ? -18 + 14 * Mathf.Sin(t * 5) : 4 * Mathf.Sin(t * .8f) + 5 * Mathf.Sin(gait * 2) * Mathf.Clamp01(sleighV / 1.5f), 0, 0);
            if ((passing && sleighV < .2f || sleighV > .6f) && jingle && !jingle.isPlaying) jingle.PlayOneShot(jingleClip);
            CrossingState = "train d " + d.ToString("F1") + " eta " + (float.IsInfinity(eta) ? "-" : eta.ToString("F1")) + (onRoad ? " on the road" : "") + ", arms " + armPhase.ToString("F2") + (warning ? " warning" : "") + ", sleigh " + sleighAt.ToString("F1") + (sleighIn ? " in" : "") + " v " + sleighV.ToString("F2");
        }

        void Sleigh(float t, float dt, bool shut)
        {
            // (A hold behind its timetable is caught up driving a little faster and resting less; only a sleigh more than a round
            // and a half off it, or seen afresh, is put where the timetable has it.)
            // The room's clock, smoothed into this machine's own (it moves by milliseconds and arrives in steps).
            double local = Time.unscaledTimeAsDouble, room = (uint)WinterNight.Clock / 1000.0, off = room - local;
            if (double.IsNaN(clockOffset) || Math.Abs(off - clockOffset) > 2) clockOffset = off; else clockOffset += (off - clockOffset) * Math.Min(1, dt * .5);
            double want = Timetable(local + clockOffset, out float wantV);
            float at = (float)(sleighU % pathLen); if (at < 0) at += pathLen;
            if (!sleighPlaced || Math.Abs(want - sleighU) > pathLen * 1.5f)
            {
                sleighU = want; sleighV = wantV; sleighPlaced = true; at = (float)(want % pathLen);
                // Arriving while the gates are shut: it waits at its line if the timetable has it on the crossing.
                if (shut) { if (Ahead(holdE, at) < Ahead(holdE, exitE)) sleighU -= Ahead(holdE, at); else if (Ahead(holdW, at) < Ahead(holdW, exitW)) sleighU -= Ahead(holdW, at); sleighV = 0; }
            }
            float goal = Mathf.Clamp(wantV + .8f * (float)(want - sleighU), 0, 3.3f), free = float.PositiveInfinity;
            // Stop at the line while the crossing is shut. Whoever is already too close to stop gently when the lamps start
            // (or is past the line) is committed and clears: the arms wait for it (CrossingUpdate). The line is never passed
            // otherwise, however long a frame is.
            if (shut && !wasShut) { committed = -1; foreach (float hold in new[] { holdE, holdW }) { float gap = Ahead(at, hold); if (gap < sleighV * sleighV / 3.2f + .3f) committed = hold; } }
            wasShut = shut; if (!shut) committed = -1;
            if (shut) foreach (float hold in new[] { holdE, holdW })
                {
                    if (hold == committed) continue; float gap = Ahead(at, hold); if (gap > 30) continue;
                    goal = Mathf.Min(goal, Mathf.Sqrt(2 * 1.1f * Mathf.Max(0, gap - .05f))); free = Mathf.Min(free, gap);
                }
            // Anybody on the road just ahead: it stops short of them.
            if (t >= nextPeople) { nextPeople = t + .5f; people.Clear(); foreach (var g in FindObjectsOfType<NativeGuestView>()) if (g) people.Add(crossing.transform.InverseTransformPoint(g.transform.position)); var own = PlayerController.instance; if (own) people.Add(crossing.transform.InverseTransformPoint(own.transform.position)); }
            foreach (var p in people)
                for (float ahead = NoseAhead - .4f; ahead < NoseAhead + 3.5f; ahead += .5f)
                {
                    var q = Pos(at + ahead); if (Mathf.Abs(p.y - q.y) > 2.2f || (new Vector2(p.x - q.x, p.z - q.z)).sqrMagnitude > .9f * .9f) continue;
                    float gap = Mathf.Max(0, ahead - NoseAhead - .1f); goal = Mathf.Min(goal, Mathf.Sqrt(2 * 1.1f * gap)); free = Mathf.Min(free, gap); break;
                }
            sleighV = Mathf.MoveTowards(sleighV, goal, (goal < sleighV ? 1.6f : .9f) * dt);
            float step = sleighV * dt; if (step >= free) { step = Mathf.Max(0, free); sleighV = 0; }
            sleighU += step; at = (float)(sleighU % pathLen); if (at < 0) at += pathLen;
            PlaceSleigh(at, sleighV);
            // The horse's trot: diagonal pairs together, a stride of 1.5 m, the swing growing with the pace.
            gait += sleighV * dt / 1.5f * 2 * Mathf.PI; float swing = 24 * Mathf.Clamp01(sleighV / 1.4f);
            // (The legs are vertices of the carriage's 11k-vertex mesh, re-sent each frame they move: only within 45 m of the eye.)
            var cam = Camera.main; bool close = !cam || (cam.transform.position - sleighT.position).sqrMagnitude < 45 * 45;
            if (legs.Count > 0 && close && (swing > .1f || legNow[legs[0].From] != legBase[legs[0].From]))
            {
                foreach (var leg in legs)
                {
                    float a = swing * Mathf.Sin(gait + (leg.Front == leg.Left ? 0 : Mathf.PI)) * (leg.Front ? 1 : -.8f);
                    var r = Quaternion.AngleAxis(a, Vector3.right);
                    for (int i = leg.From; i < leg.To; i++) { legNow[i] = leg.Hip + r * (legBase[i] - leg.Hip); legNorm[i] = r * legNormBase[i]; }
                }
                sleighMesh.SetVertices(legNow); sleighMesh.SetNormals(legNorm);
            }
            // Snow from the runners at a trot.
            if (snow && sleighV > 1 && t >= nextFleck)
            {
                nextFleck = t + .12f; var back = sleighT.TransformPoint(new Vector3(UnityEngine.Random.Range(-.5f, .5f), .05f, -2.1f));
                snow.Emit(new ParticleSystem.EmitParams { position = back, velocity = Vector3.up * .5f + UnityEngine.Random.insideUnitSphere * .3f - sleighT.forward * .3f, startSize = .09f, startLifetime = .5f, startColor = new Color(.93f, .96f, 1f, .8f) }, 1);
            }
        }
    }
}
