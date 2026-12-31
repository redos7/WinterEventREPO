using System;
using UnityEngine;

namespace StarlightCabaret
{
    // The golden fountain: a fuse that hisses, half a minute of golden rain that swells, stands, crackles and dies, sparks that
    // land on what is really there (snow swallows them, wood throws them back), its light on the ground, smoke, and in the end
    // a black shell with a last glow in it that falls to ash.
    internal sealed class FountainLook
    {
        internal const float Fuse = 2.6f, Span = 30, Stands = 48, Ash = 4.5f, Over = Fuse + Span + Stands + Ash; // seconds from the match
        const float Reach = 3.4f; const int Side = 28;
        static readonly int GroundId = Shader.PropertyToID("_Ground"), ReachId = Shader.PropertyToID("_Reach"), Age = Shader.PropertyToID("_Age"), Foot = Shader.PropertyToID("_Foot"), Wind = Shader.PropertyToID("_Wind"), Share = Shader.PropertyToID("_Share"),
            Glow = Shader.PropertyToID("_Glow"), Tall = Shader.PropertyToID("_Tall"), T = Shader.PropertyToID("_T"), Level = Shader.PropertyToID("_Level"), Char = Shader.PropertyToID("_Char"), Hot = Shader.PropertyToID("_Hot"), End = Shader.PropertyToID("_End"), Thread = Shader.PropertyToID("_Thread"), Seed = Shader.PropertyToID("_Seed"), SpanId = Shader.PropertyToID("_Span");
        internal readonly GameObject Root; internal readonly Light Lamp;
        readonly MeshRenderer shell, rain, rainFar, spray, pool, smoke, jet, halo, ember; readonly MaterialPropertyBlock block = new MaterialPropertyBlock(); readonly Texture2D ground; readonly float seed; int asked; readonly Color[] heights = new Color[Side * Side]; bool dirty;
        Vector3 at; internal const float Mouth = .212f;
        static readonly Vector3[] fusePath = new Vector3[17];

