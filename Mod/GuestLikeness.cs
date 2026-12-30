using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    /// The robot's body in one piece. A guest is drawn from some fourteen stiff parts, a draw each and one more for every
    /// lamp near them. Seen by the dozen (the small world, a room full of people looked at from the globe) those parts are
    /// one mesh with a bone a part: the same triangles, the same paint, the same pose, only fewer draws. What is painted
    /// alike is drawn together, so nobody looks any different; what is not a plain part of the body (a costume with cloth of its
    /// own, the eyelids that come and go) stays by itself.
    static class GuestBody
    {
        sealed class Soup { internal Vector3[] At, Normal; internal Vector4[] Tangent; internal Vector2[] Uv; internal int[] Corners; }
        internal sealed class Shape { internal Mesh Mesh; internal int[] Leaders; }
        static readonly Dictionary<Mesh, Soup> read = new();
        static readonly Dictionary<long, Shape> shapes = new();
        static readonly int[] pictures = { Shader.PropertyToID("_AlbedoTexture"), Shader.PropertyToID("_NormalTexture"), Shader.PropertyToID("_EmissionTexture") };
        static readonly int[] colours = { Shader.PropertyToID("_AlbedoColor"), Shader.PropertyToID("_EmissionColor"), Shader.PropertyToID("_FresnelColor") };
        internal static bool Off; // for the test stand: every part by itself
        internal static int Read => read.Count;

        internal static bool Joins(MeshRenderer r, Mesh mesh)
        {
            var paint = r.sharedMaterial;
            if (Off || !paint || !paint.shader || paint.shader.name != "Hurtable/Hurtable" || mesh.subMeshCount != 1) return false;
            if (r.name.StartsWith("eyelid", StringComparison.Ordinal) || r.name.StartsWith("mesh_grabber", StringComparison.Ordinal)) return false;
            return Of(mesh) != null;
        }

        static long Paint(Material m)
        {
            long h = m.shader.GetInstanceID();
            h = h * 31 + m.name.GetHashCode();
            foreach (int k in pictures) { var t = m.HasProperty(k) ? m.GetTexture(k) : null; h = h * 31 + (t ? t.GetInstanceID() : 0); }
            foreach (int k in colours) h = h * 31 + (m.HasProperty(k) ? m.GetColor(k).GetHashCode() : 0);
            return h;
        }

        static readonly List<long> paints = new(); static readonly List<int> leaders = new(), groups = new();
        /// One mesh for these parts, bone i being part i; the same one for everybody made of the same parts painted in the same pattern.
        internal static Shape Join(List<(Mesh mesh, Material paint)> parts)
        {
            paints.Clear(); leaders.Clear(); groups.Clear();
            long key = 17;
            for (int i = 0; i < parts.Count; i++)
            {
                long p = Paint(parts[i].paint);
                int g = paints.IndexOf(p);
                if (g < 0) { g = paints.Count; paints.Add(p); leaders.Add(i); }
                groups.Add(g);
                key = unchecked((key * 1000003 ^ parts[i].mesh.GetInstanceID()) * 31 + g);
            }
            if (shapes.TryGetValue(key, out var shape) && shape.Mesh) return shape;
            var at = new List<Vector3>(); var normal = new List<Vector3>(); var tangent = new List<Vector4>(); var uv = new List<Vector2>(); var bones = new List<BoneWeight>();
            var corners = new List<int>[paints.Count];
            for (int g = 0; g < corners.Length; g++) corners[g] = new List<int>();
            for (int i = 0; i < parts.Count; i++)
            {
                var s = Of(parts[i].mesh); int first = at.Count;
                at.AddRange(s.At); normal.AddRange(s.Normal); tangent.AddRange(s.Tangent); uv.AddRange(s.Uv);
                var bone = new BoneWeight { boneIndex0 = i, weight0 = 1 };
                for (int k = 0; k < s.At.Length; k++) bones.Add(bone);
                foreach (int c in s.Corners) corners[groups[i]].Add(first + c);
            }
            var mesh = new Mesh { name = "Guest in one piece" };
            mesh.SetVertices(at); mesh.SetNormals(normal); mesh.SetTangents(tangent); mesh.SetUVs(0, uv);
            mesh.boneWeights = bones.ToArray();
            var binds = new Matrix4x4[parts.Count]; for (int i = 0; i < binds.Length; i++) binds[i] = Matrix4x4.identity;
            mesh.bindposes = binds;
            mesh.subMeshCount = corners.Length;
            for (int g = 0; g < corners.Length; g++) mesh.SetTriangles(corners[g], g, false);
            mesh.bounds = Reach;
            shapes[key] = shape = new Shape { Mesh = mesh, Leaders = leaders.ToArray() };
            return shape;
        }
        internal static readonly Bounds Reach = new(new Vector3(0, .8f, 0), Vector3.one * 3.2f);

        // The game ships these meshes for drawing only; what the graphics card has is read back, once a mesh.
        static Soup Of(Mesh mesh)
        {
            if (read.TryGetValue(mesh, out var known)) return known;
            Soup soup = null;
            try { soup = Fetch(mesh); }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] " + mesh.name + " stays by itself: " + e.Message); }
            return read[mesh] = soup;
        }
        static Soup Fetch(Mesh mesh)
        {
            var s = new Soup();
            if (mesh.isReadable) (s.At, s.Normal, s.Tangent, s.Uv, s.Corners) = (mesh.vertices, mesh.normals, mesh.tangents, mesh.uv, mesh.triangles);
            else
            {
                int n = mesh.vertexCount;
                var streams = new byte[mesh.vertexBufferCount][]; var stride = new int[streams.Length];
                for (int i = 0; i < streams.Length; i++)
                {
                    using var b = mesh.GetVertexBuffer(i);
                    stride[i] = b.stride; streams[i] = new byte[b.stride * b.count]; b.GetData(streams[i]);
                }
                float[] Take(VertexAttribute what, int want)
                {
                    if (!mesh.HasVertexAttribute(what)) return null;
                    int stream = mesh.GetVertexAttributeStream(what), from = mesh.GetVertexAttributeOffset(what), size = Mathf.Min(want, mesh.GetVertexAttributeDimension(what));
                    var form = mesh.GetVertexAttributeFormat(what); var bytes = streams[stream]; var to = new float[n * want];
                    for (int v = 0; v < n; v++) for (int k = 0; k < size; k++)
                    {
                        int o = v * stride[stream] + from;
                        to[v * want + k] = form switch
                        {
                            VertexAttributeFormat.Float32 => BitConverter.ToSingle(bytes, o + 4 * k),
                            VertexAttributeFormat.Float16 => Mathf.HalfToFloat(BitConverter.ToUInt16(bytes, o + 2 * k)),
                            VertexAttributeFormat.SNorm16 => Mathf.Max(-1, BitConverter.ToInt16(bytes, o + 2 * k) / 32767f),
                            VertexAttributeFormat.UNorm16 => BitConverter.ToUInt16(bytes, o + 2 * k) / 65535f,
                            VertexAttributeFormat.SNorm8 => Mathf.Max(-1, (sbyte)bytes[o + k] / 127f),
                            VertexAttributeFormat.UNorm8 => bytes[o + k] / 255f,
                            _ => throw new NotSupportedException(form.ToString())
                        };
                    }
                    return to;
                }
                Vector3[] Threes(float[] f) { var a = new Vector3[n]; if (f != null) for (int i = 0; i < n; i++) a[i] = new Vector3(f[3 * i], f[3 * i + 1], f[3 * i + 2]); return a; }
                s.At = Threes(Take(VertexAttribute.Position, 3)); s.Normal = Threes(Take(VertexAttribute.Normal, 3));
                var t4 = Take(VertexAttribute.Tangent, 4); s.Tangent = new Vector4[n]; if (t4 != null) for (int i = 0; i < n; i++) s.Tangent[i] = new Vector4(t4[4 * i], t4[4 * i + 1], t4[4 * i + 2], t4[4 * i + 3]);
                var t2 = Take(VertexAttribute.TexCoord0, 2); s.Uv = new Vector2[n]; if (t2 != null) for (int i = 0; i < n; i++) s.Uv[i] = new Vector2(t2[2 * i], t2[2 * i + 1]);
                var sub = mesh.GetSubMesh(0);
                if (sub.topology != MeshTopology.Triangles) throw new NotSupportedException(sub.topology.ToString());
                using var index = mesh.GetIndexBuffer();
                var raw = new byte[index.stride * index.count]; index.GetData(raw);
                s.Corners = new int[sub.indexCount];
                for (int i = 0; i < s.Corners.Length; i++)
                    s.Corners[i] = sub.baseVertex + (index.stride == 2 ? BitConverter.ToUInt16(raw, 2 * (sub.indexStart + i)) : BitConverter.ToInt32(raw, 4 * (sub.indexStart + i)));
            }
            int all = s.At?.Length ?? 0;
            if (all == 0 || s.Corners.Length == 0) throw new InvalidOperationException("empty");
            if (s.Normal.Length != all) s.Normal = new Vector3[all];
            if (s.Tangent.Length != all) s.Tangent = new Vector4[all];
            if (s.Uv.Length != all) s.Uv = new Vector2[all];
            foreach (int c in s.Corners) if ((uint)c >= all) throw new InvalidOperationException("corner " + c + " of " + all);
            var box = mesh.bounds; box.Expand(.02f + box.size.magnitude * .02f);
            foreach (var p in s.At) if (!box.Contains(p)) throw new InvalidOperationException("read back wrong");
            return s;
        }
        /// The robot's own parts, read back ahead of need.
        internal static void Foresee()
        {
            var robot = NativeGuestView.Template(); if (!robot) return;
            foreach (var r in robot.GetComponentsInChildren<MeshRenderer>(true)) if (r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh) Joins(r, f.sharedMesh);
        }
        internal static void Release() { foreach (var s in shapes.Values) if (s.Mesh) UnityEngine.Object.Destroy(s.Mesh); shapes.Clear(); read.Clear(); }

        internal static SkinnedMeshRenderer Skin(GameObject on, Transform root)
        {
            var r = on.AddComponent<SkinnedMeshRenderer>();
            r.rootBone = root; r.quality = SkinQuality.Bone1; r.updateWhenOffscreen = false; r.skinnedMotionVectors = false;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return r;
        }
    }

    /// Somebody small: the real guest's own parts once more (the meshes and the paint are shared, not copied), each where the
    /// real one has it, on a stand that can be put anywhere at any size. Costume, hat, cape, colours, pose, the turn of the
    /// head and what is held are therefore those of the guest, this very frame.
    sealed class GuestLikeness
    {
        sealed class Piece
        {
            internal MeshRenderer From, Own; internal MeshFilter Shape; internal Transform Real, Bone;
            internal Mesh Mesh; internal Material Paint; internal bool Joined, On; internal Vector3 Scale; internal float Reach;
        }
        static readonly List<MeshRenderer> found = new(), all = new();
        static readonly List<(Mesh, Material)> joined = new();
        static MaterialPropertyBlock block;
        readonly List<Piece> pieces = new();
        readonly GameObject stand;
        Transform anchor;
        SkinnedMeshRenderer body;
        internal bool Ready => pieces.Count > 0;
        internal int Draws { get { int n = 0; foreach (var p in pieces) if (!p.Joined && p.On && p.Own.enabled) n++; return n + (body && body.enabled ? body.sharedMaterials.Length : 0); } }

        internal GuestLikeness(Transform parent)
        {
            stand = new GameObject("Guest in small"); stand.transform.SetParent(parent, false); stand.SetActive(false);
        }
        internal void Show(bool on) { if (stand && stand.activeSelf != on) stand.SetActive(on); }
        internal void Release() { if (stand) UnityEngine.Object.Destroy(stand); pieces.Clear(); body = null; }

        /// A few times a second: what the guest is made of now. "held": what is in their hand, drawn apart from them.
        internal void Look(Transform from, Transform held, Transform carried, float pixels)
        {
            anchor = from; all.Clear();
            from.GetComponentsInChildren(true, all);
            if (held) { held.GetComponentsInChildren(true, found); all.AddRange(found); }
            if (carried) { carried.GetComponentsInChildren(true, found); all.AddRange(found); }
            int n = 0; bool same = true;
            foreach (var r in all)
            {
                var mesh = r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null;
                if (!mesh || !r.sharedMaterial) continue;
                if (n >= pieces.Count || pieces[n].From != r || pieces[n].Mesh != mesh) { same = false; break; }
                n++;
            }
            if (!same || n != pieces.Count) Build();
            else foreach (var p in pieces) if (p.From.sharedMaterial != p.Paint) { p.Paint = p.From.sharedMaterial; if (p.Own) p.Own.sharedMaterials = p.From.sharedMaterials; }
            Join();
            // What would be less than a dot is not drawn.
            foreach (var p in pieces) if (p.Own) p.Own.enabled = !p.Joined && p.Reach * Mathf.Max(p.Scale.x, Mathf.Max(p.Scale.y, p.Scale.z)) * pixels > .8f;
        }
        void Build()
        {
            foreach (var p in pieces) if (p.Bone) UnityEngine.Object.Destroy(p.Bone.gameObject);
            pieces.Clear();
            foreach (var r in all)
            {
                var mesh = r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null;
                if (!mesh || !r.sharedMaterial) continue;
                var go = new GameObject(r.name); go.transform.SetParent(stand.transform, false);
                var p = new Piece { From = r, Real = r.transform, Bone = go.transform, Mesh = mesh, Paint = r.sharedMaterial, Reach = mesh.bounds.size.magnitude, Scale = Vector3.one, On = true };
                p.Shape = go.AddComponent<MeshFilter>(); p.Shape.sharedMesh = mesh;
                p.Own = go.AddComponent<MeshRenderer>(); p.Own.sharedMaterials = r.sharedMaterials;
                p.Own.shadowCastingMode = ShadowCastingMode.Off; p.Own.receiveShadows = false; p.Own.reflectionProbeUsage = r.reflectionProbeUsage;
                pieces.Add(p);
            }
            if (body) body.enabled = false;
            pattern = 0;
        }
        long pattern;
        void Join()
        {
            joined.Clear(); long now = 7;
            foreach (var p in pieces)
            {
                // A local Grinch uses a per-renderer tint. Keep these parts separate
                // so the miniature copies the block along with the native enamel.
                p.Joined = p.From && p.From.enabled && p.From.gameObject.activeInHierarchy &&
                    GuestBody.Joins(p.From, p.Mesh) && !GrinchPaint.Applied(p.From, block ??= new MaterialPropertyBlock());
                if (p.Joined) joined.Add((p.Mesh, p.Paint));
            }
            if (joined.Count < 4) { foreach (var p in pieces) p.Joined = false; if (body) body.enabled = false; pattern = 0; return; }
            var shape = GuestBody.Join(joined);
            foreach (var p in pieces) if (p.Joined) now = unchecked(now * 31 + p.From.GetInstanceID());
            now = unchecked(now * 31 + shape.Mesh.GetInstanceID());
            if (!body) body = GuestBody.Skin(stand, stand.transform);
            body.enabled = true;
            if (now != pattern)
            {
                pattern = now;
                var bones = new Transform[joined.Count]; int k = 0;
                foreach (var p in pieces) if (p.Joined) bones[k++] = p.Bone;
                body.sharedMesh = shape.Mesh; body.bones = bones; body.localBounds = GuestBody.Reach;
            }
            var paint = new Material[shape.Leaders.Length];
            for (int g = 0; g < paint.Length; g++) paint[g] = joined[shape.Leaders[g]].Item2;
            body.sharedMaterials = paint;
        }

        /// Every frame: where they stand in their parent's metres, which way, how large.
        internal void Pose(Vector3 at, Quaternion turn, float size)
        {
            if (!anchor || size <= 0) { Show(false); return; }
            var t = stand.transform; t.localPosition = at; t.localRotation = turn; t.localScale = Vector3.one * size;
            anchor.GetPositionAndRotation(out var foot, out var facing);
            var back = Quaternion.Inverse(facing); float unit = 1 / Mathf.Max(.0001f, anchor.lossyScale.y);
            int turnOf = Time.frameCount;
            foreach (var p in pieces)
            {
                // (What is not shown on the guest, the lids of open eyes, the claw of an empty hand, is asked for every few frames.)
                if (!p.On && (turnOf++ & 3) != 0) continue;
                bool on = p.From && p.From.enabled && p.From.gameObject.activeInHierarchy;
                if (on)
                {
                    p.Real.GetPositionAndRotation(out var where, out var way);
                    var scale = p.Real.lossyScale * unit;
                    p.Bone.SetLocalPositionAndRotation(back * (where - foot) * unit, back * way);
                    if (scale != p.Scale || !p.On) { p.Scale = scale; p.Bone.localScale = scale; }
                    if (!p.Joined && p.Own.enabled && p.From.HasPropertyBlock()) { block ??= new MaterialPropertyBlock(); p.From.GetPropertyBlock(block); p.Own.SetPropertyBlock(block); }
                }
                if (on == p.On) continue;
                p.On = on;
                if (p.Joined) { if (!on) p.Bone.localScale = Vector3.zero; }
                else p.Bone.gameObject.SetActive(on);
            }
            Show(true);
        }
    }

    /// Guests drawn at their true place and size, but from so far, or so many at once, that their bodies are drawn in one
    /// piece: the real guest stays, only the parts of the body give way to the joined ones, which hang on the same bones. Costumes are the
    /// guest's own. (They used to be a simpler figure.)
    sealed class GuestsAfar
    {
        sealed class Held { internal NativeGuestView Guest; internal SkinnedMeshRenderer Body; internal readonly List<Renderer> Off = new(); internal long Pattern; internal float Again; internal bool Secret, One; }
        static readonly List<Renderer> parts = new();
        static readonly List<(Mesh, Material)> joined = new();
        static readonly List<Transform> bones = new();
        readonly Dictionary<int, Held> held = new();
        readonly List<int> gone = new();
        readonly Transform parent;
        internal GuestsAfar(Transform under) => parent = under;
        internal int Count => held.Count;
        internal bool Has(int actor) => held.ContainsKey(actor);

        /// "seen": near enough to be drawn at all.
        internal void Take(int actor, NativeGuestView guest, bool seen)
        {
            if (!held.TryGetValue(actor, out var h) || h.Guest != guest) { Whole(actor); held[actor] = h = new Held { Guest = guest }; }
            else if (Time.unscaledTime < h.Again && h.Secret == !seen) return;
            h.Again = Time.unscaledTime + .4f + .01f * (actor % 20);
            var row = NativeCabaretClient.PlayerRow(actor);
            h.Secret = !seen || PartyGame.Concealed(actor) || row == null || (bool?)row["removed"] == true || (bool?)row["role"]?["hidden"] == true || (bool?)row["role"]?["flying"] == true;
            Back(h);
            joined.Clear(); bones.Clear();
            guest.GetComponentsInChildren(true, parts);
            if (!h.Secret)
                foreach (var r in parts)
                    if (r is MeshRenderer m && m.enabled && !m.forceRenderingOff && m.gameObject.activeInHierarchy && m.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh && GuestBody.Joins(m, f.sharedMesh))
                    { joined.Add((f.sharedMesh, m.sharedMaterial)); bones.Add(m.transform); }
            bool one = h.One = joined.Count >= 4; int k = 0;
            foreach (var r in parts)
            {
                bool body = one && k < bones.Count && r.transform == bones[k]; if (body) k++;
                if (r.forceRenderingOff || !h.Secret && !body && r is MeshRenderer) continue;
                r.forceRenderingOff = true; h.Off.Add(r);
            }
            if (!one) { if (h.Body) h.Body.enabled = false; return; }
            if (!h.Body)
            {
                var go = new GameObject("Guest in one piece") { layer = guest.gameObject.layer }; go.transform.SetParent(parent, false);
                h.Body = GuestBody.Skin(go, guest.transform);
            }
            var shape = GuestBody.Join(joined);
            long now = shape.Mesh.GetInstanceID(); foreach (var b in bones) now = unchecked(now * 31 + b.GetInstanceID());
            if (now != h.Pattern) { h.Pattern = now; h.Body.sharedMesh = shape.Mesh; h.Body.bones = bones.ToArray(); h.Body.localBounds = GuestBody.Reach; }
            var paint = new Material[shape.Leaders.Length]; for (int g = 0; g < paint.Length; g++) paint[g] = joined[shape.Leaders[g]].Item2;
            h.Body.sharedMaterials = paint; h.Body.enabled = true;
        }
        static void Back(Held h) { foreach (var r in h.Off) if (r) r.forceRenderingOff = false; h.Off.Clear(); }
        /// Drawn as everywhere else again.
        internal void Whole(int actor)
        {
            if (!held.TryGetValue(actor, out var h)) return;
            Back(h); if (h.Body) UnityEngine.Object.Destroy(h.Body.gameObject);
            held.Remove(actor);
        }
        /// Every frame: whoever left, or stopped being drawn, takes the joined body along.
        internal void Tick()
        {
            gone.Clear();
            foreach (var pair in held)
            {
                var h = pair.Value;
                if (!h.Guest) gone.Add(pair.Key);
                else if (h.Body) { bool on = !h.Secret && h.One && h.Guest.gameObject.activeInHierarchy; if (h.Body.enabled != on) h.Body.enabled = on; }
            }
            foreach (int actor in gone) Whole(actor);
        }
        internal void Clear() { gone.Clear(); gone.AddRange(held.Keys); foreach (int actor in gone) Whole(actor); gone.Clear(); }
    }
}
