using UnityEngine;

namespace StarlightCabaret
{
    /// The two ribbons of the third of the later suits, on somebody who moves. They are kept beside the wearer's feet, not in
    /// the world: how the wearer is carried from frame to frame (the network's steps, a warp, a sleigh) never reaches them.
    /// What they feel is the wind of a smoothed pace, the shoulders they hang from, and the turn of the body, late.
    internal sealed class KinRibbons
    {
        internal const int Points = 10;
        const float Link = .172f, Gathered = .46f;
        /// The figure at one moment: axes of its upper body, and where that is from its feet. Sky is away from the ground, however the body lies.
        internal struct Pose
        {
            internal Vector3 At, Right, Up, Ahead, Sky;
            internal Vector3 Out(Vector3 p) => At + Right * p.x + Up * p.y + Ahead * p.z;
            internal Vector3 In(Vector3 p) { p -= At; return new Vector3(Vector3.Dot(p, Right), Vector3.Dot(p, Up), Vector3.Dot(p, Ahead)); }
            /// Where they are heading along the ground. (The second half holds it through a roll, head over heels.)
            internal Vector3 Heading()
            {
                float u = Vector3.Dot(Up, Sky), a = Vector3.Dot(Ahead, Sky); var h = (Ahead - Sky * a) * u - (Up - Sky * u) * a;
                return h.sqrMagnitude > 1e-4f ? h.normalized : (Ahead - Sky * a).normalized;
            }
            internal static Pose Between(in Pose a, in Pose b, float k)
            {
                if (k >= 1) return b;
                var up = Vector3.Lerp(a.Up, b.Up, k).normalized; var ahead = Vector3.Lerp(a.Ahead, b.Ahead, k); ahead -= up * Vector3.Dot(ahead, up);
                if (ahead.sqrMagnitude < 1e-3f) return b;
                ahead.Normalize(); return new Pose { At = Vector3.Lerp(a.At, b.At, k), Up = up, Ahead = ahead, Right = Vector3.Cross(up, ahead), Sky = b.Sky };
            }
        }
        /// From the feet, along the world's axes.
        internal readonly Vector3[] P = new Vector3[2 * Points];
        /// Which way each point is broad.
        internal readonly Vector3[] Broad = new Vector3[2 * Points];
        readonly Vector3[] speed = new Vector3[2 * Points];
        static readonly Vector3[] arc = Arc();
        Pose last; Vector3 first, pace; float go, wave, hop, spread; bool set;
        // Which way each one trails: 0 straight behind the wearer, on towards its own side. It never goes round by the other.
        readonly float[] near = new float[2], end = new float[2], late = new float[2]; readonly float[] aim = new float[2];
        const float Least = -.30f, Most = 2.75f;

        internal static Vector3 Root(int side) => new Vector3(side * 2 - 1, 0, 0) * .355f + new Vector3(0, .314f, -.060f);
        /// At rest: out from the shoulder, over the arm, down beside the cloak. Even steps of one link, for the right side.
        static Vector3[] Arc()
        {
            static Vector3 Q(float u) => new Vector3(.62f * Mathf.Sin(u * 1.75f), .10f * Mathf.Sin(u * 3.6f) - .99f * Mathf.Pow(u, 1.9f), -.44f * u);
            var a = new Vector3[Points]; float u = 0;
            for (int i = 1; i < Points; i++) { while (u < 1.6f && (Q(u) - a[i - 1]).magnitude < Link) u += .001f; a[i] = Q(u); }
            return a;
        }
        static float Smooth(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }

