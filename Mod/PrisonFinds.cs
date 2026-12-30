using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;

namespace StarlightCabaret
{
    // What the wall hides: its light in the cracks before it is out, the shelf where everybody's finds stand, the six crowns; and
    // the wall itself as the mine goes deeper (Server/src/prison_finds.rs).
    internal sealed partial class Prison
    {
        // In the server's order.
        static readonly string[] Finds = { "Coalshine", "Amber", "CrystalRose", "CrystalIce", "CrystalGreen", "Bauble", "Soldier", "Bell", "Mitten", "Gingerbread", "Horseshoe", "Skate", "Spoon", "Sprats", "Key", "Star", "Crown1", "Crown2", "Crown3", "Crown4", "Crown5", "Crown6" };
        const int Wonder = 10, FirstCrown = 16;
        static readonly Color Gleaming = new Color(1, .80f, .42f);
        static Color GlowOf(int find) => find switch
        {
            0 => new Color(.80f, .90f, 1), 1 => new Color(1, .56f, .12f), 2 => new Color(1, .42f, .66f), 3 => new Color(.42f, .84f, 1), 4 => new Color(.36f, 1, .56f),
            5 => new Color(1, .30f, .24f), 6 => new Color(1, .42f, .28f), 8 => new Color(1, .36f, .34f), 9 => new Color(1, .66f, .34f), 11 => new Color(.72f, .88f, 1), 13 => new Color(.70f, .86f, 1), _ => Gleaming
        };
        static string Called(int find) => find switch
        {
            0 => L.T("звонкий уголёк"), 1 => L.T("янтарь с мушкой"), 2 => L.T("розовый кристалл"), 3 => L.T("ледяной кристалл"), 4 => L.T("зелёный кристалл"), 5 => L.T("ёлочный шар"),
            6 => L.T("оловянный солдатик"), 7 => L.T("колокольчик"), 8 => L.T("варежка"), 9 => L.T("пряничный человечек"), 10 => L.T("подкова"), 11 => L.T("конёк"), 12 => L.T("ложка Мышиного короля"),
            13 => L.T("банка шпрот"), 14 => L.T("ключ неизвестно от чего"), 15 => L.T("звезда с ёлки"), _ => L.T("корона Мышиного короля")
        };
        static int KindOf(int lump) => (int?)State?["kinds"]?[lump.ToString()] ?? 0;
        /// A number for every look a lump of the mine can have, never 0.
        internal static int LookOf(int lump) => IsNut(lump) ? 2 : TreatBites(lump) is >= 0 and var bites ? 10 + bites : 100 + KindOf(lump);
        bool ShapeOf(int lump, out Mesh shape, out Material paint)
        {
            int kind = KindOf(lump);
            if (TreatBites(lump) is >= 0 and var bites) { var treat = props.TryGetValue(bites == 0 ? "Treat" : "Treat" + bites, out var baked) ? baked : props["Gingerbread"]; shape = treat.mesh; paint = treat.paint; return true; }
            string name = IsNut(lump) ? "Nut" : kind >= Wonder && kind - Wonder < Finds.Length ? Finds[kind - Wonder] : "Lump" + lump % 3 + ".d" + kind;
            if (!props.TryGetValue(name, out var found)) found = props["Lump" + lump % 3];
            shape = found.mesh; paint = name.StartsWith("Lump", StringComparison.Ordinal) ? LumpPaint(Mathf.Min(kind, Depths - 1)) : found.paint;
            return true;
        }

