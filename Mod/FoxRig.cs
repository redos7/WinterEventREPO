using System;
using UnityEngine;

namespace StarlightCabaret
{
    /// One thing she has decided to do, with its beginning in room time. Between two of these nothing is sent.
    internal sealed class FoxPlan
    {
        internal long Id; internal string Act = "stand"; internal double Start; internal float Turn, Span, YawFrom, YawTo, Side = 1, Beat = .5f, High;
        internal Vector2 From, To; internal FoxWay Way;
        internal bool Leaps => Act == "leap" || Act == "hop" || Act == "slip";
        internal bool Moves => Way != null || Leaps;
        internal float Seconds => Turn + (Way != null ? Way.Seconds : Span);
        /// Where she is and which way she faces, t seconds after the start.
        internal void At(float t, out Vector2 at, out float yaw, out float up, out float twist, out float hipTwist)
        {
            up = twist = hipTwist = 0; float turn = Turn > 0 ? FoxActs.S(0, 1, t / Turn) : 1; yaw = YawFrom + (YawTo - YawFrom) * turn; at = From;
            if (Way != null && t > Turn)
            {
                float s = Way.Gone(t - Turn); Vector2 a = Way.At(s + .19f), b = Way.At(s - .19f); at = (a + b) * .5f; yaw = Mathf.Atan2(a.x - b.x, a.y - b.y) * Mathf.Rad2Deg; twist = Mathf.DeltaAngle(yaw, Way.Yaw(s + .24f)); hipTwist = Mathf.DeltaAngle(yaw, Way.Yaw(s - .24f));
            }
            else if (Leaps && t > Turn) { float u = Mathf.Clamp01((t - Turn) / Span); if (Act == "slip") u = 1 - (1 - u) * (1 - u); at = Vector2.Lerp(From, To, u); up = High * 4 * u * (1 - u); }
        }
    }

    /// Plays plans on the skeleton: footfalls, steps on the spot, glances, and soft joins between one act and the next.
    internal sealed class FoxRig
    {
        internal readonly FoxBody Body; internal readonly FoxPose Shown = new FoxPose(), Raw = new FoxPose(); readonly FoxPose rest = new FoxPose(), was = new FoxPose();
        internal Func<float, float, float> Ground = (x, z) => 0;
        internal Vector3 Place; internal float Yaw; internal readonly FoxBody.FootAt[] Feet = new FoxBody.FootAt[4]; internal readonly Vector3[] Soles = new Vector3[4];
        readonly bool[] down = new bool[4], stood = new bool[4]; internal readonly float[] Fell = { -9, -9, -9, -9 }; readonly Vector3[] from = new Vector3[4], sole = new Vector3[4], stepFrom = new Vector3[4], stepTo = new Vector3[4]; readonly float[] stepAt = { -9, -9, -9, -9 }, stepLong = new float[4], liftedPitch = new float[4], footYaw = new float[4];
        long id = long.MinValue, begun = long.MinValue; float changed, joinLong = .32f; Vector2 slip; float slipYaw, slipUp, clock, level; Quaternion tilt = Quaternion.identity; bool ready;
        float planTime; float wasGoal, lastGoal, prick, heard = 1; Vector2 look, lookRate, eyes; float lookWeight; string act = "";
        /// Extra from outside: a hand on her head, snow in the coat, sniffing.
        internal float Sniff, Fright; internal Vector3 Hand; internal bool Landed;
        internal bool Down(int i) => down[i];

        internal FoxRig(FoxBody body) { Body = body; }
        internal void Reset() { ready = false; id = long.MinValue; }
        static float Join(float x) { x = Mathf.Clamp01(x); float k = 1 - x; return k * k * k * (1 + 3 * x + 6 * x * x); }

