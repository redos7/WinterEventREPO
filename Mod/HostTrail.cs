using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    /// Small things round one suit: sparks, smoke where the feet were on snow, down. One mesh for all of them.
    internal sealed class HostTrail : MonoBehaviour
    {
        const int Slots = 44;
        enum Is : byte { Nothing, Spark, Smoke, Print, Down, Snow }
        struct Bit { internal Is Kind; internal Vector3 At, Speed, Side, Up; internal float Born, Life, Size, Seed; }
        readonly Bit[] bits = new Bit[Slots]; int next, alive; bool demon;
        readonly Vector3[] points = new Vector3[Slots * 4]; readonly Color32[] colours = new Color32[Slots * 4]; readonly Vector4[] uv = new Vector4[Slots * 4];
        static readonly RaycastHit[] hits = new RaycastHit[8];
        Mesh mesh; MeshRenderer drawn;

        internal static HostTrail Make(HostSuitDrive d, bool demon)
        {
            var go = new GameObject("Host suit trail") { layer = d.gameObject.layer }; var t = go.AddComponent<HostTrail>(); t.demon = demon;
            t.mesh = new Mesh { name = "Host suit trail" }; t.mesh.MarkDynamic(); t.mesh.vertices = t.points;
            var index = new int[Slots * 6];
            for (int i = 0; i < Slots; i++) { int v = i * 4, k = i * 6; index[k] = v; index[k + 1] = v + 1; index[k + 2] = v + 2; index[k + 3] = v; index[k + 4] = v + 2; index[k + 5] = v + 3; }
            t.mesh.triangles = index; go.AddComponent<MeshFilter>().sharedMesh = t.mesh; t.drawn = go.AddComponent<MeshRenderer>(); t.drawn.sharedMaterial = HostSuits.Model(d.Kind).Glow;
            t.drawn.shadowCastingMode = ShadowCastingMode.Off; t.drawn.receiveShadows = false; t.drawn.enabled = false; return t;
        }
        void OnDestroy() { if (mesh) Destroy(mesh); }
        internal void Clear() { for (int i = 0; i < Slots; i++) bits[i].Kind = Is.Nothing; alive = 0; if (drawn) drawn.enabled = false; }
        void Add(Bit b) { b.Born = Time.unscaledTime; b.Seed = UnityEngine.Random.value; bits[next] = b; next = (next + 1) % Slots; alive = Slots; }

        internal void Spark(Vector3 at, Vector3 speed, float size) => Add(new Bit { Kind = Is.Spark, At = at, Speed = speed, Life = .55f + .55f * UnityEngine.Random.value, Size = size * (.050f + .045f * UnityEngine.Random.value) });
        internal void Down(Vector3 at, float size) => Add(new Bit { Kind = Is.Down, At = at, Speed = UnityEngine.Random.insideUnitSphere * .5f, Life = 2.4f + .8f * UnityEngine.Random.value, Size = size * .115f });
        /// Snow underfoot: a drift, or the level snow of the fields, which says of itself what it is made of.
        static bool Snowy(in RaycastHit hit)
        {
            if (SnowPrints.OnPaving(hit.point - CabaretPlugin.Origin)) return false; if (Grounds.IsSnowSurface(hit.collider)) return true;
            var ground = hit.collider.GetComponent<CabaretGround>(); return ground && ground.At(hit.point) == Materials.Type.Snow;
        }
        /// Feet that come down hard: a ring of snow or dust.
        internal void Gust(Vector3 from, Vector3 up, float size)
        {
            int n = Physics.RaycastNonAlloc(from, -up, hits, 1.1f * size, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), best = -1; for (int i = 0; i < n; i++) if (!hits[i].rigidbody && (best < 0 || hits[i].distance < hits[best].distance)) best = i;
            if (best < 0) return; bool snow = Snowy(hits[best]); var x = Vector3.Cross(up, Mathf.Abs(up.x) > .7f ? Vector3.forward : Vector3.right).normalized; var z = Vector3.Cross(up, x); int count = snow ? 10 : 6;
            for (int i = 0; i < count; i++) { float a = i * Mathf.PI * 2 / count + UnityEngine.Random.value * .5f; var way = x * Mathf.Cos(a) + z * Mathf.Sin(a); Add(new Bit { Kind = snow ? Is.Snow : Is.Smoke, At = hits[best].point + up * .05f + way * (.22f * size), Speed = way * (1.1f + .5f * UnityEngine.Random.value) + up * (.35f + .3f * UnityEngine.Random.value), Life = .75f + .3f * UnityEngine.Random.value, Size = size * (snow ? .30f : .20f) }); }
        }
        /// A hot foot on snow: it glows for a moment, and smokes.
        internal void Print(Vector3 from, Vector3 ahead, Vector3 up, float side, float size)
        {
            if (ahead == Vector3.zero) return; var right = Vector3.Cross(up, ahead); from += right * (side * size);
            int n = Physics.RaycastNonAlloc(from, -up, hits, 1.1f * size, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), best = -1;
            for (int i = 0; i < n; i++) if (!hits[i].rigidbody && (best < 0 || hits[i].distance < hits[best].distance)) best = i;
            if (best < 0 || Vector3.Dot(hits[best].normal, up) < .6f || !Snowy(hits[best])) return;
            var plane = hits[best].normal; var at = hits[best].point + plane * .024f; ahead = Vector3.ProjectOnPlane(ahead, plane).normalized;
            Add(new Bit { Kind = Is.Print, At = at, Side = Vector3.Cross(plane, ahead) * (.11f * size), Up = ahead * (.17f * size), Life = 1.1f });
            for (int i = 0; i < 2; i++) Add(new Bit { Kind = Is.Smoke, At = at + plane * (.05f + .06f * i), Speed = plane * (.30f + .14f * i) + UnityEngine.Random.insideUnitSphere * .08f, Life = 1.3f + .5f * i, Size = size * .13f });
        }

        internal void Tick(HostSuitDrive d, bool shown, float dt)
        {
            if (!shown || alive <= 0) { if (drawn.enabled) { drawn.enabled = false; if (!shown) Clear(); } return; }
            if (gameObject.layer != d.gameObject.layer) gameObject.layer = d.gameObject.layer;
            float now = Time.unscaledTime; var up = d.Body.up; var eye = Camera.main; var right = eye ? eye.transform.right : Vector3.right; var top = eye ? eye.transform.up : Vector3.up;
            alive = 0; var middle = d.Body.position; var low = middle; var high = middle;
            for (int i = 0; i < Slots; i++)
            {
                ref var b = ref bits[i]; int v = i * 4; float age = now - b.Born, k = b.Life > 0 ? age / b.Life : 1;
                if (b.Kind == Is.Nothing || k >= 1 || k < 0) { b.Kind = Is.Nothing; for (int q = 0; q < 4; q++) { points[v + q] = middle; colours[v + q] = default; } continue; }
                alive++; Vector3 x, y; Color c; float kind;
                switch (b.Kind)
                {
                    case Is.Spark:
                        b.Speed += (up * .5f - b.Speed * 1.3f) * dt; b.Speed += new Vector3(Mathf.Sin(now * 9 + b.Seed * 40), 0, Mathf.Cos(now * 8 + b.Seed * 30)) * (1.6f * dt); b.At += b.Speed * dt;
                        // Drawn out along its way.
                        var way = Vector3.ProjectOnPlane(b.Speed, eye ? eye.transform.forward : Vector3.forward); float fast = Mathf.Min(way.magnitude, 3); way = fast > .05f ? way / fast : top;
                        float s = b.Size * (1 - .6f * k); x = Vector3.Cross(eye ? eye.transform.forward : Vector3.forward, way) * s; y = way * (s * (1 + .55f * fast));
                        c = Color.Lerp(new Color(1, .62f, .18f), new Color(1, .16f, .02f), k); c.a = 1 - k * k; kind = 1; break;
                    case Is.Snow:
                        b.Speed *= 1 - Mathf.Min(1, 2.6f * dt); b.Speed -= up * (.5f * dt); b.At += b.Speed * dt; float sw = b.Size * (.5f + 1.2f * k); x = right * sw; y = top * sw; c = new Color(.93f, .96f, 1, .55f * Mathf.Min(1, k * 9) * (1 - k)); kind = 2; break;
                    case Is.Smoke:
                        b.Speed *= 1 - Mathf.Min(1, 1.1f * dt); b.At += b.Speed * dt; float w = b.Size * (.55f + 1.5f * k); x = right * w; y = top * w; c = new Color(.52f, .50f, .54f, .42f * Mathf.Min(1, k * 6) * (1 - k)); kind = 2; break;
                    case Is.Print: x = b.Side; y = b.Up; c = new Color(1, .34f, .06f, .55f * (1 - k) * (1 - k)); kind = 0; break;
                    default:
                        b.Speed += (-up * .55f - b.Speed * 1.6f) * dt; b.At += (b.Speed + right * (Mathf.Sin(now * 2.1f + b.Seed * 9) * .22f)) * dt; float a = Mathf.Sin(now * 1.7f + b.Seed * 20) * 1.1f + b.Seed * 6;
                        x = (right * Mathf.Cos(a) + top * Mathf.Sin(a)) * b.Size; y = (top * Mathf.Cos(a) - right * Mathf.Sin(a)) * b.Size; c = new Color(.98f, .96f, .93f, Mathf.Min(1, (1 - k) * 3)); kind = 3; break;
                }
                points[v] = b.At - x - y; points[v + 1] = b.At - x + y; points[v + 2] = b.At + x + y; points[v + 3] = b.At + x - y;
                uv[v] = new Vector4(0, 0, kind, b.Seed); uv[v + 1] = new Vector4(0, 1, kind, b.Seed); uv[v + 2] = new Vector4(1, 1, kind, b.Seed); uv[v + 3] = new Vector4(1, 0, kind, b.Seed);
                colours[v] = colours[v + 1] = colours[v + 2] = colours[v + 3] = c; low = Vector3.Min(low, b.At); high = Vector3.Max(high, b.At);
            }
            if (drawn.enabled != alive > 0) drawn.enabled = alive > 0;
            if (alive == 0) return;
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            mesh.vertices = points; mesh.SetUVs(0, uv); mesh.colors32 = colours; var box = new Bounds(); box.SetMinMax(low - Vector3.one * .4f, high + Vector3.one * .4f); mesh.bounds = box;
        }
    }
}