        /// moved: how the feet went since the last frame. sway, hem, bell: how the cloak hangs just now.
        internal void Step(bool fresh, float dt, Pose now, Vector3 moved, float tuck, Vector3 sway, Vector3 hem, float bell, float wings = 0)
        {
            spread = wings;
            if (!set || Vector3.Dot(last.Sky, now.Sky) < .9f) { set = true; last = now; first = pace = default; go = hop = 0; fresh = true; Lay(now, tuck); }
            var v = fresh || dt <= 0 ? pace : Vector3.ClampMagnitude(moved / dt, 9);
            float all = Mathf.Min(dt, .1f); int n = Mathf.Clamp(Mathf.CeilToInt(all * 45), 1, 6); float h = all / n;
            if (fresh)
            {
                // Put somewhere else: they come along as they hang.
                Vector3 h0 = last.Heading(), h1 = now.Heading(), r0 = Vector3.Cross(last.Sky, h0), r1 = Vector3.Cross(now.Sky, h1);
                for (int i = 0; i < P.Length; i++) { P[i] = Carry(P[i] - last.At) + now.At; speed[i] = Carry(speed[i]); Broad[i] = Carry(Broad[i]); }
                Vector3 Carry(Vector3 d) => r1 * Vector3.Dot(d, r0) + now.Sky * Vector3.Dot(d, last.Sky) + h1 * Vector3.Dot(d, h0);
            }
            var from = fresh ? now : last; last = now;
            if (h <= 0) return;
            var before = from;
            for (int k = 1; k <= n; k++) { var pose = Pose.Between(from, now, k / (float)n); Into(pose); Move(before, pose, h, v, tuck, sway, hem, bell); OutOf(pose); before = pose; }
            Widen(now, dt);
        }

        void Lay(in Pose pose, float tuck)
        {
            for (int s = 0; s < 2; s++) for (int i = 0; i < Points; i++) { P[s * Points + i] = pose.Out(Root(s) + new Vector3((s * 2 - 1) * arc[i].x, arc[i].y, arc[i].z)); speed[s * Points + i] = default; }
            Widen(pose, 9);
        }

        // While they move: along the right of their heading, the sky and the heading itself, in plain numbers (this runs often).
        readonly float[] X = new float[2 * Points], Y = new float[2 * Points], Z = new float[2 * Points], vx = new float[2 * Points], vy = new float[2 * Points], vz = new float[2 * Points],
            ox = new float[2 * Points], oy = new float[2 * Points], oz = new float[2 * Points], ex = new float[Points], ey = new float[Points], ez = new float[Points];
        // The body in the same axes: its middle, its own axes, how the cloak hangs.
        float mx, my, mz, rx, ry, rz, ux, uy, uz, fx, fy, fz, swayX, swayZ, hemX, hemZ, open, ground, level;