        /// t: seconds since the plan began. room: the room's clock in seconds, for what must be alike for everybody (breath, blinks).
        internal void Step(FoxPlan plan, float t, float room, float dt, Vector3? interest)
        {
            bool snap = !ready; clock = room; t = planTime = Mathf.Max(0, t); plan.At(t, out var at, out float yaw, out float up, out float twist, out float hipTwist);
            float w = t - plan.Turn; var gait = plan.Way?.Gait; bool going = plan.Way != null && w > 0 && w < plan.Way.Seconds; var p = Raw;
            if (plan.Way != null)
            {
                if (w <= 0) FoxActs.Stand(p); else { bool enter = plan.Way.SpeedAt(0) > .1f, leave = plan.Way.SpeedAt(plan.Way.Seconds) > .1f; FoxActs.Go(gait, plan.Way.Phase(w), plan.Way.SpeedAt(w) / gait.Speed, w, plan.Way.Seconds - w, enter, leave, p); }
                p[FoxPose.HipT] += hipTwist * .8f; p[FoxPose.SpT] += (twist - hipTwist) * .8f;
            }
            else if (plan.Act == "leap") FoxActs.Leap(Mathf.Clamp01(w / plan.Span), plan.Side, p);
            else if (plan.Act == "hop") { FoxActs.Stand(p); float u = Mathf.Clamp01(w / plan.Span); p[FoxPose.Air] = FoxActs.Bump(0, .2f, 1, u); p[FoxPose.Ear] = .6f; p[FoxPose.HipP] = -7 * Mathf.Sin(u * Mathf.PI); p[FoxPose.TailP] = -6; for (int i = 0; i < 4; i++) p.Move(i, 0, .05f * Mathf.Sin(u * Mathf.PI), 0, 25 * Mathf.Sin(u * Mathf.PI)); }
            else if (plan.Act == "slip") FoxActs.Slip(Mathf.Clamp01(w / plan.Span), w, plan.Side, p);
            else FoxActs.Pose(plan.Act, t, plan.Seconds, plan.Side, plan.Beat, room, p);

            // The head goes first, the shoulders follow, the hips come last.
            if (plan.Turn > 0 && t < plan.Turn + .1f) { plan.At(t + .20f, out _, out float soon, out _, out _, out _); float left = Mathf.DeltaAngle(yaw, soon); p[FoxPose.NeckT] += Mathf.Clamp(left * 1.15f, -62, 62); p[FoxPose.SpT] += Mathf.Clamp(left * .5f, -34, 34); p[FoxPose.HipT] -= Mathf.Clamp(left * .28f, -16, 16); p[FoxPose.HeadR] -= Mathf.Clamp(left * .10f, -7, 7); }
            if (going) { float s = plan.Way.Gone(w), v = plan.Way.SpeedAt(w); p[FoxPose.NeckT] += Mathf.Clamp(Mathf.DeltaAngle(yaw + twist, plan.Way.Yaw(Mathf.Min(plan.Way.Length + .1f, s + .42f + .20f * v))) * .85f, -58, 58); }
            // A new decision: carry over what was shown and let it fade.
            if (id != plan.Id || snap)
            {
                changed = room; joinLong = plan.Act == "leap" ? .13f : plan.Act == "run" ? .24f : plan.Act == "dive" ? .10f : plan.Act == "curl" ? .6f : .34f; if (act == "leap" || act == "dive") joinLong = .16f; if (plan.Act == "slip") joinLong = .14f;
                if (snap) { Array.Clear(rest.V, 0, FoxPose.Count); slip = Vector2.zero; slipYaw = slipUp = 0; }
                else { for (int i = 0; i < FoxPose.Count; i++) rest.V[i] = Shown.V[i] - p.V[i]; slip = new Vector2(Place.x, Place.z) - at; slipYaw = Mathf.DeltaAngle(yaw, Yaw); slipUp = 0; if (slip.magnitude > 1.2f) { snap = true; Array.Clear(rest.V, 0, FoxPose.Count); slip = Vector2.zero; slipYaw = 0; } }
                id = plan.Id; act = plan.Act;
                if (snap) { plan.At(0, out var begin, out float faced, out _, out _, out _); var q = Quaternion.Euler(0, faced, 0); for (int i = 0; i < 4; i++) { sole[i] = new Vector3(begin.x, 0, begin.y) + q * FoxPose.Stand[i]; footYaw[i] = faced; } }
                for (int i = 0; i < 4; i++) { from[i] = sole[i]; stood[i] = snap || down[i]; }
            }
            float join = Join((room - changed) / joinLong); Shown.Copy(p); for (int i = 0; i < FoxPose.Count; i++) if (i < FoxPose.Fore || i >= FoxPose.Hind + 12 || (i - FoxPose.Fore) % 6 == 3) Shown.V[i] += rest.V[i] * join;
            at += slip * join; yaw += slipYaw * join; Yaw = yaw; p = Shown;

            // The ground under her, fore and aft.
            float r = yaw * Mathf.Deg2Rad; var ahead = new Vector2(Mathf.Sin(r), Mathf.Cos(r)); float gf = Ground(at.x + ahead.x * .22f, at.y + ahead.y * .22f), gh = Ground(at.x - ahead.x * .22f, at.y - ahead.y * .22f), gy = (gf + gh) * .5f; level = snap ? gy : Mathf.Lerp(level, gy, 1 - Mathf.Exp(-16 * dt));
            var lean = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(Mathf.Clamp(Mathf.Atan2(gh - gf, .44f) * Mathf.Rad2Deg, -32, 32), 0, 0) * Quaternion.Euler(0, 0, Mathf.Clamp(Mathf.Atan2(Ground(at.x + ahead.y * .11f, at.y - ahead.x * .11f) - Ground(at.x - ahead.y * .11f, at.y + ahead.x * .11f), .22f) * Mathf.Rad2Deg * .8f, -22, 22)) * Quaternion.Euler(0, -yaw, 0); tilt = snap ? lean : Quaternion.Slerp(tilt, lean, 1 - Mathf.Exp(-12 * dt)); Place = new Vector3(at.x, level + up, at.y);

            Weigh(p, yaw, dt, snap); Feel(p, room);
            // The way begins where her feet are now, after the turn, and not where they were when she made up her mind.
            if (going && begun != plan.Id) { begun = plan.Id; if (plan.Turn > 0) for (int i = 0; i < 4; i++) { from[i] = sole[i]; stood[i] = down[i] || snap; } }
            Landed = false; float air = p[FoxPose.Air]; var turnQ = Quaternion.Euler(0, yaw, 0);
            for (int i = 0; i < 4; i++)
            {
                ref var f = ref Feet[i]; f.Land = 0; f.Local = p.At(i); f.Pitch = p[FoxPose.Foot(i) + 3]; f.Toe = 0; bool wasDown = down[i];
                if (going) Tread(plan.Way, i, w, yaw, ref f);
                else if (air > .5f) { if (air > .995f || snap || air < airWas) { sole[i] = Place + turnQ * p.At(i); if (air < airWas) sole[i].y = Ground(sole[i].x, sole[i].z) + Mathf.Max(0, p.At(i).y); } f.Sole = sole[i]; f.Yaw = yaw; f.Down = false; down[i] = false; stepAt[i] = -9; }
                else Shuffle(i, plan, turnQ, yaw, dt, snap, ref f);
                Steady(i, ref f, dt, snap, air); f.Air = air; f.Grip = grip[i] = snap ? (f.Down ? 1 : 0) : Mathf.MoveTowards(grip[i], f.Down ? 1 : 0, dt / .065f); if (!wasDown && f.Down) { Fell[i] = room; Landed = true; } down[i] = f.Down; Soles[i] = f.Sole;
            }
            // Legs that land pull her down to the ground, quickly; she comes up again softly.
            if (air < .5f)
            {
                Body.High(p, Place, yaw, tilt, Feet, out float ds, out float dh); float up1 = 1 - Mathf.Exp(-46 * dt), up2 = 1 - Mathf.Exp(-9 * dt); dipFore = snap ? ds : dipFore + (ds - dipFore) * (ds > dipFore ? up1 : up2); dipHind = snap ? dh : dipHind + (dh - dipHind) * (dh > dipHind ? up1 : up2);
                float front = Mathf.Max(ds, dipFore), rear = Mathf.Max(dh, dipHind); front = Mathf.Min(front, .15f); rear = Mathf.Min(rear, .12f); p[FoxPose.HipY] -= rear + Mathf.Max(0, front - rear) * .28f; float more = Mathf.Atan2((front - rear) * .72f, .34f) * Mathf.Rad2Deg; p[FoxPose.HipP] += more * .55f; p[FoxPose.SpP] += more * .9f; p[FoxPose.NeckP] -= more * .3f;
            }
            else dipFore = dipHind = 0;
            airWas = air; Look(p, interest, dt, snap); var face = Life(p, room);
            Body.Solve(p, Place, yaw, Quaternion.Slerp(tilt, Quaternion.identity, air), Feet, face, room, dt, snap); ready = true;
        }

