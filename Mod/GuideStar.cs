using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    /// The guiding star as a being that moves: out of the hand, ahead along the way at one's own pace, waiting and circling
    /// when one stands, back again when one goes wrong; the footsteps it kindles; the ring and the beam at the friend; its end.
    /// It is given the way (EveningTrail looks for it) and where one is; it knows nothing of the world. Used by the studio too.
    internal sealed class GuideStar
    {
        /// Where one stands and looks. Held: the device is still in the hand, the star stays by it.
        internal struct Walker { internal Vector3 Feet, Eye, Hand; internal Vector3 Look; internal bool Held; }
        /// The ground below a point (feet height there), and whether it is hard (boards, ice) rather than snow.
        internal delegate bool Floor(Vector3 near, out float height, out bool hard);
        internal const float Size = .105f, Breast = 1.16f, Pace = .60f, Stance = .115f, Sole = .42f;
        const int Steps = GuideGround.Pool;

        internal readonly GuideAir Air; internal readonly GuideGround Ground; readonly Floor floor;
        internal bool Shows => mood != Mood.Off; internal bool Busy => mood != Mood.Off || AnyPrint(); internal Vector3 At => at; internal float Bright => power; internal Vector3 Shown => at;
        enum Mood { Off, Seek, Lead, Arrive, Leave }
        Mood mood; Vector3 at, go, from, control, over, lastShed; float size, power, age, enter, stand, turn, along, mine, pace, shed, hardness, ring, beam, fromSize, spin, floorAt, floorNext, reach = 1; bool high, shower; Vector3 meAt, feet, ringAt; float ringHard, ringNext;
        internal GuideStar(GuideAir air, GuideGround ground, Floor floor) { Air = air; Ground = ground; this.floor = floor; }

        // ---- the way
        readonly List<Vector3> way = new List<Vector3>(256); readonly List<float> far = new List<float>(256);
        internal float Length => far.Count > 0 ? far[far.Count - 1] : 0;
        internal void Way(List<Vector3> found)
        {
            way.Clear(); far.Clear(); float s = 0; for (int i = 0; i < found.Count; i++) { if (i > 0) s += Vector3.Distance(found[i - 1], found[i]); way.Add(found[i]); far.Add(s); }
            if (way.Count < 2) return; mine = Nearest(feet, out _, out _); float was = along; along = mood == Mood.Lead ? Mathf.Clamp(Nearest(at - Vector3.up * Breast, out _, out _), mine, mine + 6) : mine + .3f;
            // What is lit already stays where it lies and finds its place on the new way; what was only frost goes.
            float last = mine + .35f; for (int i = 0; i < Steps; i++) { ref var p = ref prints[i]; if (!p.On) continue; float q = Nearest(p.At, out float off, out _); if (off > .8f || p.Lit <= 0) p.Gone = Mathf.Max(p.Gone, .001f); else { p.S = q; last = Mathf.Max(last, q); } }
            nextPrint = last + Pace; if (mood == Mood.Seek) { mood = Mood.Lead; age = 0; }
        }
        Vector3 Point(float s, out Vector3 dir)
        {
            int n = way.Count; if (s <= 0) { dir = (way[1] - way[0]).normalized; return way[0]; } int lo = 0, hi = n - 1; while (hi - lo > 1) { int m = (lo + hi) / 2; if (far[m] <= s) lo = m; else hi = m; }
            dir = way[hi] - way[lo]; float len = far[hi] - far[lo]; dir = len > 1e-4f ? dir / len : Vector3.forward; return Vector3.Lerp(way[lo], way[hi], len > 1e-4f ? (s - far[lo]) / len : 0);
        }
        float Nearest(Vector3 p, out float off, out Vector3 on)
        {
            float best = float.MaxValue, s = 0; on = p; for (int i = 1; i < way.Count; i++) { var a = way[i - 1]; var d = way[i] - a; float len = d.sqrMagnitude, u = len > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, d) / len) : 0; var q = a + d * u; float m = (q - p).sqrMagnitude; if (m < best) { best = m; s = Mathf.Lerp(far[i - 1], far[i], u); on = q; } }
            off = Mathf.Sqrt(best); return s;
        }

        // ---- its life
        /// Somebody is looked for: the star is there. From a call's star (high): it comes down from where that one hangs.
        internal void Begin(Vector3 start, float startSize, bool fromSky)
        {
            mood = Mood.Seek; at = lastShed = from = start; fromSize = startSize; size = fromSky ? startSize : .02f; go = Vector3.zero; age = enter = stand = 0; high = fromSky; power = fromSky ? 1 : 0; ring = beam = 0; along = 0; way.Clear(); far.Clear(); shower = false; reach = 1;
            for (int i = 0; i < Steps; i++) prints[i].On = false; nextPrint = 0;
        }
        /// It goes out, whatever the reason: always the same way.
        internal void Leave() { if (mood == Mood.Off || mood == Mood.Leave || mood == Mood.Arrive) return; mood = Mood.Leave; age = 0; way.Clear(); far.Clear(); }
        /// The way is lost (no way, or not to be told): it waits by one's side until the trail says what comes.
        internal void Lose() { if (mood != Mood.Lead) return; mood = Mood.Seek; way.Clear(); far.Clear(); Melt(); }
        /// Given back to the sky (a call goes on): it is no longer here, the call's star takes it from this place.
        internal void Hand() { mood = Mood.Off; Melt(); way.Clear(); far.Clear(); }
        /// One is there: up to the friend and out in a few golden sparks; a call's star falls over both.
        internal void Arrive(Vector3 friend, Vector3 self, bool both) { if (mood == Mood.Off || mood == Mood.Arrive) return; mood = Mood.Arrive; age = 0; from = at; fromSize = size; shower = both; over = both ? GuideAir.Over(self, friend) : friend + Vector3.up * 1.92f; control = (from + over) * .5f + Vector3.up * .8f; way.Clear(); far.Clear(); Melt(); }
        internal void Off() { mood = Mood.Off; for (int i = 0; i < Steps; i++) prints[i].On = false; ring = beam = power = 0; way.Clear(); far.Clear(); }
        /// True once, when the sparks burst: the moment of the chime.
        internal bool Burst { get { bool b = burst; burst = false; return b; } }
        bool burst;

        struct Print { internal bool On; internal Vector3 At, Dir; internal float S, Lit, Gone, Side, Hard; }
        readonly Print[] prints = new Print[Steps]; float nextPrint; int printed;
        void Melt() { for (int i = 0; i < Steps; i++) if (prints[i].On) prints[i].Gone = Mathf.Max(prints[i].Gone, .001f); }

        internal void Tick(Walker me, Vector3? friend, float t, float dt)
        {
            if (mood == Mood.Off && !AnyPrint()) return; dt = Mathf.Min(dt, .1f); age += dt; enter = Mathf.Min(1, enter + dt / (high ? 1.5f : .8f)); var was = feet; feet = me.Feet; float moved = dt > 1e-4f ? Mathf.Min((feet - was).magnitude / dt, 9) : 0; pace = Mathf.Lerp(pace, moved, 1 - Mathf.Exp(-dt * 5)); stand = pace < .45f ? stand + dt : 0; turn += dt * (1.1f + .5f * go.magnitude); spin += dt;
            var before = at; bool led = mood == Mood.Lead && way.Count > 1; float off = 0; Vector3 on = feet; if (led) mine = Nearest(feet, out off, out on);
            if (mood == Mood.Seek || mood == Mood.Lead)
            {
                Vector3 want; float wantSize = Size;
                var flat = me.Look; flat.y = 0; flat = flat.sqrMagnitude > .01f ? flat.normalized : Vector3.forward; var side = new Vector3(flat.z, 0, -flat.x);
                if (me.Held) { float a = spin * 2.4f; want = me.Hand + (side * Mathf.Cos(a) + flat * Mathf.Sin(a) * .5f) * .055f + Vector3.up * (.02f * Mathf.Sin(spin * 3.1f)); wantSize = .024f; along = led ? mine + .3f : 0; }
                else if (!led) { float a = spin * 2.1f; want = feet + flat * 1.55f - side * .42f + Vector3.up * (Breast + .06f * Mathf.Sin(spin * 2.7f)) + (side * Mathf.Cos(a) + flat * Mathf.Sin(a)) * .22f; }
                else if (off > 1.7f)
                {
                    // One goes wrong: it comes back, hovers on the side the way lies on, and goes there again and again.
                    var d = on - feet; d.y = 0; d.Normalize(); float call = .5f + .5f * Mathf.Sin(spin * 2.6f); want = feet + d * Mathf.Min(1.5f + .9f * call, off) + Vector3.up * (Breast + .10f * call); along = mine;
                }
                else
                {
                    // Three and a half to five metres ahead, farther for one who runs (it flies half a second behind its goal, so the goal lies that much farther on). Whoever stands is waited for: it circles, and comes a little nearer after a while.
                    float lead = Mathf.Min(3.4f + pace * .80f, 8) - 1.0f * GuideArt.Span(1.2f, 4.5f, stand) + .35f * Mathf.Sin(spin * .9f) * GuideArt.Span(1, 2, stand), goal = Mathf.Clamp(mine + lead, 0, Mathf.Max(0, Length - .9f)), v = (goal - along) * 3.2f; along += Mathf.Clamp(v, -6.5f, Mathf.Max(4.2f, pace + 3)) * dt;
                    var p = Point(along, out var dir); var across = new Vector3(dir.z, 0, -dir.x); float wait = GuideArt.Span(.7f, 1.8f, stand), a = spin * 2.5f, play = Mathf.Lerp(.13f, 0, wait), w = .30f * wait;
                    want = p + across * (.26f + play * Mathf.Sin(spin * 2.2f) + w * Mathf.Cos(a)) + dir * (w * Mathf.Sin(a)) + Vector3.up * (Breast + .07f * Mathf.Sin(spin * 1.7f) + .05f * wait * Mathf.Sin(a * 2));
                }
                if (high && enter < 1) { float u = enter * enter * (3 - 2 * enter); var mid = Vector3.Lerp(from, want, .55f) + Vector3.up * 1.2f + Vector3.Cross(Vector3.up, want - from).normalized * 1.3f; at = (1 - u) * (1 - u) * from + 2 * u * (1 - u) * mid + u * u * want; go = (at - before) / Mathf.Max(dt, .001f); size = Mathf.Lerp(fromSize, wantSize, Mathf.Sqrt(u)); }
                else { float k = me.Held ? 13 : 7.5f; go += ((want - at) * k * k - go * 2 * k * .82f) * Mathf.Min(dt, .033f); float top = me.Held ? 5 : 11; go = Vector3.ClampMagnitude(go, top); if ((want - at).sqrMagnitude > 14 * 14) { at = want; go = Vector3.zero; } at += go * dt; size = Mathf.Lerp(size, wantSize, 1 - Mathf.Exp(-dt * 5)); }
                power = Mathf.MoveTowards(power, 1, dt * 2.5f);
            }
            else if (mood == Mood.Arrive)
            {
                float u = Mathf.Clamp01(age / .62f), e = u * u * (3 - 2 * u); at = (1 - e) * (1 - e) * from + 2 * e * (1 - e) * control + e * e * over; size = Mathf.Lerp(fromSize, Size * (shower ? 1.7f : 1.25f), e); reach = 1 + .5f * u;
                if (u >= 1) { Air.Burst(at, shower ? 18 : 18, shower ? 96 : 26, shower ? .95f : .60f, shower ? 1.15f : 1); burst = true; mood = Mood.Off; flash = 1; flashAt = at; }
            }
            else if (mood == Mood.Leave) { at += (Vector3.down * .55f + go * .2f) * dt; power = Mathf.MoveTowards(power, 0, dt / .55f); size = Mathf.Max(.01f, size - dt * .06f); if (power <= 0) mood = Mood.Off; }
            if (mood == Mood.Off) power = 0;

            // Snow glitter behind it: by the metre while it flies, a crystal now and then while it waits.
            float flown = (at - lastShed).magnitude; if (flown > 6) { lastShed = at; flown = 0; } if (mood != Mood.Off) shed += Mathf.Min(flown * (high && enter < 1 ? 11 : 17), 9) + dt * 4; for (int n = 0; shed >= 1 && n < 12; n++) { shed -= 1; var p = Vector3.Lerp(lastShed, at, GuideArt.Next()); Air.Shed(p + GuideArt.Any() * size * .5f, go * .10f + GuideArt.Any() * .16f, (.006f + .008f * GuideArt.Next()) * Mathf.Clamp(size / Size, .35f, 2.2f), .7f + .9f * GuideArt.Next(), .32f, false, .95f * power); } lastShed = at;

            Walk(led, off, dt);
            // Its glow on the ground: looked for ten times a second, eased between.
            if (power > 0 && mood != Mood.Arrive || flash > 0)
            {
                var below = flash > 0 && mood == Mood.Off ? flashAt : at; if (t >= floorNext || Mathf.Abs(floorNext - t) > 1) { floorNext = t + .1f; if (floor(below, out float h, out bool hard)) { floorAt = h; hardness = hard ? 1 : 0; } else floorAt = -999; }
                float above = below.y - floorAt; if (above > 0 && above < 3.2f) Ground.Glow(new Vector3(below.x, floorAt, below.z), 1.25f + .2f * above, hardness, (mood == Mood.Off ? flash * .9f : power * (me.Held ? .35f : .85f)) * (1 - GuideArt.Span(1.6f, 3.2f, above)), below);
            }
            flash = Mathf.MoveTowards(flash, 0, dt * 1.4f);
            if (mood != Mood.Off) { float close = Mathf.Clamp((at - me.Eye).magnitude / 3, me.Held ? 1 : .5f, 1); Air.Star(0, at, size * close * (.94f + .06f * Mathf.Sin(t * 5.3f)), power * Dim(me), .30f, turn, reach * (.55f + .45f * close)); }

            // The friend: a ring of frost and light, and a beam over the roofs as long as they are far.
            bool there = led && friend.HasValue; var to = there ? friend.Value : ringAt; float away = there ? new Vector2(to.x - feet.x, to.z - feet.z).magnitude : 0; ring = Mathf.MoveTowards(ring, there ? GuideArt.Span(2.4f, 4.6f, away) : 0, dt * 1.6f); beam = Mathf.MoveTowards(beam, there ? GuideArt.Span(7, 9.5f, away) : 0, dt * .9f);
            if (there) { ringAt = (to - ringAt).sqrMagnitude > 9 ? to : Vector3.Lerp(ringAt, to, 1 - Mathf.Exp(-dt * 12)); if (t >= ringNext || ringNext - t > 1) { ringNext = t + .25f; if (floor(to + Vector3.up, out float h, out bool hard)) { ringHard = hard ? 1 : 0; } } }
            if (ring > .002f) Ground.Feet(ringAt, 1.05f, ringHard, ring * (.88f + .12f * Mathf.Sin(t * 1.3f))); if (beam > .002f) Air.Beam(ringAt + Vector3.up * 2.1f, beam * (.50f + .06f * Mathf.Sin(t * .8f)), 26, .20f, .24f);
        }
        float flash; Vector3 flashAt;
        internal float Flash => flash; internal Vector3 Lamp => mood == Mood.Off ? flashAt : at; internal float LampPower => mood == Mood.Off ? flash * .9f : power * Mathf.Clamp01(size / Size);
        /// It steps back a little before what one looks straight at: a face, a prompt.
        float Dim(Walker me) => 1 - .45f * GuideArt.Span(.9970f, .9996f, Vector3.Dot((at - me.Eye).normalized, me.Look.normalized));
        bool AnyPrint() { if (flash > 0 || ring > 0 || beam > 0) return true; for (int i = 0; i < Steps; i++) if (prints[i].On) return true; return false; }

        void Walk(bool led, float off, float dt)
        {
            // Frost ahead, to be guessed at; the star kindles it as it passes; it melts behind one's back.
            if (led && off < 1.7f) for (int n = 0; n < 3 && nextPrint < Mathf.Min(mine + 11, Length - .55f); n++)
            {
                var p = Point(nextPrint, out var dir); dir.y = 0; if (dir.sqrMagnitude < .01f) { nextPrint += Pace; continue; } dir.Normalize(); float side = (printed++ & 1) == 0 ? -1 : 1; p += new Vector3(dir.z, 0, -dir.x) * side * Stance;
                if (floor(p + Vector3.up * .7f, out float h, out bool hard) && Mathf.Abs(h - p.y) < .5f) { p.y = h; int k = Free(); prints[k] = new Print { On = true, At = p, Dir = dir, S = nextPrint, Side = side, Hard = hard ? 1 : 0 }; } nextPrint += Pace;
            }
            for (int i = 0; i < Steps; i++)
            {
                ref var p = ref prints[i]; if (!p.On) continue; if (p.Gone <= 0 && (!led || p.S < mine - .15f || p.S > mine + 14)) p.Gone = .001f;
                if (p.Gone <= 0 && p.S < along + .1f) p.Lit = Mathf.Max(p.Lit, .001f); if (p.Lit > 0) p.Lit = Mathf.Min(1, p.Lit + dt / .38f); if (p.Gone > 0) { p.Gone += dt / (p.Lit > 0 ? 1.15f : .5f); if (p.Gone >= 1) { p.On = false; continue; } }
                // The farther ahead the fainter; frost shows some seven metres beyond the star.
                float ahead = p.S - mine, fade = p.Lit > 0 ? 1 : 1 - GuideArt.Span(6, 11, ahead); Ground.Step(i, p.At, p.Dir, Sole, p.Hard, fade, p.Lit, p.Gone, p.Side);
            }
        }
        int Free() { int k = 0; float worst = float.MaxValue; for (int i = 0; i < Steps; i++) { if (!prints[i].On) return i; if (prints[i].S < worst) { worst = prints[i].S; k = i; } } return k; }
    }

    /// A call's star: up out of the bell, nine metres and a little more over the roofs, breathing there as long as the call lasts;
    /// down over both when they meet, or lent to the guiding star when one says «find».
    internal sealed class CallStar
    {
        internal int N, By; internal bool All; internal Vector3 Foot, At, Top; internal float Age, Size, Power; internal bool Lent, Over;
        Vector3 from, bend; float back = -1, fall = -1, leave = -1, shed, turn, meetSize; Vector3 last, meet; internal bool Burst;
        internal const float High = 9.2f, Rises = 2.6f;
        internal CallStar(int n, int by, bool all, Vector3 bell, float high) { N = n; By = by; All = all; Foot = bell; from = At = last = bell; Top = bell + Vector3.up * high; bend = GuideArt.Any() * .9f; bend.y = 0; }
        internal void Return(Vector3 place, float size) { Lent = false; from = At = last = place; Size = size; back = 0; }
        internal void Meet(Vector3 over) { if (fall >= 0) return; fall = 0; from = At; meet = over; meetSize = Size; }
        internal void Leave() { if (leave < 0) leave = 0; }
        internal bool Falls => fall >= 0;
        internal void Tick(GuideAir air, int slot, float t, float dt, Vector3 eye, bool calm)
        {
            Age += dt; if (Lent || Over) return; float full = All ? .80f : .52f; full *= Mathf.Max(1, (Top - eye).magnitude / 34); var was = At; float reach = 1;
            if (fall >= 0) { fall += dt / .85f; float u = Mathf.Clamp01(fall), e = u * u * (3 - 2 * u); At = Vector3.Lerp(from, meet, e) + new Vector3(Mathf.Sin(u * 7), 0, Mathf.Cos(u * 7)) * .5f * (1 - u) * u; Size = Mathf.Lerp(meetSize, .16f, e); if (u >= 1) { air.Burst(At, 16, 100, .95f, 1.2f); Burst = Over = true; return; } }
            else if (back >= 0) { back += dt / 1.6f; float u = Mathf.Clamp01(back), e = u * u * (3 - 2 * u); At = Vector3.Lerp(from, Top, e) + Vector3.up * Mathf.Sin(e * Mathf.PI) * .4f; Size = Mathf.Lerp(GuideStar.Size, full, e); if (u >= 1) back = -1; }
            else if (Age < Rises) { float u = Mathf.Clamp01(Age / Rises), e = 1 - Mathf.Pow(1 - u, 2.6f); At = Vector3.Lerp(from, Top, e) + (bend * Mathf.Sin(e * Mathf.PI) + new Vector3(Mathf.Sin(u * 9), 0, Mathf.Cos(u * 9)) * .16f * (1 - e)); Size = Mathf.Lerp(.05f, full, Mathf.Pow(e, 1.6f)); reach = 1 + .5f * (1 - e); }
            else { At = Top + new Vector3(.10f * Mathf.Sin(t * .7f + N), .16f * Mathf.Sin(t * .9f), .10f * Mathf.Cos(t * .6f + N)); float swell = calm ? .03f : .13f; float b = Mathf.Sin(Age * 1.55f); Size = full * (1 + swell * b); reach = 1 + (calm ? .05f : .35f) * b; }
            Power = leave >= 0 ? Power - dt / 1.4f : Mathf.MoveTowards(Power, 1, dt * 5); if (leave >= 0 && Power <= 0) { Over = true; return; }
            turn += dt * .5f; air.Star(slot, At, Size, Power, .62f, turn, reach); float flown = Mathf.Min((At - last).magnitude, 2); last = At; shed += flown * (fall >= 0 ? 9 : 13) + dt * 2.2f;
            for (int n = 0; shed >= 1 && n < 10; n++) { shed -= 1; air.Shed(Vector3.Lerp(was, At, GuideArt.Next()) + GuideArt.Any() * Size * .4f, GuideArt.Any() * .22f, .010f + .016f * GuideArt.Next() * Mathf.Clamp(Size * 5, .6f, 1.6f), 1.1f + 1.2f * GuideArt.Next(), .30f, false, Power); }
        }
    }
}
