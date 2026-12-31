using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    /// Everything about a posture that is not a footfall or a glance. Angles in degrees, lengths in metres; 0 everywhere = standing as sculpted.
    internal sealed class FoxPose
    {
        internal const int
            HipX = 0, HipY = 1, HipZ = 2, HipP = 3, HipT = 4, HipR = 5,        // place, pitch (+ nose down), turn, roll of the pelvis
            SpP = 6, SpT = 7, SpR = 8,                                        // the back from pelvis to chest: how much it bends, turns, rolls
            NeckP = 9, NeckT = 10, HeadP = 11, HeadT = 12, HeadR = 13,        // pitch against the horizon, turn against the chest
            Rel = 14,                                                          // 1: the neck goes with the chest (lying on the back, head in the snow)
            Air = 15,                                                          // 1: feet are held by the body and not by the ground
            Fore = 16, Hind = 28,                                              // each foot: x, y, z, pitch, three numbers to spare for the hind ones' hocks; 6 a foot
            TailP = 40, TailC = 41, TailT = 42, TailS = 43, TailW = 44,       // lift, curl up, turn, curl sideways, wag
            Ear = 45, EarO = 46, Lid = 47, Jaw = 48, Lick = 49, Puff = 50, Gaze = 51, Blade = 52,
            Brow = 53, Frown = 54, Smile = 55, Nose = 56, Tuck = 57, Wink = 58, Count = 59;       // brows up, brows drawn in and down, corners of the mouth, nose wrinkled up
        internal readonly float[] V = new float[Count];
        internal float this[int i] { get => V[i]; set => V[i] = value; }
        internal static int Foot(int leg) => Fore + leg * 6;
        internal static readonly Vector3[] Stand = { new Vector3(-.052f, 0, .226f), new Vector3(.052f, 0, .226f), new Vector3(-.076f, 0, -.226f), new Vector3(.076f, 0, -.226f) };
        internal FoxPose() { Neutral(); }
        internal void Neutral()
        {
            Array.Clear(V, 0, Count); V[HipY] = -.014f; V[TailP] = -58; V[TailC] = 6; V[Gaze] = 1;
            for (int i = 0; i < 4; i++) Put(i, Stand[i]);
        }
        internal FoxPose Put(int leg, Vector3 at, float pitch = 0) { int f = Foot(leg); V[f] = at.x; V[f + 1] = at.y; V[f + 2] = at.z; V[f + 3] = pitch; return this; }
        internal FoxPose Move(int leg, float x, float y, float z, float pitch = 0) { int f = Foot(leg); V[f] += x; V[f + 1] += y; V[f + 2] += z; V[f + 3] += pitch; return this; }
        internal FoxPose Copy(FoxPose from) { Array.Copy(from.V, V, Count); return this; }
        internal FoxPose Mix(FoxPose to, float k) { k = Mathf.Clamp01(k); if (k > 0) for (int i = 0; i < Count; i++) V[i] += (to.V[i] - V[i]) * k; return this; }
        internal FoxPose Add(int i, float x) { V[i] += x; return this; }
        internal Vector3 At(int leg) { int f = Foot(leg); return new Vector3(V[f], V[f + 1], V[f + 2]); }
    }

    /// The skeleton worked out in the room's axes: G turns, P places. No Unity objects in here, so that it can be checked without the game.
    internal sealed class FoxBody
    {
        internal readonly string[] Names; internal readonly int[] Parent; internal readonly Vector3[] Rest, Off;
        internal readonly Quaternion[] G; internal readonly Vector3[] P;
        readonly Dictionary<string, int> ix = new Dictionary<string, int>();
        internal readonly int Hips, Spine1, Spine2, Chest, Neck1, Neck2, Head, JawB, Tongue1, Tongue2, Bell, NoseB; internal readonly int[] Tail = new int[7];
        readonly int[] ear, tip, eye, up, low, whisk, brow, lip, blade, arm, fore, wrist, paw, thigh, shin, hock, foot;
        internal Vector3 EyeSide = new Vector3(.795f, 0, -.607f), EyeAxis = new Vector3(.602f, .123f, .789f);

        internal FoxBody(string[] names, int[] parent, Vector3[] rest)
        {
            Names = names; Parent = parent; Rest = rest; int n = names.Length; G = new Quaternion[n]; P = new Vector3[n]; Off = new Vector3[n]; bent = new Vector3[n];
            for (int i = 0; i < n; i++) { ix[names[i]] = i; Off[i] = parent[i] < 0 ? rest[i] : rest[i] - rest[parent[i]]; G[i] = Quaternion.identity; P[i] = rest[i]; }
            int I(string k) => ix[k]; int[] LR(string k) => new[] { ix[k + "L"], ix[k + "R"] };
            Hips = I("Hips"); Spine1 = I("Spine1"); Spine2 = I("Spine2"); Chest = I("Chest"); Neck1 = I("Neck1"); Neck2 = I("Neck2"); Head = I("Head"); JawB = I("Jaw"); Tongue1 = I("Tongue1"); Tongue2 = I("Tongue2"); Bell = I("Bell"); NoseB = I("Nose"); brow = LR("Brow"); lip = LR("Lip");
            for (int i = 0; i < 7; i++) { Tail[i] = I("Tail" + (i + 1)); tailDir[i] = Vector3.back; }
            ear = LR("Ear"); tip = LR("EarTip"); eye = LR("Eye"); up = LR("LidUp"); low = LR("LidLow"); whisk = LR("Whisker"); blade = LR("Blade"); arm = LR("Arm"); fore = LR("Fore"); wrist = LR("Wrist"); paw = LR("Paw"); thigh = LR("Thigh"); shin = LR("Shin"); hock = LR("Hock"); foot = LR("Foot");
        }
        internal int Bone(string name) => ix[name];
        internal int PawBone(int leg) => leg < 2 ? paw[leg] : foot[leg - 2];

        // ---- what is given each frame
        internal struct Face
        {
            internal float GazeYaw, GazePitch, Weight;          // against the chest's heading and the horizon
            internal float EyeYaw, EyePitch;                    // what is left for the eyes
            internal float EarL, EarR, LidL, LidR, Sniff, Pupil; // extra turn of each ear (+ to the outside), extra closing
        }
        /// Where a foot is wanted: Joint = its lowest joint (3 cm above the sole), Pitch = how far the heel tips over the toes, Yaw of the sole.
        /// Local: the same in the standing body, for feet the body carries through the air (Air 0..1).
        internal struct FootAt { internal Vector3 Sole, Local; internal float Pitch, Toe, Yaw, Air, Land, Grip; internal bool Down; }

        internal float Overreach; internal int Over;    // how much too far the farthest foot was and whose, for the checks
        static Quaternion E(float x, float y, float z) => Quaternion.Euler(x, y, z);

        /// at: the point on the ground under her middle; tilt: the lie of the ground.
        internal void Solve(FoxPose p, Vector3 at, float yaw, Quaternion tilt, FootAt[] feet, in Face face, float t, float dt, bool snap)
        {
            var R = tilt * E(0, yaw, 0); Overreach = 0; still = snap; step = Mathf.Clamp(dt, 0, .1f);
            G[Hips] = R * E(0, p[FoxPose.HipT], 0) * E(p[FoxPose.HipP], 0, 0) * E(0, 0, p[FoxPose.HipR]);
            P[Hips] = at + R * (Rest[Hips] + new Vector3(p[FoxPose.HipX], p[FoxPose.HipY], p[FoxPose.HipZ]));
            var third = E(p[FoxPose.SpP] / 3, 0, 0) * E(0, p[FoxPose.SpT] / 3, 0) * E(0, 0, p[FoxPose.SpR] / 3);
            Turn(Spine1, G[Hips] * third); Turn(Spine2, G[Spine1] * third); Turn(Chest, G[Spine2] * third);
            // Neck and head: against the horizon, or with the chest.
            var chestAhead = G[Chest] * Vector3.forward; float turn = p[FoxPose.HipT] + p[FoxPose.SpT]; var level = tilt * E(0, yaw + turn, 0);
            float rel = p[FoxPose.Rel], w = face.Weight * p[FoxPose.Gaze]; float np = p[FoxPose.NeckP], nt = p[FoxPose.NeckT], hp = p[FoxPose.HeadP], ht = nt + p[FoxPose.HeadT];
            float gy = Mathf.Lerp(ht, face.GazeYaw, w), gp = Mathf.Lerp(hp, Mathf.Clamp(face.GazePitch, -62, 55), w);
            nt = Mathf.Lerp(nt, Mathf.Clamp(gy * .62f, -75, 75), w); np = np + (gp - hp) * .28f * w;
            Quaternion Neck(float pitch, float side, float tip) => Quaternion.Slerp(level, G[Chest], rel) * E(0, side, 0) * E(pitch, 0, 0) * E(0, 0, tip);
            float roll = p[FoxPose.HeadR];
            Turn(Neck1, Quaternion.Slerp(G[Chest], Neck(np, nt * .75f, roll * .1f), .66f)); Turn(Neck2, Quaternion.Slerp(G[Neck1], Neck(Mathf.Lerp(np, gp, .22f), Mathf.Lerp(nt, gy, .55f), roll * .4f), .85f)); Turn(Head, Neck(gp, gy, roll));
            // Asleep she has her feet under her, wherever the ring of her body lies.
            float tuck = p[FoxPose.Tuck]; if (tuck > 0) for (int i = 0; i < 4; i++) { int b = i < 2 ? Chest : Hips; var under = P[b] + G[b] * (Rest[i < 2 ? arm[i] : thigh[i - 2]] - Rest[b]) + G[b] * new Vector3(0, 0, i < 2 ? .055f : .045f); under.y = feet[i].Sole.y; feet[i].Sole = Vector3.Lerp(feet[i].Sole, under, tuck); feet[i].Yaw = Mathf.LerpAngle(feet[i].Yaw, Mathf.Atan2((G[b] * Vector3.forward).x, (G[b] * Vector3.forward).z) * Mathf.Rad2Deg, tuck); }
            for (int i = 0; i < 4; i++) if (feet[i].Air > 0) { int b = i < 2 ? Chest : Hips; feet[i].Sole = Vector3.Lerp(feet[i].Sole, P[b] + G[b] * (feet[i].Local - Rest[b]), feet[i].Air); }
            for (int i = 0; i < 2; i++) { Fore(i, p, feet[i], R); Hind(i, p, feet[2 + i], R); }
            Tails(p, R, at.y, t, dt, snap); Features(p, face, t, dt, snap);
        }
        /// How much too high the shoulders and the hips are for the feet that stand or are about to.
        internal void High(FoxPose p, Vector3 at, float yaw, Quaternion tilt, FootAt[] feet, out float shoulders, out float hips)
        {
            var R = tilt * E(0, yaw, 0); var g = R * E(0, p[FoxPose.HipT], 0) * E(p[FoxPose.HipP], 0, 0) * E(0, 0, p[FoxPose.HipR]); var h = at + R * (Rest[Hips] + new Vector3(p[FoxPose.HipX], p[FoxPose.HipY], p[FoxPose.HipZ])); var third = E(p[FoxPose.SpP] / 3, 0, 0) * E(0, p[FoxPose.SpT] / 3, 0) * E(0, 0, p[FoxPose.SpR] / 3);
            var a = g * third; var q = h + g * Off[Spine1] + a * Off[Spine2]; a = a * third; q += a * Off[Chest]; a = a * third; shoulders = hips = 0;
            for (int i = 0; i < 4; i++)
            {
                float w = feet[i].Down ? 1 : feet[i].Land; if (w <= 0) continue; var from = i < 2 ? q + a * (Rest[arm[i]] - Rest[Chest]) : h + g * (Rest[thigh[i - 2]] - Rest[Hips]); float reach = i < 2 ? .2985f : .352f; var d = feet[i].Sole + Vector3.up * .030f - from; float flat = d.x * d.x + d.z * d.z, most = Mathf.Sqrt(Mathf.Max(.012f, reach * reach - flat));
                float over = Mathf.Clamp(-d.y - most, 0, .16f) * w; if (i < 2) shoulders = Mathf.Max(shoulders, over); else hips = Mathf.Max(hips, over);
            }
        }
        void Turn(int b, Quaternion g) { G[b] = g; P[b] = P[Parent[b]] + G[Parent[b]] * Off[b]; }

        static Quaternion Frame(Vector3 along, Vector3 right) => Quaternion.LookRotation(along, right);
        /// Upper and lower bone from their root to a goal; `bend` is where the joint between them points.
        readonly Vector3[] bent; bool still; float step;
        void Two(int a, int b, int end, Vector3 goal, Vector3 bend, Vector3 right, float way)
        {
            float l1 = Off[b].magnitude, l2 = Off[end].magnitude; var d = goal - P[a]; float full = d.magnitude; const float Near = .088f;
            // Folded up right under the hip a leg has no direction: keep it a hand's breadth away.
            if (full < Near) { d += G[Parent[a]] * (Rest[end] - Rest[a]).normalized * (Near - full) * 1.6f; full = Mathf.Max(d.magnitude, 1e-4f); } float l = Mathf.Clamp(full, Mathf.Abs(l1 - l2) + .004f, (l1 + l2) * .9985f); if (full - (l1 + l2) * .9985f > Overreach) { Overreach = full - (l1 + l2) * .9985f; Over = a; }
            var dir = full > 1e-5f ? d / full : Vector3.down; var side = bend - dir * Vector3.Dot(bend, dir); side = side.sqrMagnitude > 1e-8f ? side.normalized : Vector3.Cross(right, dir).normalized;
            // Where the leg folds straight over itself the joint may not jump round: it swings.
            var home = G[Parent[a]]; if (!still && bent[a] != Vector3.zero) { var last2 = home * bent[a]; last2 -= dir * Vector3.Dot(last2, dir); if (last2.sqrMagnitude > 1e-6f) { last2 = last2.normalized; float open = Vector3.Angle(last2, side), most = 1100 * step; if (open > most) { float sign = Vector3.Dot(Vector3.Cross(last2, side), dir) < 0 ? -1 : 1; side = (Quaternion.AngleAxis(most * sign, dir) * last2).normalized; } } } bent[a] = Quaternion.Inverse(home) * side;
            float cos = Mathf.Clamp((l1 * l1 + l * l - l2 * l2) / (2 * l1 * l), -1, 1), sin = Mathf.Sqrt(1 - cos * cos); var knee = P[a] + dir * (l1 * cos) + side * (l1 * sin); var last = P[a] + dir * l;
            var hinge = Vector3.Cross(side, dir) * way;   // the elbow bends back, the knee forward: the hinge never changes sides
            G[a] = Frame(knee - P[a], hinge) * Quaternion.Inverse(Frame(Off[b], Vector3.right)); P[b] = knee;
            G[b] = Frame(last - knee, hinge) * Quaternion.Inverse(Frame(Off[end], Vector3.right)); P[end] = last;
        }
        /// From one lie to the other, but never farther than an ankle goes.
        static Quaternion Lean(Vector3 a, Vector3 b) { float open = Vector3.Angle(a, b); return Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(a, b), open < 1 ? 1 : Mathf.Min(1, 62 / open) * Mathf.Clamp01((178 - open) / 50)); }
        /// A folded foot stays under the joint it hangs from; over it the leg would turn itself inside out.
        static Vector3 Below(Vector3 joint, Vector3 end, Quaternion body) { var down = body * Vector3.down; float gap = Vector3.Dot(end - joint, down); return gap < .066f ? end + down * (.066f - gap) : end; }
        void Fore(int i, FoxPose p, in FootAt f, Quaternion R)
        {
            float s = i == 0 ? -1 : 1; float air = p[FoxPose.Air]; var chest = G[Chest];
            Turn(blade[i], chest); var shoulder = P[blade[i]] + chest * Off[arm[i]]; var sole = f.Sole; float yaw = f.Yaw; var ground = Quaternion.Slerp(E(0, yaw, 0), chest, air);
            var body = Quaternion.Slerp(R, chest, Mathf.Max(air, .35f)); var to = sole - shoulder; float ahead = Vector3.Dot(to, body * Vector3.forward), down = Mathf.Max(.05f, -Vector3.Dot(to, body * Vector3.up)); float a = Mathf.Atan2(ahead, down) * Mathf.Rad2Deg;
            // The shoulder blade glides: forward with the reaching leg, back with the one that pushes, up when she creeps.
            float glide = Mathf.Clamp(a * .42f, -20, 26) + p[FoxPose.Blade]; Turn(blade[i], chest * E(-glide, 0, 0)); Turn(arm[i], G[blade[i]]);
            float lean = f.Pitch + f.Grip * Mathf.Clamp(-a * .55f, -8, 34); var stem = ground * E(lean, 0, 0); var joint = sole + ground * new Vector3(0, Rest[paw[i]].y * (.8f + .2f * f.Grip), 0);
            var w = joint - stem * Off[paw[i]];
            // Too far away: she stands on her toes rather than tearing the leg.
            float reach = (Off[fore[i]].magnitude + Off[wrist[i]].magnitude) * .998f; var d = w - P[arm[i]]; if (d.magnitude > reach && f.Down) { w = P[arm[i]] + d.normalized * reach; var up2 = (w - joint).normalized; stem = Lean(stem * (-Off[paw[i]].normalized), up2) * stem; w = joint - stem * Off[paw[i]]; }
            w = Below(P[arm[i]], w, Quaternion.Slerp(R, chest, air)); var right = body * Vector3.right; Two(arm[i], fore[i], wrist[i], w, body * new Vector3(s * .10f, -.05f, -1), right, -1);
            G[wrist[i]] = stem; P[paw[i]] = P[wrist[i]] + stem * Off[paw[i]]; G[paw[i]] = Quaternion.Slerp(ground * E(f.Toe, 0, 0), stem, .55f * (1 - f.Grip));
        }
        void Hind(int i, FoxPose p, in FootAt f, Quaternion R)
        {
            float s = i == 0 ? -1 : 1; float air = p[FoxPose.Air]; var hips = G[Hips]; Turn(thigh[i], hips); var ground = Quaternion.Slerp(E(0, f.Yaw, 0), hips, air); var body = Quaternion.Slerp(R, hips, Mathf.Max(air, .45f));
            var to = f.Sole - P[thigh[i]]; float ahead = Vector3.Dot(to, body * Vector3.forward), down = Mathf.Max(.05f, -Vector3.Dot(to, body * Vector3.up)); float a = Mathf.Atan2(ahead, down) * Mathf.Rad2Deg;
            float lean = f.Pitch + f.Grip * (1 - Mathf.Clamp01((-f.Pitch - 20) / 30)) * Mathf.Clamp(-a * .80f - 3, -26, 46); var stem = ground * E(lean, 0, 0); var joint = f.Sole + ground * new Vector3(0, Rest[foot[i]].y * (.8f + .2f * f.Grip), 0); var h = joint - stem * Off[foot[i]];
            float reach = (Off[shin[i]].magnitude + Off[hock[i]].magnitude) * .998f; var d = h - P[thigh[i]]; if (d.magnitude > reach && f.Down) { h = P[thigh[i]] + d.normalized * reach; var up2 = (h - joint).normalized; stem = Lean(stem * (-Off[foot[i]].normalized), up2) * stem; h = joint - stem * Off[foot[i]]; }
            // (A paw behind the ear is meant to be up there.)
            if (f.Local.y < .16f) h = Below(P[thigh[i]], h, Quaternion.Slerp(R, hips, air)); Two(thigh[i], shin[i], hock[i], h, body * new Vector3(s * .22f, .10f, 1), body * Vector3.right, 1);
            G[hock[i]] = stem; P[foot[i]] = P[hock[i]] + stem * Off[foot[i]]; G[foot[i]] = Quaternion.Slerp(ground * E(f.Toe, 0, 0), stem, .55f * (1 - f.Grip));
        }

        // ---- the brush: heavy fur on a thin tail. Each piece swings after the one before it.
        readonly Vector3[] tailDir = new Vector3[7], tailRate = new Vector3[7]; internal readonly Vector3[] TailWant = new Vector3[7];
        internal static readonly float[] Girth = { .045f, .060f, .072f, .078f, .076f, .062f, .036f };
        void Tails(FoxPose p, Quaternion R, float ground, float t, float dt, bool snap)
        {
            var hipFlat = Quaternion.Slerp(R * E(0, p[FoxPose.HipT], 0), G[Hips], .30f + .7f * p[FoxPose.Air]); float lift = p[FoxPose.TailP], turn = p[FoxPose.TailT], wag = p[FoxPose.TailW];
            Turn(Tail[0], G[Hips]);
            for (int i = 0; i < 7; i++)
            {
                float swing = wag * Mathf.Sin(t * 7.4f - i * .62f) * (.35f + .11f * i) + (1.2f + .5f * i) * Mathf.Sin(t * 1.27f - .55f * i) * (1 - .6f * p[FoxPose.Lid]);
                var want = hipFlat * (E(0, turn + swing, 0) * E(lift, 0, 0) * Vector3.back); TailWant[i] = want; lift += p[FoxPose.TailC] * (i < 2 ? .7f : 1.1f); turn += p[FoxPose.TailS];
                if (snap) { tailDir[i] = want; tailRate[i] = Vector3.zero; }
                else
                {
                    // A damped spring, softer to the tip.
                    float k = Mathf.Lerp(17, 8.2f, i / 6f), z = .62f; int n = dt > .02f ? 3 : 1; float h = Mathf.Min(dt, .1f) / n;
                    for (int j = 0; j < n; j++) { tailRate[i] += ((want - tailDir[i]) * (k * k) - tailRate[i] * (2 * z * k)) * h; tailDir[i] = (tailDir[i] + tailRate[i] * h).normalized; }
                }
                float len = i < 6 ? Off[Tail[i + 1]].magnitude : .056f; var end = P[Tail[i]] + tailDir[i] * len; float floor = ground + Girth[Mathf.Min(6, i + 1)] * .80f;
                if (end.y < floor && p[FoxPose.Rel] < .5f) { float y = Mathf.Clamp((floor - P[Tail[i]].y) / len, -1, 1); var flat = new Vector3(tailDir[i].x, 0, tailDir[i].z); flat = flat.sqrMagnitude > 1e-6f ? flat.normalized : -(R * Vector3.forward); tailDir[i] = flat * Mathf.Sqrt(1 - y * y) + Vector3.up * y; }
                var rest = i < 6 ? Off[Tail[i + 1]] : new Vector3(0, .008f, -.056f); var before = i == 0 ? G[Hips] : G[Tail[i - 1]];
                G[Tail[i]] = Quaternion.FromToRotation(before * rest, tailDir[i]) * before; if (i < 6) P[Tail[i + 1]] = P[Tail[i]] + G[Tail[i]] * Off[Tail[i + 1]];
            }
        }

        // ---- ears, eyes, lids, jaw, whiskers, bell
        Vector3 bellWas, bellRate; Vector2 bellAngle, bellTurn, flop, flopRate;
        internal float BellSwing => bellTurn.magnitude;
        void Features(FoxPose p, in Face f, float t, float dt, bool snap)
        {
            var head = G[Head]; float back = p[FoxPose.Ear], o = p[FoxPose.EarO];
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1 : 1, own = i == 0 ? f.EarL : f.EarR;
                // Forward 0, back 1: the ear turns its opening outwards and lies down on the nape.
                Turn(ear[i], head * E(0, s * (62 * back + 40 * o + own), 0) * E(-34 * Mathf.Max(0, back) + 10 * Mathf.Max(0, -back), 0, 0) * E(0, 0, -s * (22 * back + 30 * o))); Turn(tip[i], G[ear[i]] * E(-26 * Mathf.Max(0, back) + flop.x, 0, -s * (7 * back + 8 * o + own * .1f) + flop.y));
                float ey = Mathf.Clamp(f.EyeYaw, -24, 24), ep = Mathf.Clamp(f.EyePitch, -17, 19); Turn(eye[i], head * E(0, ey, 0) * E(ep, 0, 0));
                float close = Mathf.Clamp01(p[FoxPose.Lid] * (1 - s * .5f * p[FoxPose.Wink]) - s * .10f * p[FoxPose.Wink] + (i == 0 ? f.LidL : f.LidR)); var axis = new Vector3(EyeSide.x * s, EyeSide.y, EyeSide.z);
                float open = 1 - close; Turn(up[i], head * Quaternion.AngleAxis(-s * (66 * open - ep * .55f * open), axis)); Turn(low[i], head * Quaternion.AngleAxis(s * (46 * open + ep * .35f * open), axis));
                float raise = p[FoxPose.Brow] - .35f * p[FoxPose.Lid] + s * p[FoxPose.Wink], frown = Mathf.Max(0, p[FoxPose.Frown] - s * .4f * p[FoxPose.Wink]); Turn(brow[i], head * E(0, 0, -s * 13 * frown + s * 5 * raise)); P[brow[i]] += head * new Vector3(-s * .0040f * frown, .0078f * raise - .0062f * frown, .0014f * frown);
                float smile = p[FoxPose.Smile] * (1 + s * .55f * p[FoxPose.Wink]) - .010f * p[FoxPose.Jaw]; Turn(lip[i], head * E(0, 0, s * 13 * smile)); P[lip[i]] += head * new Vector3(s * .0032f * smile, .0074f * smile, -.0052f * smile);
                Turn(whisk[i], head * E(0, s * (-10 * f.Sniff + 16 * back), s * (3 * Mathf.Sin(t * 31) * f.Sniff)));
            }
            float wr = p[FoxPose.Nose] + .35f * f.Sniff * (.5f + .5f * Mathf.Sin(t * 27)); Turn(NoseB, head * E(-9 * wr, 0, 0)); P[NoseB] += head * new Vector3(.0006f * Mathf.Sin(t * 13) * f.Sniff, .0022f * wr, -.0010f * wr);
            Turn(JawB, head * E(p[FoxPose.Jaw], 0, 0)); float lick = p[FoxPose.Lick]; Turn(Tongue1, G[JawB] * E(-p[FoxPose.Jaw] * .22f - 8 * lick, 0, 0)); Turn(Tongue2, G[Tongue1] * E(16 * lick, 0, 0)); P[Tongue2] += G[Tongue1] * new Vector3(0, .001f, .020f) * Mathf.Clamp01(lick);
            // The bell hangs from its ring and lags behind her.
            Turn(Bell, G[Neck1]); var now = P[Bell]; if (snap || dt <= 0) { bellWas = now; bellRate = Vector3.zero; bellAngle = bellTurn = flop = flopRate = Vector2.zero; }
            else
            {
                var v = (now - bellWas) / dt; var acc = Vector3.ClampMagnitude((v - bellRate) / Mathf.Max(dt, .008f), 45); bellRate = v; bellWas = now; float h = Mathf.Min(dt, .05f); int n = dt > .02f ? 2 : 1; h /= n;
                for (int j = 0; j < n; j++) { var pull = new Vector2(-acc.x, -acc.z) / .034f; bellTurn += (pull * .16f - bellAngle * 280 - bellTurn * 9) * h; bellAngle += bellTurn * h; }
                bellAngle = Vector2.ClampMagnitude(bellAngle, 1.0f);
                // The tips of the ears are the last to know which way she is going.
                var felt = Quaternion.Inverse(G[Head]) * acc; for (int j = 0; j < n; j++) { flopRate += (new Vector2(Mathf.Clamp(felt.y * .9f - felt.z * 1.0f, -26, 26), Mathf.Clamp(felt.x * .8f, -20, 20)) * 620 - flop * 620 - flopRate * 21) * h; flop += flopRate * h; } flop = Vector2.ClampMagnitude(flop, 24);
            }
            var hang = new Vector3(bellAngle.x, -1, bellAngle.y).normalized; hang = (hang + G[Neck1] * new Vector3(0, -.25f, .22f)).normalized; G[Bell] = Quaternion.FromToRotation(Vector3.down, hang) * E(0, Mathf.Atan2((G[Neck1] * Vector3.forward).x, (G[Neck1] * Vector3.forward).z) * Mathf.Rad2Deg, 0);
        }
    }
}
