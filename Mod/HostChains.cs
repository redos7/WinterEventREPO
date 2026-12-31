using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    /// Cloth, hair and small hanging things of the host's suits, as lines of a few points on springs. What a suit has is written
    /// in its own file (the words of suitN.bin); Authoring/HostSuitShader/Assets/Chains.cginc bends the mesh by the outcome.
    /// They live beside the wearer's feet and not in the world: how somebody is carried from frame to frame (the network's
    /// steps, a warp, a door, the train) never reaches them. They feel a smoothed pace, its changes, and the turning of the
    /// body. Steps of a fixed length, so that they move alike at any frame rate.
    internal sealed class HostChains
    {
        /// One suit's lines as they were modelled, shared by everybody who wears it.
        internal sealed class Plan
        {
            internal const int Most = 160, Lines = 32;
            internal Vector3[] At; internal int[] First, Count, Side; internal bool[] Head, Jaw, Neck, Sits; internal bool AnyHead, AnyJaw;
            internal float[] Stiff, Weight, Damp, Wind, Thick, Long, Limp, Open; internal Vector4[] Of;
            internal Vector3 BodyAt, HeadAt, JawAt; internal readonly Limb[] Limbs = new Limb[4]; internal int Total;
            internal struct Limb { internal string Socket; internal Vector3 Way; internal float Long, Root, End; }

            internal static Plan Read(FineryModel model)
            {
                JArray list; try { list = JObject.Parse(model.Words)["chains"] as JArray; } catch (Exception) { return null; }
                if (list == null || list.Count == 0) return null;
                int n = list.Count; if (n > Lines) throw new System.IO.InvalidDataException("chains: " + n); var p = new Plan { First = new int[n], Count = new int[n], Side = new int[n], Head = new bool[n], Jaw = new bool[n], Neck = new bool[n], Sits = new bool[n], Stiff = new float[n], Weight = new float[n], Damp = new float[n], Wind = new float[n], Thick = new float[n], Limp = new float[n], Open = new float[n], Long = new float[n], Of = new Vector4[Lines] };
                var all = new List<Vector3>();
                for (int c = 0; c < n; c++)
                {
                    var line = list[c]; p.First[c] = all.Count; foreach (var q in line["at"]) all.Add(new Vector3((float)q[0], (float)q[1], (float)q[2])); p.Count[c] = all.Count - p.First[c];
                    for (int i = p.First[c] + 1; i < all.Count; i++) p.Long[c] += (all[i] - all[i - 1]).magnitude;
                    float N(string k, float other) => (float?)line[k] ?? other;
                    p.Side[c] = (int)N("side", -1); p.Head[c] = (string)line["on"] == "head"; p.AnyHead |= p.Head[c]; p.AnyJaw |= p.Jaw[c] = (string)line["on"] == "jaw"; p.AnyHead |= p.Neck[c] = (string)line["root"] == "head"; p.Sits[c] = N("sits", 0) > 0; p.Stiff[c] = N("stiff", 1); p.Weight[c] = N("weight", 1); p.Damp[c] = N("damp", 1); p.Wind[c] = N("wind", 1); p.Thick[c] = N("thick", .02f); p.Limp[c] = N("limp", 0); p.Open[c] = N("open", 0);
                    p.Of[c] = new Vector4(p.First[c], p.Count[c], p.Long[c], 0); if (p.Side[c] >= n) p.Side[c] = -1;
                }
                for (int c = n; c < Lines; c++) p.Of[c] = new Vector4(0, 2, 1, 0);
                if (all.Count > Most) throw new System.IO.InvalidDataException("chains: " + all.Count);
                p.At = all.ToArray(); p.Total = all.Count;
                p.BodyAt = model.Rest["Cosmetic Parent - Body Top"].At; p.HeadAt = model.Rest["Cosmetic Parent - Head Top"].At; p.JawAt = model.Rest["Cosmetic Parent - Head Bottom"].At;
                // Straight down the legs to the soles, along the arms to the hands.
                void Put(int k, string socket, Vector3 end, float root, float tip) { var r = model.Rest["Cosmetic Parent - " + socket]; var way = Quaternion.Inverse(r.Turn) * (end - r.At); p.Limbs[k] = new Limb { Socket = "Cosmetic Parent - " + socket, Way = way.normalized, Long = way.magnitude, Root = root, End = tip }; }
                Put(0, "Leg Left", new Vector3(-.1292f, .06f, .01f), .125f, .110f); Put(1, "Leg Right", new Vector3(.1292f, .06f, .01f), .125f, .110f);
                Put(2, "Arm Left", new Vector3(-.395f, .640f, 0), .070f, .062f); Put(3, "Arm Right", new Vector3(.395f, .640f, 0), .070f, .062f);
                return p;
            }
        }

        static readonly int AtId = Shader.PropertyToID("_ChainAt"), OfId = Shader.PropertyToID("_ChainOf");
        /// How much of a turn takes them along at once: they lie on the wearer. For the rest they come after.
        const float Carried = .80f;
        const int MostSteps = 3;
        // Plain numbers in plain rows: this runs for every point of everybody who wears one, several times a frame.
        readonly Plan plan; readonly int total; readonly Vector4[] told = new Vector4[Plan.Most];
        readonly float[] x, y, z, vx, vy, vz, wx, wy, wz, rx, ry, rz, ox, oy, oz, px, py, pz, pull, slow, late, gap, cut, lx, ly, lz;
        readonly Transform[] limbs = new Transform[4]; readonly Vector3[] a1 = new Vector3[4], b1 = new Vector3[4], a0 = new Vector3[4], b0 = new Vector3[4];
        readonly float[] lax = new float[4], lay = new float[4], laz = new float[4], lbx = new float[4], lby = new float[4], lbz = new float[4], lone = new float[4];
        readonly Transform body, head, jaw, root; bool begun; float stirred, stirring;
        /// How far the mouth stands open, 0..1: what hangs from the lower jaw is shaken by it.
        internal float Stir; Vector3 pace, first, push, before; Quaternion lastTurn;
        // The trunk in this step: its middle and its own three axes.
        float mx, my, mz, r0, r1, r2, u0, u1, u2, f0, f1, f2, upx, upy, upz, seatAt;

        /// null when the suit has none.
        internal static HostChains Make(Plan plan, Transform root, Transform bodyTop)
        {
            if (plan == null) return null; Transform head = null, jaw = null; var c = new Transform[4];
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) { if (t.name == "Cosmetic Parent - Head Top") head = t; if (t.name == "Cosmetic Parent - Head Bottom") jaw = t; for (int i = 0; i < 4; i++) if (t.name == plan.Limbs[i].Socket) c[i] = t; }
            return new HostChains(plan, root, bodyTop, head ? head : bodyTop, jaw ? jaw : bodyTop, c);
        }
        HostChains(Plan p, Transform r, Transform top, Transform h, Transform low, Transform[] l)
        {
            plan = p; root = r; body = top; head = h; jaw = low; Array.Copy(l, limbs, 4); total = p.Total; float[] N() => new float[total];
            x = N(); y = N(); z = N(); vx = N(); vy = N(); vz = N(); wx = N(); wy = N(); wz = N(); rx = N(); ry = N(); rz = N(); ox = N(); oy = N(); oz = N(); px = N(); py = N(); pz = N(); pull = N(); slow = N(); late = N(); gap = N(); cut = N(); lx = N(); ly = N(); lz = N();
            for (int c = 0; c < p.First.Length; c++)
                for (int i = 0, n = p.Count[c], o = p.First[c]; i < n; i++)
                {
                    // Drawn to where it was modelled, less and less towards the end.
                    int j = o + i; float u = i / (n - 1f), k = 78 * p.Stiff[c] / Mathf.Max(p.Weight[c], .2f) * Mathf.Lerp(3.2f, .62f, Mathf.Sqrt(u)); late[j] = u; pull[j] = k; slow[j] = 2 * Mathf.Sqrt(k) * .34f * p.Damp[c];
                    if (i > 0) cut[j] = (p.At[j] - p.At[j - 1]).magnitude; int s = p.Side[c]; if (s >= 0 && p.Count[s] == n) gap[j] = (p.At[p.First[s] + i] - p.At[j]).magnitude;
                }
        }
        internal void Forget() => begun = false;

        /// moved: metres the feet went since the last frame, as shown. seat: height of what they sit on over the feet, or below 0.
        /// A picture in which nothing is reckoned anew: they hang as in the last one.
        internal void Keep(MaterialPropertyBlock block) { block.SetVectorArray(AtId, told); block.SetVectorArray(OfId, plan.Of); }
        internal void Tick(MaterialPropertyBlock block, float dt, bool fresh, Vector3 moved, bool gathered, float seat, bool asleep)
        {
            if (asleep) { if (begun) { begun = false; Array.Clear(told, 0, told.Length); } block.SetVectorArray(AtId, told); block.SetVectorArray(OfId, plan.Of); return; }
            var feet = root.position; float size = Mathf.Max(body.lossyScale.y, .05f), less = 1 / size; var up = root.up; upx = up.x; upy = up.y; upz = up.z; seatAt = seat;
            // Everything in the figure's own metres, along the world's axes, from its feet.
            Quaternion bt = body.rotation, ht = plan.AnyHead ? head.rotation : bt; Vector3 bo = (body.position - feet) * less, ho = plan.AnyHead ? (head.position - feet) * less : bo, jo = plan.AnyJaw ? (jaw.position - feet) * less : bo; var jt = plan.AnyJaw ? jaw.rotation : bt;
            for (int c = 0; c < plan.First.Length; c++)
            {
                bool on = plan.Head[c], low = plan.Jaw[c]; var q = on ? ht : low ? jt : bt; var from = on ? plan.HeadAt : low ? plan.JawAt : plan.BodyAt; var at = on ? ho : low ? jo : bo; Vector3 X = q * Vector3.right, Y = q * Vector3.up, Z = q * Vector3.forward;
                for (int i = plan.First[c], e = i + plan.Count[c]; i < e; i++) { var p = plan.At[i]; float ax = p.x - from.x, ay = p.y - from.y, az = p.z - from.z; rx[i] = at.x + X.x * ax + Y.x * ay + Z.x * az; ry[i] = at.y + X.y * ax + Y.y * ay + Z.y * az; rz[i] = at.z + X.z * ax + Y.z * ay + Z.z * az; }
            }
            // Where they rest as they were modelled, and beside it where they are drawn to: not the same for everything.
            Array.Copy(rx, lx, total); Array.Copy(ry, ly, total); Array.Copy(rz, lz, total);
            for (int c = 0; c < plan.First.Length; c++)
            {
                int o = plan.First[c], m = plan.Count[c];
                // A plait: its root goes with the head, what lies on the shoulder and the breast stays with the body.
                if (plan.Neck[c]) for (int j = 0; j < 3; j++) { int i = o + j; var p = ho + ht * (plan.At[i] - plan.HeadAt); float w = 1 - j * .38f; rx[i] += (p.x - rx[i]) * w; ry[i] += (p.y - ry[i]) * w; rz[i] += (p.z - rz[i]) * w; }
                // A beard: the head turns, and its end comes only half the way along: it lies on the breast.
                if (plan.Jaw[c]) for (int j = 1; j < m; j++) { int i = o + j; var p = bo + bt * (plan.At[i] - plan.BodyAt); float w = .55f * j / (m - 1f); rx[i] += (p.x - rx[i]) * w; ry[i] += (p.y - ry[i]) * w; rz[i] += (p.z - rz[i]) * w; }
                // Whoever sits: the skirt hangs down over the edge of the seat all round, and flat before the chair's back.
                if (seat > 0 && plan.Sits[c])
                {
                    Vector3 R0 = bt * Vector3.right, F0 = bt * Vector3.forward; float over = seat + plan.Thick[c];
                    for (int i = o + 1; i < o + m; i++)
                    {
                        if (rx[i] * upx + ry[i] * upy + rz[i] * upz > over) continue; float dx = rx[i] - bo.x, dy = ry[i] - bo.y, dz = rz[i] - bo.z, a = dx * R0.x + dy * R0.y + dz * R0.z, b = dx * F0.x + dy * F0.y + dz * F0.z, r = Mathf.Max(Mathf.Sqrt(a * a + b * b), .05f), k = Mathf.Max(1, .375f / r), side = a * k - a, ahead = Mathf.Max(b * k, -.385f) - b;
                        rx[i] += R0.x * side + F0.x * ahead; ry[i] += R0.y * side + F0.y * ahead; rz[i] += R0.z * side + F0.z * ahead;
                    }
                }
            }
            for (int i = 0; i < 4; i++) if (limbs[i]) { a1[i] = (limbs[i].position - feet) * less; b1[i] = a1[i] + limbs[i].rotation * plan.Limbs[i].Way * plan.Limbs[i].Long; }
            if (!begun)
            {
                begun = true; Lay(); Array.Copy(rx, x, total); Array.Copy(ry, y, total); Array.Copy(rz, z, total); Array.Clear(vx, 0, total); Array.Clear(vy, 0, total); Array.Clear(vz, 0, total);
                pace = first = push = default; lastTurn = bt; before = bo; Array.Clear(told, 0, told.Length); block.SetVectorArray(AtId, told); block.SetVectorArray(OfId, plan.Of); return;
            }
            if (fresh)
            {
                // Put somewhere else: they come along just as they hang.
                Turn(bt * Quaternion.Inverse(lastTurn), 1, before, bo); Lay(); lastTurn = bt; before = bo; push = default;
            }
            var v = fresh || dt <= 0 ? pace : Vector3.ClampMagnitude(moved * (less / dt), 9);
            float all = Mathf.Min(dt, .1f); int n = fresh || all <= 0 ? 0 : Mathf.Clamp(Mathf.CeilToInt(all * 70), 1, MostSteps); float h = n > 0 ? all / n : 0; var middle = before; var turn = lastTurn;
            for (int k = 1; k <= n; k++)
            {
                // The body on its way between the two pictures, so that a slow one is no harder pull than a quick one.
                float g = k / (float)n; var next = k == n ? bt : Between(lastTurn, bt, g); var at = Vector3.Lerp(before, bo, g); Turn(next * Quaternion.Inverse(turn), Carried, middle, at); turn = next; middle = at;
                for (int i = 0; i < total; i++) { px[i] = ox[i] + (rx[i] - ox[i]) * g; py[i] = oy[i] + (ry[i] - oy[i]) * g; pz[i] = oz[i] + (rz[i] - oz[i]) * g; }
                for (int i = 0; i < 4; i++) { Vector3 a = Vector3.Lerp(a0[i], a1[i], g), b = Vector3.Lerp(b0[i], b1[i], g) - a; lax[i] = a.x; lay[i] = a.y; laz[i] = a.z; lbx[i] = b.x; lby[i] = b.y; lbz[i] = b.z; lone[i] = limbs[i] ? 1 / Mathf.Max(b.sqrMagnitude, 1e-6f) : 0; }
                Vector3 R = turn * Vector3.right, U = turn * Vector3.up, F = turn * Vector3.forward; r0 = R.x; r1 = R.y; r2 = R.z; u0 = U.x; u1 = U.y; u2 = U.z; f0 = F.x; f1 = F.y; f2 = F.z; mx = middle.x; my = middle.y; mz = middle.z;
                // The pace twice smoothed: somebody who comes over the network does not go evenly. What it changes by is the push of starting and stopping.
                var past = pace; first += (v - first) * (1 - Mathf.Exp(-16 * h)); pace += (first - pace) * (1 - Mathf.Exp(-13 * h)); push = Vector3.ClampMagnitude((pace - past) / h, 26);
                stirring += ((Stir - stirred) * 160 - stirring * 15) * h; stirred += stirring * h; One(h, gathered);
            }
            if (n > 0) { Lay(); lastTurn = bt; before = bo; }
            var q1 = Quaternion.Inverse(bt); var q2 = plan.AnyHead ? Quaternion.Inverse(ht) : q1; var q3 = plan.AnyJaw ? Quaternion.Inverse(jt) : q1;
            for (int c = 0; c < plan.First.Length; c++)
            {
                var q = plan.Head[c] ? q2 : plan.Jaw[c] ? q3 : q1; Vector3 X = q * Vector3.right, Y = q * Vector3.up, Z = q * Vector3.forward; told[plan.First[c]] = default;
                for (int i = plan.First[c] + (plan.Neck[c] ? 0 : 1), e = plan.First[c] + plan.Count[c]; i < e; i++)
                {
                    float dx = x[i] - lx[i], dy = y[i] - ly[i], dz = z[i] - lz[i], l = dx * dx + dy * dy + dz * dz; if (l > 1.44f) { l = 1.2f / Mathf.Sqrt(l); dx *= l; dy *= l; dz *= l; }
                    told[i] = new Vector4(X.x * dx + Y.x * dy + Z.x * dz, X.y * dx + Y.y * dy + Z.y * dz, X.z * dx + Y.z * dy + Z.z * dz, 0);
                }
            }
            block.SetVectorArray(AtId, told); block.SetVectorArray(OfId, plan.Of);
        }
        void Lay() { Array.Copy(rx, ox, total); Array.Copy(ry, oy, total); Array.Copy(rz, oz, total); Array.Copy(a1, a0, 4); Array.Copy(b1, b0, 4); }
        static Quaternion Between(Quaternion a, Quaternion b, float k)
        {
            float s = a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w < 0 ? -1 : 1, x = a.x + (b.x * s - a.x) * k, y = a.y + (b.y * s - a.y) * k, z = a.z + (b.z * s - a.z) * k, w = a.w + (b.w * s - a.w) * k, m = 1 / Mathf.Max(Mathf.Sqrt(x * x + y * y + z * z + w * w), 1e-6f);
            return new Quaternion(x * m, y * m, z * m, w * m);
        }
        /// Takes all of them round `from` by a share of a turn, and on to `to`.
        void Turn(Quaternion by, float share, Vector3 from, Vector3 to)
        {
            float ax = from.x, ay = from.y, az = from.z;
            if (Mathf.Abs(by.w) > .9999999f) { ax = to.x - ax; ay = to.y - ay; az = to.z - az; if (ax * ax + ay * ay + az * az > 1e-14f) for (int i = 0; i < total; i++) { x[i] += ax; y[i] += ay; z[i] += az; } return; }
            Vector3 X = Vector3.Lerp(Vector3.right, by * Vector3.right, share), Y = Vector3.Lerp(Vector3.up, by * Vector3.up, share), Z = Vector3.Lerp(Vector3.forward, by * Vector3.forward, share);
            for (int i = 0; i < total; i++)
            {
                float dx = x[i] - ax, dy = y[i] - ay, dz = z[i] - az; x[i] = to.x + X.x * dx + Y.x * dy + Z.x * dz; y[i] = to.y + X.y * dx + Y.y * dy + Z.y * dz; z[i] = to.z + X.z * dx + Y.z * dy + Z.z * dz;
                dx = vx[i]; dy = vy[i]; dz = vz[i]; vx[i] = X.x * dx + Y.x * dy + Z.x * dz; vy[i] = X.y * dx + Y.y * dy + Z.y * dz; vz[i] = X.z * dx + Y.z * dy + Z.z * dz;
            }
        }

        void One(float h, bool gathered)
        {
            float clock = Time.unscaledTime, free = gathered ? .45f : 1, hard = gathered ? 1.7f : 1, soft = gathered ? 1.304f : 1, lift = .10f * Mathf.Sqrt(pace.x * pace.x + pace.z * pace.z);
            for (int c = 0; c < plan.First.Length; c++)
            {
                int o = plan.First[c], n = plan.Count[c]; float wind = 3.5f * plan.Wind[c] / Mathf.Max(plan.Weight[c], .2f);
                // The air of the pace, the push, and a breath of its own.
                float ax = -pace.x * wind - push.x * .50f + upx * lift, ay = -pace.y * wind - push.y * .50f + upy * lift, az = -pace.z * wind - push.z * .50f + upz * lift, sx = .22f * Mathf.Sin(clock * 1.1f + c * 1.7f), sz = .22f * Mathf.Cos(clock * .9f + c * 2.3f);
                // Whoever lies: cloth that is limp sinks to the ground beside him and does not stand off him like a bell. (Upright this is nothing.)
                float limp = plan.Limp[c], lie = 0; if (limp > 0) { lie = Mathf.Clamp01((1 - upy) * 1.5f); limp *= 9.81f; ax += upx * limp; ay += (upy - 1) * limp; az += upz * limp; }
                // Speaking: the beard is thrown forwards a little and nods.
                if (plan.Jaw[c]) { float say = stirred * 5.5f + Mathf.Clamp(stirring, -9, 9) * .55f; ax += f0 * say; ay += f1 * say - upy * stirred * 1.5f; az += f2 * say; }
                wx[o] = x[o] = px[o]; wy[o] = y[o] = py[o]; wz[o] = z[o] = pz[o];
                for (int j = o + 1; j < o + n; j++)
                {
                    float u = late[j] * (free + (1 - free) * lie), k = pull[j] * (hard + (1 - hard) * lie), d = slow[j] * (soft + (1 - soft) * lie); wx[j] = x[j]; wy[j] = y[j]; wz[j] = z[j];
                    x[j] += (vx[j] += ((px[j] - x[j]) * k - vx[j] * d + (ax + sx) * u) * h) * h; y[j] += (vy[j] += ((py[j] - y[j]) * k - vy[j] * d + ay * u) * h) * h; z[j] += (vz[j] += ((pz[j] - z[j]) * k - vz[j] * d + (az + sz) * u) * h) * h;
                }
            }
            for (int c = 0; c < plan.First.Length; c++)
            {
                // Neighbours in one sheet stay about as far apart as they were cut.
                int o = plan.First[c], n = plan.Count[c], s = plan.Side[c]; if (s < 0 || plan.Count[s] != n) continue; s = plan.First[s] - o; float open = 1.06f + plan.Open[c]; // a deep fold between the two holds more cloth than one sees
                for (int j = o + 1; j < o + n; j++)
                {
                    int m = j + s; float dx = x[m] - x[j], dy = y[m] - y[j], dz = z[m] - z[j], l = dx * dx + dy * dy + dz * dz, w = gap[j], most = w * open, least = w * .72f; if (l <= most * most && l >= least * least || l < 1e-8f) continue;
                    l = Mathf.Sqrt(l); l = .5f * (l - (l > most ? most : least)) / l; dx *= l; dy *= l; dz *= l; x[j] += dx; y[j] += dy; z[j] += dz; x[m] -= dx; y[m] -= dy; z[m] -= dz;
                }
            }
            float back = 1 / h;
            for (int c = 0; c < plan.First.Length; c++)
            {
                int o = plan.First[c], n = plan.Count[c]; float thick = plan.Thick[c]; bool ofHead = plan.Head[c], sits = plan.Sits[c];
                for (int j = o + 1; j < o + n; j++)
                {
                    Clear(j, thick, ofHead, sits);
                    float dx = x[j] - x[j - 1], dy = y[j] - y[j - 1], dz = z[j] - z[j - 1], l = Mathf.Sqrt(dx * dx + dy * dy + dz * dz), w = cut[j]; if (l < 1e-4f) continue; float k = l > w * 1.02f ? w * 1.02f / l : l < w * .80f ? w * .80f / l : 1;
                    if (k != 1) { x[j] = x[j - 1] + dx * k; y[j] = y[j - 1] + dy * k; z[j] = z[j - 1] + dz * k; Clear(j, thick, ofHead, sits); }
                    float ax = (x[j] - wx[j]) * back, ay = (y[j] - wy[j]) * back, az = (z[j] - wz[j]) * back; l = ax * ax + ay * ay + az * az; if (l > 64) { l = 8 / Mathf.Sqrt(l); ax *= l; ay *= l; az *= l; } vx[j] = ax; vy[j] = ay; vz[j] = az;
                }
            }
        }
        /// Outside the trunk, the limbs and the seat, over the floor.
        void Clear(int j, float thick, bool ofHead, bool sits)
        {
            float X = x[j], Y = y[j], Z = z[j], tall = X * upx + Y * upy + Z * upz, floor = .018f + thick * .5f;
            if (seatAt > 0 && tall < seatAt + thick) { float sx = X - upx * tall, sy = Y - upy * tall, sz = Z - upz * tall; float far = sx * sx + sy * sy + sz * sz; if (far < .1024f) { if (!sits) floor = seatAt + thick; else if (far > 1e-6f) { far = .32f / Mathf.Sqrt(far) - 1; X += sx * far; Y += sy * far; Z += sz * far; } } }
            if (tall < floor) { floor -= tall; X += upx * floor; Y += upy * floor; Z += upz * floor; }
            float dx = X - mx, dy = Y - my, dz = Z - mz;
            if (!ofHead)
            {
                // The trunk: upright in its own axes.
                float qy = dx * u0 + dy * u1 + dz * u2;
                if (qy <= .33f && qy >= -.42f)
                {
                    float qx = dx * r0 + dy * r1 + dz * r2, qz = dx * f0 + dy * f1 + dz * f2, r = qx * qx + qz * qz, least = .318f + thick;
                    if (r < least * least && r > 1e-6f) { r = least / Mathf.Sqrt(r) - 1; qx *= r; qz *= r; X += r0 * qx + f0 * qz; Y += r1 * qx + f1 * qz; Z += r2 * qx + f2 * qz; }
                }
                if (seatAt > 0)
                {
                    // The back of the chair, or of the bench on the train.
                    float qz = (X - mx) * f0 + (Y - my) * f1 + (Z - mz) * f2; if (qz < -.40f) { qz = -.40f - qz; X += f0 * qz; Y += f1 * qz; Z += f2 * qz; }
                }
            }
            for (int i = 0; i < 4; i++)
            {
                if (lone[i] == 0) continue; float ax = X - lax[i], ay = Y - lay[i], az = Z - laz[i], t = (ax * lbx[i] + ay * lby[i] + az * lbz[i]) * lone[i]; if (t < -.2f || t > 1.2f) continue; t = t < 0 ? 0 : t > 1 ? 1 : t;
                ax -= lbx[i] * t; ay -= lby[i] * t; az -= lbz[i] * t; ref var limb = ref plan.Limbs[i]; float least = limb.Root + (limb.End - limb.Root) * t + thick * (i < 2 ? 1 : .35f), l = ax * ax + ay * ay + az * az;
                if (l < least * least && l > 1e-6f) { l = Mathf.Sqrt(l); l = (least - l) / l * (i < 2 ? 1 : .6f); X += ax * l; Y += ay * l; Z += az * l; }
            }
            x[j] = X; y[j] = Y; z[j] = Z;
        }
    }
}
