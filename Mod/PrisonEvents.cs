using System;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    // What happens in the mine now and then (Server/src/prison_events.rs): a place turns rich, the lantern goes out, the Mouse King
    // helps himself to a lump; and the heap over the hopper's rim after a cart.
    internal sealed partial class Prison
    {
        int happens; float dark, vein; int veinAt; Transform loot; Vector3 lootFrom; float lootAt = -99;
        /// Beside him, behind his bars.
        Vector3 Hoard => MouseAt + new Vector3(-.42f, .09f, .40f);
        void Happening(double now, float t, float dt)
        {
            var e = jail["event"] as JArray; int kind = e != null ? (int)e[0] : 0; float left = kind > 0 ? (float)(((ulong)e[2] - now) / NativeCabaretClient.TickHz) : 0;
            happens = kind;
            // The lantern: gutters, goes out, and catches again; the walls had its light baked in, so they go dark with it.
            float want = kind == 2 && left > .8f ? 1 : 0; float was = dark;
            dark = Mathf.MoveTowards(dark, want, dt * (want > dark ? 1.1f : 2.2f));
            if (dark != was) Dim();
            // A rich place: gold in every crack of it, a warm breath on the coal.
            if (kind == 1) veinAt = Mathf.Clamp((int)e[3], 0, 7);
            vein = Mathf.MoveTowards(vein, kind == 1 && left > .6f ? 1 : 0, dt * 1.6f);
            Veins(t);
            veinLight.intensity = vein * (2.5f + .5f * Mathf.Sin(t * 2.6f)); veinLight.transform.localPosition = FaceAt(veinAt) + new Vector3(0, .1f, -.55f);
            if (vein > 0)
            {
                twinkle += dt * 26 * vein;
                for (; twinkle > 1; twinkle--)
                {
                    var at = new Vector2(UnityEngine.Random.Range(-.72f, .72f), UnityEngine.Random.Range(-.85f, .85f));
                    motes.Emit(new ParticleSystem.EmitParams { position = Middle + OnWall(veinAt, at, .03f), velocity = Vector3.zero, startSize = UnityEngine.Random.Range(.03f, .10f), startLifetime = UnityEngine.Random.Range(.35f, .9f), startColor = Color.Lerp(Gold, Color.white, UnityEngine.Random.Range(0, .6f)) }, 1);
                }
                if ((Time.frameCount & 3) == 0) drawn[veinAt] = t;
            }
            Loot(kind == 3, kind == 3 ? (int)e[3] : 0, t);
        }
        Light veinLight; float twinkle;
        void BuildEvents()
        {
            veinLight = Shine("Light of a rich place", room, Vector3.zero, Gold, 0, 3.1f);
            seam = new Mesh { name = "Vein of gold" }; seam.MarkDynamic(); owned.Add(seam);
            var go = new GameObject("Vein of gold"); go.transform.SetParent(room, false); seamDrawn = Show(go, seam, fissure); seamDrawn.receiveShadows = false; go.SetActive(false);
        }
        /// Two veins of gold run through the coal of that place, and breathe.
        Mesh seam; MeshRenderer seamDrawn; float seamAt = -99;
        void Veins(float t)
        {
            var go = seamDrawn.gameObject; bool on = vein > .01f && t - broke[veinAt] > Drops + .5f; if (go.activeSelf != on) go.SetActive(on);
            if (!on) return;
            go.transform.localPosition = seams[veinAt, 0].localPosition; go.transform.localRotation = seams[veinAt, 0].localRotation;
            if (t - seamAt < .07f) return;
            seamAt = t; points.Clear(); tints.Clear(); across.Clear(); corners.Clear();
            uint seed = (uint)(veinAt * 7919 + 4111) | 1; float breath = vein * (.86f + .14f * Mathf.Sin(t * 2.6f)); var gold = new Color(2.6f, 1.75f, .55f);
            Branch(veinAt, new Vector2(-.86f, -.42f), .45f, 1.9f * vein, 1.95f, .034f, ref seed, gold, breath, 0);
            Branch(veinAt, new Vector2(.80f, -.70f), 2.3f, 1.5f * vein, 1.6f, .026f, ref seed, gold, breath, 0);
            Branch(veinAt, new Vector2(-.30f, .86f), -.9f, 1.1f * vein, 1.2f, .022f, ref seed, gold, breath, 0);
            seam.Clear(); seam.SetVertices(points); seam.SetColors(tints); seam.SetUVs(0, across); seam.SetTriangles(corners, 0, false); seam.bounds = new Bounds(Vector3.zero, new Vector3(3, 4, 2));
        }
        void Dim()
        {
            foreach (var (paint, glow) in baked) if (paint) paint.SetColor(Emits, glow * (frost > 0 && paint.name.StartsWith("PrisonWall", StringComparison.Ordinal) ? Color.Lerp(Color.white, Iced, frost) : Color.white) * (paint.name == "PrisonWall3" ? 1 - .45f * wide : 1) * Mathf.Lerp(1, paint.name == "PrisonMineFinds" ? .75f : paint.name == "PrisonSnow" ? .45f : .13f, dark));
            for (int d = 0; d < Depths; d++) if (lumpPaints[d]) lumpPaints[d].SetColor(Emits, LumpGlow(d) * Mathf.Lerp(1, d == 0 ? .25f : .8f, dark));
        }
        /// The lump goes from the cart to him in a high arc, lies beside him, and is gone when he throws it back.
        void Loot(bool his, int depth, float t)
        {
            if (his && !loot)
            {
                loot = Thing(props.ContainsKey("Lump1.d" + depth) ? "Lump1.d" + depth : "Lump1", room); loot.GetComponent<MeshRenderer>().sharedMaterial = LumpPaint(depth); loot.localScale = Vector3.one * .15f;
                lootFrom = wagon ? wagon.localPosition + Vector3.up * .8f : Hoard; if (t - lootAt > 1) lootAt = -99;
            }
            if (!his) { if (loot) { Destroy(loot.gameObject); loot = null; } return; }
            float k = Mathf.Clamp01((t - lootAt) / .95f); var at = Vector3.Lerp(lootFrom, Hoard, k) + Vector3.up * (1.35f * 4 * k * (1 - k));
            loot.localPosition = at; loot.localRotation = Quaternion.Euler(k * 420, k * 260, 20);
        }
        void Stolen() { lootAt = Time.time; Play("squeak", MouseAt + Vector3.up * .4f, .9f, .85f); Soon(.95f, () => { Play("load", Hoard, .5f, 1.2f); Dust(Hoard, Vector3.up * .4f, 5, .2f, .4f, Powder, .1f, 1.6f); }); }

        // ---- the heap over the rim: it stands for a moment, then the floor goes from under it
        readonly Transform[] peak = new Transform[9]; float peakAt = -99;
        void Peak(float t, float age0)
        {
            bool shown = t - peakAt > 0 && t - peakAt < 6 && (age0 < 0 || age0 > 6 || age0 < .9f);
            for (int i = 0; i < peak.Length; i++)
            {
                if (!peak[i])
                {
                    if (!shown) continue;
                    peak[i] = Thing("Lump" + i % 3 + (props.ContainsKey("Lump0.d0") ? ".d0" : ""), room); peak[i].localScale = Vector3.one * (.17f + .02f * (i % 3)); peak[i].localRotation = Quaternion.Euler(i * 77, i * 131, i * 53);
                }
                if (peak[i].gameObject.activeSelf != shown) { peak[i].gameObject.SetActive(shown); if (shown) peak[i].GetComponent<MeshRenderer>().sharedMaterial = LumpPaint(pouredDepth); }
                if (!shown) continue;
                float a = i * 2.4f, out_ = i == 8 ? 0 : .20f + .055f * i, rise = Mathf.Clamp01((t - peakAt - .03f * i) / .4f), fall = age0 >= 0 && age0 < 1 ? Mathf.Max(0, age0 - .28f) : 0;
                peak[i].localPosition = V(plan["hopper"]["at"]) + new Vector3(Mathf.Cos(a) * out_, 1.14f - .26f * out_ - .35f * (1 - rise) * (1 - rise) - 4.9f * fall * fall, Mathf.Sin(a) * out_ * .9f);
            }
        }
        static ParticleSystem.Particle[] some;
        /// The crumbs that lie in the hopper go down with the coal.
        void Sinks()
        {
            var at = Middle + V(plan["hopper"]["at"]); some ??= new ParticleSystem.Particle[600];
            Soon(.3f, () => { foreach (var cloud in crumbs) if (cloud)
            {
                int n = cloud.GetParticles(some);
                for (int i = 0; i < n; i++) { var p = some[i].position - at; if (Mathf.Abs(p.x) < .8f && Mathf.Abs(p.z) < .8f && p.y > 0 && p.y < 1.6f) some[i].remainingLifetime = Mathf.Min(some[i].remainingLifetime, UnityEngine.Random.Range(.05f, .35f)); }
                cloud.SetParticles(some, n);
            } });
            for (int i = 0; i < 9; i++) Soon(.35f + .09f * i, () => { Dust(V(plan["hopper"]["at"]) + new Vector3(0, 1.0f, 0), Vector3.up * 1.5f, 3, .55f, .55f, Powder, .45f, 2.8f); KickNear(V(plan["hopper"]["at"]), 1.7f, 8); });
        }
    }
}
