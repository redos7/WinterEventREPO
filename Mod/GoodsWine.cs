using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
namespace StarlightCabaret
{
    // The bottle of sparkling wine (Server/src/goods_wine.rs): shaken with the key held, opened with a tap, and then poured for as
    // long as the key is held: into the cup one looks at, over a friend's lips, or, looking up, into one's own mouth. The glass, the
    // wine, its foam and bubbles are one shader (Authoring/LiquidShaders/Assets/Bottle.shader); here are only the numbers it lives by.
    internal sealed class WineKind : GoodsKind
    {
        internal const int Thirds = 24, Corked = 0, Open = 1, Empty = 2;
        internal WineKind() : base(Goods.Wine, L.T("Бутылка игристого")) { }
        internal override string Line => L.T("открыть и разлить друзьям");
        internal override string Tap(GoodsOne s) => s.Phase == Corked ? L.T("Открыть") : s.Phase == Empty ? L.T("Поставить пустую") : null;
        internal override string Hold(GoodsOne s) => s.Phase == Corked ? L.T("встряхнуть") : s.Phase == Open ? L.T("налить, глядя на бокал") : null;
        internal override bool HoldLasts => true;
        internal override bool GivesHeld(GoodsOne s) => false;
        internal override GoodsView View(GoodsStage stage, Transform parent, GoodsOne one) => new WineView(parent);
        internal override Quaternion Portrait => Quaternion.Euler(4, 180, -9);
        internal override GoodsOne Sample => new() { Kind = Kind, Uses = Thirds, Id = 1 };
        internal override void World(GoodsStage stage, GoodsDid d, bool fresh) { if (d.What == GoodsDid.Out) d.View = new WineView(stage.transform, d); }
    }
    internal static class WineArt
    {
        internal static Mesh Glass, Foil, Label, Cork, Wire; internal static Material Body, FoilSkin, Paper, CorkSkin, WireSkin;
        internal static float Bottom = .018f, Top = .352f, Lip = .358f, Whole; internal static readonly float[] Inner = new float[33];
        const int Slices = 48; static readonly float[] at = new float[Slices], wide = new float[Slices]; static float step;
        internal static bool Ready()
        {
            if (Glass) return true;
            var g = new StaticGltf("Drinks.Bottle.glb"); var told = g.Document["asset"]["extras"];
            Bottom = (float)told["bottom"]; Top = (float)told["top"]; for (int i = 0; i < 33; i++) Inner[i] = (float)told["inner"][i];
            Mesh Take(int k, string name) => GoodsArt.Mesh("bottle " + name, () => { var (v, n, uv, t) = g.MeshArrays(k); var m = new Mesh { indexFormat = v.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16, vertices = v, normals = n, uv = uv, triangles = t }; m.RecalculateBounds(); return m; });
            Foil = Take(1, "foil"); Label = Take(2, "label"); Cork = Take(3, "cork"); Wire = Take(4, "wire");
            FoilSkin = GoodsArt.Plain("bottle foil", new Color(.80f, .58f, .22f), .72f, .95f); CorkSkin = GoodsArt.Plain("bottle cork", new Color(.73f, .56f, .36f), .15f); WireSkin = GoodsArt.Plain("bottle wire", new Color(.80f, .80f, .78f), .7f, .95f);
            Paper = GoodsArt.Paint("bottle label", () =>
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true) { anisoLevel = 6, wrapMode = TextureWrapMode.Clamp }; HallPictures.Load(tex, g.ImageBytes(g.Document["images"][0]), true); GoodsArt.Own(tex);
                var m = new Material(WardrobeModels.LitShader()) { color = Color.white, mainTexture = tex }; if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex); if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", .25f); return m;
            });
            var shader = LiquidShaders.Bottle;
            Body = shader ? GoodsArt.Paint("bottle glass", () => { var m = new Material(shader); m.SetFloatArray("_Inner", Inner); m.SetVector("_Hollow", new Vector4(Bottom, Top, .0484f, .052f)); return m; })
                : GoodsArt.Plain("bottle glass, plain", new Color(.10f, .17f, .08f), .9f);
            step = (Top - Bottom) / Slices; for (int i = 0; i < Slices; i++) { at[i] = Bottom + (i + .5f) * step; float f = (at[i] - Bottom) / (Top - Bottom) * 32; int k = Mathf.Min((int)f, 31); wide[i] = Mathf.Lerp(Inner[k], Inner[k + 1], f - k); }
            Whole = Under(Vector3.up, Bottom + (Top - Bottom) * .735f);
            Glass = Take(0, "glass"); return true;
        }
        /// What lies under the plane n·p = d (m³), whichever way the bottle is turned.
        static float Under(Vector3 n, float d)
        {
            float s = Mathf.Sqrt(n.x * n.x + n.z * n.z), sum = 0;
            for (int i = 0; i < Slices; i++)
            {
                float r = wide[i], rest = d - n.y * at[i], q = s > 1e-5f ? rest / s : rest > 0 ? 9 : -9;
                sum += q >= r ? Mathf.PI * r * r : q <= -r ? 0 : r * r * (Mathf.PI - Mathf.Acos(q / r)) + q * Mathf.Sqrt(r * r - q * q);
            }
            return sum * step;
        }
        /// Where the surface of so much wine lies, square to n.
        internal static float Plane(Vector3 n, float volume)
        {
            float lo = -.42f, hi = .42f; for (int i = 0; i < 15; i++) { float m = (lo + hi) * .5f; if (Under(n, m) < volume) lo = m; else hi = m; }
            return (lo + hi) * .5f;
        }
        /// How far an open one may lean before the wine comes to the lip, two degrees less (an empty one any way).
        internal static float Leans(float full)
        {
            if (full <= .001f) return 180; float lo = 0, hi = 90; for (int i = 0; i < 10; i++) { float m = (lo + hi) * .5f, a = m * Mathf.Deg2Rad; if (Plane(new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0), Whole * full) < Mathf.Cos(a) * Top - Mathf.Sin(a) * Inner[32]) lo = m; else hi = m; } return Mathf.Max(3, lo - 2);
        }
        /// How far a bottle that full is tipped to run well (degrees).
        internal static float Tip(float full) => Mathf.Lerp(112, 66, Mathf.Clamp01(full));
    }
    internal sealed class WineView : GoodsView
    {
        readonly MaterialPropertyBlock block = new(); readonly Transform body; MeshRenderer glass; readonly List<GameObject> dress = new();
        readonly GoodsDid stands; Vector3 was, smooth, rough; Vector2 tilt, spin; readonly HandTurn hand = new(); float leans = 180, leansFor = -1; float tip, shake, foam = .003f, wet, stir, spray, sprayed, pouring; bool first = true, open; ulong last;
        static readonly int PlaneId = Shader.PropertyToID("_Plane"), StateId = Shader.PropertyToID("_State");
        internal WineView(Transform parent, GoodsDid d = null) { Root = new GameObject("Goods bottle"); Root.transform.SetParent(parent, false); body = Root.transform; stands = d; }
        void Make()
        {
            if (glass) return; WineArt.Ready(); glass = GoodsArt.Part(body, "Glass", WineArt.Glass, WineArt.Body); glass.shadowCastingMode = ShadowCastingMode.Off; glass.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            GoodsArt.Part(body, "Label", WineArt.Label, WineArt.Paper);
            foreach (var (name, mesh, skin) in new[] { ("Foil", WineArt.Foil, WineArt.FoilSkin), ("Cork", WineArt.Cork, WineArt.CorkSkin), ("Wire", WineArt.Wire, WineArt.WireSkin) }) dress.Add(GoodsArt.Part(body, name, mesh, skin).gameObject);
        }
        void Uncork(bool now) { if (open == now) return; open = now; foreach (var g in dress) g.SetActive(!now); }
        internal override void Stand(GoodsDid d, Vector3 eye)
        {
            Make(); Uncork(true); body.SetPositionAndRotation(d.At, Quaternion.Euler(0, d.Id * 47 % 360, 0)); if (first) { first = false; Wine(Vector3.up, 0, 0); }
        }
        internal override void Did(GoodsDid d)
        {
            if (d.What != GoodsDid.Cue || (d.V & 255) != 1) return; Make(); float shaken = (d.V >> 8 & 255) / 100f;
            // The cork goes, and as much foam as it was shaken.
            CabaretDrinks.Cork(WineArt.Cork, WineArt.CorkSkin, body.TransformPoint(0, .02f, 0), body.rotation, d.Way, shaken); Uncork(true); spray = .35f + 1.5f * shaken; sprayed = shaken; foam = Mathf.Max(foam, .02f + .07f * shaken); stir = 1;
        }
        internal override void Frame(in GoodsHand h)
        {
            Make(); if (One == null) return; Uncork(One.Phase != WineKind.Corked && spray <= 0 || spray > 0 || open); float dt = Mathf.Max(h.Dt, 1e-4f);
            bool held = One.Hold > 0, pours = held && One.Phase == WineKind.Open; float full = One.Phase == WineKind.Empty ? 0 : Mathf.Clamp01((One.Uses - (One.Phase == WineKind.Open ? One.Which / 100000f : 0)) / WineKind.Thirds);
            var ahead = h.Face * Vector3.forward; var flat = new Vector3(ahead.x, 0, ahead.z); flat = flat.sqrMagnitude > 1e-4f ? flat.normalized : Vector3.forward; var right = Vector3.Cross(Vector3.up, flat); bool up = ahead.y > .242f;
            tip = Mathf.MoveTowards(tip, pours ? WineArt.Tip(full) : 0, dt * (pours ? 210 : 260)); shake = Mathf.MoveTowards(shake, held && One.Phase == WineKind.Corked ? 1 : 0, dt * 5);
            // It lies in the fist a little below its middle; poured it is lifted and leans over what one looks at, or toward one's own mouth.
            float lift = Mathf.Clamp01(tip / 60), t = (float)(h.Now % 1000); var turn = Quaternion.AngleAxis((up ? -1 : 1) * tip, right) * Quaternion.LookRotation(up ? flat : -flat) * Quaternion.Euler(0, 0, -4 * (1 - lift));
            // Turned by hand it stays so; poured from it goes over to the way it is poured, and back.
            if (h.Own && h.Actor >= 0) { if (One.Phase != WineKind.Corked && Mathf.Abs(full - leansFor) > .004f) leans = WineArt.Leans(leansFor = full); var stands = hand.Of(h, Quaternion.LookRotation(-flat) * Quaternion.Euler(0, 0, -4), One.Phase == WineKind.Corked ? 180 : leans, !held && tip <= 0 && shake <= 0); if (hand.Turned) turn = Quaternion.Slerp(stands, turn, Mathf.Max(Mathf.Clamp01(tip / 30), shake)); }
            var grip = h.Grip + Vector3.up * (.10f * lift) + (up ? -flat * .02f : flat * .10f) * lift; if (shake > 0) { grip += (Vector3.up * Mathf.Sin(t * 38) * .055f + right * Mathf.Sin(t * 19) * .012f) * shake; stir = Mathf.Max(stir, shake); }
            body.SetPositionAndRotation(grip - turn * Vector3.up * .125f, turn);
            var lip = body.TransformPoint(0, WineArt.Lip, 0);
            if (pours && tip > WineArt.Tip(full) - 12 && One.Uses > 0)
            {
                float volume = 95e-6f * dt; pouring = Mathf.MoveTowards(pouring, 1, dt * 4); var eye = h.Mouth + Vector3.up * .10f; if (h.Own && Camera.main) { eye = Camera.main.transform.position; ahead = Camera.main.transform.forward; }
                var low = Vector3.Cross(Vector3.Cross(turn * Vector3.up, Vector3.down), turn * Vector3.up).normalized; CabaretDrinks.Wine(h.Actor, eye, ahead, lip + low * .012f, (turn * Vector3.up * .55f + Vector3.down * .25f) * (.6f + .4f * pouring), volume, dt, out _); foam = Mathf.Max(foam, .012f);
            }
            else pouring = 0;
            if (spray > 0)
            {
                spray -= dt; float k = Mathf.Clamp01(spray / 1.2f); var way = turn * Vector3.up;
                if (sprayed > .12f) CabaretDrinks.Foam(h.Actor, lip, way * (1.2f + 4.2f * sprayed * k) + UnityEngine.Random.insideUnitSphere * .35f, 160e-6f * sprayed * k * dt, dt);
            }
            Swing(dt); Wine(Vector3.up, full, dt);
        }
        // The first sloshing mode of a body that wide, driven by what the bottle is pushed by, as in the cups (DrinkLiquid.Slosh).
        void Swing(float dt)
        {
            var now = body.TransformPoint(0, .12f, 0); if (first || (now - was).sqrMagnitude > .5f) { first = false; was = now; rough = smooth = Vector3.zero; return; }
            var v = (now - was) / dt; was = now; float span = dt / .03f, keep = Mathf.Exp(-span); var before = smooth; smooth = v + (smooth - v + (rough - v) * span) * keep; rough = v + (rough - v) * keep;
            var push = (smooth - before) / dt; var target = Vector2.ClampMagnitude(new Vector2(push.x, push.z) / 9.81f * .6f, .5f); const float W = 17f; int n = Mathf.Clamp(Mathf.CeilToInt(dt * 200), 1, 20); float s = dt / n;
            for (int i = 0; i < n; i++) { spin += ((target - tilt) * (W * W) - spin * (2 * .07f * W)) * s; tilt += spin * s; }
            tilt = Vector2.ClampMagnitude(tilt, .55f); stir = Mathf.Max(stir * Mathf.Exp(-dt * .9f), Mathf.Clamp01(spin.magnitude * .16f));
        }
        void Wine(Vector3 level, float full, float dt)
        {
            if (!LiquidShaders.Bottle) return;
            var n = (Quaternion.Inverse(body.rotation) * new Vector3(tilt.x, 1, tilt.y)).normalized; float volume = WineArt.Whole * full, d = full > .001f ? WineArt.Plane(n, volume) : -.5f;
            // Shaken it foams and calms down over seconds; the wall stays wet above it for a while.
            foam += ((full > 0 ? .0025f + .05f * Mathf.Pow(stir, 3) : 0) - foam) * (1 - Mathf.Exp(-dt * (stir > .8f ? 1.6f : .35f)));
            float swing = d + .05f * Mathf.Min(1, tilt.magnitude * 2.2f); if (float.IsNaN(wet) || Mathf.Abs(wet - d) > .4f) wet = d; wet = Mathf.Max(swing, wet - dt * .018f);
            block.SetVector(PlaneId, new Vector4(n.x, n.y, n.z, d)); block.SetVector(StateId, new Vector4(stir, foam, full > 0 ? Mathf.Clamp01((open ? .45f : .05f) + stir * .7f) : 0, Mathf.Max(0, wet - d))); glass.SetPropertyBlock(block);
        }
        internal override bool Lingers => false;
    }
}