        // ---- before it is out
        readonly int[] hidden = { -1, -1, -1, -1, -1, -1, -1, -1 };
        AudioSource shimmer; Light behind;
        /// The light in the cracks: the cool shine of fresh coal, what glows in the deeper walls, or what lies behind them.
        Color Gleam(int face, float part, out float power)
        {
            power = .40f + .34f * part;
            if (Time.time - burst[face] < .9f) { power = 2.2f; return new Color(1, .88f, .56f); }
            if (vein > 0 && face == veinAt && hidden[face] < 0) { power = Mathf.Lerp(power, 1.1f, vein); return Color.Lerp(new Color(.74f, .80f, .88f), Gold, vein); }
            if (frosty && hidden[face] < 0) { power = 1.0f + .5f * part; return Frost; }
            if (hidden[face] < 0) return deep[face] switch { 0 => new Color(.74f, .80f, .88f), 1 => new Color(.80f, .76f, .96f), 2 => new Color(.86f, .97f, 1), _ => new Color(1, .80f, .46f) };
            power = 1.1f + .4f * part;
            return Color.Lerp(GlowOf(hidden[face]), Color.white, .12f);
        }
        void Gleams(float t, float dt)
        {
            var told = jail["hearts"] as JArray; int nearest = -1; float least = 99; var eye = Camera.main;
            for (int i = 0; i < 8; i++)
            {
                int now = told != null ? (int)told[i] : -1;
                if (now != hidden[i]) { hidden[i] = now; drawn[i] = t; if (now >= 0) Soon(.1f, () => Play("glimmer", FaceAt(Mathf.Clamp(Array.IndexOf(hidden, now), 0, 7)), .5f)); }
                if (now < 0 || !eye) continue;
                // It breathes: the cracks are drawn anew a few times a second.
                if ((Time.frameCount + i) % 4 == 0) drawn[i] = t;
                float far = (FaceAt(i) - (eye.transform.position - Middle)).magnitude; if (far < least) { least = far; nearest = i; }
            }
            float want = 0;
            if (nearest >= 0)
            {
                float part = Mathf.Clamp01(dug[nearest] / (float)Tough), beat = .75f + .25f * Mathf.Sin(t * (3 + 3 * part));
                want = (.5f + 1.1f * part) * beat; behind.color = GlowOf(hidden[nearest]); behind.transform.localPosition = FaceAt(nearest) + Vector3.back * .28f;
                if (UnityEngine.Random.value < dt * (2 + 7 * part) && cuts[nearest].Count > 0) Spark(OnWall(nearest, cuts[nearest][UnityEngine.Random.Range(0, cuts[nearest].Count)].At), Vector3.back + Vector3.up * .4f, 1, .35f, GlowOf(hidden[nearest]), .014f);
            }
            behind.intensity = Mathf.MoveTowards(behind.intensity, want, dt * 5);
            if (!shimmer) return;
            shimmer.volume = Mathf.MoveTowards(shimmer.volume, nearest >= 0 ? .85f : 0, dt * 1.4f);
            if (nearest >= 0) shimmer.transform.localPosition = FaceAt(nearest);
            if (shimmer.volume > .01f && !shimmer.isPlaying) shimmer.Play(); else if (shimmer.volume <= .01f && shimmer.isPlaying) shimmer.Pause();
        }
        /// Out of the hollow it comes, over the falling piece.
        void Revealed(int face, int find)
        {
            Comes(face, false, true); Reveal(face, find);
        }
        void Reveal(int face, int find)
        {
            var at = FaceAt(face); var light = GlowOf(find);
            Play("step3", at, .5f, 1, true); Soon(.12f, () => Play("step5", at, .55f, 1, true)); Soon(.24f, () => Play("step6", at, .6f, 1, true)); if (find >= FirstCrown) Soon(.36f, () => Play("step8", at, .7f, 1, true));
            Spark(at + Vector3.back * .15f, Vector3.back + Vector3.up * .5f, find >= FirstCrown ? 70 : 42, 2.7f, light, .018f); Glow(at + Vector3.back * .5f, light, 2.4f);
        }

        // ---- lying about or in somebody's hands
        void Carried(float t, float dt)
        {
            int first = (int?)NativeCabaretClient.World?["snow"]?["first"] ?? -999; bool shown = false;
            if (jail["kinds"] is JObject kinds) foreach (var pair in kinds)
            {
                int kind = (int)pair.Value; if (kind < Wonder || !int.TryParse(pair.Key, out int lump) || !NativeProps.Where(first + lump, out var at) || !Contains(at)) continue;
                var light = GlowOf(kind - Wonder);
                if (!shown) { shown = true; findLight.transform.position = at + Vector3.up * .12f; findLight.color = light; Halo(at, light, t); }
                if (UnityEngine.Random.value < dt * 5) Spark(at - Middle, Vector3.up, 1, .5f, light, .012f);
            }
            if (!shown && halo.Drawn.gameObject.activeSelf) halo.Drawn.gameObject.SetActive(false);
            findLight.intensity = Mathf.MoveTowards(findLight.intensity, shown ? .8f + .2f * Mathf.Sin(t * 3) : 0, dt * 3);
        }
        Light findLight; SpriteLike halo;
        /// A soft glow behind what was found, so that nobody loses it in the dust.
        void Halo(Vector3 at, Color light, float t)
        {
            var eye = Camera.main; if (!eye) return;
            var go = halo.Drawn.gameObject; if (!go.activeSelf) go.SetActive(true);
            var away = (at - eye.transform.position).normalized; go.transform.position = at + away * .05f; go.transform.rotation = eye.transform.rotation * Quaternion.Euler(0, 0, t * 11);
            go.transform.localScale = Vector3.one * (.50f + .04f * Mathf.Sin(t * 2.6f)); halo.Paint.color = new Color(light.r, light.g, light.b, .55f);
        }
        internal static string BelongsTo(int lump) => TreatBites(lump) >= 0 ? "" : KindOf(lump) >= Wonder ? L.T("Находка — на полку слева от угля") : null;

