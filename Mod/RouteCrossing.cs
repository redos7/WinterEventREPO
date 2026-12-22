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
    //   drifts and embankment, else the plain): from the open field, straight over the line on planks, through the gap in the
    //   fence into the station's yard, round there and back.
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
        const float SleighCycle = 131.072f, Cruise = 2.3f, Accel = .7f;
        const float TrainHead = 3f, WarnEta = 14f, LowerEta = 8.5f, ArmSeconds = 2.3f;
        Transform sleighT;
        float[] pathX, pathZ, pathY; float pathStep, pathLen, holdE, holdW, exitE, exitW, parkW, parkE, driveA, driveB, rest, timeA, timeB;
        double sleighU, clockOffset = double.NaN; float standSince = -1, sleighV, committed = -1, armPhase = -1, lastS = float.NaN, farS, wentAt = -9, trainDir = 1, nextPeople, nextFleck, nextBreath, lastHeading; bool sleighPlaced, wasShut, foulE, foulW;
        readonly List<Vector3> people = new List<Vector3>();
        internal static string CrossingState = "";

        // The snow one walks on there (Grounds' drifts and embankment, else the plain), in the holder's frame.
        float Top(GameObject holder, float x, float z)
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

        // The sleigh's way, a closed one: straights and bends (metres, degrees to the left), from the middle of the line out to
        // the field. (2.34.48, owner: «путь повозки через дорогу не совсем корректный») It went round and round in two drops
        // right beside the rails, with bends of 1.3 m that folded horse and sleigh to 65 degrees. Now it comes a long way
        // through the field, crosses at a right angle, turns in the station's yard and drives off again; no bend is under
        // 3.6 m, and the mountain's foot, trees, lamps and fences are clear of it (dpw-033-notes/snow-props/tools/waymap.py).
        static readonly (float metres, float left)[] Way =
        {
            (6.8f, 0), (7.854f, 90), (.5f, 0), (3.630f, 26), (1.695f, 0), (3.630f, -26), (4, 0), (12.252f, -180), (7, 0), (5.236f, -5),
            (21.812f, 0), (10.996f, -175), (2, 0), (4.817f, -46), (1, 0), (11.868f, 136), (14, 0),
            (5.803f, -66.5f), (3.770f, -60), (18.850f, 300), (3.770f, -60), (5.803f, 66.5f), (7, 0),
        };

        void BuildWay(GameObject holder)
        {
            var dense = new List<Vector2> { Vector2.zero }; double wx = 0, wz = 0, wh = 0;
            foreach (var (metres, left) in Way)
            {
                int n = Mathf.CeilToInt(metres / .1f); double turn = left * Math.PI / 180 / n;
                for (int k = 0; k < n; k++) { wh += turn / 2; wx += Math.Cos(wh) * metres / n; wz += Math.Sin(wh) * metres / n; wh += turn / 2; dense.Add(new Vector2((float)wx, (float)wz)); }
            }
            // (it closes to the millimetre; what is left is spread along it)
            var gapAt = dense[dense.Count - 1]; for (int i = 0; i < dense.Count; i++) dense[i] -= gapAt * (i / (float)(dense.Count - 1));
            float total = 0; var cum = new float[dense.Count]; for (int i = 1; i < dense.Count; i++) cum[i] = total += Vector2.Distance(dense[i - 1], dense[i]);
            int m = Mathf.CeilToInt(total / .2f); pathStep = total / m; pathLen = total; pathX = new float[m]; pathZ = new float[m]; pathY = new float[m];
            for (int i = 0, j = 0; i < m; i++)
            {
                float u = i * pathStep; while (j < cum.Length - 2 && cum[j + 1] < u) j++;
                var p = Vector2.Lerp(dense[j], dense[j + 1], Mathf.InverseLerp(cum[j], cum[j + 1], u)); pathX[i] = p.x; pathZ[i] = p.y;
                // Follow the embankment crest at the same spacing as the runners; the plain needs only every other point.
                pathY[i] = Banked(p.x) || i % 2 == 0 || i == m - 1 ? RoadAt(holder, p.x, p.y) : float.NaN;
            }
            for (int i = 0; i < m; i++) if (float.IsNaN(pathY[i])) pathY[i] = (pathY[i - 1] + (float.IsNaN(pathY[i + 1]) ? pathY[i - 1] : pathY[i + 1])) / 2;
            // Where the sleigh waits for the gates (at the foot of the embankment, on the level) and where it is clear of them,
            // each way; where it rests at the loops.
            holdE = holdW = exitE = exitW = parkW = parkE = -1; float most = float.MinValue, least = float.MaxValue;
            for (int i = 0; i < m; i++)
            {
                float u = i * pathStep; var at = Pos(u); var head = Heading(u);
                float nose = at.x + head.x * NoseAhead;
                if (head.x < -.9f && Mathf.Abs(at.z) < .3f) { if (holdE < 0 && nose < GateX + 3.1f) holdE = Wrap(u - pathStep); }
                if (at.x > most) { most = at.x; parkW = u; }
                if (at.x < least) { least = at.x; parkE = u; }
            }
            // Walk on from each hold to where the sleigh's tail is past the far gate; the westward hold is the first place after the
            // yard loop's far end where the nose reaches the east gate.
            exitE = Walk(holdE, u => { var a = Pos(u); var h = Heading(u); return a.x - h.x * TailBehind < -GateX - .5f; });
            holdW = Walk(parkE, u => { var a = Pos(u); var h = Heading(u); return h.x > .3f && a.x + h.x * NoseAhead > -GateX - 2.2f; });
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

        // Planks lie between and beside the rails, just under the rails' tops (the line falls 2.4 cm a metre there). The road's
        // snow runs up to them on both sides: horse and runners used to go through the rails, 12 cm below their tops.
        const float PlankEnd = 1.5f, PlankFall = .0238f;
        static float PlankTop(float z) => .163f - PlankFall * z;
        static bool Banked(float x) => x > -13 && x < 7.6f;
        float RoadAt(GameObject holder, float x, float z)
        {
            float y = Top(holder, x, z) + .045f, off = Mathf.Abs(x);
            return off < 2.7f && Mathf.Abs(z) < 2 ? Mathf.Lerp(Mathf.Max(y, PlankTop(z)), y, Mathf.SmoothStep(0, 1, (off - PlankEnd) / 1.2f)) : y;
        }

        // The way, the road and what stands there: three steps while loading.
        void CrossingWay() { crossing = Holder("Route level crossing", CrossingS); BuildWay(crossing); }
        void CrossingRoad()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            // The road: a ribbon of packed snow along the way, its middle and edges each on the ground, a skirt down its edges.
            var road = new Shape();
            float roadLow = float.MaxValue, roadHigh = float.MinValue;
            // Five points across: the banks and drifts are not straight from edge to edge, and the ground came through a ribbon
            // of three. The straight over the line is driven both ways and laid once.
            Vector3[] Section(int i)
            {
                var centre = new Vector3(pathX[i], pathY[i], pathZ[i]); var tangent = Heading(i * pathStep); bool banked = Banked(centre.x);
                float half = Mathf.Lerp(RoadHalf, 1.05f, Mathf.InverseLerp(6.5f, 10.5f, Mathf.Abs(centre.x))); var side = new Vector3(-tangent.z, 0, tangent.x) * half;
                var across = new Vector3[5]; across[2] = centre;
                foreach (int k in new[] { 0, 4, 1, 3 })
                {
                    var p = centre + side * (k / 2f - 1);
                    p.y = k == 0 || k == 4 || banked ? RoadAt(crossing, p.x, p.z) : (centre.y + across[k == 1 ? 0 : 4].y) / 2;
                    if (Mathf.Abs(p.x) < PlankEnd - .08f) p.y = Mathf.Min(p.y, .07f);
                    across[k] = p;
                }
                if (Mathf.Abs(centre.x) < PlankEnd - .08f) across[2].y = Mathf.Min(across[2].y, .07f);
                roadLow = Mathf.Min(roadLow, Mathf.Min(across[0].y, across[4].y)); roadHigh = Mathf.Max(roadHigh, Mathf.Max(across[0].y, across[4].y));
                return across;
            }
            var skirt = Vector3.down * .4f; Vector3[] before = null, first = null; int count = pathX.Length;
            for (int i = 0; i <= count; i++)
            {
                int at = i % count; bool twice = Mathf.Abs(pathX[at]) < 6.6f && Mathf.Abs(pathZ[at]) < .02f && Heading(at * pathStep).x > .9f;
                if (twice) { before = null; continue; }
                if (before != null && i < count && i % 2 == 1 && !Banked(pathX[at])) continue;
                var here = i == count && first != null ? first : Section(at); if (i == 0) first = here;
                if (before != null)
                {
                    for (int k = 0; k < 4; k++) road.Quad("Fresh snow", before[k + 1], here[k + 1], here[k], before[k]);
                    road.Quad("Fresh snow", before[0], here[0], here[0] + skirt, before[0] + skirt);
                    road.Quad("Fresh snow", before[4] + skirt, here[4] + skirt, here[4], before[4]);
                }
                before = here;
            }
            sights.Show("Route crossing road", road, crossing.transform, Vector3.zero, Quaternion.identity).GetComponent<MeshRenderer>().sharedMaterial = craft.PackedSnow;
            // The planking, along the line: four planks between the rails, three outside each, a finger's gap for the flanges.
            var planks = new Shape(); int plank = 0;
            void Plank(float x, float wide)
            {
                float uneven = .006f * Mathf.Sin(plank * 2.1f), longer = .05f * Mathf.Sin(plank * 3.7f);
                planks.Box(plank++ % 3 == 1 ? "OakLight" : "Oak", new Vector3(x, -.055f - Mathf.Abs(uneven), longer), new Vector3(wide - .015f, .11f, 3.1f));
            }
            for (int k = 0; k < 4; k++) Plank(-.345f + k * .22f, .22f);
            for (int k = 0; k < 3; k++) { Plank(.71f + .13f + k * .26f, .26f); Plank(-.74f - .13f - k * .26f, .26f); }
            sights.Show("Route crossing planks", planks, crossing.transform, new Vector3(0, PlankTop(0), 0), Quaternion.Euler(Mathf.Atan(PlankFall) * Mathf.Rad2Deg, 0, 0));
            roadNote = roadLow.ToString("F2") + " to " + roadHigh.ToString("F2") + " m over the rail, laid in " + clock.ElapsedMilliseconds + " ms";
        }
        string roadNote;
        void Crossing()
        {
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
                // Snow on what stands still of it: the sign, the warning board, the lamp board. The arm shakes its own off.
                SoftSnow.Pillow(post, new Vector3(face * .09f, 2.645f, 0), Quaternion.identity, new Vector2(.05f, 1.0f), .060f, k * 5 + 1, 0, .4f, 24);
                SoftSnow.Pillow(post, new Vector3(face * .07f, 2.128f, 0), Quaternion.identity, new Vector2(.05f, .64f), .040f, k * 5 + 2, 0, .4f, 18);
                SoftSnow.Pillow(post, new Vector3(face * .05f, 1.65f, 0), Quaternion.identity, new Vector2(.045f, .60f), .040f, k * 5 + 3, 0, .4f, 18);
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
            team = craft.Sleigh(waits.transform);
            var lantern = new GameObject("Sleigh lantern light").AddComponent<Light>();
            lantern.transform.SetParent(team.Sleigh, false); lantern.transform.localPosition = new Vector3(.95f, 1.92f, .95f);
            lantern.type = LightType.Point; lantern.color = new Color(1, .74f, .45f); lantern.intensity = 2.5f; lantern.range = 4.4f; lantern.shadows = LightShadows.None;
            PlaceSleigh(Wrap(parkW));
            // A warm lamp on a post by the road, west of the line, and its light on the snow of the road.
            {
                var lampAt = new Vector3(5.2f, 0, -2.6f); lampAt.y = Top(crossing, lampAt.x, lampAt.z); var lp = new Shape(); lp.Box("Iron", new Vector3(0, 1.3f, 0), new Vector3(.1f, 2.6f, .1f)); lp.Box("Iron", new Vector3(0, 2.62f, 0), new Vector3(.3f, .05f, .3f)); SoftSnow.Pillow(lp, new Vector3(0, 2.643f, 0), Quaternion.identity, new Vector2(.29f, .29f), .075f, 8.8f, .03f, .3f, 16);
                var post = sights.Show("Route crossing lamp post", lp, crossing.transform, lampAt, Quaternion.identity);
                var bulb = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(bulb.GetComponent<Collider>()); bulb.name = "Route crossing warm lamp"; bulb.transform.SetParent(post.transform, false);
                bulb.transform.localPosition = new Vector3(0, 2.45f, 0); bulb.transform.localScale = new Vector3(.22f, .3f, .22f); bulb.GetComponent<MeshRenderer>().sharedMaterial = sights.Warm();
                sights.Pools(crossing.transform, "Route crossing light on the snow", new List<(Vector3, float, float)> { (new Vector3(lampAt.x, 0, lampAt.z), 2.8f, .36f), (new Vector3(0, 0, 0), 2.6f, .18f) });
            }
            Debug.Log("[Starlight Cabaret] Route: crossing road along the sleigh's way, " + pathLen.ToString("F1") + " m round, " + roadNote + "; holds at " + holdE.ToString("F1") + "/" + holdW.ToString("F1") + ", clear at " + exitE.ToString("F1") + "/" + exitW.ToString("F1") + ", rests " + rest.ToString("F1") + " s at each loop; ground " + string.Join(" ", new[] { -9f, -6, -3, 0, 3, 6, 9, 14, 20 }.Select(q => q + ":" + Top(crossing, q, 0).ToString("F2"))) + "; the sleigh and its people " + (team.Skin.sharedMesh.GetIndexCount(0) / 3) + " triangles, a rest of " + rest.ToString("F1") + " s at each loop");
            bell = sights.Voice(crossing.transform, Vector3.up * 2, 4, 60, .5f);
            bellClip = sights.Clip("crossing");
            jingle = sights.Voice(waits.transform, Vector3.up * 1.5f, 3, 35, .45f);
            jingleClip = sights.Clip("route-sleigh-bells");
            yip = sights.Voice(transform, Vector3.zero, 3, 40, .5f);
            yipClip = sights.Clip("route-fox-bark");
        }

        // The horse and the sleigh each stand on their own piece of the road; the harness between them gives (EstateLife.Team).
        void PlaceSleigh(float u)
        {
            sleighT.localPosition = Pos(u) + Vector3.up * .005f; sleighT.localRotation = Quaternion.LookRotation(Heading(u), Vector3.up);
            void Stand(Transform body, Vector3 fore, Vector3 hind, float middle)
            {
                body.position = crossing.transform.TransformPoint(Vector3.Lerp(hind, fore, middle) + Vector3.up * .005f);
                body.rotation = crossing.transform.rotation * Quaternion.LookRotation(fore - hind, Vector3.up);
            }
            Stand(team.Horse, Pos(u + 1.31f), Pos(u + .42f), .5f);
            Stand(team.Sleigh, Pos(u - .35f), Pos(u - 2.0f), .485f);
        }
        // How fast it takes the bend it is in or comes to.
        float Bend(float at)
        {
            float turn = Mathf.Max(Vector3.Angle(Heading(at - .6f), Heading(at + .6f)), Vector3.Angle(Heading(at + .9f), Heading(at + 2.1f))) * Mathf.Deg2Rad / 1.2f;
            return Mathf.Clamp(Mathf.Sqrt(1.5f / Mathf.Max(.05f, turn)), 1.5f, 3.3f);
        }

        void CrossingUpdate(float t, float dt)
        {
            // The train: which way it goes (from how its distance moves), when its nose reaches the road, whether it is on it.
            float s = sights.train.TravelDistance, v = sights.Speed;
            // (2.34.47) One late word from the server sets the train back a hand's breadth for a frame; that turned its way about
            // here, and the gates went up again before an engine twenty metres off. It has turned when it has gone half a metre back.
            if (!float.IsNaN(lastS))
            {
                float ds = track.Delta(farS, s);
                if (Mathf.Abs(ds) > 5) farS = s;
                else if (ds * trainDir > .002f) { if (ds * trainDir > .02f) wentAt = t; farS = s; }
                else if (ds * trainDir < -.5f) { trainDir = -trainDir; farS = s; wentAt = t; }
            }
            else farS = s;
            lastS = s;
            float d = track.Delta(s, CrossingS); // the crossing's distance ahead of the engine along the line
            // The event server pulls five coaches. A player-hosted trip has only one.
            float frontGap = d - TrainHead - RoadHalf;
            float rearGap = -sights.train.TailDistance - RoadHalf - d;
            bool onRoad = frontGap < .6f && rearGap < .6f;
            bool moving = v > .05f || t - wentAt < .8f; v = Mathf.Max(v, .05f);
            float eta = float.PositiveInfinity;
            if (!onRoad && moving)
            {
                float gap = trainDir > 0 ? frontGap : rearGap;
                // (It leaves the cabaret's platform 52 m before the road, still gathering speed: the distance counts too.)
                if (gap > 0 && gap < 150) eta = Mathf.Min(gap / v, gap / 5.5f);
            }
            // Standing at the cabaret's platform, 26 m short of the road, with the timetable about to send it off: the road shuts
            // as if it were coming (a train sent off by hand there gets the gates down some 3 s before it reaches the road).
            bool standsShort = !onRoad && !moving && frontGap > 0 && frontGap < 40;
            bool departing = standsShort && sights.train.DepartureLeft > 0;
            if (departing) eta = sights.train.DepartureLeft + Mathf.Sqrt(2 * frontGap / .9f);
            // A round stops at the platform for a few seconds and goes on over the road: gates that came down for it stay down
            // while it stands there up to 8 s (no down-up-down), then go up if it stays.
            if (!standsShort) standSince = -1; else if (standSince < 0) standSince = t;
            if (standsShort && armPhase > .5f && t - standSince < 8) eta = Mathf.Min(eta, LowerEta - .1f);
            bool warning = onRoad || eta < WarnEta;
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
            if (warning && (moving || departing) && t >= nextBell && bell && bellClip)
            {
                nextBell = t + (bellClip.length > 1 ? bellClip.length - .05f : .55f);
                bell.PlayOneShot(bellClip);
            }
            Sleigh(t, dt, warning || armPhase > .001f);
            bool passing = moving && (onRoad || eta < 4);
            Drive(dt, shut: warning || armPhase > .001f, passing);
            if ((passing && sleighV < .2f || sleighV > .6f) && jingle && jingleClip && !jingle.isPlaying)
                jingle.PlayOneShot(jingleClip);
            CrossingState = "train d " + d.ToString("F1") + " eta " + (float.IsInfinity(eta) ? "-" : eta.ToString("F1")) + (onRoad ? " on the road" : "") + ", arms " + armPhase.ToString("F2") + (warning ? " warning" : "") + ", sleigh " + sleighAt.ToString("F1") + (sleighIn ? " in" : "") + " v " + sleighV.ToString("F2");
        }

        bool Foul(float from, float to)
        {
            for (float u = NoseAhead + .5f, end = Ahead(from, to) + NoseAhead + 1; u < end; u += .7f)
            {
                var q = Pos(from + u);
                foreach (var p in people) if (Mathf.Abs(p.y - q.y) < 2.2f && (new Vector2(p.x - q.x, p.z - q.z)).sqrMagnitude < .9f * .9f) return true;
            }
            return false;
        }
        // The horse's legs, the coachman's eyes and hands, the horse's breath.
        void Drive(float dt, bool shut, bool passing)
        {
            float heading = sleighT.localEulerAngles.y, turn = dt > 0 ? Mathf.Clamp(Mathf.DeltaAngle(lastHeading, heading) / dt, -90, 90) : 0; lastHeading = heading;
            var cam = Camera.main; if (cam && (cam.transform.position - sleighT.position).sqrMagnitude > 90 * 90) return;
            // The room's clock: he waves to the same guest on every screen.
            float t = Mathf.Repeat((float)((Time.unscaledTimeAsDouble + (double.IsNaN(clockOffset) ? 0 : clockOffset)) % 3600), 3600);
            var gaze = sleighT.TransformPoint(new Vector3(0, 1.6f, 9)); bool person = false; float near = 7.5f * 7.5f;
            if (shut || passing)
            {
                // The gate ahead while it moves, then the engine.
                gaze = crossing.transform.TransformPoint(passing ? new Vector3(0, 2, (float)Mathf.Clamp(track.Delta(CrossingS, lastS), -25, 25)) : new Vector3(Mathf.Sign(sleighT.localPosition.x) * GateX, 1.6f, 0));
            }
            else foreach (var p in people)
                {
                    var at = crossing.transform.TransformPoint(p); float d = (at - sleighT.position).sqrMagnitude; if (d > near || Mathf.Abs(at.y - sleighT.position.y) > 2.5f) continue;
                    near = d; gaze = at + Vector3.up * .6f; person = true;
                }
            team.Move(t, dt, sleighV, turn, gaze, person, passing);
            // Breath in the frost, now one puff, now the next, quicker at a trot.
            if (breath && team.Seen && Time.time >= nextBreath)
            {
                nextBreath = Time.time + (sleighV > .6f ? 1.1f : 2.7f);
                for (int k = 0; k < 3; k++) breath.Emit(new ParticleSystem.EmitParams { position = team.Head.TransformPoint(new Vector3((k - 1) * .06f, .40f, .80f)), velocity = team.Head.forward * (.35f + .12f * k) + sleighT.forward * sleighV * .55f + Vector3.up * .10f, startSize = .13f + .05f * k, startLifetime = .8f + .15f * k, startColor = new Color(.80f, .87f, .95f, .16f) }, 1);
            }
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
            // Kept standing for longer than a round (somebody in its way), it lets that round go where it stands: it used to be
            // put on the timetable's place, out of the guest's sight, and once onto the rails behind a shut gate.
            if (sleighPlaced) while (want - sleighU > pathLen * 1.2f) sleighU += pathLen;
            if (!sleighPlaced || Math.Abs(want - sleighU) > pathLen * 1.5f)
            {
                sleighU = want; sleighV = wantV; sleighPlaced = true; at = (float)(want % pathLen);
                // Arriving while the gates are shut: it waits at its line if the timetable has it on the crossing.
                if (shut) { if (Ahead(holdE, at) < Ahead(holdE, exitE)) sleighU -= Ahead(holdE, at) + .1f; else if (Ahead(holdW, at) < Ahead(holdW, exitW)) sleighU -= Ahead(holdW, at) + .1f; sleighV = 0; at = (float)(sleighU % pathLen); if (at < 0) at += pathLen; }
            }
            float goal = Mathf.Min(Bend(at), Mathf.Clamp(wantV + .8f * (float)(want - sleighU), 0, 3.3f)), free = float.PositiveInfinity;
            // Stop at the line while the crossing is shut. Whoever is already too close to stop gently when the lamps start
            // (or is past the line) is committed and clears: the arms wait for it (CrossingUpdate). The line is never passed
            // otherwise, however long a frame is.
            if (shut && !wasShut) { committed = -1; foreach (float hold in new[] { holdE, holdW }) { float gap = Ahead(at, hold); if (gap < sleighV * sleighV / 3.2f + .3f) committed = hold; } }
            wasShut = shut; if (!shut) committed = -1;
            foreach (float hold in new[] { holdE, holdW })
            {
                // (Nor does it start over the rails while somebody stands on the road beyond: it would stop for them on the line.)
                if (!shut && !(hold == holdE ? foulE : foulW) || shut && hold == committed) continue;
                float gap = Ahead(at, hold); if (gap > pathLen - .6f) gap = 0; if (gap > 30) continue;   // (a hair over the line is at the line)
                goal = Mathf.Min(goal, Mathf.Sqrt(2 * 1.1f * Mathf.Max(0, gap - .05f))); free = Mathf.Min(free, gap);
            }
            // Anybody on the road just ahead: it stops short of them.
            if (t >= nextPeople) { nextPeople = t + .5f; people.Clear(); foreach (var g in FindObjectsOfType<NativeGuestView>()) if (g) people.Add(crossing.transform.InverseTransformPoint(g.transform.position)); var own = PlayerController.instance; if (own) people.Add(crossing.transform.InverseTransformPoint(own.transform.position)); }
            if (nextPeople == t + .5f) { foulE = Foul(holdE, exitE); foulW = Foul(holdW, exitW); }
            foreach (var p in people)
                for (float ahead = NoseAhead - .4f; ahead < NoseAhead + 3.5f; ahead += .5f)
                {
                    var q = Pos(at + ahead); if (Mathf.Abs(p.y - q.y) > 2.2f || (new Vector2(p.x - q.x, p.z - q.z)).sqrMagnitude > .9f * .9f) continue;
                    float gap = Mathf.Max(0, ahead - NoseAhead - .1f); goal = Mathf.Min(goal, Mathf.Sqrt(2 * 1.1f * gap)); free = Mathf.Min(free, gap); break;
                }
            sleighV = Mathf.MoveTowards(sleighV, goal, (goal < sleighV ? 1.6f : .9f) * dt);
            float step = sleighV * dt; if (step >= free) { step = Mathf.Max(0, free); sleighV = 0; }
            sleighU += step; at = (float)(sleighU % pathLen); if (at < 0) at += pathLen;
            PlaceSleigh(at);
            // Snow from the runners at a trot.
            if (snow && sleighV > 1 && t >= nextFleck)
            {
                nextFleck = t + .12f; var back = team.Sleigh.TransformPoint(new Vector3(UnityEngine.Random.Range(-.5f, .5f), .05f, -.9f));
                snow.Emit(new ParticleSystem.EmitParams { position = back, velocity = Vector3.up * .5f + UnityEngine.Random.insideUnitSphere * .3f - sleighT.forward * .3f, startSize = .09f, startLifetime = .5f, startColor = new Color(.93f, .96f, 1f, .8f) }, 1);
            }
        }
    }
}
