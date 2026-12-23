using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The small world within the world shows who is in the large one: a little robot for every guest inside, where they
    // stand, the way up they stand, in their own colour, walking as they walk. Nothing is sent for it: every guest's place
    // is known to every client already.
    //
    // All the figures are one mesh and one draw, moved in arrays that are kept from frame to frame. They hang on the
    // model's own transform, so its turning, rolling and unfolding are theirs too. Nothing is made before the model has
    // opened for the first time.
    internal sealed partial class Places
    {
        sealed class MiniatureGuests
        {
            const float Tall = 3.1f;          // how much larger than life they are, so as to be seen at all
            const float Apart = 1.5f, Far = 4.2f; // elbow room in the model's metres, and how far a crowd may push one off
            const int Most = 64;

            sealed class Figure
            {
                internal int Actor;
                internal bool Here, Secret, Low, Placed;
                internal float Shown, Phase, Pace, NextLook;
                internal Vector3 At, Up, Push, Real;
                internal Quaternion Turn;
                internal int Body = -1, Head = -1, Hat = -1;
                internal float HatWide = 1, HatTall = 1, Crowd;
            }

            readonly Places room;
            readonly Transform model;
            readonly Vector3 pivot;
            readonly Dictionary<int, Figure> known = new();
            readonly List<Figure> shown = new();
            MeshRenderer draw, rooms;
            Mesh mesh;
            Vector3[] points;
            Vector2[] uv;
            int made;
            Material paint;

            internal int Count => shown.Count;
            // The same little robots elsewhere (WinterGlassLife.cs): whom to show, where, and how large.
            internal Func<Vector3, bool> Here;
            internal Func<int, bool> Who;
            internal Func<Vector3, Vector3> Where;
            internal float Size = Tall;
            internal Color Shade = Color.white;
            internal void Hide() { if (draw && !draw.forceRenderingOff) draw.forceRenderingOff = true; }
            internal void Release() { if (mesh) Destroy(mesh); if (paint) { Destroy(paint.mainTexture); Destroy(paint); } }

            internal MiniatureGuests(Places places, Transform model, Vector3 pivot)
            {
                room = places;
                this.model = model;
                this.pivot = pivot;
            }

            // ---- where: the model has the flights, the study on the wall and the village at their true proportions. The
            // rooms at the top are drawn closer to it, and the gear tunnel, eighty metres long, as a short loop.
            internal static Vector3 Fit(Vector3 q)
            {
                if (q.y > 0) q.y = q.y < 6.48f ? q.y * .525f : 3.4f + (q.y - 6.48f);
                else if (q.z > 16.8f && q.y > -28.5f && q.y < -15.5f && Mathf.Abs(q.x - 4.5f) < 5.8f) q.z = 16.8f + (q.z - 16.8f) * .085f;
                return q;
            }

            // ---- the little robot: a barrel of a body, half a ball of a head, two eyes, arms and legs
            const int Torso = 0, Skull = 1, LeftLeg = 2, RightLeg = 3, LeftArm = 4, RightArm = 5, Cap = 6;
            const int InkBody = 0, InkHead = 1, InkWhite = 2, InkDark = 3, InkHat = 4, InkTrim = 5;
            static Vector3[] form; static byte[] part, ink, shade; static int[] corners;
            static readonly Vector3[] Joint = { default, default, new(-.12f,.36f,0), new(.12f,.36f,0), new(-.27f,.86f,0), new(.27f,.86f,0), new(0,1.36f,0) };

            static void Shape()
            {
                if (form != null) return;
                var v = new List<Vector3>(); var p = new List<byte>(); var k = new List<byte>(); var s = new List<byte>(); var t = new List<int>();
                void Turned(int which, int colour, int sides, params (float y, float r, int light)[] rings)
                {
                    int first = v.Count;
                    foreach (var (y, r, light) in rings)
                        for (int i = 0; i < sides; i++)
                        {
                            float a = 2 * Mathf.PI * i / sides;
                            v.Add(new Vector3(r * Mathf.Sin(a), y, r * Mathf.Cos(a)));
                            p.Add((byte)which); k.Add((byte)colour);
                            // Lit a little from the front and above, once and for all.
                            s.Add((byte)Mathf.Clamp(light + Mathf.RoundToInt(1.4f * Mathf.Cos(a - .6f)), 0, 7));
                        }
                    for (int j = 0; j + 1 < rings.Length; j++)
                        for (int i = 0; i < sides; i++)
                        {
                            int a = first + j * sides + i, b = first + j * sides + (i + 1) % sides, c = a + sides, d = b + sides;
                            t.Add(a); t.Add(b); t.Add(c); t.Add(b); t.Add(d); t.Add(c);
                        }
                    int top = first + (rings.Length - 1) * sides;
                    for (int i = 1; i + 1 < sides; i++) { t.Add(top); t.Add(top + i); t.Add(top + i + 1); }
                }
                void Limb(int which, Vector3 centre, Vector3 half, int light)
                {
                    int n = v.Count;
                    for (int i = 0; i < 8; i++)
                    {
                        v.Add(centre + new Vector3((i & 1) == 0 ? -half.x : half.x, (i & 2) == 0 ? -half.y : half.y, (i & 4) == 0 ? -half.z : half.z));
                        p.Add((byte)which); k.Add(InkBody); s.Add((byte)Mathf.Clamp(light + ((i & 2) == 0 ? -1 : 1) + ((i & 4) == 0 ? -1 : 1), 0, 7));
                    }
                    int[] f = { 0,2,1, 1,2,3, 4,5,6, 5,7,6, 0,1,4, 1,5,4, 2,6,3, 3,6,7, 0,4,2, 2,4,6, 1,3,5, 3,7,5 };
                    foreach (int i in f) t.Add(n + i);
                }
                void Eye(float x)
                {
                    foreach (var (r, z, colour) in new[] { (.085f, .245f, InkWhite), (.038f, .262f, InkDark) })
                    {
                        int n = v.Count;
                        for (int i = 0; i < 5; i++)
                        {
                            float a = 2 * Mathf.PI * i / 5;
                            v.Add(new Vector3(x + r * Mathf.Sin(a), 1.2f + r * Mathf.Cos(a), z));
                            p.Add(Skull); k.Add((byte)colour); s.Add(7);
                        }
                        for (int i = 1; i < 4; i++) { t.Add(n); t.Add(n + i + 1); t.Add(n + i); t.Add(n); t.Add(n + i); t.Add(n + i + 1); }
                    }
                }
                Turned(Torso, InkBody, 8, (.34f,.2f,2), (.46f,.27f,3), (.9f,.26f,5), (1.02f,.2f,5));
                Turned(Skull, InkHead, 8, (1.04f,.23f,3), (1.24f,.25f,5), (1.38f,.17f,6), (1.44f,.06f,7));
                Eye(-.1f); Eye(.1f);
                for (int side = -1; side <= 1; side += 2)
                {
                    Limb(side < 0 ? LeftLeg : RightLeg, new Vector3(side * .12f, .18f, .02f), new Vector3(.07f, .18f, .1f), 2);
                    Limb(side < 0 ? LeftArm : RightArm, new Vector3(side * .315f, .66f, .02f), new Vector3(.05f, .22f, .06f), 4);
                }
                Turned(Cap, InkTrim, 6, (1.36f,.23f,6), (1.43f,.23f,7));
                Turned(Cap, InkHat, 6, (1.43f,.2f,4), (1.62f,.1f,6), (1.78f,.02f,7));
                form = v.ToArray(); part = p.ToArray(); ink = k.ToArray(); shade = s.ToArray(); corners = t.ToArray();
            }

            // ---- colour: one small picture, a row a colour and eight shades of it along the row
            static readonly Color[] Fixed =
            {
                new(.96f,.96f,.92f), new(.06f,.07f,.1f), new(.86f,.16f,.15f), new(.2f,.62f,.32f), new(.25f,.5f,.9f), new(1f,.76f,.27f), new(.2f,.8f,.78f)
            };
            const int White = 0, Dark = 1, Red = 2, Green = 3, Blue = 4, Gold = 5, Teal = 6;
            int palette, rows;
            Vector2 Paint(int row, int light) => new((light + .5f) / 8, (row + .5f) / rows);

            void Colours()
            {
                var colours = MetaManager.instance ? MetaManager.instance.colors : null;
                palette = colours != null ? Mathf.Clamp(colours.Count, 1, 240) : 1;
                rows = palette + Fixed.Length;
                var picture = new Texture2D(8, rows, TextureFormat.RGB24, false) { name = "Little robots", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < rows; y++)
                {
                    Color c = y >= palette ? Fixed[y - palette] : colours != null && colours.Count > y && colours[y] ? colours[y].color : new Color(.7f, .72f, .76f);
                    // The darkest robots would be holes in the night sky.
                    if (y < palette) c = Color.Lerp(c, new Color(.5f, .55f, .66f), .3f * (1 - Mathf.Max(c.r, Mathf.Max(c.g, c.b))));
                    for (int x = 0; x < 8; x++) picture.SetPixel(x, y, Color.Lerp(c * .34f, Color.Lerp(c, Color.white, .1f), x / 7f));
                }
                picture.Apply(false, true);
                room.owned.Add(picture);
                paint = new Material(room.tideWheels[0].GetComponent<MeshRenderer>().sharedMaterial) { name = "Little robots", mainTexture = picture };
                if (paint.HasProperty("_Color")) paint.SetColor("_Color", Color.black);
                if (paint.HasProperty("_EmissionMap")) paint.SetTexture("_EmissionMap", picture);
                if (paint.HasProperty("_EmissionColor")) paint.SetColor("_EmissionColor", Shade * 1.25f);
                room.owned.Add(paint);
            }

            MeshRenderer Piece(string name, Mesh shape)
            {
                room.owned.Add(shape);
                var go = new GameObject(name);
                go.transform.SetParent(model, false);
                go.AddComponent<MeshFilter>().sharedMesh = shape;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = paint;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                r.forceRenderingOff = true;
                if (Where == null) room.below.Add(r);
                return r;
            }

            void Make()
            {
                Shape();
                Colours();
                mesh = new Mesh { name = "Little robots", indexFormat = IndexFormat.UInt32 };
                mesh.MarkDynamic();
                draw = Piece("Guests in miniature", mesh);
                if (Where == null) Rooms();
            }

            // The study, the archive and the tunnel are not in the model: three outlines in brass, for whoever is there.
            void Rooms()
            {
                var v = new List<Vector3>(); var c = new List<Vector2>(); var t = new List<int>();
                var gold = Paint(palette + Gold, 4);
                void Bar(Vector3 a, Vector3 b, float w = .1f)
                {
                    int n = v.Count;
                    var along = (b - a).normalized;
                    var x = Vector3.Cross(Mathf.Abs(along.y) > .9f ? Vector3.right : Vector3.up, along).normalized * w;
                    var y = Vector3.Cross(along, x);
                    foreach (var end in new[] { a, b }) { v.Add(end + x); v.Add(end + y); v.Add(end - x); v.Add(end - y); }
                    for (int i = 0; i < 4; i++)
                    {
                        c.Add(gold); c.Add(gold);
                        int p = n + i, q = n + (i + 1) % 4;
                        t.Add(p); t.Add(p + 4); t.Add(q); t.Add(q); t.Add(p + 4); t.Add(q + 4);
                    }
                }
                void Outline(float y, float x, float z0, float z1)
                {
                    Vector3 a = new(-x, y, z0), b = new(x, y, z0), d = new(x, y, z1), e = new(-x, y, z1);
                    Bar(a, b); Bar(b, d); Bar(d, e); Bar(e, a);
                }
                Outline(0, 6, -9.12f, 2.88f);
                Outline(3.4f, 3.75f, -6.92f, .98f);
                Bar(new Vector3(0, 0, -3.12f), new Vector3(0, 3.4f, -3.12f), .16f);
                Bar(new Vector3(0, -6, 0), new Vector3(0, 0, 0), .16f);
                // The tunnel's belt, seen from its side.
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 before = default;
                    for (int i = 0; i <= 20; i++)
                    {
                        float a = Mathf.PI * (i / 20f), run = 93 + 5 * Mathf.Sin(a);
                        var p = Fit(new Vector3(4.5f + side * 1.55f, -22 - 5 * Mathf.Cos(a), run));
                        if (i == 0) Bar(new Vector3(p.x, p.y, 16.8f), p); else Bar(before, p);
                        before = p;
                    }
                    Bar(before, Fit(new Vector3(4.5f + side * 1.55f, -17, 40)));
                }
                for (int i = 0; i < v.Count; i++) v[i] -= pivot;
                var shape = new Mesh { name = "Rooms in miniature" };
                shape.SetVertices(v); shape.SetUVs(0, c); shape.SetTriangles(t, 0);
                shape.RecalculateBounds();
                shape.UploadMeshData(true);
                rooms = Piece("Rooms in miniature", shape);
            }

            void Room(int figures)
            {
                if (figures <= made) return;
                int n = form.Length;
                made = Mathf.Min(Most, (figures + 7) / 8 * 8);
                Array.Resize(ref points, made * n);
                Array.Resize(ref uv, made * n);
                var t = new int[made * corners.Length];
                for (int f = 0; f < made; f++) for (int i = 0; i < corners.Length; i++) t[f * corners.Length + i] = f * n + corners[i];
                mesh.Clear();
                mesh.SetVertices(points);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(t, 0, false);
                mesh.bounds = new Bounds(new Vector3(0, 3, 0), new Vector3(60, 80, 70));
                foreach (var figure in shown) figure.Body = -1; // painted anew
            }

            // ---- who
            void Look(Figure f, NativeGuestView guest)
            {
                var row = NativeCabaretClient.PlayerRow(f.Actor);
                f.Secret = PartyGame.Concealed(f.Actor) || row == null || (bool?)row["removed"] == true ||
                    (bool?)row["role"]?["hidden"] == true || (bool?)row["role"]?["flying"] == true;
                if (row == null) return;
                f.Low = (bool?)row["crouched"] == true;
                var code = (string)row["colors"];
                int body = Mathf.Min(NativeGuestView.ColourAt(code, false), palette - 1), head = Mathf.Min(NativeGuestView.ColourAt(code, true), palette - 1);
                int preset = (int?)row["costume"] ?? 0, hat = -1;
                if (((int?)row["finery"] ?? 0) > 1) hat = palette + Gold;
                else if (ChristmasWardrobe.Exists(preset)) hat = palette + ChristmasWardrobe.Category(preset) switch { 2 => Teal, 3 => Blue, 4 => Gold, _ => preset % 3 == 0 ? Green : preset % 3 == 1 ? Red : White };
                // How wide and how high, off the hat they wear.
                if (guest)
                {
                    Bounds all = default; bool any = false;
                    foreach (var piece in guest.Headwear) if (piece) { if (any) all.Encapsulate(piece.bounds); else { all = piece.bounds; any = true; } }
                    if (any)
                    {
                        var up = guest.transform.up;
                        float high = Vector3.Dot(new Vector3(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z)), all.size);
                        float wide = (all.size.x + all.size.y + all.size.z - high) * .5f;
                        f.HatTall = Mathf.Clamp(high / .42f, .5f, 1.7f);
                        f.HatWide = Mathf.Clamp(wide / .5f, .75f, 1.6f);
                    }
                }
                if (body == f.Body && head == f.Head && hat == f.Hat) return;
                f.Body = body; f.Head = head; f.Hat = hat;
                repaint = true;
            }
            bool repaint;

            void Stand(int actor, NativeGuestView guest, bool inside, Vector3 feet, Quaternion turn, float dt)
            {
                if (!known.TryGetValue(actor, out var f))
                {
                    if (!inside || known.Count >= Most) return;
                    known.Add(actor, f = new Figure { Actor = actor, Phase = actor * 1.7f });
                }
                f.Here = true;
                if (Time.unscaledTime >= f.NextLook) { f.NextLook = Time.unscaledTime + .4f + .01f * (actor % 10); Look(f, guest); }
                // A secret is a secret at once; coming and going is soft.
                if (f.Secret) f.Shown = 0;
                else f.Shown = Mathf.MoveTowards(f.Shown, inside ? 1 : 0, dt * 2.2f);
                if (!inside && f.Shown <= 0) { f.Placed = false; return; }
                var q = Where != null ? Where(feet) : room.doorFrame.InverseTransformPoint(feet) - room.lipAt;
                if (!inside) q = f.Real; // it fades where it went out
                float step = f.Placed ? (q - f.Real).magnitude : 0;
                if (step > 3) step = 0;
                f.Pace = Mathf.Lerp(f.Pace, dt > 0 ? step / dt : 0, 1 - Mathf.Exp(-9 * dt));
                f.Phase += Mathf.Min(f.Pace, 6) * dt * 3.4f;
                f.Real = q;
                f.At = Where != null ? q : Fit(q) - pivot;
                if (Where != null) f.Pace = Mathf.Min(f.Pace * (Size < .5f ? GlassScale : 1), 6);
                f.Turn = Quaternion.Inverse(room.doorFrame.rotation) * turn;
                f.Up = f.Turn * Vector3.up;
                if (!f.Placed) { f.Placed = true; f.Push = default; }
            }

            /// Once a frame while the model is open. dt and all else come from the frame; nothing here is kept in lists anew.
            internal void Draw()
            {
                if (draw == null) Make();
                if (rooms) rooms.forceRenderingOff = false;
                float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
                foreach (var pair in known) pair.Value.Here = false;
                var guests = NativeCabaretClient.Guests;
                if (guests != null)
                    foreach (var pair in guests)
                    {
                        var guest = pair.Value;
                        if (!guest || !guest.Valid || !guest.gameObject.activeInHierarchy) continue;
                        Stand(pair.Key, guest, Who != null ? Who(pair.Key) : Here != null ? Here(guest.transform.position) : guest.InsideNow && !BehindGlass(guest.transform.position) && !LibraryGravity.Workshop(room.doorFrame.InverseTransformPoint(guest.transform.position) - room.lipAt), guest.transform.position, guest.transform.rotation, dt);
                    }
                var pc = PlayerController.instance;
                var camera = Camera.main;
                if (Where == null && pc && pc.rb && camera && NativeCabaretClient.Active)
                {
                    var axes = LibraryGravity.Frame(pc.rb.position);
                    var ahead = Vector3.ProjectOnPlane(camera.transform.forward, axes * Vector3.up);
                    if (ahead.sqrMagnitude < 1e-4f) ahead = axes * Vector3.forward;
                    Stand(CabaretNetwork.Actor, null, room.inLibrary, pc.rb.position, Quaternion.LookRotation(ahead, axes * Vector3.up), dt);
                }
                int before = shown.Count;
                shown.Clear();
                foreach (var pair in known)
                {
                    var f = pair.Value;
                    if (!f.Here) f.Shown = Mathf.MoveTowards(f.Shown, 0, dt * 2.2f);
                    if (f.Shown > 0 && !f.Secret && f.Placed && f.Body >= 0) shown.Add(f);
                    else if (!f.Here) gone.Add(pair.Key);
                }
                foreach (int actor in gone) known.Remove(actor);
                gone.Clear();
                draw.forceRenderingOff = shown.Count == 0;
                if (shown.Count == 0) return;
                Room(shown.Count);
                if (Where == null) MakeRoom(dt);
                if (before != shown.Count || repaint || order != Order()) { order = Order(); repaint = false; Repaint(); }
                for (int i = 0; i < shown.Count; i++) Pose(shown[i], i * form.Length);
                for (int i = shown.Count * form.Length; i < points.Length; i++) points[i] = default;
                mesh.SetVertices(points, 0, points.Length, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            }
            readonly List<int> gone = new();
            int order;
            int Order()
            {
                int h = shown.Count;
                foreach (var f in shown) h = unchecked(h * 397 ^ f.Actor);
                return h;
            }

            // Friends in one spot stand round it, not in one another.
            void MakeRoom(float dt)
            {
                float ease = 1 - Mathf.Exp(-7 * dt);
                for (int i = 0; i < shown.Count; i++)
                {
                    var f = shown[i];
                    Vector3 away = default;
                    float crowd = 0;
                    for (int j = 0; j < shown.Count; j++)
                    {
                        if (i == j) continue;
                        var g = shown[j];
                        var d = f.At + f.Push - g.At - g.Push;
                        if (d.sqrMagnitude < 36) crowd++;
                        if (d.sqrMagnitude > Apart * Apart || Vector3.Dot(f.Up, g.Up) < .5f) continue;
                        float near = d.magnitude;
                        if (near < .05f) { float a = f.Actor * 2.399963f; d = f.Turn * new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); near = .05f; }
                        away += d.normalized * (Apart - near);
                    }
                    f.Crowd = Mathf.Lerp(f.Crowd, crowd, ease);
                    away = Vector3.ProjectOnPlane(away, f.Up);
                    // Left alone, one drifts back to one's true place.
                    f.Push = Vector3.ClampMagnitude(f.Push + away * (.5f * ease) - f.Push * (away.sqrMagnitude > 1e-5f ? .06f * ease : .5f * ease), Far);
                }
            }

            void Repaint()
            {
                for (int i = 0; i < shown.Count; i++)
                {
                    var f = shown[i];
                    for (int k = 0; k < form.Length; k++)
                    {
                        int row = ink[k] switch { InkBody => f.Body, InkHead => f.Head, InkWhite => palette + White, InkDark => palette + Dark, InkTrim => palette + White, _ => Mathf.Max(f.Hat, 0) };
                        uv[i * form.Length + k] = Paint(Mathf.Max(row, 0), shade[k]);
                    }
                }
                mesh.SetUVs(0, uv);
            }

            void Pose(Figure f, int first)
            {
                float grown = Mathf.SmoothStep(0, 1, f.Shown) * Size, go = Mathf.Clamp01(f.Pace / 2.2f);
                float swing = Mathf.Sin(f.Phase) * .75f * go, idle = Mathf.Sin(Time.time * 1.7f + f.Actor) * (1 - go);
                Vector3 x = f.Turn * Vector3.right * grown, y = f.Up * (grown * (f.Low ? .68f : 1)), z = f.Turn * Vector3.forward * grown;
                Vector3 at = f.At + f.Push + y * (.03f * go * Mathf.Abs(Mathf.Cos(f.Phase)) + .008f * idle);
                float s = Mathf.Sin(swing), c = Mathf.Cos(swing), nod = .05f * idle;
                for (int k = 0; k < form.Length; k++)
                {
                    var p = form[k];
                    int which = part[k];
                    if (which >= LeftLeg && which <= RightArm)
                    {
                        var j = Joint[which];
                        float turn = which == LeftLeg || which == RightArm ? s : -s, dy = p.y - j.y, dz = p.z - j.z;
                        p.y = j.y + dy * c - dz * turn;
                        p.z = j.z + dy * turn + dz * c;
                    }
                    else if (which == Cap)
                    {
                        if (f.Hat < 0) p = Joint[Cap];
                        else { p.x *= f.HatWide; p.z *= f.HatWide; p.y = Joint[Cap].y + (p.y - Joint[Cap].y) * f.HatTall; }
                        p.z += nod * (p.y - 1);
                    }
                    else if (which == Skull) p.z += nod * (p.y - 1);
                    points[first + k] = new Vector3(
                        at.x + x.x*p.x + y.x*p.y + z.x*p.z,
                        at.y + x.y*p.x + y.y*p.y + z.y*p.z,
                        at.z + x.z*p.x + y.z*p.y + z.z*p.z);
                }
            }

            /// A soft light round each, and a ring of small stars at one's own feet (drawn in the lamps' mesh).
            internal void Glow(LibraryLight pen, float open)
            {
                if (draw == null || open < .3f) return;
                foreach (var f in shown)
                {
                    float grown = Mathf.SmoothStep(0, 1, f.Shown) * open, size = model.lossyScale.x;
                    var middle = room.doorFrame.InverseTransformPoint(model.TransformPoint(f.At + f.Push + f.Up * (.8f * Tall)));
                    pen.Glow(middle, 4.6f * size, f.Actor == CabaretNetwork.Actor ? new Color(1, .84f, .5f) : new Color(.55f, .8f, 1), .34f * grown / (1 + .5f * f.Crowd), false); // friends together share one glow
                    if (f.Actor != CabaretNetwork.Actor) continue;
                    for (int i = 0; i < 5; i++)
                    {
                        float a = Time.time * .8f + i * 1.2566f;
                        var p = f.At + f.Push + f.Up * .15f + f.Turn * new Vector3(1.8f * Mathf.Sin(a), 0, 1.8f * Mathf.Cos(a));
                        pen.Glow(room.doorFrame.InverseTransformPoint(model.TransformPoint(p)), .8f * size, new Color(1, .84f, .5f), .85f * grown, true);
                    }
                }
            }

            /// The figure looked straight at from close by, for its name; 0: none.
            internal int LookedAt(Transform eye, out Vector3 head)
            {
                head = default;
                if (draw == null) return 0;
                int best = 0; float near = .996f; // within the figure itself, at the distance one looks from
                foreach (var f in shown)
                {
                    if (f.Shown < .9f || f.Actor == CabaretNetwork.Actor) continue;
                    var at = model.TransformPoint(f.At + f.Push + f.Up * (1.2f * Tall));
                    var to = at - eye.position;
                    if (to.sqrMagnitude > 4.2f * 4.2f) continue;
                    float straight = Vector3.Dot(to.normalized, eye.forward);
                    if (straight <= near) continue;
                    near = straight; best = f.Actor; head = at;
                }
                return best;
            }
        }
    }
}
