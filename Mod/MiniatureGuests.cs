using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The small world within the world shows who is in the large one: every guest inside, where they stand, the way up they
    // stand, as they are: the same robot in the same costume and colours, moving as they move this moment, only smaller
    // (GuestLikeness.cs). Nothing is sent for it: every guest's place and pose are known to every client already.
    //
    // They hang on the model's own transform, so its turning, rolling and unfolding are theirs too. Nothing is made before
    // the model has opened for the first time.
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
                internal bool Here;
                internal float Shown, NextLook, Crowd;
                internal Vector3 At, Up, Push;
                internal Quaternion Turn;
                internal GuestLikeness Likeness;
            }

            readonly Places room;
            readonly Transform model;
            readonly Vector3 pivot;
            readonly Dictionary<int, Figure> known = new();
            readonly List<Figure> shown = new();
            MeshRenderer rooms;
            Transform crowd;
            Material paint;

            internal int Count => shown.Count;
            internal IEnumerable<int> Actors { get { foreach (var f in shown) yield return f.Actor; } }
            internal int Draws { get { int n = 0; foreach (var f in shown) n += f.Likeness?.Draws ?? 0; return n; } }
            // The same elsewhere (WinterGlassLife.cs): whom to show, where, and how large.
            internal Func<Vector3, bool> Here;
            internal Func<Vector3, Vector3> Where;
            internal float Size = Tall;
            internal void Hide() { if (crowd && crowd.gameObject.activeSelf) crowd.gameObject.SetActive(false); }
            internal void Release() { foreach (var f in known.Values) f.Likeness?.Release(); known.Clear(); shown.Clear(); if (crowd) Destroy(crowd.gameObject); if (paint) Destroy(paint); }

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
                room.below.Add(r);
                return r;
            }

            void Make()
            {
                crowd = new GameObject("Guests in miniature").transform;
                crowd.SetParent(model, false);
                if (Where == null) Rooms();
            }

            // The study, the archive and the tunnel are not in the model: three outlines in brass, for whoever is there.
            void Rooms()
            {
                var gold = Color.Lerp(new Color(1f, .76f, .27f) * .34f, new Color(1f, .784f, .343f), 4 / 7f) * 1.25f;
                paint = new Material(room.tideWheels[0].GetComponent<MeshRenderer>().sharedMaterial) { name = "Rooms in brass", mainTexture = null };
                if (paint.HasProperty("_Color")) paint.SetColor("_Color", Color.black);
                if (paint.HasProperty("_EmissionMap")) paint.SetTexture("_EmissionMap", null);
                if (paint.HasProperty("_EmissionColor")) paint.SetColor("_EmissionColor", gold);
                room.owned.Add(paint);
                var v = new List<Vector3>(); var t = new List<int>();
                void Bar(Vector3 a, Vector3 b, float w = .1f)
                {
                    int n = v.Count;
                    var along = (b - a).normalized;
                    var x = Vector3.Cross(Mathf.Abs(along.y) > .9f ? Vector3.right : Vector3.up, along).normalized * w;
                    var y = Vector3.Cross(along, x);
                    foreach (var end in new[] { a, b }) { v.Add(end + x); v.Add(end + y); v.Add(end - x); v.Add(end - y); }
                    for (int i = 0; i < 4; i++)
                    {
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
                shape.SetVertices(v); shape.SetTriangles(t, 0);
                shape.RecalculateBounds();
                shape.UploadMeshData(true);
                rooms = Piece("Rooms in miniature", shape);
            }

            // ---- who
            // Only costume and prop refreshes are staggered. Check visibility every frame,
            // including while a figure fades and when a name is requested before the next draw.
            static bool Hidden(int actor)
            {
                var row = NativeCabaretClient.PlayerRow(actor);
                return PartyGame.Concealed(actor) || row == null || (bool?)row["removed"] == true ||
                    (bool?)row["role"]?["hidden"] == true || (bool?)row["role"]?["flying"] == true;
            }

            void Look(Figure f, NativeGuestView guest)
            {
                var row = NativeCabaretClient.PlayerRow(f.Actor);
                // Oneself: one's own avatar, which the game keeps for the shadow.
                var own = !guest && PlayerAvatar.instance && PlayerAvatar.instance.playerAvatarVisuals ? PlayerAvatar.instance.playerAvatarVisuals.transform : null;
                var from = guest ? guest.transform : own;
                if (!from) return;
                f.Likeness ??= new GuestLikeness(crowd);
                var eye = Camera.main; float far = eye ? Mathf.Max(.2f, (crowd.TransformPoint(f.At) - eye.transform.position).magnitude) : 1;
                float pixels = Size * crowd.lossyScale.x * Screen.height / (2 * Mathf.Tan((eye ? eye.fieldOfView : 60) * .5f * Mathf.Deg2Rad) * far);
                f.Likeness.Look(from, FestiveShop.InHandOf(f.Actor), NativeProps.RootOf((int?)row["grab"] ?? -1), pixels);
            }

            void Stand(int actor, NativeGuestView guest, bool inside, Vector3 feet, Quaternion turn, float dt)
            {
                // Leave the figure in its last place to fade out and free its slot,
                // even if this player is still connected elsewhere on the estate.
                if (!inside || Hidden(actor)) return;
                if (!known.TryGetValue(actor, out var f))
                {
                    if (known.Count >= Most) return;
                    known.Add(actor, f = new Figure { Actor = actor });
                }
                f.Here = true;
                if (guest && f.Shown > 0) guest.SmallAt = Time.frameCount;
                f.Shown = Mathf.MoveTowards(f.Shown, 1, dt * 2.2f);
                var q = Where != null ? Where(feet) : room.doorFrame.InverseTransformPoint(feet) - room.lipAt;
                f.At = Where != null ? q : Fit(q) - pivot;
                f.Turn = Quaternion.Inverse(room.doorFrame.rotation) * turn;
                f.Up = f.Turn * Vector3.up;
                if (Time.unscaledTime >= f.NextLook) { f.NextLook = Time.unscaledTime + .4f + .01f * (actor % 10); Look(f, guest); }
            }

            /// Once a frame while the model is open. dt and all else come from the frame; nothing here is kept in lists anew.
            internal void Draw()
            {
                if (!crowd) Make();
                if (!crowd.gameObject.activeSelf) crowd.gameObject.SetActive(true);
                if (rooms) rooms.forceRenderingOff = false;
                float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
                foreach (var pair in known) pair.Value.Here = false;
                var guests = NativeCabaretClient.Guests;
                if (guests != null)
                    foreach (var pair in guests)
                    {
                        var guest = pair.Value;
                        if (!guest || !guest.Valid || !guest.gameObject.activeInHierarchy) continue;
                        Stand(pair.Key, guest, Here != null ? Here(guest.transform.position) : guest.InsideNow && !Elsewhere(guest.transform.position) && !LibraryGravity.Workshop(room.doorFrame.InverseTransformPoint(guest.transform.position) - room.lipAt), guest.transform.position, guest.transform.rotation, dt);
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
                shown.Clear();
                foreach (var pair in known)
                {
                    var f = pair.Value;
                    if (!f.Here) f.Shown = Hidden(f.Actor) ? 0 : Mathf.MoveTowards(f.Shown, 0, dt * 2.2f);
                    if (f.Shown > 0 && f.Likeness != null && f.Likeness.Ready) shown.Add(f);
                    else { f.Likeness?.Show(false); if (!f.Here) gone.Add(pair.Key); }
                }
                foreach (int actor in gone) { known[actor].Likeness?.Release(); known.Remove(actor); }
                gone.Clear();
                if (Where == null) MakeRoom(dt);
                foreach (var f in shown) f.Likeness.Pose(f.At + f.Push, f.Turn, Mathf.SmoothStep(0, 1, f.Shown) * Size);
            }
            readonly List<int> gone = new();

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

            /// A soft light round each, and a ring of small stars at one's own feet (drawn in the lamps' mesh).
            internal void Glow(LibraryLight pen, float open)
            {
                if (!crowd || open < .3f) return;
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
                if (!crowd) return 0;
                int best = 0; float near = .996f; // within the figure itself, at the distance one looks from
                foreach (var f in shown)
                {
                    if (f.Shown < .9f || f.Actor == CabaretNetwork.Actor) continue;
                    var at = model.TransformPoint(f.At + f.Push + f.Up * (1.2f * Tall));
                    var to = at - eye.position;
                    if (to.sqrMagnitude > 4.2f * 4.2f) continue;
                    float straight = Vector3.Dot(to.normalized, eye.forward);
                    if (straight <= near || Hidden(f.Actor)) continue;
                    near = straight; best = f.Actor; head = at;
                }
                return best;
            }
        }
    }
}