        // ---- mass: what the legs do to her body, a moment later
        Vector3 placeWas, speed, sway, swayRate; float airWas, yawWas, spin, bank, dipFore, dipHind;
        void Weigh(FoxPose p, float yaw, float dt, bool snap)
        {
            if (snap || dt <= 0) { placeWas = Place; yawWas = yaw; speed = sway = swayRate = Vector3.zero; spin = bank = 0; return; }
            int n = Mathf.Clamp(Mathf.CeilToInt(dt / .0085f), 1, 12); float h = dt / n; var v = Vector3.ClampMagnitude((Place - placeWas) / dt, 9); float w = Mathf.Clamp(Mathf.DeltaAngle(yawWas, yaw) / dt, -540, 540); placeWas = Place; yawWas = yaw; var back = Quaternion.Inverse(Quaternion.Euler(0, yaw, 0));
            for (int i = 0; i < n; i++)
            {
                float k = 1 - Mathf.Exp(-22 * h); var push = (v - speed) * (k / h); speed += (v - speed) * k; spin += (w - spin) * (1 - Mathf.Exp(-14 * h)); var a = back * push; a.y *= p[FoxPose.Air] > .5f ? 0 : .55f;
                // About one and a half swings a second, gone after two.
                swayRate += (Vector3.Scale(a, new Vector3(-.55f, -.6f, -.62f)) - sway * 88 - swayRate * 8.6f) * h; sway += swayRate * h;
            }
            sway = Vector3.ClampMagnitude(sway, .060f); float z = sway.z; p[FoxPose.HipZ] += z; p[FoxPose.HipX] += sway.x; p[FoxPose.HipY] += Mathf.Clamp(sway.y, -.05f, .02f) - .25f * Mathf.Abs(z); p[FoxPose.HipP] += z * 95; p[FoxPose.SpP] += z * 40; p[FoxPose.NeckP] -= z * 210; p[FoxPose.HeadP] -= z * 60;
            // Leans into her curves; the brush swings out against them.
            float lean = Mathf.Clamp(new Vector2(speed.x, speed.z).magnitude * spin * Mathf.Deg2Rad / 9.81f * Mathf.Rad2Deg, -24, 24); bank += (lean - bank) * (1 - Mathf.Exp(-9 * dt)); p[FoxPose.HipR] -= bank * .75f; p[FoxPose.HipX] += bank * .0030f; p[FoxPose.HeadR] += bank * .22f; p[FoxPose.TailT] += Mathf.Clamp(spin * .085f, -34, 34);
        }

