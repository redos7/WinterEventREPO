using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // What comes out of a party popper, and out of a handful of confetti. The string is wound for a quarter of a second, it
    // cracks with a puff of smoke, and then: gold foil, streamers that unroll and hang on whatever they meet, paper
    // snowflakes, hearts, stars that glow in the dark, and once in a while a sweet on a parachute or a flight of paper butterflies.
    // Which it is comes from the pull's own number in the room, so everybody sees the same.
    //
    // All the paper of the estate is in eight meshes, one draw each (and one a lamp), lit by a shader of its own
    // (Authoring/PartyPaperShader). What lies still costs nothing until it goes. A full hall pulling at once shares the
    // same room: each popper then holds less, and the oldest paper on the floor goes first.
    internal sealed class PartyPoppers
    {
        internal enum Filling { Gold, Streamers, Flakes, Hearts, Stars, Sweet, Butterflies, Handful, Foil }
        const int Heaps = 8, Pieces = 460, Strips = 34, Points = 12, Voices = 10;
        const float Wind = .27f, Seg = .16f;
        enum Is : byte { Gone, Air, Lies, Worn }
        const int Leaf = 0, Flake = 1, Heart = 2, Star = 3, Dot = 4, Wing = 5, Band = 6, Gore = 7;
        static readonly Color32 Gold = new(255, 190, 74, 255), Pale = new(255, 232, 178, 255), Cherry = new(206, 38, 66, 255), Ivory = new(250, 240, 220, 255), Ice = new(168, 218, 242, 255),
            Snow = new(238, 248, 255, 255), Rose = new(255, 122, 152, 255), Mint = new(120, 226, 190, 255), Glow = new(196, 255, 168, 255), Violet = new(158, 120, 232, 255), Silver = new(214, 222, 232, 255), Fir = new(34, 132, 84, 255);

        struct Piece
        {
            internal Vector3 P, V, N, T, SpinOn; internal float Spin, Size, Tall, Born, Until, Ground, Foil, Light, Seed, Swing;
            internal Color32 C; internal byte Tile; internal Is State; internal bool Asked, Flies, Inked; internal NativeGuestView On; internal Vector3 Off, Lean; internal int Settle;
        }
        sealed class Strip
        {
            internal readonly Vector3[] P = new Vector3[Points], Was = new Vector3[Points];
            internal Is State; internal float Born, Until, Width, Seed, Ground, Foil, Light; internal Color32 C; internal int Pin = -1, Still, Out; internal Vector3 Hook, Mouth; internal NativeGuestView On; internal bool Drawn, Inked;
        }
        sealed class Heap
        {
            internal readonly Piece[] Paper = new Piece[Pieces]; internal readonly Strip[] Strip = new Strip[Strips];
            internal Vector3[] At = new Vector3[Pieces * 4 + Strips * Points * 2], Normal = new Vector3[Pieces * 4 + Strips * Points * 2];
            internal Color32[] C = new Color32[Pieces * 4 + Strips * Points * 2]; internal Vector2[] Uv = new Vector2[Pieces * 4 + Strips * Points * 2], Look = new Vector2[Pieces * 4 + Strips * Points * 2];
            internal Mesh Mesh; internal MeshRenderer Draw; internal Vector3 Middle; internal int Alive, Next; internal bool Fresh, Moved, Ink; internal float BoundsAt; internal readonly List<(NativeGuestView guest, Vector3 top)> Heads = new();
        }
        sealed class Pull
        {
            internal ulong Id; internal Filling What; internal Vector3 At; internal Quaternion Turn; internal int Actor; internal float Start; internal bool Cracked, Sound;
            internal GameObject Model; internal Transform Cord; internal Func<(bool, Vector3, Quaternion)> Hand;
        }
        readonly Heap[] heaps = new Heap[Heaps];
        readonly List<Pull> pulls = new();
        readonly Stack<GameObject> spare = new();
        readonly Transform owner; readonly List<Object> assets; readonly FestiveItemArt art; readonly FestiveEffects effects;
        readonly Material paper, cordPaint; readonly AudioSource[] voices = new AudioSource[Voices]; int voice; readonly AudioClip crack, wind, rustle;
        ParticleSystem smoke;
        readonly System.Random dice = new(7);
        readonly RaycastHit[] hits = new RaycastHit[12];
        int raysLeft; float lastStep = 1 / 60f; // (a streamer keeps where it was a step ago, so it must know how long that was)
        internal int Alive { get; private set; }
        internal float Cost { get; private set; }
        internal Action<Vector3, ulong> Cracked;

        internal PartyPoppers(Transform parent, List<Object> keep, FestiveItemArt models, FestiveEffects fx, AudioClip crackClip, AudioClip windClip, AudioClip rustleClip)
        {
            owner = parent; assets = keep; art = models; effects = fx; crack = crackClip; wind = windClip; rustle = rustleClip;
            FestiveShaders.Late("CabaretShaders.partyPaper");
            var shader = FestiveShaders.Find("StarlightCabaret/PartyPaper", Shader.Find("Sprites/Default"));
            var sheet = Sheet(); assets.Add(sheet);
            paper = new Material(shader) { name = "Party paper", mainTexture = sheet }; assets.Add(paper);
            cordPaint = new Material(Shader.Find("Standard")) { name = "Popper string", color = new Color(.92f, .86f, .72f) }; assets.Add(cordPaint);
        }

        /// What this pull holds: the same for everybody in the room, another every evening.
        internal static Filling Which(ulong id)
        {
            ulong h = id * 0x9E3779B97F4A7C15UL ^ (NativeCabaretClient.Epoch * 0xC2B2AE3D27D4EB4FUL); h ^= h >> 29; h *= 0xBF58476D1CE4E5B9UL; h ^= h >> 32;
            int roll = (int)(h % 100);
            return roll < 22 ? Filling.Gold : roll < 45 ? Filling.Streamers : roll < 61 ? Filling.Flakes : roll < 77 ? Filling.Hearts : roll < 92 ? Filling.Stars : roll < 96 ? Filling.Sweet : Filling.Butterflies;
        }

        internal void Go(ulong id, int actor, Vector3 at, Quaternion turn, bool handful, bool sound, Func<(bool, Vector3, Quaternion)> hand)
        {
            if (handful) { Burst(id, Filling.Handful, at, turn, actor); if (sound) Say(rustle, at, .30f, id); return; }
            var p = new Pull { Id = id, What = Which(id), At = at, Turn = turn, Actor = actor, Start = Time.time, Sound = sound, Hand = hand };
            if (pulls.Count < 40)
            {
                p.Model = spare.Count > 0 ? spare.Pop() : New(); p.Cord = p.Model.transform.Find("String"); p.Model.SetActive(true); p.Model.transform.localScale = Vector3.one;
            }
            pulls.Add(p); Hold(p, 0);
            if (sound) Say(wind, at, .22f, id);
        }
        /// A small handful of gold foil out of an opened present (GreatTreePresents.cs).
        internal void Foil(ulong id, Vector3 at) => Burst(id, Filling.Foil, at, Quaternion.identity, 0);
        GameObject New()
        {
            var model = art.Model(0, owner);
            var cord = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(cord.GetComponent<Collider>()); cord.name = "String"; cord.transform.SetParent(model.transform, false);
            var r = cord.GetComponent<MeshRenderer>(); r.sharedMaterial = cordPaint; r.shadowCastingMode = ShadowCastingMode.Off;
            return model;
        }
        void Hold(Pull p, float age)
        {
            if (p.Hand != null) { var (here, at, turn) = p.Hand(); if (here) { p.At = at; p.Turn = turn; } }
            if (!p.Model) return;
            float k = Mathf.Clamp01(age / Wind), after = age - Wind;
            // Wound: it is drawn back a little, trembling, the string longer and longer; then it kicks and is empty.
            float kick = after > 0 ? Mathf.Exp(-9 * after) : 0, shake = after > 0 ? 0 : .0035f * k;
            var tilt = Quaternion.Euler(Mathf.Sin(age * 92) * 60 * shake * 10, 0, Mathf.Cos(age * 77) * 60 * shake * 10 - 16 * kick);
            var t = p.Model.transform; t.SetPositionAndRotation(p.At + p.Turn * (Vector3.down * (.028f * k * (after > 0 ? 0 : 1) + .055f * kick)), p.Turn * tilt);
            t.localScale = Vector3.one * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.9f, 1.25f, after)));
            if (!p.Cord) return;
            float length = after > 0 ? .05f + .02f * Mathf.Sin(after * 30) * kick : Mathf.Lerp(.02f, .15f, k * k);
            var low = p.Model.GetComponent<MeshFilter>().sharedMesh.bounds.min.y;
            p.Cord.localScale = new Vector3(.0022f, length, .0022f); p.Cord.localPosition = new Vector3(0, low - length * .5f + .004f, 0);
        }

        float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
        Vector3 Ball() { for (; ; ) { var v = new Vector3(R(-1, 1), R(-1, 1), R(-1, 1)); if (v.sqrMagnitude < 1 && v.sqrMagnitude > .01f) return v; } }

        Heap Near(Vector3 at)
        {
            Heap best = null; float least = float.MaxValue;
            for (int i = 0; i < Heaps; i++)
            {
                var h = heaps[i] ??= Make(i);
                float far = h.Alive == 0 ? 6 : (h.Middle - at).magnitude; far += 9f * h.Alive / Pieces;
                if (far < least) { least = far; best = h; }
            }
            if (best.Alive == 0) best.Middle = at;
            return best;
        }
        Heap Make(int i)
        {
            var h = new Heap(); for (int k = 0; k < Strips; k++) h.Strip[k] = new Strip();
            var mesh = h.Mesh = new Mesh { name = "Party paper " + i, indexFormat = IndexFormat.UInt16 }; assets.Add(mesh); mesh.MarkDynamic();
            var t = new int[Pieces * 6 + Strips * (Points - 1) * 6]; int n = 0;
            for (int k = 0; k < Pieces; k++) { int v = 4 * k; t[n++] = v; t[n++] = v + 1; t[n++] = v + 2; t[n++] = v; t[n++] = v + 2; t[n++] = v + 3; }
            for (int k = 0; k < Strips; k++) for (int j = 0; j < Points - 1; j++) { int v = Pieces * 4 + (k * Points + j) * 2; t[n++] = v; t[n++] = v + 1; t[n++] = v + 3; t[n++] = v; t[n++] = v + 3; t[n++] = v + 2; }
            mesh.vertices = h.At; mesh.normals = h.Normal; mesh.colors32 = h.C; mesh.uv = h.Uv; mesh.uv2 = h.Look; mesh.triangles = t;
            var go = new GameObject("Party paper"); go.transform.SetParent(owner, false); go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.AddComponent<MeshFilter>().sharedMesh = mesh; h.Draw = go.AddComponent<MeshRenderer>(); h.Draw.sharedMaterial = paper;
            h.Draw.shadowCastingMode = ShadowCastingMode.Off; h.Draw.receiveShadows = false; h.Draw.reflectionProbeUsage = ReflectionProbeUsage.Off; h.Draw.enabled = false;
            return h;
        }

        // ---- the crack
        void Burst(ulong id, Filling what, Vector3 at, Quaternion turn, int actor)
        {
            var h = Near(at); var up = turn * Vector3.up; float now = Time.time;
            var side = Vector3.Cross(up, Mathf.Abs(up.y) > .9f ? Vector3.right : Vector3.up).normalized; var ahead = Vector3.Cross(side, up);
            // Nothing goes through a wall: how far it is that way, and the floor under it all.
            float room = Look(at, up, 7, out var wall, out _) ? Mathf.Max(.1f, (wall - at).magnitude - .06f) : 7;
            float ground = Look(at + Vector3.up * .1f, Vector3.down, 9, out var floor, out _) ? floor.y : at.y - 1.4f;
            // Many at once: less in each.
            float full = Mathf.Lerp(1, .34f, Mathf.InverseLerp(250, 2600, Alive));
            Vector3 Way(float wide, float slow, float fast) { float a = R(0, 6.283f), w = Mathf.Sqrt(R(0, 1)) * wide; return (up + (side * Mathf.Cos(a) + ahead * Mathf.Sin(a)) * w).normalized * R(slow, fast); }
            void Sheets(int n, float wide, float slow, float fast, float size, float tall, byte tile, float foil, float light, float life, params Color32[] inks)
            {
                n = Mathf.Max(4, Mathf.RoundToInt(n * full));
                for (int i = 0; i < n; i++)
                {
                    ref var p = ref Slot(h); float k = R(.72f, 1.25f);
                    p = new Piece { P = at + Ball() * .02f, V = Way(wide, slow, fast), N = Ball().normalized, SpinOn = Ball().normalized, Spin = R(4, 15) * (R(0, 1) < .5f ? -1 : 1), Size = size * k, Tall = size * tall * k,
                        Born = now, Until = now + life * R(.7f, 1.3f), Ground = ground, Foil = foil, Light = light, Seed = R(0, 100), Swing = R(.2f, .5f), C = inks[dice.Next(inks.Length)], Tile = tile, State = Is.Air };
                    p.T = Vector3.Cross(p.N, Mathf.Abs(p.N.y) > .9f ? Vector3.right : Vector3.up).normalized;
                    if (p.V.magnitude > room * 3) p.V *= room * 3 / p.V.magnitude;
                    h.Alive++; Alive++;
                }
            }
            void Ribbons(int n, float foil, params Color32[] inks)
            {
                n = Mathf.Max(1, Mathf.RoundToInt(n * full));
                for (int i = 0; i < n; i++)
                {
                    Strip s = null; foreach (var q in h.Strip) if (q.State == Is.Gone) { s = q; break; }
                    if (s == null) { foreach (var q in h.Strip) if (s == null || q.Born < s.Born) s = q; }
                    var v = Way(.62f, 5.2f, 8.4f) * Mathf.Min(1, room / 2.2f);
                    s.State = Is.Air; s.Inked = false; s.Born = now; s.Until = now + R(17, 28); s.Width = R(.011f, .017f); s.Seed = R(0, 100); s.Ground = ground; s.Foil = foil; s.Light = 0; s.C = inks[i % inks.Length]; s.Pin = -1; s.On = null; s.Still = 0; s.Out = 1; s.Mouth = at;
                    for (int k = 0; k < Points; k++) { s.P[k] = at; s.Was[k] = at - v * lastStep; }
                    h.Moved = true;
                }
            }
            switch (what)
            {
                case Filling.Gold: Sheets(112, .60f, 3.4f, 9.6f, .019f, .55f, Leaf, 1, .16f, 26, Gold, Gold, Pale); Sheets(46, .8f, 2.6f, 8, .011f, 1, Dot, 1, .20f, 26, Gold, Pale); Ribbons(3, 1, Gold, Pale); break;
                case Filling.Streamers: Ribbons(14, .15f, Cherry, Ivory, Gold, Fir, Ice, Violet); Sheets(46, .65f, 3.2f, 8.5f, .017f, .6f, Leaf, .15f, .04f, 20, Cherry, Ivory, Gold, Fir); break;
                case Filling.Flakes: Sheets(92, .8f, 2.8f, 8.2f, .029f, 1, Flake, .25f, .06f, 30, Snow, Ice, Snow); Sheets(38, .7f, 3, 8, .010f, 1, Dot, .9f, .12f, 24, Silver, Ice); break;
                case Filling.Hearts: Sheets(98, .65f, 3.2f, 9, .024f, 1, Heart, .22f, .07f, 28, Cherry, Rose, Cherry, Ivory); Sheets(26, .7f, 3, 8, .011f, 1, Dot, 1, .16f, 24, Gold); Ribbons(3, .1f, Rose, Cherry); break;
                case Filling.Stars: Sheets(90, .7f, 3, 8.8f, .021f, 1, Star, .05f, .95f, 38, Glow, Glow, Mint, Pale); Sheets(24, .7f, 3, 8, .011f, .6f, Leaf, .6f, .1f, 22, Violet, Silver); break;
                case Filling.Sweet: Sheets(56, .6f, 3.2f, 8.5f, .017f, .6f, Leaf, .7f, .1f, 24, Gold, Cherry, Ivory); Parachute(h, at, up, Mathf.Min(room, 2.4f), ground, now); break;
                case Filling.Butterflies:
                    Sheets(34, .65f, 3, 8, .013f, .7f, Leaf, .8f, .12f, 22, Gold, Violet);
                    for (int i = 0; i < Mathf.Max(6, 15 * full); i++) Butterfly(h, at, Way(.9f, 1.6f, 3.4f), ground, now, new[] { Violet, Rose, Ice, Gold, Mint }[i % 5]);
                    break;
                case Filling.Foil: Sheets(30, .85f, .9f, 2.5f, .013f, .55f, Leaf, 1, .16f, 8, Gold, Gold, Pale); Sheets(16, .9f, .8f, 2.2f, .008f, 1, Dot, 1, .20f, 7, Gold, Pale); break;
                case Filling.Handful: Sheets(58, .95f, 1.6f, 4.2f, .026f, 1, Flake, .2f, .06f, 28, Snow, Ice, Snow); Sheets(36, 1, 1.5f, 4.2f, .010f, 1, Dot, 1, .14f, 24, Silver, Ice, Pale); Sheets(16, .9f, 1.5f, 3.8f, .015f, .6f, Leaf, .9f, .1f, 24, Silver, Pale); break;
            }
            // Smoke, a small one, with the wind of the crack in it.
            if (what < Filling.Handful)
            {
                if (!smoke) { smoke = FestiveEffects.Layer(owner, "Popper smoke", 160); effects.PrepareSmoke(smoke); }
                effects.PopperPuff(smoke, at, up, room);
            }
            // Neighbours start a little, and some of it stays on them.
            var guests = NativeCabaretClient.Guests; if (guests == null) return;
            foreach (var pair in guests)
            {
                var g = pair.Value; if (!g || !g.Valid || !g.gameObject.activeInHierarchy) continue;
                var d = g.Head - at; float far = d.magnitude;
                if (what < Filling.Handful && far < 4.2f && pair.Key != actor) g.Blink(.16f + .05f * (float)dice.NextDouble());
                else if (what < Filling.Handful && pair.Key == actor) g.Blink(.12f);
            }
            h.BoundsAt = 0; h.Draw.enabled = true;
        }
        ref Piece Slot(Heap h)
        {
            // A free one; or else the one that has lain longest.
            int old = -1; float born = float.MaxValue;
            for (int i = 0; i < Pieces; i++)
            {
                int k = (h.Next + i) % Pieces; ref var p = ref h.Paper[k];
                if (p.State == Is.Gone) { h.Next = k + 1; return ref p; }
                float b = p.State == Is.Lies ? p.Born - 100 : p.Born; if (b < born && !p.Flies) { born = b; old = k; }
            }
            h.Alive--; Alive--; h.Paper[Mathf.Max(old, 0)] = default; return ref h.Paper[Mathf.Max(old, 0)];
        }
        // A sweet under a canopy of eight gores: fourteen pieces that keep their places round the sweet: gores, the sweet in its paper, four strings.
        void Parachute(Heap h, Vector3 at, Vector3 up, float room, float ground, float now)
        {
            float seed = R(0, 100); var top = at + up * room * .92f; if (top.y < at.y + .4f) top.y = at.y + .4f;
            for (int i = 0; i < 14; i++)
            {
                ref var p = ref Slot(h);
                p = new Piece { P = at, Off = at, Born = now, Until = now + 34, Ground = ground, Seed = seed, State = Is.Air, Flies = true, Settle = i, Asked = true, Swing = i, SpinOn = top, Foil = i < 8 ? .15f : .8f,
                    C = i < 8 ? i % 2 == 0 ? Cherry : Ivory : i < 10 ? Gold : Ivory, Tile = i < 8 ? (byte)Gore : i == 8 ? (byte)Dot : (byte)Leaf, Size = i < 8 ? .080f : i == 8 ? .024f : i == 9 ? .044f : .0013f, Tall = i < 8 ? .105f : i == 8 ? .024f : .014f, N = Vector3.up, T = Vector3.right };
                h.Alive++; Alive++;
            }
        }
        void Butterfly(Heap h, Vector3 at, Vector3 way, float ground, float now, Color32 c)
        {
            float seed = R(0, 100), stay = R(6, 10); var home = at + new Vector3(way.x * .45f, way.y * .16f, way.z * .45f) + Vector3.up * R(-.1f, .55f);
            for (int i = 0; i < 2; i++)
            {
                ref var p = ref Slot(h);
                p = new Piece { P = at, Off = at, Born = now, Until = now + stay + 22, Ground = ground, Seed = seed, State = Is.Air, Flies = true, Settle = 20 + i, Swing = stay, SpinOn = home, Foil = .3f, Light = .45f, C = c, Tile = Wing, Size = .046f, Tall = .060f, N = Vector3.up, T = Vector3.right };
                h.Alive++; Alive++;
            }
        }

        // ---- the way down
        bool Look(Vector3 from, Vector3 way, float far, out Vector3 at, out Vector3 normal)
        {
            at = from + way * far; normal = Vector3.up; float least = far; bool any = false;
            int n = Physics.RaycastNonAlloc(from, way, hits, far, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider; if (hits[i].distance >= least || hits[i].rigidbody || hits[i].distance <= 0 || c is CharacterController || c.GetComponentInParent<NativeGuestView>()) continue;
                least = hits[i].distance; at = hits[i].point; normal = hits[i].normal; any = true;
            }
            return any;
        }
        // What somebody wears of it, and where the top of their head or hat is: asked for once a frame, however much lies there.
        sealed class Wearer { internal Vector3 Top; internal int Frame = -1, Papers, Strips; }
        readonly Dictionary<NativeGuestView, Wearer> wearers = new();
        Wearer Of(NativeGuestView g)
        {
            if (!wearers.TryGetValue(g, out var w)) wearers[g] = w = new Wearer();
            if (w.Frame != Time.frameCount) { w.Frame = Time.frameCount; w.Top = Top(g); }
            return w;
        }
        void Heads()
        {
            foreach (var h in heaps) h?.Heads.Clear();
            var guests = NativeCabaretClient.Guests; if (guests == null) return;
            foreach (var g in guests.Values)
            {
                if (!g || !g.Valid || !g.gameObject.activeInHierarchy) continue;
                var head = g.Head; bool asked = false; Vector3 top = default;
                foreach (var h in heaps)
                {
                    if (h == null || h.Alive == 0 || h.Heads.Count >= 14 || (h.Middle - head).sqrMagnitude > 12) continue;
                    if (!asked) { asked = true; top = Of(g).Top; }
                    h.Heads.Add((g, top));
                }
            }
        }
        static Vector3 Top(NativeGuestView g)
        {
            var at = g.Head + g.transform.up * .15f; float y = at.y;
            foreach (var hat in g.Headwear) if (hat && hat.enabled) { var b = hat.bounds; if (b.size.y < .7f) y = Mathf.Max(y, Mathf.Lerp(b.min.y, b.max.y, .72f)); }
            at.y = y; return at;
        }

        const MeshUpdateFlags Quietly = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
        readonly System.Diagnostics.Stopwatch watch = new();
        internal void Tick()
        {
            float now = Time.time, dt = Mathf.Clamp(Time.deltaTime, .002f, .05f);
            for (int i = pulls.Count - 1; i >= 0; i--)
            {
                var p = pulls[i]; float age = now - p.Start; Hold(p, age);
                if (!p.Cracked && age >= Wind)
                {
                    p.Cracked = true; var mouth = p.At + p.Turn * Vector3.up * .140f;
                    Burst(p.Id, p.What, mouth, p.Turn, p.Actor); if (p.Sound) { Say(crack, mouth, .46f, p.Id); Cracked?.Invoke(mouth, p.Id); }
                }
                if (age < Wind + 1.3f) continue;
                if (p.Model) { p.Model.SetActive(false); spare.Push(p.Model); }
                pulls.RemoveAt(i);
            }
            if (Alive == 0 && !AnyStrip()) { Cost = 0; lastStep = dt; return; }
            watch.Restart(); raysLeft = 26; if (Time.frameCount % 3 == 0) Heads();
            if (Time.frameCount % 45 == 0) Count();
            var eye = Camera.main ? Camera.main.transform.position : Vector3.zero;
            foreach (var h in heaps)
            {
                if (h == null || !h.Draw.enabled) continue;
                h.Moved = h.Fresh; h.Fresh = false; int alive = 0;
                // Very much paper at once: each piece every other frame, a step twice as long.
                bool many = Alive > 900; int odd = Time.frameCount & 1; float step = many ? dt * 2 : dt;
                for (int k = 0; k < Pieces; k++) { ref var p = ref h.Paper[k]; if (p.State == Is.Gone) continue; if (!many || (k & 1) == odd) Move(h, ref p, k, now, step, eye); if (p.State != Is.Gone) alive++; }
                Alive += alive - h.Alive; h.Alive = alive;
                bool strips = false;
                for (int k = 0; k < Strips; k++) { var s = h.Strip[k]; if (s.State == Is.Gone && !s.Drawn) continue; strips = true; if (!many || (k & 1) == odd) Move(h, s, k, now, step, many ? lastStep * 2 : lastStep); }
                if (h.Moved) { h.Mesh.SetVertices(h.At, 0, h.At.Length, Quietly); h.Mesh.SetNormals(h.Normal, 0, h.Normal.Length, Quietly); }
                if (h.Ink) { h.Ink = false; h.Mesh.SetColors(h.C, 0, h.C.Length, Quietly); h.Mesh.SetUVs(0, h.Uv, 0, h.Uv.Length, Quietly); h.Mesh.SetUVs(1, h.Look, 0, h.Look.Length, Quietly); }
                if (now > h.BoundsAt) Bound(h, now);
                if (alive == 0 && !strips) h.Draw.enabled = false;
            }
            lastStep = Mathf.Max(dt, .002f);
            Cost = Mathf.Lerp(Cost, (float)watch.Elapsed.TotalMilliseconds, .1f);
        }
        void Count()
        {
            gone.Clear(); foreach (var pair in wearers) { pair.Value.Papers = pair.Value.Strips = 0; if (!pair.Key) gone.Add(pair.Key); }
            foreach (var g in gone) wearers.Remove(g);
            foreach (var h in heaps)
            {
                if (h == null || !h.Draw.enabled) continue;
                for (int k = 0; k < Pieces; k++) if (h.Paper[k].State == Is.Worn && h.Paper[k].On) Of(h.Paper[k].On).Papers++;
                foreach (var s in h.Strip) if (s.State != Is.Gone && s.On) Of(s.On).Strips++;
            }
        }
        readonly List<NativeGuestView> gone = new();
        bool AnyStrip() { foreach (var h in heaps) if (h != null && h.Draw.enabled) return true; return false; }
        void Bound(Heap h, float now)
        {
            h.BoundsAt = now + .2f; bool any = false; var b = new Bounds(); 
            for (int k = 0; k < Pieces; k++) if (h.Paper[k].State != Is.Gone) { if (any) b.Encapsulate(h.Paper[k].P); else { b = new Bounds(h.Paper[k].P, Vector3.zero); any = true; } }
            foreach (var s in h.Strip) if (s.State != Is.Gone) for (int i = 0; i < Points; i += 3) { if (any) b.Encapsulate(s.P[i]); else { b = new Bounds(s.P[i], Vector3.zero); any = true; } }
            if (!any) return; b.Expand(1.6f); h.Mesh.bounds = b; h.Middle = b.center;
        }

        void Move(Heap h, ref Piece p, int k, float now, float dt, Vector3 eye)
        {
            float age = now - p.Born;
            if (now >= p.Until) { p.State = Is.Gone; Clear(h, k); return; }
            if (p.State == Is.Air && p.Flies) { Fly(h, ref p, k, age, now, dt); return; }
            if (p.State == Is.Air)
            {
                // Shot out hard, stopped by the air within a metre or two, then it flutters: paper falls slower than it flew.
                float drag = Mathf.Lerp(1.55f, 8.5f, Mathf.Clamp01(age / .55f));
                p.V += (Vector3.down * (p.Foil > .5f ? 8.4f : 6.6f) - p.V * drag) * dt;
                float sway = Mathf.Clamp01((age - .35f) * 2);
                p.P += p.V * dt + new Vector3(Mathf.Sin(age * 3.1f + p.Seed), 0, Mathf.Cos(age * 2.7f + p.Seed * 1.7f)) * (p.Swing * sway * dt);
                Turn(ref p, p.Spin * dt * Mathf.Lerp(1.6f, .55f, sway));
                if (!p.Asked && p.V.y < 0 && raysLeft > 0) { p.Asked = true; raysLeft--; if (Look(p.P + Vector3.up * .05f, Vector3.down, 7, out var at, out var n) && n.y > .35f) { p.Ground = at.y; p.Lean = n; } }
                if (p.V.y < 0) foreach (var (g, top) in h.Heads)
                {
                    var d = p.P - top; if (d.x * d.x + d.z * d.z > .020f || Mathf.Abs(d.y) > .06f) continue;
                    var wearer = Of(g); if (wearer.Papers >= 5) continue; wearer.Papers++;
                    p.State = Is.Worn; p.On = g; p.Off = Quaternion.Inverse(g.transform.rotation) * d; p.Until = Mathf.Min(p.Until, now + R(9, 16)); p.Lean = Vector3.up; Flat(ref p); break;
                }
                if (p.P.y <= p.Ground + .006f) { p.P.y = p.Ground + .004f + .006f * Mathf.Repeat(p.Seed, 1); if (p.Lean == default) p.Lean = Vector3.up; Flat(ref p); p.State = Is.Lies; }
            }
            else if (p.State == Is.Worn)
            {
                if (!p.On || !p.On.gameObject.activeInHierarchy || p.On.Gathered) { p.State = Is.Air; p.V = Vector3.up * .3f; p.On = null; p.Asked = false; return; }
                p.P = Of(p.On).Top + p.On.transform.rotation * p.Off;
            }
            else if (p.Until - now > 1.6f) { if (p.Settle == 1) return; p.Settle = 1; }
            float left = Mathf.Clamp01((p.Until - now) / 1.6f);
            // Not in one's own eyes.
            if (p.State == Is.Air && (p.P - eye).sqrMagnitude < .10f) left = 0;
            Quad(h, k, p.P, p.T, Vector3.Cross(p.N, p.T), p.N, p.Size * left, p.Tall * left, ref p);
        }
        // Round its own axis by a small angle, without the engine being asked for a quaternion each time.
        static void Turn(ref Piece p, float angle)
        {
            var a = p.SpinOn; float s = Mathf.Sin(angle), c = Mathf.Cos(angle), l = 1 - c;
            var n = p.N; float d = (a.x * n.x + a.y * n.y + a.z * n.z) * l;
            p.N = new Vector3(n.x * c + (a.y * n.z - a.z * n.y) * s + a.x * d, n.y * c + (a.z * n.x - a.x * n.z) * s + a.y * d, n.z * c + (a.x * n.y - a.y * n.x) * s + a.z * d);
            var t = p.T; d = (a.x * t.x + a.y * t.y + a.z * t.z) * l;
            p.T = new Vector3(t.x * c + (a.y * t.z - a.z * t.y) * s + a.x * d, t.y * c + (a.z * t.x - a.x * t.z) * s + a.y * d, t.z * c + (a.x * t.y - a.y * t.x) * s + a.z * d);
        }
        void Flat(ref Piece p)
        {
            float a = p.Seed * 7; var lean = (p.Lean + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * .16f).normalized;
            p.N = lean; p.T = Vector3.Cross(lean, new Vector3(Mathf.Cos(a * 1.3f), 0, Mathf.Sin(a * 1.3f))).normalized; if (p.T.sqrMagnitude < .1f) p.T = Vector3.right; p.V = default;
        }

        void Fly(Heap h, ref Piece p, int k, float age, float now, float dt)
        {
            if (p.Settle < 20)
            {
                // The parachute: up with the crack, open at the top, down at a hand's breadth a second and swinging.
                var top = p.SpinOn; float open = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.35f, .8f, age)), fall = Mathf.Max(0, age - .55f) * .34f, floor = p.Ground + .02f;
                var origin = Vector3.Lerp(p.Off, top, 1 - Mathf.Exp(-5 * age)); origin.y -= fall; float swing = Mathf.Sin(age * 1.9f + p.Seed) * .30f * open; origin += new Vector3(Mathf.Sin(age * .5f + p.Seed), 0, Mathf.Cos(age * .43f + p.Seed)) * (.22f * open * Mathf.Min(1, age * .3f));
                bool down = origin.y - .02f <= floor; if (down) { origin.y = floor + .02f; swing = 0; }
                float sink = down ? Mathf.Clamp01((floor + .36f - (top.y - fall)) / .34f) : 0; // the canopy comes down over it
                var hang = Quaternion.Euler(swing * 40, p.Seed * 30, swing * 26); float left = Mathf.Clamp01((p.Until - now) / 1.6f);
                if (p.Settle >= 10)
                {
                    float b = (p.Settle - 10) * Mathf.PI / 2 + p.Seed; var rim = origin + hang * (Vector3.up * Mathf.Lerp(.30f - .12f, .02f, sink) + new Vector3(Mathf.Sin(b), 0, Mathf.Cos(b)) * (.17f * open)); var cord = origin - rim; float l = cord.magnitude; cord /= Mathf.Max(l, .001f);
                    p.P = rim + cord * (l * .5f); Quad(h, k, p.P, Vector3.Cross(cord, Mathf.Abs(cord.y) > .95f ? Vector3.right : Vector3.up).normalized, cord, hang * Vector3.forward, p.Size * left, l * .5f * left, ref p); return;
                }
                if (p.Settle >= 8) { p.P = origin; Quad(h, k, origin, hang * Vector3.right, hang * Vector3.up, hang * Vector3.forward, p.Size * left, p.Tall * left, ref p); return; }
                float a = p.Settle * Mathf.PI / 4 + p.Seed; var crown = origin + hang * Vector3.up * Mathf.Lerp(.30f, .035f, sink); var out_ = hang * new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                var above = hang * Vector3.up; var slope = (out_ * Mathf.Lerp(.25f, 1, open) - above * Mathf.Lerp(1, Mathf.Lerp(.55f, .05f, sink), open)).normalized; var across = Vector3.Cross(above, out_).normalized;
                p.P = crown + slope * p.Tall; Quad(h, k, p.P, across, -slope, Vector3.Cross(slope, across).normalized, p.Size * left * Mathf.Lerp(.35f, 1, open), p.Tall * left, ref p);
                return;
            }
            // A butterfly: two wings on one body, going round where the crack threw it, then down to rest with its wings slowly closing and opening.
            float stay = p.Swing, rest = Mathf.Clamp01((age - stay) / 1.4f), s = p.Seed, base_ = p.Ground; Vector3 homeAt = p.SpinOn, threw = p.Off;
            Vector3 Path(float t)
            {
                float go = 1 - Mathf.Exp(-2.2f * t); var home = homeAt;
                var q = Vector3.Lerp(threw, home, go) + new Vector3(Mathf.Sin(t * 1.3f + s) + .5f * Mathf.Sin(t * 2.9f + s * 2), .35f * Mathf.Sin(t * 2.1f + s * 3), Mathf.Cos(t * 1.1f + s) + .5f * Mathf.Cos(t * 2.3f + s)) * (.55f * go);
                q.y = Mathf.Max(q.y, base_ + .25f); return q;
            }
            var here = Path(Mathf.Min(age, stay)); var then = Path(Mathf.Min(age, stay) + .06f); var goes = then - here; goes.y *= .4f; if (goes.sqrMagnitude < 1e-6f) goes = Vector3.forward; goes.Normalize();
            if (!p.Asked && age > stay - .6f) { p.Asked = true; if (Look(Path(stay) + Vector3.up * .05f, Vector3.down, 7, out var at, out _)) p.Ground = at.y; }
            here.y = Mathf.Lerp(here.y, p.Ground + .014f, rest * rest * (3 - 2 * rest)); p.P = here;
            float beat = Mathf.Lerp(20, 1.6f, rest), flap = Mathf.Lerp(.15f + 1.0f * Mathf.Sin(age * beat + s), .75f + .5f * Mathf.Sin(age * 1.6f + s), rest), hand = p.Settle == 20 ? 1 : -1;
            var right = Vector3.Cross(Vector3.up, goes).normalized; var wing = right * (hand * Mathf.Cos(flap)) + Vector3.up * Mathf.Sin(flap); float gone = Mathf.Clamp01((p.Until - now) / 1.4f);
            Quad(h, k, here + wing * (p.Size * gone), wing, goes, Vector3.Cross(goes, wing).normalized, p.Size * gone, p.Tall * gone, ref p);
        }

        void Move(Heap h, Strip s, int slot, float now, float dt, float before)
        {
            int first = Pieces * 4 + slot * Points * 2;
            if (s.State == Is.Gone || now >= s.Until) { s.State = Is.Gone; s.Drawn = false; for (int i = 0; i < Points * 2; i++) h.At[first + i] = default; h.Moved = true; return; }
            float age = now - s.Born; bool sleeps = s.Still > 25 && s.On == null;
            if (sleeps && s.Until - now > 2) return;
            if (!sleeps)
            {
                // It unrolls out of the popper: a length more every few hundredths of a second.
                while (s.Out < Points && age > s.Out * .028f) s.Out++;
                float drag = Mathf.Exp(-(age < .5f ? 1.1f : 3.2f) * dt), most = 0;
                if (s.On && (!s.On.gameObject.activeInHierarchy || s.On.Gathered)) { s.On = null; s.Pin = -1; }
                for (int i = 0; i < Points; i++)
                {
                    if (i >= s.Out) { s.P[i] = s.Was[i] = s.Mouth; continue; }
                    var p = s.P[i]; var v = (p - s.Was[i]) * (drag * dt / before); s.Was[i] = p;
                    float air = Mathf.Clamp01(age * 2) * .0010f; v += Vector3.down * ((age < .4f ? 3.5f : 5.2f) * dt * dt) + new Vector3(Mathf.Sin(now * 2.3f + i * .8f + s.Seed), 0, Mathf.Cos(now * 1.9f + i * .9f + s.Seed)) * (air * Mathf.Min(1, 20 * dt) * (p.y > s.Ground + .05f ? .35f : 0));
                    if (v.sqrMagnitude > 121 * dt * dt) v = v.normalized * (11 * dt);
                    s.P[i] = p + v;
                }
                if (s.Pin < 0 && s.On == null)
                {
                    // Its end catches on what it meets; a strip that comes down over somebody stays on them.
                    var step = s.P[0] - s.Was[0];
                    if (step.sqrMagnitude > .0004f && Look(s.Was[0], step.normalized, step.magnitude + .03f, out var at, out var n)) { if (n.y < .55f) { s.Pin = 0; s.Hook = at + n * .012f; } else s.Ground = at.y; }
                    if (age > .35f) foreach (var (g, top) in h.Heads)
                    {
                        for (int i = 1; i < Points - 1 && s.On == null; i += 2) if ((s.P[i] - top).sqrMagnitude < .030f && Of(g).Strips == 0) { Of(g).Strips++; s.On = g; s.Pin = i; s.Until = Mathf.Min(s.Until, now + R(10, 15)); }
                        if (s.On) break;
                    }
                }
                if (s.On) s.Hook = Of(s.On).Top + Vector3.up * .01f;
                for (int turn = 0; turn < 3; turn++)
                {
                    if (s.Pin >= 0) s.P[s.Pin] = s.Hook;
                    for (int i = 1; i < s.Out; i++)
                    {
                        var d = s.P[i] - s.P[i - 1]; float l = d.magnitude; if (l < 1e-5f) continue; float over = l - Seg; if (over < 0 && l > Seg * .35f) continue; // (it curls: only pulling straightens it)
                        d *= .5f * over / l; if (i - 1 != s.Pin) s.P[i - 1] += d; if (i != s.Pin) s.P[i] -= d;
                    }
                }
                if (age > .3f && Time.frameCount % 4 == slot % 4 && raysLeft > 0) { raysLeft--; int i = 1 + (int)(now * 7 + slot) % (Points - 1); if (Look(s.P[i] + Vector3.up * .12f, Vector3.down, 6, out var at, out var n) && n.y > .5f) s.Ground = Mathf.Min(at.y, s.P[i].y + .12f); }
                for (int i = 0; i < s.Out; i++)
                {
                    float low = s.Ground + .006f + .012f * Mathf.Abs(Mathf.Sin(i * 1.7f + s.Seed));
                    if (s.P[i].y < low) { s.P[i].y = low; s.Was[i] = Vector3.Lerp(s.Was[i], s.P[i], .6f); }
                    most = Mathf.Max(most, (s.P[i] - s.Was[i]).sqrMagnitude);
                }
                s.Still = age > 2 && most < 4e-7f ? s.Still + 1 : 0;
            }
            s.Drawn = true; h.Moved = true; float left = Mathf.Clamp01((s.Until - now) / 1.8f);
            for (int i = 0; i < Points; i++)
            {
                // A curl runs along it: the paper shows its face, its edge, its back.
                var along = s.P[Mathf.Min(i + 1, Points - 1)] - s.P[Mathf.Max(i - 1, 0)]; if (along.sqrMagnitude < 1e-7f) along = Vector3.up; along.Normalize();
                var a = Vector3.Cross(along, Mathf.Abs(along.y) > .9f ? Vector3.right : Vector3.up).normalized; var b = Vector3.Cross(along, a);
                float w = i * 1.15f + s.Seed, wide = s.Width * left * (i == 0 || i == Points - 1 ? .6f : 1); var side = a * Mathf.Cos(w) + b * Mathf.Sin(w); var curl = (b * Mathf.Cos(w * 1.6f) - a * Mathf.Sin(w * 1.6f)) * .022f;
                var normal = Vector3.Cross(along, side); int v = first + 2 * i; var at = s.P[i] + (i >= s.Out ? default : curl);
                h.At[v] = at - side * wide; h.At[v + 1] = at + side * wide; h.Normal[v] = h.Normal[v + 1] = normal;
                if (s.Inked) continue;
                h.Ink = true; h.C[v] = h.C[v + 1] = s.C;
                float u = (Band % 4 + .3f) / 4, u2 = (Band % 4 + .7f) / 4; h.Uv[v] = new Vector2(u, .75f); h.Uv[v + 1] = new Vector2(u2, .75f); h.Look[v] = h.Look[v + 1] = new Vector2(s.Foil, s.Light);
            }
            s.Inked = true;
        }

        void Clear(Heap h, int k) { int v = 4 * k; h.At[v] = h.At[v + 1] = h.At[v + 2] = h.At[v + 3] = default; h.Fresh = h.Moved = true; }
        static void Quad(Heap h, int k, Vector3 at, Vector3 x, Vector3 y, Vector3 n, float wide, float tall, ref Piece p)
        {
            int v = 4 * k; x *= wide; y *= tall;
            h.At[v] = at - x - y; h.At[v + 1] = at - x + y; h.At[v + 2] = at + x + y; h.At[v + 3] = at + x - y;
            h.Normal[v] = h.Normal[v + 1] = h.Normal[v + 2] = h.Normal[v + 3] = n; h.Moved = true;
            if (p.Inked) return; // (its colour and shape are written once)
            p.Inked = h.Ink = true;
            h.C[v] = h.C[v + 1] = h.C[v + 2] = h.C[v + 3] = p.C;
            float u = p.Tile % 4 * .25f, w = p.Tile / 4 * .5f; const float e = .004f;
            h.Uv[v] = new Vector2(u + e, w + e); h.Uv[v + 1] = new Vector2(u + e, w + .5f - e); h.Uv[v + 2] = new Vector2(u + .25f - e, w + .5f - e); h.Uv[v + 3] = new Vector2(u + .25f - e, w + e);
            h.Look[v] = h.Look[v + 1] = h.Look[v + 2] = h.Look[v + 3] = new Vector2(p.Foil, p.Light);
        }

        void Say(AudioClip clip, Vector3 at, float loud, ulong id)
        {
            if (!clip) return; int busy = 0; foreach (var o in voices) if (o && o.isPlaying) busy++;
            var s = voices[voice]; if (!s) { var go = new GameObject("Popper sound"); go.transform.SetParent(owner, false); s = voices[voice] = go.AddMapSound(); s.playOnAwake = false; FestiveItemArt.ConfigureSound(s); }
            voice = (voice + 1) % Voices; if (busy >= Voices) return; // a salvo is as loud as ten
            s.transform.position = at; s.clip = clip; s.loop = false; s.volume = loud / (1 + .12f * busy); s.pitch = .94f + .12f * (id * 37 % 11) / 10f; s.Play();
        }
        internal void Clear()
        {
            foreach (var p in pulls) if (p.Model) { p.Model.SetActive(false); spare.Push(p.Model); }
            pulls.Clear(); Alive = 0; wearers.Clear();
            foreach (var h in heaps)
            {
                if (h == null) continue; Array.Clear(h.Paper, 0, Pieces); foreach (var s in h.Strip) { s.State = Is.Gone; s.Drawn = false; s.On = null; }
                Array.Clear(h.At, 0, h.At.Length); h.Alive = 0; h.Mesh.vertices = h.At; h.Draw.enabled = false;
            }
            foreach (var v in voices) if (v) v.Stop(); if (smoke) smoke.Clear();
        }

        // ---- eight shapes on one sheet
        static Texture2D Sheet()
        {
            const int n = 128; var px = new Color32[n * 4 * n * 2];
            for (int tile = 0; tile < 8; tile++) for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float u = (x + .5f) * 2 / n - 1, v = (y + .5f) * 2 / n - 1, r = Mathf.Sqrt(u * u + v * v), ang = Mathf.Atan2(v, u), d, shade = 1;
                switch (tile)
                {
                    case Leaf: d = Mathf.Min(.92f - Mathf.Abs(u), .92f - Mathf.Abs(v)); shade = .9f + .1f * Mathf.Sin(u * 5 + v * 2); break;
                    case Flake:
                        { float q = ang - Mathf.Round(ang / (Mathf.PI / 3)) * (Mathf.PI / 3), l = r * Mathf.Cos(q), c = Mathf.Abs(r * Mathf.Sin(q)); d = Mathf.Max(.085f - c, Mathf.Max(l > .30f && l < .70f ? .075f - Mathf.Abs(c - (l - .30f) * .7f) : -1, .24f - r)); d = Mathf.Min(d, .95f - r); break; }
                    case Heart: { float a = Mathf.Abs(u) * 1.12f, b = v * 1.12f + .12f; float q = a * a + b * b - .62f; d = -(q * q * q - a * a * b * b * b * 1.25f) * 6; d = Mathf.Clamp(d, -1, 1); shade = 1 - .16f * Mathf.Exp(-30 * u * u); break; }
                    case Star: { float q = ang - Mathf.PI / 2; q -= Mathf.Round(q / (Mathf.PI * .4f)) * (Mathf.PI * .4f); d = (.46f - r * Mathf.Cos(Mathf.Abs(q) - Mathf.PI * .4f) * 1.12f) * .8f; shade = .86f + .14f * Mathf.Cos(q * 10); break; }
                    case Dot: d = .9f - r; shade = .92f + .08f * Mathf.Cos(r * 9); break;
                    case Wing: // the body's side is on the left, the fore wing above
                        { float a = (u + 1) * .5f; float fore = .50f - new Vector2((a - .48f) * 1.02f, (v - .40f) * .92f).magnitude, hind = .36f - new Vector2((a - .34f) * 1.05f, (v + .50f) * .86f).magnitude; d = Mathf.Max(fore, hind);
                          shade = d < .07f ? .30f : new Vector2(a - .62f, v - .48f).magnitude < .11f || new Vector2(a - .38f, v + .55f).magnitude < .08f ? 1.25f : .82f + .18f * Mathf.Sin(ang * 14); break; }
                    case Band: d = 1; shade = .93f + .07f * Mathf.Sin(u * 9); break;
                    default: { float w = Mathf.Lerp(.12f, .96f, Mathf.Pow((1 - v) * .5f, .7f)); d = Mathf.Min(w - Mathf.Abs(u), Mathf.Min(1 - Mathf.Abs(v), 1)); shade = .8f + .2f * Mathf.Cos(u / w * 1.3f); break; }
                }
                float alpha = Mathf.Clamp01(.5f + d * 11); byte s = (byte)(Mathf.Clamp01(shade * .8f) * 255); px[(tile / 4 * n + y) * n * 4 + tile % 4 * n + x] = new Color32(s, s, s, (byte)(alpha * 255));
            }
            var t = new Texture2D(n * 4, n * 2, TextureFormat.RGBA32, true) { name = "Party paper", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 2 };
            t.SetPixels32(px); t.Apply(true, true); return t;
        }
    }
}
