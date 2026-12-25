using Newtonsoft.Json.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    /// The king and the lady (HostSuits.cs): heavy cloth, late and slow, that lies on the legs and never goes through them; what
    /// hangs from the head swings after it. Surface: Authoring/HostSuitShader/Assets/HostGown.shader.
    internal sealed class HostGowns : HostSuitPart
    {
        static readonly int SwayId = Shader.PropertyToID("_Sway"), HemId = Shader.PropertyToID("_Hem"), TuckId = Shader.PropertyToID("_Tuck"), LegsId = Shader.PropertyToID("_Legs"), NodId = Shader.PropertyToID("_Nod");
        readonly bool heavy; readonly Vector4[] legs = new Vector4[4];
        Transform left, right, head; bool looked;
        float lag, lagging, bell, belling, rush;
        Vector3 sway, swing, hem, trailing, ahead, headAt, headGo, nod, nodding;

        internal HostGowns(int kind)
        {
            if (HostSuits.Model(kind).Lit.HasProperty("_GlowGain")) { painted = true; lit = Time.unscaledTime; ReadPetal(HostSuits.Model(kind)); return; }
            heavy = kind == HostSuits.King;
            var model = HostSuits.Model(kind); var shader = FestiveShaders.Find("StarlightCabaret/HostGown", null);
            if (shader && model.Lit.shader != shader) model.Lit.shader = shader;
            // Borders and lace run round and round.
            if (model.Art) { model.Art.wrapModeU = TextureWrapMode.Repeat; model.Art.anisoLevel = 4; model.Lit.SetTexture("_Art", model.Art); }
        }

        static void Spring(ref Vector3 at, ref Vector3 speed, Vector3 to, float stiff, float damp, float dt) { speed += ((to - at) * stiff - speed * damp) * dt; at += speed * dt; }
        static Transform Find(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        // ---- the lady: her cloth and hair hang on the chains (HostChains.cs); here are the sign and the rose
        static readonly int GlowGainId = Shader.PropertyToID("_GlowGain");
        readonly bool painted; readonly float lit; float petalAt = -99; HostPetal petal; Vector4 petalUv; Material paint;
        void ReadPetal(FineryModel model)
        {
            paint = model.Lit;
            try { if (JObject.Parse(model.Words)["petal"] is JArray q && q.Count == 4) petalUv = new Vector4((float)q[0], (float)q[1], (float)q[2], (float)q[3]); } catch (Newtonsoft.Json.JsonException) { }
        }
        /// The sign is switched on with a few soft tries, then it burns evenly; about once in a minute it dips for a moment.
        internal static float Sign(float since, float clock)
        {
            float on = since < .25f ? 0 : since < .37f ? .55f : since < .62f ? .12f : since < .80f ? .85f : since < .95f ? .40f : Mathf.Lerp(.75f, 1, (since - .95f) / .7f);
            float w = Mathf.Repeat(clock, 57); float wink = w < .5f ? 1 - .55f * Mathf.Sin(w / .5f * Mathf.PI) * Mathf.Sin(w / .5f * Mathf.PI) : 1;
            return Mathf.Clamp01(on) * wink * (1 + .012f * Mathf.Sin(clock * 21));
        }
        void Painted(HostSuitDrive d, float dt, MaterialPropertyBlock block)
        {
            block.SetVector(GlowGainId, Vector4.one * (1.6f * Sign(d.Shown ? 9 : Time.unscaledTime - lit, d.Clock)));
            var facing = d.transform.forward; float spin = dt > 0 && !d.Fresh ? Mathf.Abs(Vector3.SignedAngle(ahead, facing, d.transform.up)) / dt : 0; ahead = facing;
            // A quick turn now and then costs the rose a petal. (Nothing that would give somebody away in a game.)
            if (spin > 260 && spin < 2000 && petalUv.z > 0 && Time.unscaledTime - petalAt > 9 && !d.Shown && !d.Own && d.Away < 14 && !d.Gathered && d.Visible && !PartyGame.Playing)
            {
                petalAt = Time.unscaledTime; if (!petal) petal = HostPetal.Make(paint, petalUv, d.gameObject.layer);
                petal.Fall(d.transform.TransformPoint(new Vector3(-.26f, .74f, .16f)), d.Body.position, d.Body.up, d.Velocity * .3f - d.transform.right * .4f);
            }
        }
        internal override void Hidden() { if (petal) petal.gameObject.SetActive(false); }
        internal override void Gone() { if (petal) Object.Destroy(petal.gameObject); }

        internal override void Tick(HostSuitDrive d, float dt, MaterialPropertyBlock block)
        {
            if (painted) { Painted(d, dt, block); return; }
            var frame = d.transform; var facing = frame.forward;
            if (!looked) { looked = true; left = Find(d.Body, "Cosmetic Parent - Leg Left"); right = Find(d.Body, "Cosmetic Parent - Leg Right"); head = Find(d.Body, "Cosmetic Parent - Head Top"); }
            var top = head ? head.TransformPoint(new Vector3(0, .35f, .25f)) : frame.position; var moved = top - headAt; headAt = top;
            if (d.Fresh) { headGo = default; ahead = facing; }
            else headGo = Vector3.Lerp(headGo, Vector3.ClampMagnitude(moved / Mathf.Max(dt, 1e-4f), 9), 1 - Mathf.Exp(-14 * dt));
            float spin = dt > 0 ? Vector3.SignedAngle(ahead, facing, frame.up) * Mathf.Deg2Rad / dt : 0; ahead = facing;
            var here = frame.InverseTransformDirection(d.Velocity); var wind = head ? head.InverseTransformDirection(headGo) : default;
            // The mantle weighs more than the gown: it follows later, swings less and settles sooner.
            float stiff = heavy ? 40 : 62, damp = heavy ? 8.8f : 8.5f, light = heavy ? .72f : 1;
            for (float rest = dt; rest > 0; rest -= .012f)
            {
                float h = Mathf.Min(rest, .012f);
                var pull = Vector3.ClampMagnitude(new Vector3(-here.x * .050f, Mathf.Clamp(-here.y * .03f, -.05f, .08f), -here.z * (here.z > 0 ? .105f : .035f)) * light, .34f);
                // Up: it is left behind. Down: it opens a little, never above the knees.
                float open = d.Gathered ? 0 : here.y > .6f ? Mathf.Min((here.y - .6f) * .10f, .22f) : here.y < -.6f ? Mathf.Min((-here.y - .6f) * .13f, .34f) : 0; open *= light;
                belling += ((open - bell) * (open > bell ? 70 : 50) - belling * (open > bell ? 11 : 8.5f)) * h; bell += belling * h;
                Spring(ref sway, ref swing, pull, stiff, damp, h); Spring(ref hem, ref trailing, sway * .7f, stiff * .62f, damp * .75f, h);
                lagging += ((Mathf.Clamp(spin * .13f, -.55f, .55f) - lag) * stiff * .85f - lagging * damp * .9f) * h; lag += lagging * h;
                Spring(ref nod, ref nodding, Vector3.ClampMagnitude(new Vector3(-wind.x * .020f, -wind.y * .012f, -wind.z * .020f), .09f), 120, 7, h);
            }
            bell = Mathf.Clamp(bell, -.2f, .4f); rush = Mathf.Lerp(rush, d.Gathered ? 0 : Mathf.Clamp01((-here.y - 1.5f) / 5), 1 - Mathf.Exp(-8 * dt));
            sway = Vector3.ClampMagnitude(sway, .38f); hem = Vector3.ClampMagnitude(hem, .28f); lag = Mathf.Clamp(lag, -.6f, .6f); nod = Vector3.ClampMagnitude(nod, .12f);
            Leg(frame, left, 0); Leg(frame, right, 2);
            block.SetVector(SwayId, new Vector4(sway.x, sway.y, sway.z, lag)); block.SetVector(HemId, new Vector4(hem.x, hem.y * .5f, hem.z, .009f + .004f * Mathf.Min(d.Along, 4)));
            block.SetVector(TuckId, new Vector4(d.Tuck, bell, .012f * rush, 0)); block.SetVectorArray(LegsId, legs); block.SetVector(NodId, nod);
        }
        /// Hip and foot in the body's frame; w how thick the leg is there.
        void Leg(Transform frame, Transform t, int i)
        {
            if (!t) return;
            Vector3 a = frame.InverseTransformPoint(t.position), b = frame.InverseTransformPoint(t.TransformPoint(new Vector3(0, -.46f, .03f)));
            legs[i] = new Vector4(a.x, a.y, a.z, .135f); legs[i + 1] = new Vector4(b.x, b.y, b.z, .165f);
        }
    }

    /// One petal of the rose on its way down.
    internal sealed class HostPetal : MonoBehaviour
    {
        Mesh mesh; Vector3 at, go, up; float floor, age, seed;
        internal static HostPetal Make(Material paint, Vector4 uv, int layer)
        {
            var g = new GameObject("Host suit trail") { layer = layer }; var p = g.AddComponent<HostPetal>(); const int n = 4;
            var v = new Vector3[n * n]; var m = new Vector3[n * n]; var t = new Vector4[n * n]; var u = new Vector4[n * n]; var c = new Color32[n * n]; var none = new Vector4[n * n]; var i = new int[(n - 1) * (n - 1) * 6]; int k = 0;
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float a = x / (n - 1f), b = y / (n - 1f), s = (a - .5f) * 2; int q = y * n + x;
                v[q] = new Vector3(s * .024f * (.55f + .45f * Mathf.Sin(b * Mathf.PI * .8f + .3f)), .010f * s * s + .012f * b * b, (b - .5f) * .055f); m[q] = Vector3.up; t[q] = new Vector4(1, 0, 0, 1);
                u[q] = new Vector4(Mathf.Lerp(uv.x, uv.z, a), Mathf.Lerp(uv.y, uv.w, b), 0, 0); c[q] = new Color32(128, 0, 0, 255);
                if (x < n - 1 && y < n - 1) { i[k++] = q; i[k++] = q + n; i[k++] = q + 1; i[k++] = q + 1; i[k++] = q + n; i[k++] = q + n + 1; }
            }
            p.mesh = new Mesh { name = "Petal", vertices = v, normals = m, colors32 = c }; p.mesh.SetUVs(0, t); p.mesh.SetUVs(1, none); p.mesh.SetUVs(2, none); p.mesh.SetUVs(3, u); p.mesh.triangles = i; p.mesh.bounds = new Bounds(Vector3.zero, Vector3.one * .1f);
            g.AddComponent<MeshFilter>().sharedMesh = p.mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = paint; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; g.SetActive(false); return p;
        }
        internal void Fall(Vector3 from, Vector3 feet, Vector3 sky, Vector3 pace) { at = from; go = pace; up = sky; floor = Vector3.Dot(feet, sky) + .012f; age = 0; seed = Random.value * 6; gameObject.SetActive(true); Update(); }
        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, .05f); age += dt; if (age > 7) { gameObject.SetActive(false); return; }
            float over = Vector3.Dot(at, up) - floor; var side = Vector3.Cross(up, Mathf.Abs(up.y) > .7f ? Vector3.forward : Vector3.up).normalized; var other = Vector3.Cross(up, side);
            if (over > 0)
            {
                go = Vector3.Lerp(go, side * (.34f * Mathf.Sin(age * 3.1f + seed)) + other * (.26f * Mathf.Cos(age * 2.6f + seed)) - up * (.42f + .16f * Mathf.Sin(age * 6.2f + seed)), 1 - Mathf.Exp(-3 * dt)); at += go * dt;
                transform.rotation = Quaternion.LookRotation(side, up) * Quaternion.Euler(38 * Mathf.Sin(age * 3.1f + seed), age * 70, 42 * Mathf.Cos(age * 2.6f + seed));
            }
            transform.position = at; transform.localScale = Vector3.one * Mathf.Clamp01((7 - age) * 1.5f);
        }
        void OnDestroy() { if (mesh) Destroy(mesh); }
    }
}