        /// Moods, 0..1: read from ears, brows, lids, the corners of the mouth, the brush. Never from a word.
        internal float Curious, Playful, Wary, Sleepy, Cheeky, Content, Pupil = .4f;
        void Feel(FoxPose p, float room)
        {
            float free = 1 - Mathf.Clamp01(p[FoxPose.Lid] * 1.2f), slow = Mathf.Sin(room * .37f) * .5f + Mathf.Sin(room * .23f + 1) * .5f;
            p[FoxPose.Ear] += -.38f * Curious + .62f * Wary - .12f * Playful + .15f * Sleepy; p[FoxPose.EarO] += .42f * Sleepy + .30f * Content; p[FoxPose.Wink] += Cheeky * (.75f + .25f * slow); p[FoxPose.Brow] += 1.1f * Curious - .5f * Sleepy + .25f * Playful + .5f * Cheeky; p[FoxPose.Frown] += .85f * Wary + .18f * Cheeky; p[FoxPose.Smile] += 1.25f * Cheeky + .55f * Playful + .75f * Content - .3f * Wary;
            p[FoxPose.Lid] = Mathf.Clamp01(p[FoxPose.Lid] + free * (.46f * Sleepy + .24f * Cheeky + .40f * Content + .06f * Wary - .02f * Curious)); p[FoxPose.TailP] += -14 * Wary + 13 * Playful + 6 * Cheeky; p[FoxPose.TailW] += 6 * Playful + 3 * Cheeky; p[FoxPose.HeadR] += 11 * Curious * slow + 8 * Cheeky * (.6f + .4f * slow); p[FoxPose.HipY] -= .022f * Wary; p[FoxPose.Nose] += .5f * Cheeky * Mathf.Max(0, slow);
            Pupil = Mathf.Clamp01(.40f + .35f * Curious + .45f * Wary + .25f * Playful - .15f * Content);
        }