        // ---- the shelf
        readonly Transform[] kept = new Transform[Finds.Length]; readonly float[] keptAt = new float[Finds.Length];
        Light crownLight; TextMeshPro plate; float plated = -99; int platedFor = -1;
        static readonly (float y, int count)[] Boards = { (.75f, 6), (1.20f, 5), (1.65f, 5), (2.10f, 6) };
        static Vector3 PlaceOf(int find)
        {
            int row = find < 6 ? 0 : find < 11 ? 1 : find < 16 ? 2 : 3, i = find - (row == 0 ? 0 : row == 1 ? 6 : row == 2 ? 11 : 16);
            return new Vector3(-7.82f, Boards[row].y, 3.85f + 1.80f * (i + .5f) / Boards[row].count);
        }
        void BuildFinds()
        {
            behind = Shine("Light behind the coal", room, Vector3.zero, Color.white, 0, 1.7f); findLight = Shine("Light of a find", room, Vector3.zero, Color.white, 0, 1.8f);
            crownLight = Shine("Light over the crowns", room, new Vector3(-7.32f, 2.42f, 4.75f), new Color(1, .80f, .42f), 0, 1.7f);
            halo = Star("Halo of a find", room, (Texture2D)starDrawn.Paint.mainTexture);
            for (int k = 0; k < 2; k++) airs[k] = Shine("Light of the wall " + k, room, new Vector3(k == 0 ? -4 : 3.6f, 1.5f, 5), Color.white, 0, 5.2f);
            var sample = LoadingUI.instance ? LoadingUI.instance.levelNameText : null;
            plate = QuestReplaceKit.Text(place, "Name of a find", Middle + new Vector3(-7.6f, 2.5f, 4.75f), Quaternion.Euler(0, -90, 0), new Vector2(1.9f, .34f), .9f, new Color(1, .90f, .70f), sample ? DjHud.Alphabet(sample.font) : null, owned);
            plate.transform.SetParent(room, true); plate.gameObject.SetActive(false);
        }
        void Shelved(float t)
        {
            var told = jail["shelf_of"] as JObject;
            for (int i = 0; i < Finds.Length; i++)
            {
                bool there = told != null && told[i.ToString()] != null;
                if (there && !kept[i] && props.TryGetValue(Finds[i], out var found))
                {
                    kept[i] = Thing(Finds[i], ShelfRoom); keptAt[i] = Time.time - seenSince > 1 ? t : -99;
                    float size = i >= FirstCrown ? .115f : .125f; kept[i].localScale = Vector3.one * size; kept[i].localRotation = Quaternion.Euler(0, 90 + (i * 37 % 25 - 12), 0);
                }
                if (kept[i] && kept[i].gameObject.activeSelf != there) kept[i].gameObject.SetActive(there);
                if (!there || !kept[i]) continue;
                float age = t - keptAt[i], drop = Mathf.Clamp01(age / .35f), low = props[Finds[i]].mesh.bounds.min.y * kept[i].localScale.x;
                float hop = crownedAt > 0 && i >= FirstCrown ? Hop(t - crownedAt - .5f * (i - FirstCrown)) : 0;
                kept[i].localPosition = PlaceOf(i) + new Vector3(.25f * (1 - drop) * (1 - drop), -low + .10f * (1 - drop) * (1 - drop) + hop, 0);
                if (hop > 0) kept[i].localRotation = Quaternion.Euler(0, 90 + hop * 900, 0);
            }
            // All six at home have a light of their own, for good.
            bool six = told != null; for (int i = FirstCrown; i < Finds.Length && six; i++) six = told[i.ToString()] != null;
            crownLight.intensity = Mathf.MoveTowards(crownLight.intensity, six ? .95f + .08f * Mathf.Sin(t * 1.7f) + 2.2f * Mathf.Clamp01(1 - (t - crownedAt - 3) / 4) * (t - crownedAt > 2.9f ? 1 : 0) : 0, Time.deltaTime * 4);
            // Whose it is: when it is put there, and when one looks at it.
            int at = t - plated < 4 ? platedFor : LookedAt(); bool shown = at >= 0 && told?[at.ToString()] != null;
            if (plate.gameObject.activeSelf != shown) plate.gameObject.SetActive(shown);
            if (!shown) return;
            string who = (string)told[at.ToString()];
            string words = Called(at) + "\n<size=70%>" + L.F("найдено: {0}", string.IsNullOrEmpty(who) ? L.T("кто-то давно") : who); if (plate.text != words) plate.text = words;
            var p = PlaceOf(at); plate.transform.localPosition = new Vector3(-7.55f, p.y + .36f, Mathf.Clamp(p.z, 4.2f, 5.3f));
        }
        static float Hop(float age) => age < 0 || age > .5f ? 0 : .16f * Mathf.Sin(age / .5f * Mathf.PI);
        int LookedAt()
        {
            var eye = Camera.main; if (!eye) return -1;
            var from = eye.transform.position - Middle; var way = eye.transform.forward;
            if (way.x > -.3f || from.x > -5.2f) return -1;
            var p = from + way * ((-7.82f - from.x) / way.x); int best = -1; float least = .19f;
            for (int i = 0; i < Finds.Length; i++) if (kept[i] && kept[i].gameObject.activeSelf) { var to = PlaceOf(i) + Vector3.up * .11f; float off = new Vector2(p.z - to.z, p.y - to.y).magnitude; if (off < least) { least = off; best = i; } }
            return best;
        }
        void PutOnShelf(int find)
        {
            plated = Time.time; platedFor = find; var at = PlaceOf(find) + Vector3.up * .12f;
            Play("step5", at, .5f, 1, true); Soon(.13f, () => Play("step8", at, .55f, 1, true)); Spark(at, Vector3.right + Vector3.up * .5f, 30, 1.7f, GlowOf(find), .015f); Glow(at + Vector3.right * .4f, GlowOf(find), 1.6f);
        }
        float crownedAt = -99;
        /// All six are home: each hops in its turn up the scale, then gold comes down over the whole shelf.
        void Crowned()
        {
            crownedAt = Time.time; var middle = new Vector3(-7.7f, 2.3f, 4.75f);
            for (int i = 0; i < 6; i++) { int n = i; Soon(.5f * n + .02f, () => { var at = PlaceOf(FirstCrown + n) + Vector3.up * .15f; Play("step" + (n + 1), at, .8f, 1, true); Spark(at, Vector3.up, 26, 2.2f, Gold, .018f); Glow(at + Vector3.right * .5f, Gold, 2); }); }
            Soon(3.1f, () =>
            {
                foreach (string step in new[] { "step1", "step3", "step5", "step8" }) Play(step, middle, .8f, 1, true); Play("bell", middle, .9f, 1);
                Flash(middle + Vector3.right * .6f, Gold, 3.4f); Spark(middle, Vector3.up + Vector3.right * .6f, 150, 4.6f, Gold, .024f); Sway(middle, .4f);
            });
        }