        internal float Hard { get; private set; }
        internal FountainLook(Transform parent, int number, bool light, bool shellOnly = false)
        {
            seed = ShowArt.Hash(number * .917f); Root = new GameObject("Golden fountain"); Root.transform.SetParent(parent, false); Root.layer = parent ? parent.gameObject.layer : 0; var t = Root.transform;
            shell = ShowArt.Part(t, "Casing", "Fountain", ShowArt.Solids("fountain", "Fountain"));
            if (shellOnly) return;
            var wide = new Bounds(new Vector3(0, 1.8f, 0), new Vector3(9, 5.4f, 9)); Material Rain(bool fuse) => ShowArt.Paint("GoldenRain", fuse ? "fuse spray" : "golden rain", m => { m.SetFloat("_Fuse", fuse ? 1 : 0); m.SetFloat(ReachId, Reach); m.SetFloat(SpanId, Span); });
            rain = ShowArt.Glow(t, "Golden rain", "Sparks", Rain(false), wide); rainFar = ShowArt.Glow(t, "Golden rain from afar", "SparksFar", Rain(false), wide); spray = ShowArt.Glow(t, "Spray of the fuse", "SparksFar", Rain(true), new Bounds(new Vector3(0, .25f, 0), Vector3.one));
            pool = ShowArt.Glow(t, "Its light on the ground", "Ground", ShowArt.Paint("GoldenPool", "golden pool", m => m.SetFloat(ReachId, Reach)), new Bounds(Vector3.zero, new Vector3(7, 3, 7)));
            smoke = ShowArt.Glow(t, "Smoke", "Puffs", ShowArt.Paint("ShowSmoke", "fountain smoke", m => m.SetFloat(SpanId, Span)), new Bounds(new Vector3(0, 2.5f, 0), new Vector3(10, 7, 10)));
            jet = ShowArt.Card(t, "Root of the jet", ShowArt.Paint("ShowFlame", "fountain jet", m => { m.SetFloat("_Mode", 1); m.SetVector("_Size", new Vector4(.115f, .95f, 0, 0)); m.renderQueue = 3008; }), 2.4f); jet.transform.localPosition = Vector3.up * Mouth;
            halo = ShowArt.Card(t, "Its light in the air", ShowArt.Paint("ShowFlame", "fountain halo", m => { m.SetFloat("_Mode", 2); m.SetVector("_Size", new Vector4(1.25f, 1.25f, 0, 0)); m.SetColor("_Tint", new Color(1, .56f, .20f)); m.SetFloat("_Pixel", .012f); m.SetFloat("_Least", .4f); }), 30);
            ember = ShowArt.Card(t, "Burning point", ShowArt.Paint("ShowFlame", "fuse point", m => { m.SetFloat("_Mode", 3); m.SetVector("_Size", new Vector4(.020f, .020f, 0, 0)); m.renderQueue = 3009; }), .3f);
            ground = new Texture2D(Side, Side, TextureFormat.RGFloat, false, true) { name = "Ground round a fountain", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; if (light) Lamp = ShowArt.Lamp(t, "Fountain light", new Color(1, .46f, .11f), 8.5f);
            if (fusePath[16] == default) Measure();
        }
        // The way of the fuse, out of the model itself: the middle of its corners from the hole to the end.
        static void Measure()
        {
            var mesh = ShowArt.Mesh("Fountain"); int s = Array.IndexOf(ShowArt.Finishes("Fountain"), "fuse"); var v = mesh.vertices; var along = new System.Collections.Generic.List<Vector4>(); mesh.GetUVs(1, along); var n = new int[17]; var sum = new Vector3[17];
            foreach (int i in mesh.GetIndices(s)) { int k = Mathf.RoundToInt(along[i].x * 16); sum[k] += v[i]; n[k]++; } for (int k = 0; k < 17; k++) fusePath[k] = n[k] > 0 ? sum[k] / n[k] : fusePath[Mathf.Max(0, k - 1)];
        }
        static Vector3 FuseAt(float along) { float k = Mathf.Clamp01(along) * 16; int i = Mathf.Min(15, (int)k); return Vector3.Lerp(fusePath[i], fusePath[i + 1], k - i); }

        /// Its strength at a moment since the match: what the shader does with each spark (Show.cginc, flow_at).
        internal static float Flow(float sinceMatch)
        {
            float age = sinceMatch - Fuse, u = age / Span; if (u <= 0 || u >= 1) return 0;
            float f = .26f * ShowArt.Span(0, .03f, u) + .74f * ShowArt.Span(.05f, .36f, u); f *= .94f + .06f * Mathf.Sin(age * 2.1f) * Mathf.Sin(age * 1.27f + 1); f += .16f * ShowArt.Span(.76f, .81f, u) * (1 - ShowArt.Span(.85f, .89f, u));
            float die = ShowArt.Span(.86f, 1, u); f *= 1 - die * (.80f + .20f * die); return f * (1 - die * .75f * (Mathf.Repeat(Mathf.Sin(Mathf.Floor(age * 7) * 12.9898f) * 43758.5453f, 1) >= .56f ? 1 : 0));
        }
        /// Set down at a place. The ground round it is felt out a few points a frame by `Feel`.
        internal void Place(Vector3 foot, float turn, float hard)
        {
            at = foot; Hard = hard; Root.transform.SetPositionAndRotation(foot, Quaternion.Euler(0, turn, 0)); for (int i = 0; i < heights.Length; i++) heights[i] = new Color(0, hard, 0); asked = 0; ground.SetPixels(heights); ground.Apply(false);
        }
        /// height(world point over the foot) gives the ground's height there and how hard it is; false: nothing below.
        internal delegate bool Sounding(Vector3 over, out float height, out float hard);
        internal void Feel(Sounding sound, int points)
        {
            if (asked >= Side * Side) return;
            for (int n = 0; n < points && asked < Side * Side; n++, asked++)
            {
                int x = asked % Side, y = asked / Side; var p = at + new Vector3(((x + .5f) / Side * 2 - 1) * Reach, 0, ((y + .5f) / Side * 2 - 1) * Reach);
                if (sound(p, out float h, out float hard)) heights[asked] = new Color(Mathf.Clamp(h - at.y, -3, 2.2f), hard, 0); else heights[asked] = new Color(-3, 0, 0); dirty = true;
            }
            if (dirty && (asked >= Side * Side || asked % (Side * 4) < points)) { ground.SetPixels(heights); ground.Apply(false); dirty = false; }
        }

        /// In a hand or in a picture: the casing alone.
        internal void Carry(float clock, Vector3 foot, Quaternion turn, float distance) { Root.transform.SetPositionAndRotation(foot, turn); if (shell.enabled != distance < 30) shell.enabled = distance < 30; }
        /// since: seconds from the match; below 0 it has not been lit.
        internal void Draw(float clock, float since, Vector3 wind, float distance, float share)
        {
            float age = since - Fuse, flow = Flow(since), burnt = Mathf.Clamp01(age / Span), ash = Mathf.Clamp01((since - (Over - Ash)) / Ash); bool burning = age > 0 && age < Span + 3, fuse = since >= 0 && age < .1f; float flick = .86f + .14f * Mathf.PerlinNoise(clock * 11, seed * 7) + .05f * Mathf.Sin(clock * 47);
            block.Clear(); block.SetVector(Char, new Vector4(since < Fuse ? 9 : Mathf.Lerp(.216f, .135f, Mathf.Pow(burnt, .6f)), .022f, ash, 0)); block.SetFloat(Hot, age <= 0 ? 0 : Mathf.Max(flow, age > Span ? Mathf.Exp(-(age - Span) * .22f) * (.8f + .2f * Mathf.Sin(clock * 3)) : .35f)); block.SetFloat(End, since < 0 ? 2 : since >= Fuse ? -1 : 1 - since / Fuse); shell.SetPropertyBlock(block); shell.enabled = distance < 45 && ash < 1;
            // Sparks: all of them near by, a quarter from afar.
            bool close = distance < 20; rain.enabled = burning && close; rainFar.enabled = burning && !close; smoke.enabled = age > 0 && age < Span + 9 && distance < 60; pool.enabled = (burning || fuse) && distance < 60; jet.enabled = halo.enabled = flow > .004f; spray.enabled = ember.enabled = fuse && distance < 30;
            var foot = new Vector4(at.x, at.y, at.z, Mouth);
            if (burning) { block.Clear(); block.SetTexture(GroundId, ground); block.SetFloat(Age, age); block.SetVector(Foot, foot); block.SetVector(Wind, wind * .55f); block.SetFloat(Share, share); (close ? rain : rainFar).SetPropertyBlock(block); }
            if (spray.enabled)
            {
                var tip = FuseAt(1 - since / Fuse); ember.transform.localPosition = tip; var w = Root.transform.TransformPoint(tip); block.Clear(); block.SetTexture(GroundId, ground); block.SetFloat(Age, since + .4f); block.SetVector(Foot, new Vector4(w.x, w.y, w.z, 0)); block.SetFloat(Share, .5f); spray.SetPropertyBlock(block);
                block.Clear(); block.SetFloat(T, clock); block.SetFloat(Level, flick); ember.SetPropertyBlock(block);
            }
            if (pool.enabled)
            {
                block.Clear(); block.SetTexture(GroundId, ground); block.SetVector(Foot, foot); block.SetFloat(T, clock); block.SetFloat(Glow, fuse ? .05f * flick : flow * flick * 1.05f); block.SetFloat(Tall, fuse ? .3f : .4f + 2.3f * flow); pool.SetPropertyBlock(block);
            }
            if (smoke.enabled) { block.Clear(); block.SetVector(Foot, foot); block.SetVector(Wind, wind); block.SetFloat(Age, age); block.SetFloat(Glow, flow * flick); block.SetFloat(Thread, 0); smoke.SetPropertyBlock(block); }
            if (jet.enabled)
            {
                block.Clear(); block.SetFloat(T, clock); block.SetFloat(Seed, seed); block.SetFloat(Level, (.35f + .75f * flow) * flick); jet.SetPropertyBlock(block); jet.transform.localScale = new Vector3(1, .30f + .85f * flow, 1);
                halo.transform.localPosition = Vector3.up * (Mouth + .25f + .75f * flow); block.SetFloat(Level, flow * flick * Mathf.Lerp(.22f, .55f, Mathf.InverseLerp(4, 40, distance))); halo.SetPropertyBlock(block); halo.transform.localScale = Vector3.one * (.45f + .75f * flow);
            }
            if (Lamp) { Lamp.enabled = flow > .004f || fuse; Lamp.transform.localPosition = Vector3.up * (fuse ? .28f : Mouth + .25f + .95f * flow); Lamp.range = fuse ? 1.6f : 5 + 4 * flow; Lamp.intensity = fuse ? .45f * flick : 2.6f * flow * flick; }
        }
        internal void Drop() { if (Root) { Root.SetActive(false); UnityEngine.Object.Destroy(Root); if (ground) UnityEngine.Object.Destroy(ground); } }
    }
}