        readonly float[] grip = new float[4]; readonly Vector3[] wished = new Vector3[4], carry = new Vector3[4], put = new Vector3[4];
        /// Whoever decides about a foot, it never jumps: what does not fit is made good by one quick little step.
        void Steady(int i, ref FoxBody.FootAt f, float dt, bool snap, float air)
        {
            var want = f.Sole; if (snap || dt <= 0) { wished[i] = put[i] = want; carry[i] = Vector3.zero; return; }
            if (air > .5f) { wished[i] = put[i] = want; carry[i] = Vector3.zero; return; }
            if ((want - wished[i]).magnitude > (4.5f + 2.1f * new Vector2(speed.x, speed.z).magnitude) * dt + .006f) carry[i] = put[i] - want; wished[i] = want; float full = carry[i].magnitude, off = Mathf.Max(full * Mathf.Exp(-19 * dt), full - 6.5f * dt); if (full > 1e-5f) carry[i] *= off / full; if (off < .0025f) { carry[i] = Vector3.zero; put[i] = want; return; }
            put[i] = want + carry[i]; f.Sole = put[i] + Vector3.up * Mathf.Min(.035f, off * .40f); if (off > .012f) { f.Down = false; f.Land = Mathf.Max(f.Land, .6f); }
        }

        void Tread(FoxWay way, int i, float t, float yaw, ref FoxBody.FootAt f)
        {
            var list = way.Feet[i]; int k = -1; while (k + 1 < list.Count && list[k + 1].On <= t) k++;
            float Y(Vector3 q) => Ground(q.x, q.z); float sink = way.Gait.Sink * Mathf.Clamp01(t * 3) * Mathf.Clamp01((way.Seconds - t) * 3 + (way.SpeedAt(way.Seconds) > .1f ? 1 : 0));
            // How long the foot that stands from before may stand: until she has gone on by a leg's reach.
            float r = way.Yaw(0) * Mathf.Deg2Rad; var o = way.At(0); float lag = (from[i].x - o.x) * Mathf.Sin(r) + (from[i].z - o.y) * Mathf.Cos(r) - (i < 2 ? FoxWay.Fore : FoxWay.Hind), loose = way.Reach(way.Trail + lag) * (i == 1 || i == 2 ? .82f : 1);
            if (list.Count == 0) { sole[i].y = Y(sole[i]); f.Sole = sole[i]; f.Yaw = footYaw[i]; f.Down = true; return; }
            if (k == 0 && t < .11f && list[0].On < .11f && !(stood[i] && list[0].On < 0) && t <= list[0].Off + .11f || k >= 0 && t <= list[k].Off && list[k].On < 0 && !stood[i])
            {
                // Another gait began while this foot was in the air: down with it, where the new one wants it.
                float n = Mathf.Clamp01(t / .11f), e = n * n * (3 - 2 * n); var to = list[k].At; to.y = Y(to); var q = Vector3.Lerp(from[i], to, e); if (stood[i]) q.y += .035f * Mathf.Sin(n * Mathf.PI); sole[i] = q; f.Sole = q; f.Yaw = footYaw[i] = Mathf.LerpAngle(footYaw[i], list[k].Yaw, e); f.Pitch += 24 * (1 - e); f.Down = n >= 1; return;
            }
            float Off(int n) => n >= 0 && list[n].On < 0 && stood[i] ? Mathf.Min(list[n].Off, loose) : list[n].Off;
            if (k >= 0 && t <= Off(k)) { var q = list[k].On < 0 && stood[i] ? from[i] : list[k].At; q.y = Y(q) - sink; sole[i] = q; f.Sole = q; f.Yaw = footYaw[i] = list[k].Yaw; f.Down = true; return; }
            if (k + 1 >= list.Count) { var q = list[k].At; q.y = Y(q); sole[i] = q; f.Sole = q; f.Yaw = footYaw[i] = list[k].Yaw; f.Down = true; return; }
            var next = list[k + 1]; Vector3 a; float off; if (k >= 0) { a = list[k].On < 0 && stood[i] ? from[i] : list[k].At; off = Off(k); } else { a = from[i]; off = Mathf.Max(0, next.On - Mathf.Max(.16f, (1 - way.Gait.Duty) * way.Gait.Stride / way.Gait.Speed * 1.15f)); off = stood[i] ? Mathf.Min(off, loose) : 0; }
            if (t < off) { a.y = Y(a); sole[i] = a; f.Sole = a; f.Yaw = footYaw[i]; f.Down = true; return; }
            float u = Mathf.Clamp01((t - off) / Mathf.Max(.02f, next.On - off)); a.y = Y(a) - sink; var b = next.At; b.y = Y(b) - sink; float go = u * u * (3 - 2 * u); go = Mathf.Lerp(u, go, .72f); var at = Vector3.Lerp(a, b, go);
            float lift = way.Gait.Lift * Mathf.Min(1, .35f + (b - a).magnitude / Mathf.Max(.1f, way.Gait.Stride)); float arc = Mathf.Sin(Mathf.PI * Mathf.Pow(u, i < 2 ? .82f : .92f)); lift *= 1 + .40f * (Hash(Mathf.RoundToInt(next.On * 97) + i * 31) - .5f); at.y += (lift + sink) * arc;
            // Round the leg that stands, not through it.
            float gone = way.Gone(t) + (i < 2 ? FoxWay.Fore : FoxWay.Hind); var own = way.At(gone); float oy = way.Yaw(gone) * Mathf.Deg2Rad, off2 = (at.x - own.x) * Mathf.Sin(oy) + (at.z - own.y) * Mathf.Cos(oy), most = Mathf.Max(way.Trail + .045f, (k < 0 || list[k].On < 0 ? Mathf.Abs(lag) : 0) * (1 - u)), over = Mathf.Abs(off2) - most;
            if (over > 0) { float back = Mathf.Sign(off2) * (over - .05f * over / (over + .05f)); at.x -= Mathf.Sin(oy) * back; at.z -= Mathf.Cos(oy) * back; }
            float ny = next.Yaw * Mathf.Deg2Rad, wide = Mathf.Max(0, .040f - way.Gait.Track) * Mathf.Sin(Mathf.PI * u) * (i % 2 == 0 ? -1 : 1); at.x += Mathf.Cos(ny) * wide; at.z -= Mathf.Sin(ny) * wide; sole[i] = at; f.Sole = at; f.Yaw = footYaw[i] = Mathf.LerpAngle(footYaw[i], next.Yaw, u); f.Down = false; f.Land = FoxActs.S(.62f, 1, u);
            // Heel first off the ground, folded at the wrist in the middle, toes stretched for the landing.
            float fold = i < 2 ? 78 : 46; f.Pitch += fold * FoxActs.Bump(-.25f, .34f, 1.02f, u) * Mathf.Clamp01(lift / .045f) * (way.Gait == FoxGait.Slink ? .8f : 1); f.Toe = 38 * FoxActs.Bump(-.3f, .22f, .75f, u) - 10 * FoxActs.Bump(.6f, .88f, 1.1f, u);
        }