        // ---- deeper
        /// The wall gives way from the hopper's end to the other, and another is behind it.
        void Deeper()
        {
            Play("rumble", new Vector3(0, 1.5f, 6), 1, .9f); Shaken(Vector3.zero, 1); Shaken(new Vector3(-4, 0, 3), 1); Shaken(new Vector3(4, 0, 3), 1); KickNear(new Vector3(0, 1.5f, 6), 3, 16);
            for (int n = 0; n < 8; n++)
            {
                int i = 7 - n; giving[i] = Time.time + .5f + .16f * n;
                Soon(.5f + .16f * n, () =>
                {
                    int to = WallNow(i); var at = FaceAt(i); Deepen(i, to); giving[i] = 0; cuts[i].Clear(); told[i] = null; drawn[i] = Time.time; broke[i] = loose[i].Broke = Time.time - Drops; loose[i].Landed = true;
                    Dust(at, Vector3.back * .9f, 20, .6f, .6f, Powder, .6f, 2.8f); Dust(at + Vector3.down * .9f, Vector3.back * 1.5f, 10, .5f, .4f, Powder, .5f, 2.6f);
                    chipDepth = to; for (int c = 0; c < 22; c++) Crumb(at + new Vector3(UnityEngine.Random.Range(-.8f, .8f), UnityEngine.Random.Range(-.9f, .9f), -.15f), UnityEngine.Random.Range(.02f, .08f), new Vector3(0, 0, UnityEngine.Random.Range(-1.8f, -.3f))); chipDepth = 0;
                    flare[i] = 1; if (i % 2 == 1) Play(Of("fall", i), at, .8f, 1); KickNear(at, 1.2f, 6);
                });
            }
        }
        readonly float[] giving = new float[8];
        int WallNow(int face) => jail?["walls"] is JArray w && w.Count > face ? Mathf.Clamp((int)w[face], 0, Depths - 1) : 0;
        /// Whoever comes in later sees the wall as it is now.
        void Depth() { for (int i = 0; i < 8; i++) { int want = WallNow(i); if (giving[i] == 0 && want != deep[i] && stones[want, i, 0]) Deepen(i, want); } }
        // The deeper walls are only fetched once somebody is in the mine: nobody waits for them.
        bool deeperAsked;
        IEnumerator FetchDeeper()
        {
            deeperAsked = true;
            if (!Packed.Has("PrisonDeep.glb")) yield break;
            var reading = HallWork.Run(9, () => Read("PrisonDeep.glb"));
            while (!reading.IsCompleted) yield return null;
            if (reading.IsFaulted) { Debug.LogWarning("[Starlight Cabaret] Deeper mine unavailable: " + reading.Exception); yield break; }
            var (model, pictures) = reading.Result;
            // Put up unseen, or for a moment one looks through the coal at all that lies behind it.
            var before = new HashSet<string>(parts.Keys);
            foreach (var step in PutUp(model, pictures, false)) yield return step;
            foreach (var part in parts) if (!before.Contains(part.Key) && !part.Key.StartsWith("Heart.", StringComparison.Ordinal)) part.Value.gameObject.SetActive(true);
            Sort(); Glows();
            for (int d = 1; d < Depths; d++) foreach (var (kind, file, most) in new[] { ("heavy", "prison-blow", 6), ("coal", "prison-tap", 5), ("fall", "prison-fall", 3) })
            {
                var of = new List<AudioClip>();
                for (int n = 1; n <= most; n++) if (Have(file + d + "-" + n)) { of.Add(Recording(file + d + "-" + n)); yield return null; }
                if (of.Count > 0) takes[kind + d] = of.ToArray();
            }
        }
        /// The sound of a place: of the wall it shows now.
        string Of(string kind, int face) => deep[face] > 0 && takes.ContainsKey(kind + deep[face]) ? kind + deep[face] : kind;

