using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // The Christmas bauble on a short chain at a prisoner's ankle (instead of an iron ball). Only a picture, worked out in every
    // game for itself: it lies on the floor, rolls after its prisoner, hops on quick steps, and hangs straight down while the
    // foot is high up. It touches nothing but the floor, so it catches nowhere.
    [DefaultExecutionOrder(530)]
    internal sealed class PrisonBauble : MonoBehaviour
    {
        // Long enough to lie beside the foot and not under the hem, which it is kept out of (Skirt, from the middle of the body).
        const float String = .26f, Radius = .075f, Eye = .096f, Skirt = .44f, Far = 7.5f, Near = 4, Quick = 2.1f;
        const int Links = 7;
        static Mesh ball, link; static Material paint, glass; static bool failed; static Vector3 shackle; static AudioClip[] tinkles;
        static readonly List<Object> owned = new List<Object>();
        static float quietUntil;

        Transform body, globe; readonly Transform[] chain = new Transform[Links]; NativeGuestView guest; AudioSource voice; Renderer[] drawn;
        bool own, placed, shown = true, linked = true, down; float ground, asked, scale = 1, rang; int last = -1;
        Vector3 at, speed, ring; Quaternion rolled = Quaternion.identity;

        /// On the ring at the left ankle, if the robe's files have both.
        internal static void Hang(IEnumerable<GameObject> robe, Transform wearer, bool own, string words)
        {
            var foot = robe.FirstOrDefault(r => r.transform.parent && r.transform.parent.name == "Cosmetic Parent - Leg Left"); if (!foot || !Read(words)) return;
            var go = new GameObject("Prison bauble") { layer = foot.layer }; go.transform.SetParent(foot.transform, false); go.AddComponent<PrisonBauble>().Begin(wearer, own);
        }
        static bool Read(string words)
        {
            if (ball) return true; if (failed) return false;
            try
            {
                var s = JObject.Parse(words)["shackle"]; if (s is JObject named) s = named["at"]; if (!(s is JArray p) || p.Count < 3) { failed = true; return false; }
                shackle = new Vector3((float)p[0], (float)p[1], (float)p[2]);
                var g = new StaticGltf("PrisonBauble.glb"); var picture = new Texture2D(2, 2, TextureFormat.RGB24, true) { name = "Prison bauble" }; owned.Add(picture);
                HallPictures.Load(picture, g.ImageBytes(g.Document["images"][0]), true);
                paint = QuestReplaceKit.Lit(Color.white, .15f, .78f, Color.white * .34f, owned); paint.mainTexture = picture; if (paint.HasProperty("_EmissionMap")) paint.SetTexture("_EmissionMap", picture); paint.enableInstancing = true;
                foreach (var node in (JArray)g.Document["nodes"])
                {
                    if (node["mesh"] == null) continue; string name = (string)node["name"]; var m = new Mesh { name = name }; owned.Add(m); g.FillMesh(m, (int)node["mesh"], false);
                    if (name == "Bauble") ball = m; else if (name == "Link") link = m;
                }
                if (!ball || !link) throw new System.IO.InvalidDataException("parts");
                Glass(picture);
                tinkles = Enumerable.Range(1, 5).Select(n => EventFoley.Effect("prison-bauble-" + n, owned)).Where(c => c).ToArray();
                return true;
            }
            catch (Exception e) { failed = true; ball = null; Debug.LogWarning("[Starlight Cabaret] prison bauble: " + e.Message); return false; }
        }
        /// The ball has the surface of the robe itself, polished: that one carries a room of its own to mirror, and thin red glass without
        /// a window in it is only a brown ball in the mine's light.
        static void Glass(Texture2D picture)
        {
            var lit = HostSuits.Model(HostSuits.Robe)?.Lit; if (!lit || !lit.HasProperty("_Mask")) return;
            Texture2D Flat(string name, int wide, Func<int, Color32> at) { var t = new Texture2D(wide, 1, TextureFormat.RGBA32, false, true) { name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp }; owned.Add(t); for (int x = 0; x < wide; x++) t.SetPixel(x, 0, at(x)); t.Apply(false, true); return t; }
            glass = new Material(lit) { name = "Prison bauble glass", enableInstancing = true }; owned.Add(glass); glass.SetTexture("_Albedo", picture); glass.SetTexture("_Glow", Texture2D.blackTexture);
            glass.SetTexture("_Bump", Flat("Bauble, smooth", 1, _ => new Color32(128, 128, 255, 255)));
            // Metal, rough, occlusion, give: the last sixteenth of its picture is the gold cap.
            glass.SetTexture("_Mask", Flat("Bauble, polished", 16, x => x < 15 ? new Color32(56, 30, 255, 0) : new Color32(255, 70, 255, 0)));
            var uv = ball.uv; var n = ball.normals; int count = n.Length; var tangent = new Vector4[count]; var at = new Vector4[count]; var none = new Vector4[count]; var up = new Vector4[count]; var tone = new Color32[count];
            for (int i = 0; i < count; i++)
            {
                var t = Vector3.Cross(Mathf.Abs(n[i].y) < .95f ? Vector3.up : Vector3.right, n[i]).normalized; tangent[i] = new Vector4(t.x, t.y, t.z, 1);
                at[i] = new Vector4(uv[i].x, uv[i].y, 0, 0); up[i] = new Vector4(0, 1, 0, 0); tone[i] = new Color32(186, 0, 0, 255);
            }
            ball.SetUVs(0, tangent); ball.SetUVs(1, none); ball.SetUVs(2, up); ball.SetUVs(3, at); ball.colors32 = tone;
        }
        internal static void Dispose() { foreach (var o in owned) if (o) Destroy(o); owned.Clear(); ball = link = null; paint = glass = null; failed = false; tinkles = null; }

        void Begin(Transform wearer, bool mine)
        {
            body = wearer; own = mine;
            Transform Piece(string name, Mesh shape) { var go = new GameObject(name) { layer = gameObject.layer }; go.transform.SetParent(transform, false); go.AddComponent<MeshFilter>().sharedMesh = shape; go.AddComponent<MeshRenderer>().sharedMaterial = paint; return go.transform; }
            globe = Piece("Bauble", ball); if (glass) globe.GetComponent<MeshRenderer>().sharedMaterial = glass;
            for (int i = 0; i < Links; i++) chain[i] = Piece("Link", link);
            drawn = GetComponentsInChildren<Renderer>(); for (int i = 1; i < drawn.Length; i++) drawn[i].shadowCastingMode = ShadowCastingMode.Off;
        }
        void Start() => guest = GetComponentInParent<NativeGuestView>();
        void OnEnable() => placed = false;

        /// The floor under a point near the foot: looked for a few times a second, the wearer's own soles else.
        float Floor(Vector3 near)
        {
            if (Time.unscaledTime < asked) return ground;
            asked = Time.unscaledTime + (Away > 5 ? .35f : .11f); float soles = body.position.y;
            ground = Physics.Raycast(new Vector3(near.x, ring.y + .25f * scale, near.z), Vector3.down, out var hit, 1.1f * scale, 1, QueryTriggerInteraction.Ignore) && hit.normal.y > .5f ? hit.point.y : Mathf.Min(soles, ring.y - .02f);
            return ground;
        }
        float Away => Camera.main ? Vector3.Distance(Camera.main.transform.position, ring) : 0;
        void LateUpdate()
        {
            if (!body || !globe) return;
            scale = transform.lossyScale.y; ring = transform.TransformPoint(shackle); bool see = body.up.y > .3f && scale > .3f && Away < Far;
            if (see != shown) { shown = linked = see; foreach (var one in drawn) if (one) one.enabled = see; placed = false; }
            if (!see) return;
            // The links are seen from near only; there the ball has its shadow too.
            bool near = Away < Near + (linked ? .3f : 0); if (near != linked) { linked = near; for (int i = 1; i < drawn.Length; i++) if (drawn[i]) drawn[i].enabled = near; if (drawn[0]) drawn[0].shadowCastingMode = near ? ShadowCastingMode.On : ShadowCastingMode.Off; }
            float dt = Mathf.Min(Time.deltaTime, .1f), reach = (String + Eye - .018f) * scale, r = Radius * scale;
            if (!placed || (at - ring).sqrMagnitude > .8f) { placed = true; asked = 0; at = ring - body.forward * .10f * scale - body.right * .24f * scale + Vector3.down * .1f * scale; at.y = Mathf.Max(at.y, Floor(at) + r); speed = Vector3.zero; }
            float floor = Floor(at);
            for (float left = dt; left > 1e-5f; left -= .0125f)
            {
                float h = Mathf.Min(left, .0125f); var was = at; speed += Vector3.down * 9.81f * h; bool lies = at.y <= floor + r + .004f;
                if (lies) { float slow = Mathf.Exp(-3.2f * h); speed.x *= slow; speed.z *= slow; } else speed *= Mathf.Exp(-.9f * h);
                at += speed * h; var off = at - ring; float far = off.magnitude; bool pulled = far > reach;
                if (pulled) at = ring + off / far * reach;
                // On the floor, whatever the chain would have; the foot is higher than the chain is long only in the air and on a seat.
                if (at.y < floor + r) { at.y = floor + r; if (ring.y - floor < reach + r) { var flat = new Vector2(at.x - ring.x, at.z - ring.z); float room = Mathf.Sqrt(Mathf.Max(1e-4f, reach * reach - (at.y - ring.y) * (at.y - ring.y))); if (flat.magnitude > room) { flat *= room / flat.magnitude; at.x = ring.x + flat.x; at.z = ring.z + flat.y; } } }
                if (at.y <= floor + r + .02f)
                {
                    var out_ = new Vector3(at.x - body.position.x, 0, at.z - body.position.z); float off2 = out_.magnitude, least = Skirt * scale;
                    if (off2 < least) { if (off2 < .02f) out_ = -body.right; at += out_.normalized * Mathf.Min(least - off2, 1.6f * h); }
                }
                speed = Vector3.ClampMagnitude((at - was) / h, 7);
            }
            bool on = at.y <= floor + r + .006f; float pace = new Vector2(speed.x, speed.z).magnitude;
            if (on) { if (pace > .02f) rolled = Quaternion.AngleAxis(pace * dt / r * Mathf.Rad2Deg, Vector3.Cross(Vector3.up, new Vector3(speed.x, 0, speed.z)).normalized) * rolled; if (!down) Tinkle(pace); if (pace > Quick && UnityEngine.Random.value < dt * 2.6f) speed.y = UnityEngine.Random.Range(.6f, 1.0f); }
            else if ((at - ring).y < -.09f * scale) rolled = Quaternion.Slerp(rolled, Quaternion.FromToRotation(rolled * Vector3.up, ring - at) * rolled, 1 - Mathf.Exp(-14 * dt));
            down = on;
            globe.SetPositionAndRotation(at, rolled); if (linked) Chain(floor);
        }
        /// The links: from the ring to the ball's side that looks at it, sagging by what is left of their length.
        void Chain(float floor)
        {
            var to = at + (ring - at).normalized * Eye * scale; var way = to - ring; float whole = String * scale, straight = way.magnitude, sag = Mathf.Sqrt(Mathf.Max(0, whole * whole - straight * straight)) * .5f; float low = floor + .008f * scale;
            Vector3 P(float k) { var p = ring + way * k + Vector3.down * sag * 4 * k * (1 - k) * .75f; p.y = Mathf.Max(p.y, Mathf.Min(low, Mathf.Min(ring.y, to.y))); return p; }
            for (int i = 0; i < Links; i++)
            {
                Vector3 a = P((float)i / Links), b = P((i + 1f) / Links); var along = b - a; if (along.sqrMagnitude < 1e-8f) along = Vector3.down;
                chain[i].SetPositionAndRotation((a + b) / 2, Quaternion.LookRotation(along, Mathf.Abs(along.normalized.y) > .95f ? body.forward : Vector3.up) * Quaternion.Euler(0, 0, i % 2 * 90));
            }
        }
        /// It is glass: heard when it comes down on quick steps. In the mine hardly, for there are twelve of them.
        void Tinkle(float pace)
        {
            if (pace < Quick * .75f || tinkles == null || tinkles.Length == 0 || Time.time < rang || !NativeCabaretClient.Viewing || !guest && !own) return;
            bool mine = Prison.Contains(ring); if (mine && Time.time < quietUntil) return;
            rang = Time.time + UnityEngine.Random.Range(.42f, .75f); quietUntil = Time.time + .35f;
            if (!voice) { voice = gameObject.AddMapSound(); voice.spatialBlend = 1; voice.dopplerLevel = 0; voice.minDistance = 1; voice.rolloffMode = AudioRolloffMode.Linear; voice.playOnAwake = false; }
            int n = UnityEngine.Random.Range(0, tinkles.Length); if (n == last) n = (n + 1) % tinkles.Length; last = n;
            voice.maxDistance = mine ? 6 : 14; voice.clip = tinkles[n]; voice.volume = (mine ? .30f : .85f) * (own ? .5f : 1); voice.pitch = UnityEngine.Random.Range(.94f, 1.08f); voice.Play();
        }
    }
}