        /// On the spot: a foot stays where it is until it is wanted somewhere else, then takes a step.
        void Shuffle(int i, FoxPlan plan, Quaternion turnQ, float yaw, float dt, bool snap, ref FoxBody.FootAt f)
        {
            // While she turns, a foot goes where it will be needed, not where it was.
            var here = Place; var turnNow = turnQ; if (plan.Turn > 0 && planTime < plan.Turn) { plan.At(planTime + (plan.Act == "chase" ? .10f : .17f), out _, out float soon, out _, out _, out _); turnQ = Quaternion.Euler(0, soon, 0); yaw = soon; }
            var wish = p2(Shown.At(i)); float high = Shown.At(i).y; Vector3 p2(Vector3 v) { var q = Place + turnQ * v; q.y = Ground(q.x, q.z); return q; }
            if (snap) { sole[i] = wish; footYaw[i] = yaw; stepAt[i] = -9; }
            float quick = plan.Act == "chase" ? .10f : plan.Turn > 0 && planTime < plan.Turn ? .135f : .19f; float s = clock - stepAt[i]; bool stepping = s < stepLong[i];
            if (Mathf.Abs(high) > .004f) { var q = wish; q.y += high; sole[i] = snap ? q : Vector3.Lerp(sole[i], q, 1 - Mathf.Exp(-26 * dt)); footYaw[i] = snap ? yaw : Mathf.LerpAngle(footYaw[i], yaw, 1 - Mathf.Exp(-18 * dt)); f.Sole = sole[i]; f.Yaw = footYaw[i]; f.Down = false; f.Toe = high > 0 ? 30 * Mathf.Clamp01(high / .05f) : 0; stepAt[i] = -9; return; }
            if (!stepping && !snap)
            {
                float miss = (new Vector2(wish.x, wish.z) - new Vector2(sole[i].x, sole[i].z)).magnitude, askew = Mathf.Abs(Mathf.DeltaAngle(footYaw[i], yaw)); bool hang = sole[i].y > Ground(sole[i].x, sole[i].z) + .006f; int busy = 0; for (int j = 0; j < 4; j++) if (j != i && clock - stepAt[j] < stepLong[j]) busy += (j ^ i) == 3 ? 0 : plan.Turn > 0 && planTime < plan.Turn ? 1 : 2;
                if (hang || miss > .17f || (miss > .018f || askew > 14) && busy < 2) { stepAt[i] = clock; stepLong[i] = hang ? .13f : quick * Mathf.Lerp(.8f, 1.25f, Mathf.Clamp01(miss / .22f)); stepFrom[i] = sole[i]; stepping = true; s = 0; }
            }
            if (stepping)
            {
                float u = Mathf.Clamp01(s / stepLong[i]), e = u * u * (3 - 2 * u); var q = Vector3.Lerp(stepFrom[i], wish, e); q.y = Mathf.Lerp(stepFrom[i].y, wish.y, e) + Mathf.Sin(u * Mathf.PI) * Mathf.Min(.045f, .012f + .22f * (wish - stepFrom[i]).magnitude); sole[i] = q; footYaw[i] = Mathf.LerpAngle(footYaw[i], yaw, e); f.Pitch += 26 * Mathf.Sin(u * Mathf.PI) * (f.Pitch > -30 ? 1 : 0); f.Down = u > .92f;
            }
            else { sole[i].y = Ground(sole[i].x, sole[i].z); f.Down = true; }
            f.Sole = sole[i]; f.Yaw = footYaw[i];
        }

