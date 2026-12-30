using System;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace StarlightCabaret
{
    // What one works towards: the pick that grows with the blocks one brings down, and the heart of the mountain, which beats far
    // behind the wall, clearer with every depth, and opens for everybody at once (Server/src/prison_heart.rs).
    internal sealed partial class Prison
    {
        // ---- the pick
        int TierOf(int actor) => Mathf.Clamp((int?)jail?["tiers"]?[actor.ToString()] ?? 0, 0, 4);
        readonly Mesh[] heads = new Mesh[5]; readonly Material[] pickPaints = new Material[5];
        static readonly Color[] PickGlow = { default, new Color(.92f, .94f, 1), new Color(1.05f, 1.20f, 1.30f), new Color(1.25f, 1.06f, .74f), new Color(1.5f, .42f, .30f) };
        void Fit(Swinger s, int tier)
        {
            string name = tier == 0 ? "Pick" : "Pick" + tier; if (!props.TryGetValue(name, out var made) && (tier < 4 || !props.TryGetValue("Pick3", out made))) { tier = 0; made = props["Pick"]; }
            if (s.Tier == tier) return;
            s.Tier = tier; s.Pick.GetComponent<MeshFilter>().sharedMesh = made.mesh;
            if (tier > 0 && !pickPaints[tier]) { var m = new Material(made.paint) { name = name }; owned.Add(m); if (tier == 4 && !props.ContainsKey("Pick4")) m.color = new Color(.46f, .20f, .18f); m.SetColor(Emits, PickGlow[tier]); pickPaints[tier] = m; }
            s.Pick.GetComponent<MeshRenderer>().sharedMaterial = tier == 0 ? made.paint : pickPaints[tier];
            if (s.Edge) s.Edge.GetComponent<MeshFilter>().sharedMesh = heads[tier] ??= Edge(made.mesh);
        }
        /// It rings, gleams, and one turns it once in the hand.
        void Grew(int actor, int tier, Vector3 at)
        {
            var s = Swings(actor); s.GrewAt = Time.time; var tint = tier == 3 ? Gold : tier == 2 ? new Color(.66f, .92f, 1) : new Color(.92f, .96f, 1);
            var where = s.Pick ? s.Pick.TransformPoint(0, .4f, 0) - Middle : at;
            Play("pick" + tier, where, .9f, 1, true); Spark(where, Vector3.up, 40, 2.6f, tint, .016f); Glow(where, tint, 1.8f);
        }

        // ---- the heart
        float opensAt = -99, hushed = -99, wide; readonly SpriteLike[] rays = new SpriteLike[2]; AudioSource tremble; Light heartLight; int hearts;
        readonly System.Collections.Generic.Dictionary<string, (Material paint, Color glow)> beating = new System.Collections.Generic.Dictionary<string, (Material, Color)>();
        Transform Part(string name) => parts.TryGetValue(name, out var p) ? p : null;
        void Shown(Transform part, bool on) { if (part && part.gameObject.activeSelf != on) part.gameObject.SetActive(on); }
        /// Its own copy of the wall's paint, glowing by so much of what was baked.
        void Beats(string name, float by)
        {
            var part = Part(name); if (!part || !part.gameObject.activeSelf) return;
            if (!beating.TryGetValue(name, out var own))
            {
                var r = part.GetComponent<MeshRenderer>(); own = (new Material(r.sharedMaterial) { name = name }, r.sharedMaterial.GetColor(Emits)); owned.Add(own.paint); r.sharedMaterial = own.paint; beating[name] = own;
            }
            own.paint.SetColor(Emits, own.glow * by);
        }
        static float Heartbeat(float t) { float a = Mathf.Repeat(t, 1.2f), b = Mathf.Repeat(t - .27f, 1.2f); return Mathf.Exp(-a * 6.5f) + .62f * Mathf.Exp(-b * 7.5f); }
        void BuildHeart()
        {
            heartLight = Shine("Light of the heart", room, new Vector3(0, 2.6f, 3.9f), new Color(1, .72f, .34f), 0, 13);

            // Rays with nothing in their middle: the heart itself is seen there.
            const int N = 128; var burst = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "Rays", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float a = (x - N / 2 + .5f) / (N / 2), b = (y - N / 2 + .5f) / (N / 2), r = Mathf.Sqrt(a * a + b * b), way = Mathf.Atan2(b, a);
                float blades = Mathf.Pow(.5f + .5f * Mathf.Sin(way * 9 + 1.3f * Mathf.Sin(way * 4)), 2.4f);
                burst.SetPixel(x, y, new Color(1, 1, 1, Mathf.SmoothStep(0, 1, (r - .24f) / .16f) * Mathf.Pow(Mathf.Clamp01(1 - r), 1.5f) * (.12f + .88f * blades)));
            }
            burst.Apply(true, true); owned.Add(burst);
            for (int i = 0; i < 2; i++) { rays[i] = Star("Rays of the heart " + i, room, burst); rays[i].Paint.renderQueue = 3150; }
            foreach (string name in new[] { "Notch.0", "Notch.1", "Notch.2", "Notch.3", "Notch.heart", "Notch.board", "Heart.far.d0" }) Shown(Part(name), false);
        }
        void Hearting(double now, float t, float dt)
        {
            var h = jail["heart"] as JArray; int steps = h != null ? (int)h[0] : 0; bool open = h != null && (ulong)h[2] > now;
            float age = open ? (float)((now - (ulong)h[1]) / NativeCabaretClient.TickHz) : 99, beat = Heartbeat(steps >= 4 ? t * 1.5f : t); bool ripe = steps >= 4;
            hearts = steps;
            Shown(Part("Notch.board"), h != null); for (int i = 0; i < 4; i++) Shown(Part("Notch." + i), h != null && steps > i); Shown(Part("Notch.heart"), h != null && ripe);
            Beats("Notch.heart", .8f + .8f * beat);
            for (int d = 0; d < 3; d++) { string far = "Heart.far.d" + d; Shown(Part(far), h != null && deep[3] == d); Beats(far, .62f + .42f * beat + .3f * dark); }
            bool gate = h != null && deep[3] == 3; float swing = !open ? 0 : 87 * Overshoot(Mathf.Clamp01((age - .25f) / 1.5f)) * (1 - Mathf.SmoothStep(0, 1, (age - 6.9f) / 1.3f));
            var left = Part("Heart.door.L.d3"); var right = Part("Heart.door.R.d3");
            Shown(left, gate); Shown(right, gate); if (gate && left) { left.localRotation = Quaternion.Euler(0, -swing, 0); right.localRotation = Quaternion.Euler(0, swing, 0); }
            foreach (string name in new[] { "Heart.door.L.d3", "Heart.door.R.d3" }) Beats(name, ripe ? .95f + .45f * beat : 1 - .45f * wide);
            bool inside = gate; Shown(Part("Heart.cave.d3"), inside); Shown(Part("Heart.core.d3"), inside); Beats("Heart.cave.d3", .80f + .25f * beat + .45f * wide); Beats("Heart.core.d3", 1.05f + .55f * beat + 1.1f * wide);
            var core = Part("Heart.core.d3"); if (inside && core) { core.localRotation = Quaternion.Euler(0, t * 26, 0); core.localScale = Vector3.one * (1 + .07f * beat); }
            // While it stands open the wall round it steps back, and all the light there is comes out of the gate.
            float was = wide; wide = Mathf.Clamp01(swing / 60); if (wide != was) Dim();
            heartLight.intensity = Mathf.MoveTowards(heartLight.intensity, open ? 4.4f * wide * (.9f + .14f * beat) : ripe ? .3f + .45f * beat : 0, dt * 7);
            for (int i = 0; i < 2; i++)
            {
                var go = rays[i].Drawn.gameObject; if (go.activeSelf != wide > .02f) go.SetActive(wide > .02f); if (wide <= .02f) continue;
                var eye = Camera.main; go.transform.localPosition = new Vector3(0, 2.75f, 6.15f - .05f * i); if (eye) go.transform.rotation = eye.transform.rotation * Quaternion.Euler(0, 0, (i == 0 ? 7 : -5) * t + 40 * i);
                go.transform.localScale = Vector3.one * ((i == 0 ? 7.6f : 6.2f) * wide * (1 + .05f * beat)); rays[i].Paint.color = new Color(2.3f, 1.55f, .70f, (.78f + .20f * beat) * wide);
            }
            if (open && age > .6f && age < 6.5f) Golden(dt * 75);
            if (!tremble) return;
            tremble.volume = Mathf.MoveTowards(tremble.volume, ripe ? .8f : 0, dt * .8f);
            if (tremble.volume > .01f && !tremble.isPlaying) tremble.Play(); else if (tremble.volume <= .01f && tremble.isPlaying) tremble.Pause();
        }
        static float Overshoot(float k) { float q = k - 1; return 1 + 2.2f * q * q * q + 1.2f * q * q; }
        float golden;
        /// Slow golden dust through the whole mine.
        void Golden(float many)
        {
            for (golden += many; golden > 1; golden--)
                motes.Emit(new ParticleSystem.EmitParams { position = Middle + new Vector3(Random.Range(-6.5f, 5f), Random.Range(1.4f, 4.4f), Random.Range(-3.2f, 5.4f)), velocity = new Vector3(Random.Range(-.12f, .12f), Random.Range(-.42f, -.16f), Random.Range(-.25f, .02f)), startSize = Random.Range(.05f, .13f), startLifetime = Random.Range(3.5f, 7f), startColor = Color.Lerp(new Color(1, .78f, .30f), new Color(1, .96f, .80f), Random.Range(0, .8f)) }, 1);
        }
        void Ripens()
        {
            var at = new Vector3(0, 2.4f, 5.9f); Play("charged", at, 1, 1, true); foreach (var (after, step) in new[] { (0f, "step1"), (.15f, "step3"), (.3f, "step5"), (.45f, "step8") }) Soon(after, () => Play(step, at, .8f, 1, true));
            Shaken(new Vector3(0, 0, 4), 1); KickNear(at, 2, 12); for (int i = 2; i < 6; i++) Jar(i, Vector2.zero, .9f);
            for (int i = 0; i < 14; i++) Billow(new Vector3(Random.Range(-1.3f, 1.3f), Random.Range(1.4f, 4), 6), new Vector3(0, .1f, -.8f), .6f, .25f, 2, 1);
        }
        void HeartOpens(Vector3 at)
        {
            opensAt = Time.time; hushed = Time.time + 8.4f; lively = 0; var gate = new Vector3(0, 2.6f, 6);
            Play("heart", gate, 1, 1, true); Glow(at + Vector3.back * .4f, Gold, 3); RingOfDust(at, Vector3.back); Spark(at, Vector3.back, 60, 6, Gold, .024f);
            for (int i = 0; i < 8; i++) Jar(i, Vector2.zero, 1.1f);
            KickNear(gate, 3.2f, 16); Shaken(gate, 1); Sway(gate, .5f);
            Soon(.35f, () => { for (int i = 0; i < 34; i++) Billow(new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(1.3f, 4), 6.2f), new Vector3(Random.Range(-.6f, .6f), Random.Range(-.1f, .5f), Random.Range(-2.8f, -.7f)), Random.Range(.6f, 1.2f), Random.Range(.24f, .40f), Random.Range(1.8f, 3.2f), 1); });
            Soon(1.2f, () => { Spark(gate, Vector3.back + Vector3.up * .3f, 150, 6.5f, Gold, .026f); KickNear(gate, 2.4f, 16); });
            Soon(7.9f, () => { Play("slam", gate, .9f, .7f); KickNear(gate, 2.4f, 12); });
        }
    }
}
