using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The guests' own baubles on the great tree outdoors (Server/src/great_tree.rs says which hangs on which place, and whose it is).
    // The places are GreatTreeForm.Seats: number k is the same twig for everybody, and it moves with its bough.
    internal static class BaubleTree
    {
        internal const int Seats = GreatTreeForm.SeatCount; const float Reach = 3.9f /* (as many twigs at hand as before the tree grew a metre wider) */, Fly = .95f;
        sealed class Hung { internal int Seat; internal uint Which; internal string Name; internal Transform Top; internal MeshRenderer Glass; internal MeshFilter Shape; internal bool Far; internal float Ring = -99, Dip = -99, Came = -99; internal Vector3 From; internal bool Moved; internal int Cell; }
        static readonly Dictionary<int, Hung> hung = new(); static JToken from; static Transform root; static readonly List<int> gone = new(); static readonly MaterialPropertyBlock block = new(); static int aimed = -1; static float aimAt, hallAt = -1; static bool first = true;
        /// Everything that hangs there, whatever it is: what (0 a bauble) and whose.
        static readonly Dictionary<int, (int What, string Name)> all = new(); internal static int What(int seat) => all.TryGetValue(seat, out var o) ? o.What : -1;
        internal static int Count => hung.Count; static readonly int Hue = Shader.PropertyToID("_Hue"), Look = Shader.PropertyToID("_Look");

        /// Twig k in the tree's own space: evenly over the canopy below the top, a hand's breadth inside the tips.
        internal static Vector3 Seat(int k, out Vector3 out_)
        {
            // Where the bough is now: the wind and the weight on it move what hangs there with it.
            var seat = GreatTreeForm.Seats[k]; out_ = seat.Out; return GreatTree.Look != null ? GreatTree.Look.Now(seat) : seat.At;
        }
        /// Where the hall's tree stands, or null.
        static Transform Tree(VenueModel hall) { if (root) return root; if (GreatTree.Foot == null) return null; root = new GameObject("Guests' baubles").transform; root.SetParent(GreatTree.Look.Root.transform, false); return root; }

        internal static void Tick(GoodsStage stage, VenueModel hall)
        {
            var list = NativeCabaretClient.World?["ornaments"]; if (list == null || !ShowArt.Ready) { if (hung.Count > 0) Clear(); return; } var tree = Tree(hall); if (!tree) return; var cam = Camera.main; if (!cam) return; float clock = ShowTime.Clock(stage), now = Time.unscaledTime;
            if (!ReferenceEquals(list, from)) { from = list; Read((JArray)list, now); first = false; } if (hung.Count == 0) return; Mirror(cam, tree); BaubleNames.Tick();
            var eye = cam.transform.position; bool near = (tree.position + Vector3.up * Mathf.Clamp(eye.y - tree.position.y, 0, GreatTreeForm.Tall) - eye).sqrMagnitude < 34 * 34; if (root.gameObject.activeSelf != near) root.gameObject.SetActive(near); if (!near) return;
            foreach (var h in hung.Values)
            {
                var at = Seat(h.Seat, out var out_); float far = (tree.TransformPoint(at) - eye).magnitude; bool small = far > (h.Far ? 3.0f : 3.4f); if (small != h.Far) { h.Far = small; h.Shape.sharedMesh = BaubleLook.Shape(BaubleLook.Form(h.Which), small); }
                float came = now - h.Came, ring = now - h.Ring, dip = now - h.Dip; bool moves = came < Fly + 2.5f || ring < 6 || dip < 2.5f || far < 4.2f; if (!moves && h.Moved) continue; h.Moved = !moves;
                // It comes in a bow out of the hand; the twig gives under it and finds its height again; a finger or a neighbour sets it swinging.
                if (came < Fly) { float k = came / Fly, e = ShowArt.Ease(k); h.Top.position = Vector3.Lerp(h.From, tree.TransformPoint(at + Vector3.up * .05f), e) + Vector3.up * (.18f * Mathf.Sin(e * Mathf.PI)); h.Top.rotation = Quaternion.LookRotation(-tree.TransformDirection(out_)); continue; }
                float give = dip < 2.5f ? -.030f * Mathf.Exp(-dip * 2.6f) * Mathf.Cos(dip * 11) : 0, sway = 1.1f * Mathf.Sin(clock * 1.1f + h.Seat) + (ring < 6 ? 17 * Mathf.Exp(-ring * .75f) * Mathf.Sin(ring * 7.4f) : 0), side = .9f * Mathf.Sin(clock * .83f + h.Seat * 2.1f) + (ring < 6 ? 9 * Mathf.Exp(-ring * .7f) * Mathf.Sin(ring * 6.1f + 1) : 0);
                h.Top.localPosition = at + Vector3.up * give; h.Top.localRotation = Quaternion.LookRotation(-out_) * Quaternion.Euler(sway, ring < 6 ? 25 * Mathf.Exp(-ring * .6f) * Mathf.Sin(ring * 2.6f) : 0, side);
            }
        }
        static void Read(JArray list, float now)
        {
            var live = new HashSet<int>(); all.Clear(); foreach (var r in list) if (r is JArray o && o.Count >= 4) all[(int)o[0]] = ((int)o[1], (string)o[3]);
            foreach (var r in list)
            {
                if (r is not JArray a || a.Count < 4 || (int)a[1] != 0) continue; int seat = (int)a[0]; uint which = (uint)a[2]; string name = (string)a[3]; if ((uint)seat >= Seats) continue; live.Add(seat);
                if (hung.TryGetValue(seat, out var h) && h.Which == which && h.Name == name) continue; if (h != null) Remove(seat); int form = BaubleLook.Form(which);
                h = new Hung { Seat = seat, Which = which, Name = name, Cell = BaubleNames.Cell(name), Far = true }; h.Top = new GameObject("Bauble " + seat).transform; h.Top.SetParent(root, false); var drop = new GameObject("Under the ribbon").transform; drop.SetParent(h.Top, false); drop.localPosition = Vector3.down * BaubleLook.Ribbon;
                h.Glass = ShowArt.Part(drop, "Glass", "B ball", BaubleLook.Glass(form, true)); h.Shape = h.Glass.GetComponent<MeshFilter>(); h.Shape.sharedMesh = BaubleLook.Shape(form, true); foreach (var part in new[] { ShowArt.Part(drop, "Cap", "B cap", BaubleLook.Brass), ShowArt.Part(drop, "Ribbon", "B ribbon", BaubleLook.Satin) }) { part.sharedMaterial.enableInstancing = true; part.shadowCastingMode = ShadowCastingMode.Off; }
                block.Clear(); block.SetColor(Hue, BaubleLook.Hues[BaubleLook.Colour(which)]); block.SetVector(Look, BaubleLook.Dress(which, h.Cell, ShowArt.Hash(seat * .377f))); h.Glass.SetPropertyBlock(block); hung[seat] = h;
            }
            gone.Clear(); foreach (int seat in hung.Keys) if (!live.Contains(seat)) gone.Add(seat); foreach (int seat in gone) Remove(seat);
        }
        static void Remove(int seat) { if (hung.TryGetValue(seat, out var h) && h.Top) Object.Destroy(h.Top.gameObject); hung.Remove(seat); }

        /// Somebody has hung it just now (with the place it left the hand), or has touched it.
        internal static void Ting(GoodsStage stage, int seat, bool hanging, int actor)
        {
            if (!root) return; if (hanging) GreatTree.Dip(seat); else GreatTree.Dip(seat, .3f);
            if (!hung.TryGetValue(seat, out var h)) { stage.Sound(hanging ? "show_hang" : "show_ting", root.TransformPoint(Seat(seat, out _)), .24f, 1.12f + .2f * ShowArt.Hash(seat * .77f)); return; } float now = Time.unscaledTime, wait = 0; var at = root.TransformPoint(Seat(seat, out _));
            if (hanging) { if (BaubleGoods.Last.TryGetValue(actor, out var hand) && now - hand.at < 1.2f) { h.From = hand.top; h.Came = now; wait = Fly; } h.Dip = now + wait; }
            h.Ring = now + wait; stage.Sound(hanging ? "show_hang" : "show_ting", at, hanging ? .34f : .30f, .92f + .16f * ShowArt.Hash(seat * .77f));
            // Its glass knocks softly at whoever hangs beside it.
            foreach (var o in hung.Values) if (o != h) { float d = (Seat(o.Seat, out _) - Seat(seat, out _)).magnitude; if (d < .24f) o.Ring = now + wait + .10f + d; }
        }
        /// A free twig nearest to where one looks, on the side one stands (-1: none, or no tree at hand).
        internal static int Free(GoodsStage stage) => Nearest(stage, true); 
        internal static bool AtTree(GoodsStage stage) { var cam = Camera.main; if (!cam || !root) return false; var to = root.position - cam.transform.position; to.y = 0; return to.magnitude < GreatTreeStand.Radius + 2; }
        static int Nearest(GoodsStage stage, bool free)
        {
            var cam = Camera.main; if (!cam || !root || !AtTree(stage)) return -1; var eye = cam.transform.position; var way = cam.transform.forward; int best = -1; float worth = free ? .74f : .06f;
            for (int k = 0; k < Seats; k++) { if (all.ContainsKey(k) == free) continue; var at = Seat(k, out var out_); var p = root.TransformPoint(at + (free ? Vector3.zero : Vector3.down * .14f)); var to = p - eye; float far = to.magnitude; if (far > Reach) continue; /* (one stands under these boughs as often as before them: which way a twig points does not matter, only how near it is and whether one looks at it) */ float off = Vector3.Cross(way, to / far).magnitude; if (Vector3.Dot(way, to) < 0) continue; if (!free) off = Mathf.Max(0, off - .055f / far); if (off < worth) { worth = off; best = k; } }
            return best;
        }
        /// The one looked at (-1: none).
        internal static int Aimed(GoodsStage stage) { if (Time.unscaledTime >= aimAt) { aimAt = Time.unscaledTime + .07f; aimed = all.Count == 0 ? -1 : Nearest(stage, false); } return all.ContainsKey(aimed) ? aimed : -1; }
        internal static string Whose(int seat) => all.TryGetValue(seat, out var h) ? Titles.Plain(h.Name) : "";
        internal static bool Own(int seat) => all.TryGetValue(seat, out var h) && h.Name == BaubleKind.MyName;

        // What the glass mirrors: the hall itself, taken once from where the tree stands, a side a frame, and again when the evening has moved on.
        static Camera lens; static RenderTexture cube; static int side = 6; static float taken = -999;
        static void Mirror(Camera eye, Transform tree)
        {
            if (side >= 6) { if (Time.unscaledTime - taken < 45 || (tree.position - eye.transform.position).sqrMagnitude > 14 * 14) return; taken = Time.unscaledTime; side = 0; }
            if (!cube) { cube = new RenderTexture(128, 128, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { dimension = TextureDimension.Cube, useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, name = "The hall in a bauble" }; cube.Create(); }
            if (!lens) { lens = new GameObject("Bauble's eye").AddComponent<Camera>(); lens.enabled = false; lens.nearClipPlane = .25f; lens.farClipPlane = 60; lens.clearFlags = CameraClearFlags.SolidColor; lens.backgroundColor = new Color(.02f, .03f, .07f); lens.renderingPath = RenderingPath.Forward; lens.allowHDR = false; lens.allowMSAA = false; lens.useOcclusionCulling = false; }
            // From just before the tree, on the hall's side: the glass looks away from its own fir.
            var to = hallMiddle - tree.position; to.y = 0; lens.transform.position = tree.position + to.normalized * (GreatTreeForm.Wide + .5f) + Vector3.up * 2.2f; lens.cullingMask = eye.cullingMask & ~(1 << 5); lens.RenderToCubemap(cube, 1 << side); if (++side == 6) { cube.GenerateMips(); BaubleLook.Hall = cube; for (int f = 0; f < BaubleLook.Forms; f++) { BaubleLook.Glass(f); BaubleLook.Glass(f, true); } }
        }
        static readonly Vector3 hallMiddle = new(0, 0, -68);
        internal static void Clear() { all.Clear(); foreach (var h in hung.Values) if (h.Top) Object.Destroy(h.Top.gameObject); hung.Clear(); from = null; if (root) Object.Destroy(root.gameObject); root = null; if (lens) Object.Destroy(lens.gameObject); if (cube) { cube.Release(); Object.Destroy(cube); cube = null; BaubleLook.Hall = null; } side = 6; taken = -999; BaubleNames.Clear(); }
    }

    /// Names in gold letters: written once each into one sheet all baubles share.
    internal static class BaubleNames
    {
        const int Wide = 2048, Tall = 2048, Columns = 10, Rows = 25, Layer = 30; static readonly Dictionary<string, int> cells = new(); static readonly Queue<string> asked = new(); static RenderTexture sheet; static Camera pen; static TextMeshPro name, year; static int next;
        internal static int Cell(string who) { who ??= ""; if (cells.TryGetValue(who, out int k)) return k; k = next++ % (Columns * Rows); foreach (var pair in cells) if (pair.Value == k) { cells.Remove(pair.Key); break; } cells[who] = k; asked.Enqueue(who); return k; }
        /// One name a frame.
        internal static void Tick()
        {
            if (asked.Count == 0) return; string who = asked.Dequeue(); if (!cells.TryGetValue(who, out int k)) return;
            if (!sheet) { sheet = new RenderTexture(Wide, Tall, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear) { useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, name = "Names on baubles" }; sheet.Create(); var was = RenderTexture.active; RenderTexture.active = sheet; GL.Clear(false, true, Color.black); RenderTexture.active = was; BaubleLook.NameSheet = sheet; }
            if (!pen)
            {
                pen = new GameObject("Brush").AddComponent<Camera>(); pen.enabled = false; pen.transform.position = Vector3.down * 460; pen.orthographic = true; pen.orthographicSize = .5f; pen.nearClipPlane = .1f; pen.farClipPlane = 5; pen.cullingMask = 1 << Layer; pen.clearFlags = CameraClearFlags.SolidColor; pen.backgroundColor = Color.black; pen.allowHDR = pen.allowMSAA = false; pen.renderingPath = RenderingPath.Forward;
                TextMeshPro Line(string n, float y, float tall, float most) { var t = new GameObject(n).AddComponent<TextMeshPro>(); t.gameObject.layer = Layer; t.transform.SetParent(pen.transform, false); t.transform.localPosition = new Vector3(0, y, 1); var face = FestiveLettering.Face(Treatment.Frost); if (face) t.font = face; t.rectTransform.sizeDelta = new Vector2(2.30f, tall); t.alignment = TextAlignmentOptions.Center; t.color = Color.white; t.richText = t.parseCtrlCharacters = false; t.enableAutoSizing = true; t.fontSizeMin = .6f; t.fontSizeMax = most; t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Truncate; return t; }
                name = Line("Name", .15f, .62f, 7.5f); year = Line("Year", -.30f, .34f, 3.4f); year.text = "2027";
            }
            name.text = Titles.Plain(who); name.ForceMeshUpdate(); year.ForceMeshUpdate(); name.gameObject.SetActive(true); year.gameObject.SetActive(who != "2027"); int c = k % Columns, r = k / Columns; pen.rect = new Rect(c / (float)Columns, 1 - (r + 1) / (float)Rows, 1f / Columns, 1f / Rows); pen.targetTexture = sheet; pen.aspect = Wide / (float)Columns / (Tall / (float)Rows); var fog = RenderSettings.fog; RenderSettings.fog = false; pen.Render(); RenderSettings.fog = fog; pen.targetTexture = null; name.gameObject.SetActive(false); year.gameObject.SetActive(false); sheet.GenerateMips();
        }
        internal static void Clear() { cells.Clear(); asked.Clear(); next = 0; if (pen) Object.Destroy(pen.gameObject); if (sheet) { sheet.Release(); Object.Destroy(sheet); sheet = null; BaubleLook.NameSheet = null; } }
    }
}