        void Look(FoxPose p, Vector3? interest, float dt, bool snap)
        {
            var head = Place + Quaternion.Euler(0, Yaw, 0) * new Vector3(0, .54f + p[FoxPose.HipY] * .6f, .33f); if (Body.P[Body.Head] != Body.Rest[Body.Head] && !snap) head = Body.P[Body.Head]; float heading = Yaw + p[FoxPose.HipT] + p[FoxPose.SpT]; float want = 0; Vector2 goal = new Vector2(p[FoxPose.NeckT] + p[FoxPose.HeadT], p[FoxPose.HeadP]);
            if (interest is Vector3 q)
            {
                var d = q - head; float flat = Mathf.Max(.05f, new Vector2(d.x, d.z).magnitude), y = Mathf.DeltaAngle(heading, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg); want = 1 - FoxActs.S(118, 150, Mathf.Abs(y)); y = Mathf.Clamp(y, -96, 96); if (want > 0) goal = new Vector2(y, Mathf.Atan2(-d.y, flat) * Mathf.Rad2Deg);
            }
            lookWeight = snap ? want : Mathf.MoveTowards(lookWeight, want, dt * 3.2f);
            if (snap) { look = goal; lookRate = Vector2.zero; } else { look.x = Mathf.SmoothDamp(look.x, goal.x, ref lookRate.x, .105f, 620, Mathf.Max(dt, 1e-4f)); look.y = Mathf.SmoothDamp(look.y, goal.y, ref lookRate.y, .115f, 480, Mathf.Max(dt, 1e-4f)); }
            // First the ears, then the eyes, then the head.
            var ahead = Vector2.ClampMagnitude(goal - look, 26) * lookWeight; eyes = snap ? ahead : Vector2.Lerp(eyes, ahead, 1 - Mathf.Exp(-(heard > .7f ? 34 : 6) * dt));
            float turn = Mathf.Clamp(goal.x - wasGoal, -80, 80); wasGoal = snap ? goal.x : Mathf.Lerp(wasGoal, goal.x, 1 - Mathf.Exp(-3.2f * dt)); prick = snap ? 0 : Mathf.Lerp(prick, Mathf.Clamp(turn, -52, 52), 1 - Mathf.Exp(-48 * dt)); heard = Mathf.Abs(turn) > 9 ? Mathf.Min(1, heard + dt * 11) : 1; if (Mathf.Abs(goal.x - lastGoal) > 14) heard = 0; lastGoal = goal.x;
        }

