using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // From up there the whole estate is in the picture at once. It stays the real one, its lamps, its train and everybody
        // on it; but what is too small to be made out from where the eye is, is not drawn. A few hundred pieces are looked at
        // every frame, with room between going and coming back, so nothing is ever seen to go.
        sealed partial class Road
        {
            const float Tiny = .013f, Back = 1.3f;
            const int EachFrame = 420;
            readonly List<Renderer> pieces = new(), found = new();
            readonly HashSet<Renderer> gone = new();
            readonly List<(Light light, LightShadows was)> sharp = new();
            readonly List<Transform> branches = new();
            int next, nextBranch;
            float againAt;
            internal int Gone => gone.Count;

            void Before(Camera cam) { }

            void Thin(Vector3 body)
            {
                if (Time.unscaledTime > againAt) { againAt = Time.unscaledTime + 25; branches.Clear(); nextBranch = 0; foreach (Transform t in room.transform.root) branches.Add(t); pieces.RemoveAll(r => !r); }
                var watch = System.Diagnostics.Stopwatch.StartNew();
                while (nextBranch < branches.Count && watch.Elapsed.TotalMilliseconds < .8)
                {
                    var b = branches[nextBranch++];
                    if (!b || b == root || b.GetComponentInChildren<NativeGuestView>(true) && !room.transform.IsChildOf(b)) continue;
                    if (room.transform.IsChildOf(b) && b.childCount > 0) { foreach (Transform t in b) branches.Add(t); if (b.TryGetComponent<Renderer>(out var own)) Know(own); continue; }
                    b.GetComponentsInChildren(true, found);
                    foreach (var r in found) Know(r);
                    found.Clear();
                }
                var eye = Camera.main; if (!eye || pieces.Count == 0) return;
                var at = eye.transform.position; float half = eye.fieldOfView / 70f;
                for (int n = Mathf.Min(EachFrame, pieces.Count); n > 0; n--)
                {
                    if (next >= pieces.Count) next = 0;
                    var r = pieces[next++];
                    if (!r || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                    bool off = gone.Contains(r); if (r.forceRenderingOff != off) continue; // (somebody else's business)
                    var b = r.bounds; float size = b.size.magnitude * .7f; if (size > 60) continue;
                    float far = Mathf.Sqrt(b.SqrDistance(at)), least = Tiny * half * Mathf.Max(far, 5);
                    if (!off && size < least) { r.forceRenderingOff = true; gone.Add(r); }
                    else if (off && size > least * Back) { r.forceRenderingOff = false; gone.Remove(r); }
                }
            }
            readonly HashSet<Renderer> known = new();
            void Know(Renderer r)
            {
                if (r && !r.GetComponentInParent<NativeGuestView>() && !(r is ParticleSystemRenderer) && !(root && r.transform.IsChildOf(root)) && known.Add(r)) pieces.Add(r);
            }
            // ---- guests far below: the nearest few are themselves, the others one light mesh, as seen through the pond's water
            const int Whole = 10;
            readonly Dictionary<int, List<Renderer>> plain = new();
            readonly List<(float far, int actor, NativeGuestView guest)> order = new();
            readonly HashSet<int> light = new();
            MiniatureGuests beyond;
            float sortAt;
            MiniatureGuests Small() => new(room, root, default) { Who = actor => light.Contains(actor), Where = feet => Local(feet), Size = 1, Shade = new Color(.62f, .64f, .74f) };
            void Sort(Vector3 body)
            {
                if (Time.unscaledTime >= sortAt)
                {
                    sortAt = Time.unscaledTime + .35f; order.Clear(); light.Clear();
                    var guests = NativeCabaretClient.Guests; if (guests == null) return;
                    foreach (var pair in guests)
                        if (pair.Value && pair.Value.gameObject.activeInHierarchy) { float far = (pair.Value.transform.position - body).magnitude; order.Add((far - (plain.ContainsKey(pair.Key) ? 0 : 1.5f), pair.Key, pair.Value)); }
                    order.Sort((a, b) => a.far.CompareTo(b.far));
                    for (int i = 0; i < order.Count; i++)
                    {
                        var (far, actor, guest) = order[i];
                        if (i < Whole && far < 60 || far < 9) { Back2(actor); continue; }
                        light.Add(actor);
                        if (plain.ContainsKey(actor)) continue;
                        var off = new List<Renderer>();
                        foreach (var r in guest.GetComponentsInChildren<Renderer>(true)) if (!r.forceRenderingOff) { r.forceRenderingOff = true; off.Add(r); }
                        plain[actor] = off;
                    }
                }
                if (light.Count > 0) { beyond ??= Small(); beyond.Draw(); } else beyond?.Hide();
            }
            void Back2(int actor)
            {
                if (!plain.TryGetValue(actor, out var off)) return;
                foreach (var r in off) if (r) r.forceRenderingOff = false;
                plain.Remove(actor);
            }
            void Thick()
            {
                foreach (var off in plain.Values) foreach (var r in off) if (r) r.forceRenderingOff = false;
                plain.Clear(); light.Clear(); beyond?.Hide(); sortAt = 0;
                foreach (var r in gone) if (r) r.forceRenderingOff = false;
                gone.Clear(); pieces.Clear(); known.Clear(); branches.Clear(); next = nextBranch = 0; againAt = 0;
            }
        }
    }
}
