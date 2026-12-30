using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    // The firecracker one gets for every fourth collapse of one's own: it goes where it belongs, into the crack between two places of
    // the coal. Looked at with one in the pocket and the key held, it is put in and lit; one steps back, and three pieces come down
    // at once. Glints never lie there, so a blow is never mistaken for it. What it does is the world's (prison_growth.rs).
    internal sealed partial class Prison
    {
        const float Joint = .95f, Fuse = 2.6f;
        /// Between two places; at every second one a post stands, there it is the crack beside the post.
        float CrackX(int i) => FaceAt(i).x + Joint + (i % 2 == 0 ? .27f : 0);
        sealed class Cracker { internal Transform One; internal Light Glow; internal Vector3 At; internal ulong Due; internal int Face; internal AudioSource Hiss; }
        readonly List<Cracker> crackers = new List<Cracker>(); Transform crackerHeld; float stuffing, stuffedAt = -9; int crackAt = -1; AudioClip bang, fizz; bool bangAsked;
        readonly Dictionary<int, SpriteLike[]> smudges = new Dictionary<int, SpriteLike[]>();
        int Pocket(int actor) => Growing ? (int?)jail?["pocket"]?[actor.ToString()] ?? 0 : 0;

        Transform CrackerModel(Transform on)
        {
            var root = new GameObject("Firecracker").transform; root.SetParent(on, false); if (props.ContainsKey("Cracker")) { Thing("Cracker", root); return root; }
            QuestReplaceKit.Block(root, PrimitiveType.Cylinder, Vector3.zero, new Vector3(.045f, .062f, .045f), Quaternion.identity, Paint(new Color(.84f, .17f, .14f)), "Paper"); QuestReplaceKit.Block(root, PrimitiveType.Cylinder, new Vector3(0, -.02f, 0), new Vector3(.047f, .012f, .047f), Quaternion.identity, Paint(new Color(.93f, .86f, .71f)), "Band");
            QuestReplaceKit.Block(root, PrimitiveType.Cylinder, new Vector3(.004f, .078f, 0), new Vector3(.007f, .020f, .007f), Quaternion.Euler(0, 0, -12), Paint(new Color(.93f, .86f, .71f)), "Fuse"); return root;
        }
        /// The crack between two places, when one looks at it from near enough: the place left of it (the last: right).
        int Crack(Vector3 from, Vector3 way, out Vector3 at)
        {
            at = default; if (way.z < .3f) return -1; at = from + way * ((6.3f - from.z) / way.z); if ((at - from).magnitude > 2.6f || at.y < .55f || at.y > 1.95f) return -1;
            for (int i = 0; i < 7; i++) if (Mathf.Abs(at.x - CrackX(i)) < .13f) { at.x = CrackX(i); return i; }
            return -1;
        }
        bool AtCrack(Vector3 from, Vector3 way, bool down, KeyCode key, out string hint)
        {
            hint = ""; crackAt = -1; if (arm.Raised > 0 || Pocket(CabaretNetwork.Actor) == 0 || !HasPick(CabaretNetwork.Actor)) return false;
            int crack = Crack(from, way, out var at); if (crack < 0 || BlockAt(crack) || BlockAt(crack + 1)) return false; foreach (var c in crackers) if (Mathf.Abs(c.Face - crack) <= 1) return false;
            crackSeen = Time.unscaledTime; crackAt = crack; hint = key + L.T("   Держать — петарду в трещину, и отойти!"); if (Time.time - stuffedAt < 1.5f) { hint = ""; return true; }
            stuffing = down ? stuffing + Time.deltaTime / .55f : 0; if (stuffing < 1) return true;
            stuffing = 0; stuffedAt = Time.time; Send(new JObject { { "op", "cracker" }, { "face", crack } }); return true;
        }
        void Cracking(float t, float dt)
        {
            if (!Growing || !cordPaint) return; var eye = Camera.main;
            // In the hand while one looks at a crack: it goes towards it as long as the key is held.
            bool held = crackAt >= 0 && eye && Time.unscaledTime - crackSeen < .15f && t - stuffedAt > .3f; if (held && !crackerHeld) { crackerHeld = CrackerModel(room); crackerHeld.localScale = Vector3.one * 1.15f; } if (crackerHeld && crackerHeld.gameObject.activeSelf != held) crackerHeld.gameObject.SetActive(held);
            if (held) { var near = eye.transform.TransformPoint(-.16f, -.16f, .48f); var there = Middle + new Vector3(CrackX(crackAt), 1.25f, 6.22f); crackerHeld.position = Vector3.Lerp(near, there, .82f * Mathf.SmoothStep(0, 1, stuffing)); crackerHeld.rotation = eye.transform.rotation * Quaternion.Euler(-20 - 50 * stuffing, 0, 14); }
            if (!bangAsked && (crackers.Count > 0 || Pocket(CabaretNetwork.Actor) > 0)) { bangAsked = true; bang = CrackerSound("fx_petard_bang_2"); fizz = CrackerSound("fx_petard_fuse_hiss"); }
            for (int i = crackers.Count - 1; i >= 0; i--)
            {
                var c = crackers[i]; float left = (float)((double)c.Due - Now) / NativeCabaretClient.TickHz; if (left < -.6f || !c.One) { Burnt(i); continue; }
                float burnt = Mathf.Clamp01(1 - left / Fuse); var end = c.At + new Vector3(0, .08f - .05f * burnt, -.07f); c.One.localRotation = Quaternion.Euler(-24 + 2 * Mathf.Sin(t * (20 + 40 * burnt)), 0, 0); c.Glow.transform.localPosition = end + Vector3.back * .08f; c.Glow.intensity = 1.1f + .8f * Random.value + burnt;
                if (Random.value < dt * (40 + 50 * burnt)) Spark(end, Vector3.back + Vector3.up * .5f, 2, 2.2f, new Color(1, .80f, .40f), .012f); if (Random.value < dt * 14) Dust(end, Vector3.up * .5f, 1, .12f, .4f, new Color(.62f, .60f, .58f), .03f, 1.2f);
            }
            if (Time.unscaledTime - crackSeen > .15f) stuffing = 0; Smudged(t);
        }
        float crackSeen = -9;
        AudioClip CrackerSound(string name) { using var from = typeof(EventFoley).Assembly.GetManifestResourceStream("CabaretAudio." + name + ".wav"); if (from == null) return null; using var read = new System.IO.BinaryReader(from); var clip = EventFoley.ReadPcm(read, name); owned.Add(clip); return clip; }
        void Burnt(int i) { var c = crackers[i]; if (c.One) Destroy(c.One.gameObject); if (c.Glow) Destroy(c.Glow.gameObject); if (c.Hiss) Destroy(c.Hiss.gameObject); crackers.RemoveAt(i); }
        void Lit(int face, int actor)
        {
            var at = new Vector3(CrackX(Mathf.Min(face, 6)), 1.25f, 6.20f); ulong due = (ulong)(Now + Fuse * NativeCabaretClient.TickHz); if (jail["fuses"] is JArray all) foreach (var f in all) if ((int)f[0] == face) due = (ulong)f[1];
            var c = new Cracker { One = CrackerModel(room), At = at, Due = due, Face = face, Glow = Shine("Light of a fuse", room, at, new Color(1, .72f, .34f), 1, 2.2f) }; c.One.localPosition = at; crackers.Add(c); Play("ready", at, .5f); Spark(at + Vector3.up * .08f, Vector3.up, 14, 2, Gold, .012f);
            if (fizz) { c.Hiss = Voice("Fuse", room, 9, .7f); c.Hiss.transform.localPosition = at; c.Hiss.clip = fizz; c.Hiss.loop = true; c.Hiss.Play(); }
        }
        void Banged(int face, Vector3 at)
        {
            for (int i = crackers.Count - 1; i >= 0; i--) if (crackers[i].Face == face) { at = crackers[i].At; Burnt(i); }
            if (bang) { var v = Voice("Bang", room, 18, 1); v.transform.localPosition = at; v.PlayOneShot(bang); Destroy(v.gameObject, 5); } else Play("slam", at, 1, 1.25f); Play("thud", at, 1, .6f); Spark(at, Vector3.back, 90, 9, new Color(1, .84f, .5f), .024f); Dust(at, Vector3.back * 1.6f, 34, .8f, .8f, new Color(.30f, .28f, .27f), .35f, 3.4f); RingOfDust(at, Vector3.back); Glow(at + Vector3.back * .4f, new Color(1, .86f, .6f), 4.5f); KickNear(at, 4, 8); Shaken(at, 1); Sway(at, .3f);
            for (int n = 0; n < 9; n++) Chip(at, Vector3.back + Random.insideUnitSphere * .7f, 2, .05f, 4.5f);
        }
        /// Soot: dark smudges on the face of whoever stood too near, for half a minute.
        /// On the round of the face, degrees and height from the head's own node: a cheek, the nose, the other cheek (the cap begins at .36).
        static readonly (float Turn, float Up)[] SootAt = { (-37, .02f), (2, .10f), (39, -.01f) }; readonly Dictionary<int, Transform> sooty = new Dictionary<int, Transform>();
        void Smudged(float t)
        {
            var eye = Camera.main; var soot = jail["soot"] as JObject; List<int> clean = null; foreach (var pair in smudges) if (soot == null || soot[pair.Key.ToString()] == null) (clean ??= new List<int>()).Add(pair.Key);
            if (clean != null) foreach (int a in clean) { foreach (var s in smudges[a]) if (s.Drawn) Destroy(s.Drawn.gameObject); smudges.Remove(a); sooty.Remove(a); } if (soot == null || !eye) return;
            foreach (var one in soot)
            {
                int actor = int.Parse(one.Key); float left = (float)((double)(ulong)one.Value - Now) / NativeCabaretClient.TickHz, k = Mathf.Clamp01(left / 4); bool me = actor == CabaretNetwork.Actor;
                if (!smudges.TryGetValue(actor, out var marks)) { marks = new SpriteLike[me ? 5 : 3]; for (int i = 0; i < marks.Length; i++) { marks[i] = Star("Soot", room, soft); marks[i].Paint.renderQueue = 3300; } smudges[actor] = marks; }
                Transform guest = me ? null : NativeCabaretClient.FindGuest(actor), face = null; if (guest && (!sooty.TryGetValue(actor, out face) || !face)) { foreach (var part in guest.GetComponentsInChildren<Transform>(true)) if (part.name == "Cosmetic Parent - Head Top") { face = part; break; } sooty[actor] = face; }
                for (int i = 0; i < marks.Length; i++)
                {
                    var m = marks[i]; bool shown = me || face && guest.gameObject.activeInHierarchy; if (m.Drawn.gameObject.activeSelf != shown) m.Drawn.gameObject.SetActive(shown); if (!shown) continue; float a = i * 2.4f + actor;
                    if (me) { m.Drawn.transform.SetPositionAndRotation(eye.transform.TransformPoint(.52f * Mathf.Cos(a), .30f * Mathf.Sin(a), .40f), eye.transform.rotation); m.Drawn.transform.localScale = new Vector3(.24f, .17f, 1) * (1 + .2f * Mathf.Sin(a * 3)); }
                    else { var on = Quaternion.Euler(0, SootAt[i].Turn, 0); m.Drawn.transform.SetPositionAndRotation(face.TransformPoint(new Vector3(0, SootAt[i].Up, .27f) + on * Vector3.forward * .295f), face.rotation * on); m.Drawn.transform.localScale = new Vector3(1.25f, 1, 1) * (i == 1 ? .30f : .22f); }
                    m.Paint.color = new Color(.03f, .028f, .027f, (me ? .55f : .85f) * k);
                }
            }
        }
    }
}