        static float Hash(int n) { unchecked { uint x = (uint)n * 747796405u + 2891336453u; x = ((x >> (int)((x >> 28) + 4)) ^ x) * 277803737u; return ((x >> 22) ^ x) / 4294967296f; } }
        FoxBody.Face Life(FoxPose p, float room)
        {
            // Blinks, ears that go their own ways, small darts of the eyes: from the room's clock, alike for all.
            var f = new FoxBody.Face { GazeYaw = look.x, GazePitch = look.y, Weight = lookWeight, EyeYaw = eyes.x, EyePitch = eyes.y, Sniff = Sniff }; int n = Mathf.FloorToInt(room / 3.7f); float at = room - n * 3.7f - 2.9f * Hash(n), blink = FoxActs.Bump(0, .06f, .17f, at); if (Hash(n + 77) > .72f) blink = Mathf.Max(blink, FoxActs.Bump(.26f, .32f, .43f, at)); f.LidL = blink; f.LidR = FoxActs.Bump(.008f, .068f, .178f, at) > blink ? blink : blink;
            for (int s = 0; s < 2; s++)
            {
                float len = 2.3f + s * .9f; int m = Mathf.FloorToInt(room / len) + s * 1000; float q = room / len - Mathf.Floor(room / len), h = Hash(m), g = Hash(m + 1); float turn = Mathf.Lerp(Aim(h), Aim(g), FoxActs.S(.80f, .93f, q)); if (Hash(m + 31) > .8f) turn += 26 * FoxActs.Bump(.4f, .43f, .5f, q); if (s == 0) f.EarL = turn; else f.EarR = turn;
            }
            f.EarL += prick < 0 ? -prick * .9f : -prick * .45f; f.EarR += prick > 0 ? prick * .9f : prick * .45f;
            float Aim(float h) => h < .45f ? 0 : h < .72f ? 16 : h < .9f ? 34 : -8;
            int k = Mathf.FloorToInt(room / .83f); if (Hash(k + 500) > .55f) { f.EyeYaw += (Hash(k + 501) - .5f) * 11; f.EyePitch += (Hash(k + 502) - .5f) * 6; }
            return f;
        }
    }
}
