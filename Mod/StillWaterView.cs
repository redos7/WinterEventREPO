using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // What of the estate shows through the water. It is the real one, drawn by the same camera; so its ice and all
        // that lies below the ice are off, and so is what stands too far away to be seen through the pond. All of it is
        // switched once on the way in. The nearest guests on the ice are themselves, the others one light mesh.
        sealed partial class Water
        {
            const int Skaters = 10;
            const float Shows = 28;
            readonly List<Renderer> hushed = new(), found = new();
            readonly List<Light> dim = new();
            readonly List<(Light light, LightShadows shadows)> sharp = new();
            readonly List<Transform> branches = new();
            int nextBranch;
            float again;
            bool hushing;

            void Before(Camera cam)
            {
                if (cam != Camera.main) return;
                if (veil && veil.enabled) PlaceVeil(cam);
            }

            void Hush()
            {
                branches.Clear(); nextBranch = 0; hushing = true;
                foreach (Transform t in room.transform.root) branches.Add(t);
                // All of it while the water is dark: a list this long takes a few milliseconds, once.
                if (dark > .9f) HushSome(12);
            }
            static bool Heavenly(string name) => name.IndexOf("sky", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("aurora", StringComparison.OrdinalIgnoreCase) >= 0
                || name.StartsWith("Moon", StringComparison.Ordinal) && name != "Moon door";
            void HushSome(float budget = 1.5f)
            {
                if (!hushing)
                {
                    // The cellars switch their own lights and tides on and off: looked at again every second.
                    if (Time.unscaledTime < again) return;
                    branches.Clear(); nextBranch = 0; hushing = true;
                    foreach (Transform t in room.transform) if (t.name.IndexOf("boiler", StringComparison.OrdinalIgnoreCase) >= 0) branches.Add(t);
                }
                float ice = CabaretPlugin.Origin.y + WaterAt.y + .05f;
                var middle = CabaretPlugin.Origin + WaterAt;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                while (nextBranch < branches.Count && watch.Elapsed.TotalMilliseconds < budget)
                {
                    var branch = branches[nextBranch++];
                    if (!branch || branch == root || branch == ground || made.Contains(branch.gameObject)) continue;
                    if (branch.name.StartsWith("Native ", StringComparison.Ordinal) && branch.GetComponentInChildren<NativeGuestView>(true)) continue;
                    if (room.transform.IsChildOf(branch)) { foreach (Transform t in branch) branches.Add(t); continue; }
                    branch.GetComponentsInChildren(false, found);
                    foreach (var r in found)
                    {
                        if (!r || !r.enabled || r.forceRenderingOff || root && r.transform.IsChildOf(root) || r.GetComponentInParent<NativeGuestView>()) continue;
                        var b = r.bounds;
                        if (b.size.x > 100 && Heavenly(branch.name)) continue;
                        float away = new Vector2(Mathf.Max(0, Mathf.Abs(b.center.x - middle.x) - b.extents.x), Mathf.Max(0, Mathf.Abs(b.center.z - middle.z) - b.extents.z)).magnitude;
                        // Behind the station and inside it nothing shows but what stands higher; small things are lost in the ripples.
                        var at = b.center - CabaretPlugin.Origin;
                        bool behind = b.min.z - CabaretPlugin.Origin.z > -41.3f && b.max.y - CabaretPlugin.Origin.y < (at.z > -27 ? 6.2f : 3.2f) && Mathf.Abs(at.x) < 13.2f;
                        bool small = Mathf.Max(b.size.x, b.size.y, b.size.z) < .035f * (away + 4);
                        // The library lies to the west with a night sky of its own; and snow of the eaves would hang in the water alone.
                        bool alone = at.x < -21.5f || r.name is "Grounds icicles" or "Grounds eave snow" or "Grounds snow caps" || r.name.EndsWith("Station canopy and clock tower", StringComparison.Ordinal);
                        if (b.min.y > ice && away < Shows && !behind && !small && !alone) continue;
                        r.forceRenderingOff = true; hushed.Add(r);
                    }
                    found.Clear();
                    foreach (var l in branch.GetComponentsInChildren<Light>(false))
                        if (l.shadows != LightShadows.None && !(root && l.transform.IsChildOf(root))) { sharp.Add((l, l.shadows)); l.shadows = LightShadows.None; }
                    foreach (var l in branch.GetComponentsInChildren<Light>(false))
                        if (l.enabled && l.type != LightType.Directional && !(root && l.transform.IsChildOf(root)) && ((l.transform.position - middle).magnitude > Shows || l.transform.position.y < ice)) { l.enabled = false; dim.Add(l); }
                }
                if (nextBranch < branches.Count) return;
                hushing = false; again = Time.unscaledTime + 1;
            }
            void Wake()
            {
                hushing = false;
                foreach (var r in hushed) if (r) r.forceRenderingOff = false;
                hushed.Clear();
                foreach (var l in dim) if (l) l.enabled = true;
                dim.Clear();
                foreach (var (l, shadows) in sharp) if (l) l.shadows = shadows;
                sharp.Clear();
                foreach (var off in plain.Values) foreach (var r in off) if (r) r.forceRenderingOff = false;
                plain.Clear(); light.Clear();
                beyond?.Hide();
            }

            readonly Dictionary<int, List<Renderer>> plain = new();
            readonly List<(float far, int actor, NativeGuestView guest)> order = new();
            readonly HashSet<int> light = new();
            MiniatureGuests beyond;
            float sortAt;
            void Sort()
            {
                if (Time.unscaledTime >= sortAt)
                {
                    sortAt = Time.unscaledTime + .35f;
                    order.Clear(); light.Clear();
                    var guests = NativeCabaretClient.Guests; var eye = Camera.main;
                    if (guests == null || !eye) return;
                    var middle = CabaretPlugin.Origin + WaterAt;
                    foreach (var pair in guests)
                    {
                        var g = pair.Value;
                        if (!g || !g.gameObject.activeInHierarchy) continue;
                        if (Below(g.transform.position)) { Whole(pair.Key); continue; }
                        float far = (g.transform.position - eye.transform.position).magnitude;
                        order.Add((far - (plain.ContainsKey(pair.Key) ? 0 : .5f), pair.Key, g));
                    }
                    order.Sort((a, b) => a.far.CompareTo(b.far));
                    for (int i = 0; i < order.Count; i++)
                    {
                        var (_, actor, guest) = order[i];
                        bool near = (guest.transform.position - middle).sqrMagnitude < 16 * 16;
                        if (i < Skaters && near) { Whole(actor); continue; }
                        if (near) light.Add(actor);
                        if (plain.ContainsKey(actor)) continue;
                        var off = new List<Renderer>();
                        foreach (var r in guest.GetComponentsInChildren<Renderer>(true)) if (!r.forceRenderingOff) { r.forceRenderingOff = true; off.Add(r); }
                        plain[actor] = off;
                    }
                }
                if (light.Count > 0) beyond?.Draw(); else beyond?.Hide();
            }
            void Whole(int actor)
            {
                if (!plain.TryGetValue(actor, out var off)) return;
                foreach (var r in off) if (r) r.forceRenderingOff = false;
                plain.Remove(actor);
            }
        }
    }
}
