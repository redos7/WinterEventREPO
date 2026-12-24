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
            int next, nextBranch, nextFound;
            readonly System.Diagnostics.Stopwatch watch = new();
            float againAt;
            internal int Gone => gone.Count;

            void Before(Camera cam) { if (veiled.Count > 0) Dressed(); }

            // The first look down on the whole estate used to cost a stumble: hundreds of things were drawn for the first time in one
            // frame. So while the ribbon is on its way down, a small eye high over the estate looks at it a piece at a time.
            const int Above = 49, Tiles = 6; static readonly int[] along = { 40, 58, 66, 74, 92, 120, 160, 215, 285, 385 }; int Looks => Above + Tiles * along.Length; int looked; Camera scout; RenderTexture scouted;
            void Foresee()
            {
                if (looked >= Looks || Time.frameCount % 3 != 0) return;
                var main = Camera.main; if (!main) return;
                if (!scout)
                {
                    scout = new GameObject("High scout").AddComponent<Camera>(); scout.enabled = false; scout.transform.SetParent(root, false); scout.cullingMask = main.cullingMask; scout.renderingPath = main.renderingPath; scout.allowHDR = main.allowHDR; scout.allowMSAA = false;
                    scout.clearFlags = CameraClearFlags.SolidColor; scout.backgroundColor = Color.black; scout.nearClipPlane = 1; scout.farClipPlane = 170; scout.fieldOfView = 17; scout.useOcclusionCulling = false; scout.transform.localPosition = new Vector3(-2, 62, -20);
                    scouted = new RenderTexture(64, 64, 24, main.allowHDR ? RenderTextureFormat.DefaultHDR : RenderTextureFormat.Default); scout.targetTexture = scouted;
                }
                if (looked < Above) { int x = looked % 7 - 3, y = looked / 7 - 3; scout.transform.localRotation = Quaternion.Euler(90, 0, 0) * Quaternion.Euler(y * 16, x * 16, 0); }
                else
                {
                    // And from the road itself, the way one will look going up it.
                    int k = looked - Above, i = along[k / Tiles], t = k % Tiles; var side = Side(i); float yaw = Mathf.Atan2(-side.z, side.x) * Mathf.Rad2Deg;
                    scout.fieldOfView = 34; scout.farClipPlane = 430; scout.transform.localPosition = (Vector3)Plan.Samples[i] + Vector3.up * 1.5f; scout.transform.localRotation = Quaternion.Euler(t < 3 ? 1 : 30, yaw + (t % 3 - 1) * 33, 0);
                }
                looked++;
                try { scout.Render(); } catch (System.Exception) { looked = Looks; }
                if (looked >= Looks) Unscout();
            }
            void Unscout() { if (scout) { scout.targetTexture = null; Destroy(scout.gameObject); } if (scouted) { scouted.Release(); Destroy(scouted); } scout = null; scouted = null; }

            void Thin(Vector3 body)
            {
                bool looking = nextBranch < branches.Count || nextFound < found.Count;
                if (!looking && Time.unscaledTime > againAt) { againAt = Time.unscaledTime + 25; branches.Clear(); nextBranch = 0; foreach (Transform t in room.transform.root) branches.Add(t); pieces.RemoveAll(r => !r); looking = true; }
                // (By the piece, not by the branch: one branch holds thousands, and to know them all in one frame was the stumble
                // that came a few seconds up the road, just as the estate came into view.)
                watch.Restart();
                while (looking && watch.Elapsed.TotalMilliseconds < .8)
                {
                    if (nextFound < found.Count) { Know(found[nextFound++]); continue; }
                    if (nextBranch >= branches.Count) break;
                    found.Clear(); nextFound = 0; var b = branches[nextBranch++];
                    if (!b || b == root || b.GetComponentInChildren<NativeGuestView>(true) && !room.transform.IsChildOf(b)) continue;
                    if (room.transform.IsChildOf(b) && b.childCount > 0) { foreach (Transform t in b) branches.Add(t); if (b.TryGetComponent<Renderer>(out var own)) Know(own); continue; }
                    b.GetComponentsInChildren(true, found);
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
                if (r && !known.Contains(r) && !r.GetComponentInParent<NativeGuestView>() && !(r is ParticleSystemRenderer) && !(root && r.transform.IsChildOf(root)) && known.Add(r)) pieces.Add(r);
            }
            // ---- guests far below: the nearest few are themselves, the others one light mesh, as seen through the pond's water
            const int Whole = 10;
            readonly Dictionary<int, List<Renderer>> plain = new();
            readonly List<(float far, int actor, NativeGuestView guest)> order = new();
            readonly HashSet<int> light = new();
            MiniatureGuests beyond;
            float sortAt;
            MiniatureGuests Small() => new(room, root, default) { Who = actor => light.Contains(actor), Where = feet => Local(feet), Size = 1, Shade = new Color(.78f, .92f, .98f) };
            void Sort(Vector3 body)
            {
                if (Time.unscaledTime >= sortAt)
                {
                    sortAt = Time.unscaledTime + .35f; order.Clear(); light.Clear();
                    var guests = NativeCabaretClient.Guests; if (guests == null) return;
                    foreach (var pair in guests)
                        if (pair.Value && pair.Value.gameObject.activeInHierarchy) { float far = (pair.Value.transform.position - body).magnitude; order.Add((far - (plain.ContainsKey(pair.Key) ? 0 : 1.5f), pair.Key, pair.Value)); }
                    order.Sort((a, b) => a.far.CompareTo(b.far));
                    // (A few at a time: a full house changed over in one frame was a stumble at the first step.)
                    int turned = 0;
                    for (int i = 0; i < order.Count; i++)
                    {
                        var (far, actor, guest) = order[i];
                        if (i < Whole && far < 60 || far < 9) 
                        {
                            if (plain.ContainsKey(actor)) { if (turned >= 3 && far > 9) { light.Add(actor); continue; } turned++; Back2(actor); }
                            continue;
                        }
                        if (plain.ContainsKey(actor)) { light.Add(actor); continue; }
                        if (++turned > 3) continue;
                        light.Add(actor);
                        var off = new List<Renderer>();
                        foreach (var r in guest.GetComponentsInChildren<Renderer>(true)) if (!r.forceRenderingOff) { r.forceRenderingOff = true; off.Add(r); }
                        plain[actor] = off;
                    }
                    if (turned >= 3) sortAt = Time.unscaledTime + .03f;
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
                gone.Clear(); pieces.Clear(); known.Clear(); branches.Clear(); found.Clear(); next = nextBranch = nextFound = 0; againAt = 0;
            }
        }
    }
}