        // ---- what shines in the deeper walls: it breathes, and flares up where one strikes
        static readonly Color[] Inner = { Color.black, new Color(.86f, .82f, .98f), new Color(.98f, 1.06f, 1.14f), new Color(1.12f, .84f, .54f) };
        static readonly Color[] Air = { Color.black, new Color(.60f, .52f, 1), new Color(.44f, .80f, 1), new Color(1, .66f, .28f) };
        static readonly float[] Airy = { 0, .42f, .62f, .55f };
        readonly MeshRenderer[,,] shining = new MeshRenderer[Depths, 8, 2];
        readonly Light[] airs = new Light[2]; readonly float[] flare = new float[8];
        MaterialPropertyBlock lits; static readonly int Emits = Shader.PropertyToID("_EmissionColor");
        void Glows()
        {
            for (int d = 1; d < Depths; d++) for (int i = 0; i < 8; i++)
            {
                if (stones[d, i, 4]) shining[d, i, 0] = stones[d, i, 4].GetComponent<MeshRenderer>();
                if (d == 3 && stones[d, i, 3]) shining[d, i, 1] = stones[d, i, 3].GetComponent<MeshRenderer>();
            }
        }
        void Shines(float t, float dt)
        {
            lits ??= new MaterialPropertyBlock();
            for (int k = 0; k < 2; k++)
            {
                var tint = Color.black; float power = 0;
                for (int i = 4 * k; i < 4 * k + 4; i++)
                {
                    int d = deep[i]; flare[i] = Mathf.MoveTowards(flare[i], 0, dt * 2.2f);
                    if (d == 0) continue;
                    float breath = .82f + .18f * Mathf.Sin(t * 1.15f + i * 1.9f) + .9f * flare[i] + .5f * dark;
                    for (int m = 0; m < 2; m++) if (shining[d, i, m]) { lits.SetColor(Emits, Inner[d] * (m == 0 ? breath : .62f * breath)); shining[d, i, m].SetPropertyBlock(lits); }
                    tint += Air[d] * Airy[d]; power += Airy[d] * breath / 4;
                }
                if (tint.maxColorComponent > 0) airs[k].color = tint / tint.maxColorComponent;
                airs[k].intensity = Mathf.MoveTowards(airs[k].intensity, power, dt * 2);
            }
        }
    }
}