        void Move(in Pose was, in Pose pose, float h, Vector3 v, float tuck, Vector3 sway, Vector3 hem, float bell)
        {
            // The pace, twice smoothed: a body that comes over the network does not go evenly.
            first += (v - first) * (1 - Mathf.Exp(-14 * h)); pace += (first - pace) * (1 - Mathf.Exp(-10 * h));
            var sky = pose.Sky; float rise = Vector3.Dot(pace, sky); var flat = pace - sky * rise; float fast = flat.magnitude;
            float want = Smooth(.35f, 2.2f, fast) * (1 - tuck); go += (want - go) * (1 - Mathf.Exp(-(want > go ? 7 : 2.4f) * h));
            hop += (Mathf.Clamp(-rise, -3, 3.4f) * (1 - tuck) - hop) * (1 - Mathf.Exp(-9 * h));
            Vector3 ahead = pose.Heading(), right = Vector3.Cross(sky, ahead), then = was.Heading();
            // The world keeps most of them where they are while the body turns; then they come round.
            float turned = Mathf.Atan2(Vector3.Dot(Vector3.Cross(then, ahead), sky), Vector3.Dot(then, ahead));
            float led = Mathf.Clamp(turned * .35f, -5 * h, 5 * h), ls = Mathf.Sin(led), lc = 1 - Mathf.Cos(led); turned -= led;
            wave += h * (1.5f + 5.0f * go); if (wave > 628.31853f) wave -= 628.31853f;
            float link = Link * Mathf.Lerp(1, Gathered, tuck), silk = (1 - Mathf.Exp(-24 * h)) / 16, len = link * .97f, back13 = 1 - Mathf.Exp(-13 * h), fade = Mathf.Exp(-4.2f * h);
            void Along(Vector3 d, out float x, out float y, out float z) { x = d.x * right.x + d.y * right.y + d.z * right.z; y = d.x * sky.x + d.y * sky.y + d.z * sky.z; z = d.x * ahead.x + d.y * ahead.y + d.z * ahead.z; }
            Along(pose.At, out mx, out my, out mz); Along(pose.Right, out rx, out ry, out rz); Along(pose.Up, out ux, out uy, out uz); Along(pose.Ahead, out fx, out fy, out fz);
            swayX = sway.x; swayZ = sway.z; hemX = hem.x; hemZ = hem.z; open = bell; ground = Mathf.Lerp(.13f, .05f, tuck); level = uy < .7f ? .5f + .5f * Mathf.Clamp01(uy / .7f) : 1; // head over heels
            float ax = Vector3.Dot(flat, right), az = Vector3.Dot(flat, ahead);
            for (int s = 0; s < 2; s++)
            {
                int o = s * Points; float x = s * 2 - 1; Along(pose.Out(Root(s)), out float px, out float py, out float pz);
                X[o] = px; Y[o] = py; Z[o] = pz; float rawX = px, rawY = py, rawZ = pz, gx = px, gy = py, gz = pz, trailX = px, trailZ = pz;
                if (fast > .30f) { float a = Mathf.Atan2(-ax * x, az); aim[s] = a < -1.9f ? Most : Mathf.Clamp(a + .12f, Least, Most); }
                Swing(ref near[s], x * turned, aim[s], 8, h); Swing(ref end[s], x * turned, aim[s], 4.5f, h);
                late[s] = Mathf.Clamp(late[s] + x * turned, -1.0f, 1.1f) * fade;
                for (int i = 1; i < Points; i++)
                {
                    float u = i / (Points - 1f), l = i * Link, qx = px, qy = py, qz = pz;
                    if (go < .999f)
                    {
                        // Standing: the arc, breathing, turned as late as it is far from the shoulder.
                        var a = arc[i]; float bx = a.x + .05f * u * Mathf.Sin(wave * .8f + s * 2 + u * 3), bz = a.z - .05f * u * Mathf.Sin(wave * .6f + u * 5);
                        float turn = late[s] * (.35f + .65f * u), si = Mathf.Sin(turn), co = Mathf.Cos(turn);
                        qx += x * (bx * co - bz * si); qy += a.y + .03f * u * Mathf.Sin(wave + u * 6 + s); qz += bz * co + bx * si;
                    }
                    if (go > .001f)
                    {
                        // Going: behind, a little out and down, with waves that run along it.
                        float wide = Mathf.Min(l * 1.1f, 1.2f), w1 = Mathf.Sin(wave - l * 4.6f + s * 1.9f) * .185f * wide, w2 = Mathf.Sin(wave * .83f - l * 3.7f + s * 2.6f + 1) * .145f * wide, way = Mathf.Lerp(near[s], end[s], u) + .30f * (1 - u) * (1 - u);
                        float sw = Mathf.Sin(way), cw = Mathf.Cos(way), k = go < .999f ? go : 1; trailX += x * sw * (Link * .93f); trailZ -= cw * (Link * .93f);
                        qx += (trailX + x * cw * w1 - qx) * k; qy += (py - .20f * l + .03f + w2 - qy) * k; qz += (trailZ + sw * w1 - qz) * k;
                    }
                    // (2.36) Held out on both sides like wings, their ends still trailing up a little.
                    if (spread > .001f)
                    {
                        float k = spread * (1 - tuck), out_ = l * (.94f - .10f * u), up_ = l * (.46f - .30f * u) + .05f * u * Mathf.Sin(wave * 1.3f + u * 4);
                        qx += (px + x * out_ - qx) * k; qy += (py + up_ - qy) * k; qz += (pz - .30f * l * (.5f + .5f * u) - qz) * k;
                    }
                    // A fall lifts them, a rise draws them down, and both a little out.
                    qy += hop * .22f * l * (1 - .7f * spread); qx += x * Mathf.Abs(hop) * .05f * l;
                    if (tuck > 0) { qx += (px + x * .14f * u - qx) * tuck; qy += (py - .42f * u - qy) * tuck; qz += (pz - .20f * u - qz) * tuck; }
                    // One link from the last, and where that would be under the ground, along it.
                    float dx = qx - rawX, dy = qy - rawY, dz = qz - rawZ, k1 = len / Mathf.Max(Mathf.Sqrt(dx * dx + dy * dy + dz * dz), 1e-4f); rawX = qx; rawY = qy; rawZ = qz; dx *= k1; dy *= k1; dz *= k1;
                    if (gy + dy < ground + .02f)
                    {
                        dy = Mathf.Clamp(ground + .02f - gy, -len, len); float f = Mathf.Sqrt(dx * dx + dz * dz); if (f < 1e-3f) { dx = x; dz = 0; f = 1; }
                        f = Mathf.Sqrt(Mathf.Max(len * len - dy * dy, 0)) / f; dx *= f; dz *= f;
                    }
                    gx += dx; gy += dy; gz += dz; Clear(ref gx, ref gy, ref gz, x, i);
                    float stiff = Mathf.Lerp(Mathf.Lerp(30, 44, go) * (1 - .40f * u), 120, spread), damp = 1.55f * Mathf.Sqrt(stiff); int j = o + i;
                    if (led != 0) { float cx = X[j] - mx, cz = Z[j] - mz; X[j] += cz * ls - cx * lc; Z[j] += -cx * ls - cz * lc; cx = vx[j]; cz = vz[j]; vx[j] += cz * ls - cx * lc; vz[j] += -cx * ls - cz * lc; }
                    vx[j] += ((gx - X[j]) * stiff - vx[j] * damp) * h; vy[j] += ((gy - Y[j]) * stiff - vy[j] * damp) * h; vz[j] += ((gz - Z[j]) * stiff - vz[j] * damp) * h;
                    ox[j] = X[j]; oy[j] = Y[j]; oz[j] = Z[j]; X[j] += vx[j] * h; Y[j] += vy[j] * h; Z[j] += vz[j] * h;
                }
                // A quick turn can lay one across the body to the other side. It goes back the way it came: over the chest or behind the back.
                float seen = 0, about = 0;
                for (int i = 0; i < Points; i++)
                {
                    int j = o + i; float back = mz - Z[j], out_ = (X[j] - mx) * x;
                    // How far round the body, counted along it from the shoulder.
                    float at = Mathf.Atan2(out_, back), on = at - seen; seen = at; about += i == 0 ? at : on > 3.1415927f ? on - 6.2831853f : on < -3.1415927f ? on + 6.2831853f : on;
                    float by = (about > 3 ? 3 - about : about < -.62f ? -.62f - about : 0) * back13; if (by == 0 || i == 0) continue;
                    float bs = Mathf.Sin(by), bc = Mathf.Cos(by) - 1, dz = out_ * bs - back * bc, dx = x * (out_ * bc + back * bs); X[j] += dx; Z[j] += dz; ox[j] += dx; oz[j] += dz;
                }
                for (int pass = 0; pass < 2; pass++)
                {
                    for (int i = 2; i < Points; i++) Apart(o + i - 2, o + i, link * 1.88f, i > 2);
                    for (int i = 4; i < Points; i++) Apart(o + i - 4, o + i, link * 3.1f, i > 4);
                    for (int j = o + 1; j < o + Points; j++) Clear(ref X[j], ref Y[j], ref Z[j], x, j - o);
                    for (int j = o + 1; j < o + Points; j++)
                    {
                        float dx = X[j] - X[j - 1], dy = Y[j] - Y[j - 1], dz = Z[j] - Z[j - 1], m = Mathf.Sqrt(dx * dx + dy * dy + dz * dz); if (m < 1e-4f) continue;
                        m = (m - link) / m; if (j == o + 1) { X[j] -= dx * m; Y[j] -= dy * m; Z[j] -= dz * m; continue; }
                        m *= .5f; dx *= m; dy *= m; dz *= m; X[j] -= dx; Y[j] -= dy; Z[j] -= dz; X[j - 1] += dx; Y[j - 1] += dy; Z[j - 1] += dz;
                    }
                }
                // Silk bends, it does not crease: what goes to and fro from one point to the next is taken out, any wider bend stays.
                Even(X, ex, o, silk); Even(Y, ey, o, silk); Even(Z, ez, o, silk);
                for (int i = 1; i < Points - 1; i++) { X[o + i] -= ex[i]; Y[o + i] -= ey[i]; Z[o + i] -= ez[i]; }
                // Never longer than it is, from the shoulder on.
                for (int j = o + 1; j < o + Points; j++)
                {
                    float dx = X[j] - X[j - 1], dy = Y[j] - Y[j - 1], dz = Z[j] - Z[j - 1], m = Mathf.Sqrt(dx * dx + dy * dy + dz * dz); if (m < 1e-4f) continue;
                    m = link / m; X[j] = X[j - 1] + dx * m; Y[j] = Y[j - 1] + dy * m; Z[j] = Z[j - 1] + dz * m;
                }
                for (int j = o + 1; j < o + Points; j++)
                {
                    float dx = (X[j] - ox[j]) / h, dy = (Y[j] - oy[j]) / h, dz = (Z[j] - oz[j]) / h, m = dx * dx + dy * dy + dz * dz; if (m > 81) { m = 9 / Mathf.Sqrt(m); dx *= m; dy *= m; dz *= m; }
                    vx[j] = dx; vy[j] = dy; vz[j] = dz;
                }
            }
        }
        /// Between the world's axes and those of the heading.
        void Into(in Pose pose)
        {
            Vector3 s = pose.Sky, a = pose.Heading(), r = Vector3.Cross(s, a);
            for (int i = 0; i < P.Length; i++)
            {
                var p = P[i]; X[i] = p.x * r.x + p.y * r.y + p.z * r.z; Y[i] = p.x * s.x + p.y * s.y + p.z * s.z; Z[i] = p.x * a.x + p.y * a.y + p.z * a.z;
                p = speed[i]; vx[i] = p.x * r.x + p.y * r.y + p.z * r.z; vy[i] = p.x * s.x + p.y * s.y + p.z * s.z; vz[i] = p.x * a.x + p.y * a.y + p.z * a.z;
            }
        }
        void OutOf(in Pose pose)
        {
            Vector3 s = pose.Sky, a = pose.Heading(), r = Vector3.Cross(s, a);
            for (int i = 0; i < P.Length; i++)
            {
                float x = X[i], y = Y[i], z = Z[i]; P[i] = new Vector3(r.x * x + s.x * y + a.x * z, r.y * x + s.y * y + a.y * z, r.z * x + s.z * y + a.z * z);
                x = vx[i]; y = vy[i]; z = vz[i]; speed[i] = i % Points == 0 ? default : new Vector3(r.x * x + s.x * y + a.x * z, r.y * x + s.y * y + a.y * z, r.z * x + s.z * y + a.z * z);
            }
        }
        static void Swing(ref float at, float turned, float to, float rate, float h) { at = Mathf.Clamp(at + turned, Least, Most); at += Mathf.Clamp((to - at) * rate, -7, 7) * h; }
        static void Even(float[] v, float[] to, int o, float silk)
        {
            for (int i = 1; i < Points - 1; i++)
            {
                float a = v[o + i - 1], b = v[o + i], c = v[o + i + 1];
                to[i] = ((i > 1 ? v[o + i - 2] : a * 2 - b) + (i < Points - 2 ? v[o + i + 2] : c * 2 - b) + b * 6 - (a + c) * 4) * silk;
            }
        }
        void Apart(int a, int b, float least, bool both)
        {
            float dx = X[b] - X[a], dy = Y[b] - Y[a], dz = Z[b] - Z[a], m = dx * dx + dy * dy + dz * dz; if (m >= least * least || m < 1e-8f) return;
            m = Mathf.Sqrt(m); m = (least - m) / m * (both ? .5f : 1); dx *= m; dy *= m; dz *= m; X[b] += dx; Y[b] += dy; Z[b] += dz; if (both) { X[a] -= dx; Y[a] -= dy; Z[a] -= dz; }
        }
        /// Outside the cloak as it hangs now, the head and the crown, and over the ground.
        void Clear(ref float x, ref float y, ref float z, float side, int i)
        {
            if (y < ground) y = ground;
            float ax = x - mx, ay = y - my, az = z - mz, qx = ax * rx + ay * ry + az * rz, qz = ax * fx + ay * fy + az * fz; if (qx * qx + qz * qz > 1.7f) return;
            float qy = ax * ux + ay * uy + az * uz; if (qy < -1 || qy > 1.3f) return;
            float t = (.349f - qy) / .87f; t = t < 0 ? 0 : t > 1 ? 1 : t; float w = t * t, cx = (swayX + hemX * t) * w, cz = (swayZ + hemZ * t) * w, least = Around(qy, t, open); if (i == 1 && least > .39f) least = .39f;
            least *= level; float dx = qx - cx, dz = qz - cz, r = dx * dx + dz * dz; if (r >= least * least) return;
            r = Mathf.Sqrt(r); if (r < .02f) { dx = side * .02f; dz = -.01f; r = .0224f; }
            // Out, and on towards its own side: never held on the wrong one.
            float over = least - r, turn = dx * side < 0 || dz > 0 ? over * .5f : 0, nx = dx / r, nz = dz / r, tx = nz, tz = -nx; if (tx * side < 0) { tx = -tx; tz = -tz; }
            dx = nx * least + tx * turn; dz = nz * least + tz * turn; r = least / Mathf.Sqrt(dx * dx + dz * dz); dx = cx + dx * r - qx; dz = cz + dz * r - qz;
            x += rx * dx + fx * dz; y += ry * dx + fy * dz; z += rz * dx + fz * dz;
        }
        internal static float Around(float y, float t, float bell) => y > .349f ? .43f : .405f + .03f * t + .135f * t * t + (bell > 0 ? bell : 0) * .75f * t * t;

        /// Its breadth is carried along it from the shoulder, so it can point anywhere without folding over.
        void Widen(in Pose pose, float dt)
        {
            float keep = Mathf.Exp(-14 * dt); var heading = pose.Heading();
            for (int s = 0; s < 2; s++)
            {
                int o = s * Points; float x = s * 2 - 1; var b = (pose.Sky * .8f - heading * .6f) * -x;
                for (int i = 0; i < Points; i++)
                {
                    var t = (P[o + Mathf.Min(i + 1, Points - 1)] - P[o + Mathf.Max(i - 1, 0)]).normalized; var c = b - t * Vector3.Dot(b, t); if (c.sqrMagnitude > .01f) b = c.normalized;
                    float u = i / (Points - 1f), a = x * (1.3f * u - .25f) + .40f * Mathf.Sin(wave * .55f + u * 4 + x) * u;
                    var to = b * Mathf.Cos(a) + Vector3.Cross(t, b) * Mathf.Sin(a);
                    var now = Vector3.Lerp(to, Broad[o + i], keep); if (now.sqrMagnitude < .05f) now = Broad[o + i] + Vector3.Cross(t, to) * .3f;
                    Broad[o + i] = now.normalized;
                }
            }
        }
    }
}
