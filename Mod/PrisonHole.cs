using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    // The way out as it looks from inside the mine (Server/src/prison_escape.rs has the rules): the loose stone, the earth behind
    // it and the spoon, the boards, the passage and the chamber under the snow. What of it the art has not brought is a grey box.
    internal sealed partial class Prison
    {
        static JObject wayOut;
        internal static JObject WayOut
        {
            get
            {
                if (wayOut != null) return wayOut;
                using var stream = typeof(Prison).Assembly.GetManifestResourceStream("Prison.escape");
                using var file = new StreamReader(stream);
                return wayOut = JObject.Parse(file.ReadToEnd());
            }
        }
        /// The middle of the hole on the wall; how wide and how high it is.
        static Vector3 Hole => V(WayOut["hole"]);
        static float HoleWide => (float)WayOut["wide"];
        static float HoleHigh => (float)WayOut["high"];
        const int EarthWide = 4, EarthTall = 3, EarthDeep = 6, Tugs = 3;

        // ---- what is solid: the wall with the hole in it, the passage, and what stops the hole (the server's own boxes)
        BoxCollider plug;
        /// The wall in three pieces round the hole, the first of them in its old place in the list.
        static JArray HoleIn(JArray solids)
        {
            // The cleft behind the shelf is a hole of the same kind.
            var mouth = V(WayOut["shelf"]["mouth"]);
            return HoleIn(HoleIn(solids, Hole.x, Hole.z, HoleWide, HoleHigh), mouth.x, mouth.z, (float)WayOut["shelf"]["wide"], (float)WayOut["shelf"]["high"]);
        }
        static JArray HoleIn(JArray solids, float hx, float pz, float wide, float high)
        {
            var cut = new JArray(); var more = new List<JArray>();
            float px = hx - .25f;
            foreach (var row in solids)
            {
                float x = (float)row[0], y = (float)row[1], z = (float)row[2], w = (float)row[3], h = (float)row[4], d = (float)row[5];
                if (Mathf.Abs(x - px) > .01f || w > .51f || Mathf.Abs(z - pz) > (d - wide) / 2) { cut.Add(row.DeepClone()); continue; }
                float near = z - d / 2, far = z + d / 2, a = pz - wide / 2, b = pz + wide / 2, low = y - h / 2, top = y + h / 2;
                cut.Add(new JArray(x, y, (near + a) / 2, w, h, a - near));
                more.Add(new JArray(x, y, (b + far) / 2, w, h, far - b));
                more.Add(new JArray(x, (low + high + top) / 2, pz, w, top - low - high, wide));
            }
            foreach (var row in more) cut.Add(row);
            return cut;
        }
        void BuildPassage(Transform walls)
        {
            // (Said of itself, for the walls of the cellar are built with it too.)
            BoxCollider Box(string name, Vector3 at, Vector3 size, global::Materials.Type kind)
            {
                var part = new GameObject(name); part.transform.SetParent(walls, false); part.transform.localPosition = at;
                var box = part.AddComponent<BoxCollider>(); box.size = size;
                CabaretGround.Mark(box, transform, kind);
                return box;
            }
            var rows = (JArray)WayOut["solids"];
            for (int i = 0; i < rows.Count; i++) Box("Passage box " + i, V(rows[i]), new Vector3((float)rows[i][3], (float)rows[i][4], (float)rows[i][5]), global::Materials.Type.Gravel);
            BuildCellar(Box);
            plug = Box("Mine box plug", new Vector3(Hole.x - .25f, HoleHigh / 2, Hole.z), new Vector3(.5f, HoleHigh, HoleWide), global::Materials.Type.Gravel);
        }
        /// The rock's own picture goes where the hole is; the rim of the hole covers the ragged edge.
        static void Pierce(Mesh rock)
        {
            if (!NativeCabaretClient.Implements("escape")) return;
            var at = rock.vertices; var tris = rock.triangles; var keep = new List<int>(tris.Length);
            var low = new Vector3(-99, .06f, Hole.z - .45f); var high = new Vector3(-7.9f, .78f, Hole.z + .45f);
            bool cleft = NativeCabaretClient.Implements("ways");
            for (int i = 0; i < tris.Length; i += 3)
            {
                Vector3 a = at[tris[i]], b = at[tris[i + 1]], c = at[tris[i + 2]], least = Vector3.Min(a, Vector3.Min(b, c)), most = Vector3.Max(a, Vector3.Max(b, c));
                bool Touches(Vector3 from, Vector3 to) => least.x < to.x && most.y > from.y && least.y < to.y && most.z > from.z && least.z < to.z;
                // (Behind the shelf only what lies wholly in the rock: a loose stone stands in front of it.)
                bool touches = Touches(low, high) || cleft && most.x < -8 && most.z > 3.95f && least.z < 4.55f && least.y < 1.8f && most.y > .06f;
                if (!touches) { keep.Add(tris[i]); keep.Add(tris[i + 1]); keep.Add(tris[i + 2]); }
            }
            rock.SetTriangles(keep, 0);
        }

        // ---- what is seen
        Transform stone, board, dugOut, roof, tunnel, ownSpoon, ownScoop;
        readonly Transform[] planks = new Transform[3];
        Mesh earth, hollows; MeshRenderer earthDrawn, hollowsDrawn; Color32[] hollow; Vector3[] earthAt; Vector2[] earthUv; int[] earthTris;
        readonly float[] shownEarth = new float[EarthWide * EarthTall];
        const int GridWide = 25, GridTall = 21;
        const float Thick = .5f;
        readonly List<(Vector2 at, float when, float deep)> dents = new List<(Vector2, float, float)>();
        ParticleSystem clay;
        Light coldLight, mouthLight, handLight;
        AudioSource draught, under;
        Material clayPaint;
        bool wayBuilt, wayOpen, wayOn;
        int tugged; float tuggedAt = -9, stoneAt = -99, throughAt = -99, boardAt = -99;
        bool boarded;
        static readonly Color Clay = new Color(.30f, .215f, .155f);

        Transform Part(string name, Func<Transform> grey)
        {
            if (parts.TryGetValue(name, out var made)) return made;
            var t = grey(); t.name = name + " (grey)";
            return t;
        }
        void BuildEscape()
        {
            wayBuilt = NativeCabaretClient.Implements("escape");
            if (!wayBuilt) return;
            var rockGrey = QuestReplaceKit.Lit(new Color(.34f, .33f, .36f), 0, .08f, new Color(.10f, .10f, .115f), owned);
            clayPaint = QuestReplaceKit.Lit(Clay * 1.5f, 0, .06f, Clay * .38f, owned);
            // The art's earth comes as the picture of a square that is not shown.
            if (parts.TryGetValue("Escape.earth", out var square))
            {
                square.gameObject.SetActive(false); var drawn = square.GetComponent<MeshRenderer>().sharedMaterial; var picture = drawn ? drawn.mainTexture : null;
                // (Seen on 31 December in the client of the server's gate, which plays without a graphics card: no picture here. The plain clay stays then, and with it the prison.)
                if (picture)
                {
                    picture.wrapMode = TextureWrapMode.Repeat;
                    clayPaint = QuestReplaceKit.Lit(new Color(1, .84f, .68f), 0, .04f, new Color(.46f, .34f, .235f), owned); clayPaint.mainTexture = picture;
                    if (clayPaint.HasProperty("_EmissionMap")) clayPaint.SetTexture("_EmissionMap", picture);
                }
                else Debug.LogWarning("[Starlight Cabaret] Prison: the earth has no picture (" + (drawn && drawn.shader ? drawn.shader.name : "no paint") + "), plain clay instead");
            }
            var plankGrey = QuestReplaceKit.Lit(new Color(.42f, .28f, .16f), 0, .1f, new Color(.13f, .085f, .05f), owned);
            var snowGrey = QuestReplaceKit.Lit(new Color(.70f, .80f, .95f), 0, .1f, new Color(.16f, .24f, .42f), owned);
            Transform Cube(Transform parent, Vector3 at, Vector3 size, Material paint, float turn = 0) => QuestReplaceKit.Block(parent, PrimitiveType.Cube, at, size, Quaternion.Euler(turn, 0, 0), paint).transform;

            stone = Part("Escape.stone", () => Cube(room, new Vector3(Hole.x + .05f, Hole.y, Hole.z), new Vector3(.22f, .74f, .84f), rockGrey, 3));
            Part("Escape.rim", () =>
            {
                var rim = new GameObject("rim").transform; rim.SetParent(room, false); rim.localPosition = new Vector3(Hole.x, 0, Hole.z);
                foreach (var (z, y, high, wide) in new[] { (-.56f, .40f, .84f, .30f), (.56f, .40f, .84f, .30f), (0f, .87f, .28f, 1.40f) }) Cube(rim, new Vector3(-.27f, y, z), new Vector3(.62f, high, wide), rockGrey);
                return rim;
            });
            board = Part("Escape.board", () =>
            {
                var b = new GameObject("board").transform; b.SetParent(room, false); b.localPosition = new Vector3(Hole.x + .14f, Hole.y + .02f, Hole.z);
                for (int i = 0; i < 3; i++) planks[i] = Cube(b, new Vector3(0, (i - 1) * .27f, 0), new Vector3(.05f, .22f, 1.05f), plankGrey, new[] { -7, 4, -3 }[i]);
                return b;
            });
            board.gameObject.SetActive(false);
            dugOut = Part("Escape.heap", () => QuestReplaceKit.Block(room, PrimitiveType.Sphere, new Vector3(Hole.x + .55f, 0, Hole.z), new Vector3(.7f, .4f, .9f), Quaternion.identity, clayPaint).transform);
            heapSize = dugOut.localScale; dugOut.gameObject.SetActive(false);
            tunnel = Part("Escape.tunnel", () =>
            {
                var t = new GameObject("tunnel").transform; t.SetParent(room, false);
                foreach (var row in (JArray)WayOut["solids"]) if ((float)row[1] < 1.6f) Cube(t, V(row), new Vector3((float)row[3], (float)row[4], (float)row[5]), clayPaint);
                return t;
            });
            roof = Part("Escape.roof", () => Cube(room, new Vector3(-13.1f, 1.70f, Hole.z), new Vector3(3, .5f, 2.8f), snowGrey));
            roofAt = roof.localPosition;
            beyond = new List<GameObject> { tunnel.gameObject, roof.gameObject }; foreach (var name in new[] { "Escape.den", "Escape.flame" }) if (parts.TryGetValue(name, out var more)) beyond.Add(more.gameObject);
            foreach (var part in beyond) part.SetActive(false);
            BuildEarth();
            clay = Cloud("Earth crumbs", 420, clayPaint, 1.2f, (s, r) =>
            {
                r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = props["Lump0"].mesh; r.alignment = ParticleSystemRenderSpace.World; r.receiveShadows = true;
                var main = s.main; main.startRotation3D = true;
                var hit = s.collision; hit.enabled = true; hit.type = ParticleSystemCollisionType.World; hit.bounce = .12f; hit.dampen = .6f; hit.quality = ParticleSystemCollisionQuality.High; hit.collidesWith = 1; hit.radiusScale = .8f;
                var small = s.sizeOverLifetime; small.enabled = true; small.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 1), new Keyframe(.85f, 1), new Keyframe(1, 0)));
            });
            coldLight = Shine("Light through the snow", room, new Vector3(-13.1f, .55f, Hole.z), new Color(.50f, .68f, 1), 0, 4.2f);
            mouthLight = Shine("Light in the hole", room, new Vector3(Hole.x - .45f, .42f, Hole.z), new Color(.52f, .70f, 1), 0, 2.4f);
            handLight = Shine("Light by the bunks", room, new Vector3(Hole.x + .42f, .92f, Hole.z - .42f), new Color(1, .74f, .48f), 0, 2.3f);
            ownSpoon = Spoon(out ownScoop); ownSpoon.gameObject.SetActive(false); OwnShadow.Carry(ownSpoon.gameObject);
        }
        Vector3 heapSize, roofAt; List<GameObject> beyond;
        /// Crouched before the hole: the head goes down before one is under the stones, not after.
        internal static bool Ducks
        {
            get
            {
                if (!instance || !instance.wayOpen || !PlayerController.instance || !PlayerController.instance.rb) return false;
                var at = PlayerController.instance.rb.position - Middle; return at.x < -6.75f && at.x > -9.2f && Mathf.Abs(at.z - Hole.z) < .75f;
            }
        }
        /// Grip at the pivot, the bowl towards +z.
        Transform Spoon(out Transform full)
        {
            Transform spoon;
            if (props.ContainsKey("Trowel")) { spoon = Thing("Trowel", room); full = Thing("Scoop", spoon); return spoon; }
            spoon = new GameObject("Mine spoon").transform; spoon.SetParent(room, false);
            var tin = QuestReplaceKit.Lit(new Color(.55f, .53f, .50f), .3f, .35f, new Color(.13f, .125f, .12f), owned);
            QuestReplaceKit.Block(spoon, PrimitiveType.Cylinder, new Vector3(0, 0, .06f), new Vector3(.022f, .13f, .022f), Quaternion.Euler(90, 0, 0), tin);
            QuestReplaceKit.Block(spoon, PrimitiveType.Sphere, new Vector3(0, 0, .235f), new Vector3(.085f, .03f, .12f), Quaternion.identity, tin);
            full = QuestReplaceKit.Block(spoon, PrimitiveType.Sphere, new Vector3(0, .018f, .235f), new Vector3(.078f, .05f, .105f), Quaternion.identity, clayPaint).transform;
            return spoon;
        }

        // ---- the earth: a skin over the hole that one dents where one scoops, and that falls away where nothing is left behind it
        void BuildEarth()
        {
            for (int i = 0; i < shownEarth.Length; i++) shownEarth[i] = EarthDeep;
            earth = new Mesh { name = "Earth in the hole" }; earth.MarkDynamic(); owned.Add(earth);
            earthAt = new Vector3[GridWide * GridTall]; earthUv = new Vector2[earthAt.Length];
            for (int y = 0; y < GridTall; y++) for (int x = 0; x < GridWide; x++) earthUv[y * GridWide + x] = new Vector2(x / (GridWide - 1f) * 1.1f, y / (GridTall - 1f));
            var go = new GameObject("Earth in the hole"); go.transform.SetParent(room, false); go.transform.localPosition = new Vector3(Hole.x, 0, Hole.z);
            earthDrawn = Show(go, earth, clayPaint);
            // The deeper, the darker, and darkest where a spoon has just been: no light in the mine is near enough to do that.
            hollows = new Mesh { name = "Shade in the earth" }; hollows.MarkDynamic(); owned.Add(hollows); hollow = new Color32[earthAt.Length];
            var ink = new Material(Shader.Find("Sprites/Default")) { name = "Shade in the earth" }; owned.Add(ink);
            var dark = new GameObject("Shade in the earth"); dark.transform.SetParent(go.transform, false); dark.transform.localPosition = new Vector3(.006f, 0, 0);
            hollowsDrawn = Show(dark, hollows, ink);
            Shape(true);
        }
        /// Where a point of the hole lies, metres along and up from its middle.
        static Vector2 Cell(int x, int y) => new Vector2((x + .5f) / EarthWide * HoleWide - HoleWide / 2, (y + .5f) / EarthTall * HoleHigh - HoleHigh / 2);
        /// How much earth is left at a point, 0..1.
        float Level(float along, float up)
        {
            float u = Mathf.Clamp((along + HoleWide / 2) / HoleWide * EarthWide - .5f, 0, EarthWide - 1), v = Mathf.Clamp((up + HoleHigh / 2) / HoleHigh * EarthTall - .5f, 0, EarthTall - 1);
            int x = Mathf.Min((int)u, EarthWide - 2), y = Mathf.Min((int)v, EarthTall - 2); float a = Mathf.SmoothStep(0, 1, u - x), b = Mathf.SmoothStep(0, 1, v - y);
            float At(int i, int k) => shownEarth[k * EarthWide + i];
            return Mathf.Lerp(Mathf.Lerp(At(x, y), At(x + 1, y), a), Mathf.Lerp(At(x, y + 1), At(x + 1, y + 1), a), b) / EarthDeep;
        }
        float DepthAt(float along, float up)
        {
            float deep = (1 - Level(along, up)) * Thick + .035f * Mathf.PerlinNoise(along * 9 + 3, up * 9 + 7) + .014f * Mathf.PerlinNoise(along * 31 + 5, up * 31);
            foreach (var d in dents) { float off = (new Vector2(along, up) - d.at).sqrMagnitude / (.085f * .085f); if (off < 6) deep += d.deep * Mathf.Exp(-off) * (1 - Mathf.Clamp01((Time.time - d.when - .35f) / .5f)); }
            return deep;
        }
        static readonly (int, int)[] Around = { (3, 0), (-3, 0), (0, 3), (0, -3), (2, 2), (-2, 2), (2, -2), (-2, -2) };
        List<int> shadeTris = new List<int>();
        void Shape(bool faces)
        {
            for (int y = 0; y < GridTall; y++) for (int x = 0; x < GridWide; x++)
            {
                float along = (x / (GridWide - 1f) - .5f) * .96f, up = (y / (GridTall - 1f) - .5f) * .80f;
                earthAt[y * GridWide + x] = new Vector3(-.03f - DepthAt(along, up), up + HoleHigh / 2, along);
            }
            earth.vertices = earthAt;
            if (faces)
            {
                earth.uv = earthUv; var tris = new List<int>();
                bool Gone(int i) { var p = earthAt[i]; return Level(p.z, p.y - HoleHigh / 2) < .045f; }
                for (int y = 0; y + 1 < GridTall; y++) for (int x = 0; x + 1 < GridWide; x++)
                {
                    int a = y * GridWide + x, b = a + 1, c = a + GridWide, d = c + 1;
                    if (Gone(a) && Gone(b) && Gone(c) && Gone(d)) continue;
                    tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d);
                }
                earth.SetTriangles(tris, 0); shadeTris = tris;
            }
            earth.RecalculateNormals(); earth.RecalculateBounds();
            for (int y = 0; y < GridTall; y++) for (int x = 0; x < GridWide; x++)
            {
                int i = y * GridWide + x; float here = -earthAt[i].x, round = 0;
                foreach (var (dx, dy) in Around) round -= earthAt[Mathf.Clamp(y + dy, 0, GridTall - 1) * GridWide + Mathf.Clamp(x + dx, 0, GridWide - 1)].x;
                float shade = .50f * Mathf.Clamp01((here - .05f) / Thick) + 9 * Mathf.Max(0, here - round / Around.Length);
                hollow[i] = new Color(.035f, .022f, .014f, Mathf.Clamp(shade, 0, .82f));
            }
            hollows.Clear(); hollows.vertices = earthAt; hollows.colors32 = hollow; hollows.SetTriangles(shadeTris, 0); hollows.RecalculateBounds();
        }
        /// The very surface under the eye.
        bool OnEarth(Vector3 from, Vector3 way, out Vector2 at, out Vector3 place)
        {
            at = default; place = default;
            if (way.x > -.05f) return false;
            float x = Hole.x - .05f;
            for (int i = 0; i < 4; i++)
            {
                place = from + way * ((x - from.x) / way.x);
                at = new Vector2(Mathf.Clamp(place.z - Hole.z, -HoleWide / 2, HoleWide / 2), Mathf.Clamp(place.y - Hole.y, -HoleHigh / 2, HoleHigh / 2));
                x = Hole.x - .03f - DepthAt(at.x, at.y);
            }
            place = new Vector3(x, Hole.y + at.y, Hole.z + at.x);
            return true;
        }

        // ---- the key
        readonly PrisonRules.Swing spoon = new PrisonRules.Swing();
        float spoonAt = -9, scoopedAt = -9, pushedAt = -9; bool handSpent; int scooped; Vector3 into; bool tossed = true, sank;
        /// Nobody is told what to do; the key alone says that something can be done.
        bool AtHole(Vector3 from, Vector3 way, bool down, bool pressed, KeyCode key, out string hint)
        {
            hint = "";
            float best = 1;
            if (!wayBuilt || !wayOn || wayOpen || boarded || NativeProps.InHand >= 0 || !On(from, way, Hole, 2.1f, .66f, .52f, ref best)) { spoon.Drop(); handSpent = down; return false; }
            if (tugged < Tugs)
            {
                if (pressed && Time.time >= nextAsk) { nextAsk = Time.time + .74f; handSpent = true; Send(new JObject { { "op", "tug" } }); Wobble(); }
                hint = key + "   …";
                return true;
            }
            spoonAt = Time.time;
            if (!down) handSpent = false;
            if (scooped < 2) hint = key + "   …";
            if (!OnEarth(from, way, out var at, out var place)) return true;
            float was = spoon.Raised;
            var blow = spoon.Step(down && !handSpent, Time.unscaledTimeAsDouble);
            if (spoon.Raised > 0) into = place;
            if (was <= .02f && spoon.Raised > .02f) { pushedAt = Time.time; Play("scoop", place, .55f); Crumble(place, 3, .5f); }
            if (blow == PrisonRules.Blow.None) return true;
            bool full = blow != PrisonRules.Blow.Short;
            scooped++; scoopedAt = Time.time; tossed = false; heavy = full;
            Send(new JObject { { "op", "scoop" }, { "full", full }, { "at", new JArray(Math.Round(at.x, 2), Math.Round(at.y, 2)) } });
            Dent(at, full); Crumble(place, full ? 9 : 5, 1);
            return true;
        }
        /// From the guard's side: a friend looks at the Nutcracker and calls him over. What it is good for they find out themselves.
        float calledAt = -99;
        bool Calls(Vector3 from, Vector3 way, bool pressed, KeyCode key, out string hint)
        {
            hint = ""; float best = 1;
            if (!wayBuilt || NativeProps.InHand >= 0 || Time.time - calledAt < 6 || !On(from, way, guard.Figure.Root.localPosition + Vector3.up * 1.05f, 7, .55f, 1.15f, ref best)) return false;
            hint = key + L.T("   Позвать Щелкунчика");
            if (pressed && Time.time >= nextAsk) { nextAsk = Time.time + .8f; Send(new JObject { { "op", "call" } }); }
            return true;
        }
        bool heavy;
        void Dent(Vector2 at, bool full) { dents.Add((at, Time.time, full ? .085f : .05f)); if (dents.Count > 14) dents.RemoveAt(0); }
        void Wobble() { tuggedAt = Time.time; Play("tug", Hole + Vector3.right * .1f, .7f); Dust(Hole + new Vector3(.1f, .3f, 0), new Vector3(.4f, -.2f, 0), 4, .16f, .3f, Powder, .3f, 1.6f); Crumble(Hole + new Vector3(.12f, .3f, 0), 4, .4f); }
        void Crumble(Vector3 at, int count, float pace)
        {
            for (int i = 0; i < count; i++)
                clay.Emit(new ParticleSystem.EmitParams
                {
                    position = Middle + at + Scatter(.05f) + Vector3.right * .04f, velocity = new Vector3(UnityEngine.Random.Range(.2f, .9f), UnityEngine.Random.Range(-.1f, .7f), UnityEngine.Random.Range(-.5f, .5f)) * pace, startSize = UnityEngine.Random.Range(.008f, .028f),
                    startLifetime = UnityEngine.Random.Range(2.5f, 5), startColor = Color.white, rotation3D = Scatter(180)
                }, 1);
        }

        // ---- what the server tells of
        readonly Dictionary<int, (float at, Vector3 place, Transform spoon, Transform full)> spooners = new Dictionary<int, (float, Vector3, Transform, Transform)>();
        void EscapeHappened(string kind, Vector3 at, int actor, int streak)
        {
            if (!wayBuilt || WaysHappened(kind, at, actor, streak)) return;
            bool mine = actor == CabaretNetwork.Actor;
            switch (kind)
            {
                case "tug": case "stoneout":
                    if (!mine) Wobble();
                    if (kind == "stoneout") { stoneAt = Time.time; Play("stoneout", Hole + Vector3.right * .3f, .9f); Soon(StoneFalls, () => { Dust(Hole + new Vector3(.5f, -.3f, .8f), Vector3.up * .3f, 8, .26f, .35f, Powder); KickNear(Hole, .8f, 4); }); }
                    break;
                case "scoop": case "pick_at":
                    if (mine) break;
                    spooners.TryGetValue(actor, out var s); if (!s.spoon) s.spoon = Spoon(out s.full);
                    s.at = Time.time; s.place = at; spooners[actor] = s;
                    Play("scoop", at, .4f); Dent(new Vector2(at.z - Hole.z, at.y - Hole.y), kind == "scoop"); Crumble(at, 6, 1); Soon(.3f, () => Play("toss", at + Vector3.right * .5f, .3f));
                    break;
                case "board": case "gone": if (kind == "board" || at.z < 2 && at.x < -7) Nailed(); break;
                // Two knuckles on the iron.
                case "call": calledAt = streak == 1 ? Time.time : Time.time - 4.5f; Play("bars", at + new Vector3(0, -.25f, .4f), .45f, 1.7f); Soon(.17f, () => Play("bars", at + new Vector3(0, -.25f, .4f), .5f, 1.75f)); break;
                case "daylight":
                    throughAt = Time.time; Play("through", Hole, .9f); Crumble(Hole, 26, 1.6f); Dust(Hole, Vector3.right * .8f, 14, .3f, .35f, Powder, .25f, 2.4f); Flakes(26, 2.6f); KickNear(Hole, 1, 3);
                    break;
            }
        }
        /// By the sounds: the stone stands on the floor, the planks are slapped on and the hammer comes down three times.
        const float StoneFalls = .72f;
        static readonly float[] Hammer = { .45f, .83f, 1.21f };
        void Nailed()
        {
            boardAt = Time.time; Play("board", Hole + Vector3.right * .2f, .9f);
            foreach (float at in Hammer) Soon(at, () => { KickNear(Hole, .9f, 4); Dust(Hole + Vector3.right * .2f, Vector3.right * .4f, 4, .2f, .3f, Powder, .3f, 1.6f); });
        }
        /// Out of the joint, and then out of the hole, comes the yard's own snow.
        void Flakes(int count, float pace)
        {
            for (int i = 0; i < count; i++)
                motes.Emit(new ParticleSystem.EmitParams
                {
                    position = Middle + Hole + new Vector3(.12f, UnityEngine.Random.Range(-.34f, .36f), UnityEngine.Random.Range(-.40f, .40f)), velocity = new Vector3(UnityEngine.Random.Range(.35f, 1), UnityEngine.Random.Range(-.15f, .1f), UnityEngine.Random.Range(-.25f, .25f)) * pace,
                    startSize = UnityEngine.Random.Range(.010f, .022f), startLifetime = UnityEngine.Random.Range(1.4f, 3), startColor = new Color(.84f, .92f, 1, .95f)
                }, 1);
        }

        // ---- every frame
        float flakesAt; float trembled;
        void Escaping(double now, float hz, float t, float dt)
        {
            if (!wayBuilt || !(jail["escape"] is JObject way)) return;
            wayOn = (bool?)way["on"] == true && (bool?)way["used"] != true && (way["way"] == null || (int)way["way"] == 0);
            bool open = (bool?)way["open"] == true, shut = (ulong?)way["board"] > now;
            tugged = (int?)way["tugs"] ?? 0;
            if (plug.enabled == open) plug.enabled = !open;
            wayOpen = open;
            bool stoneWay = way["way"] == null || (int)way["way"] == 0, over = shut && wayOn || (bool?)way["used"] == true && stoneWay;
            // Put on while nobody looked: they are simply there.
            if (over && !boarded && t - boardAt > 1.5f) boardAt = t - 9;
            boarded = over;
            Boarding(t);

            // The stone: in its place, moved a finger's breadth with every tug, then on the floor.
            bool lies = tugged >= Tugs && (wayOn || (bool?)way["used"] == true && stoneWay);
            if (lies && stoneAt < 0) stoneAt = t - 9;
            if (!lies) stoneAt = -99;
            float shake = Mathf.Exp(-(t - tuggedAt) * 6) * Mathf.Sin((t - tuggedAt) * 38), outBy = wayOn ? tugged * .022f : 0, falls = lies ? Mathf.Clamp01((t - stoneAt) / StoneFalls) : 0, slid = Mathf.SmoothStep(0, 1, falls * 2), dropped = Mathf.Clamp01(falls * 2 - 1);
            var home = stoneHome ??= stone.localPosition;
            stone.localPosition = lies ? home + new Vector3(.05f + .30f * slid + .10f * dropped, .05f * Mathf.Sin(slid * Mathf.PI) - .05f * dropped * dropped, .98f * Mathf.SmoothStep(0, 1, falls)) : home + new Vector3(outBy, 0, .004f * shake);
            stone.localRotation = lies ? Quaternion.Euler(0, 0, 14 * dropped) : Quaternion.Euler(1.6f * shake, 2.4f * shake, 0);

            // The earth sinks to what the server says is left of it.
            bool moved = dents.Count > 0; int sum = 0;
            if (way["earth"] is JArray left) for (int i = 0; i < shownEarth.Length && i < left.Count; i++)
            {
                int have = (int)left[i]; sum += have;
                if (shownEarth[i] != have) { shownEarth[i] = Mathf.MoveTowards(shownEarth[i], have, dt * 9); moved = true; }
            }
            dents.RemoveAll(d => t - d.when > .9f);
            bool seen = lies && sum > 0; if (earthDrawn.enabled != seen) earthDrawn.enabled = hollowsDrawn.enabled = seen;
            if (moved && seen) Shape(true);
            float gone = 1 - sum / (float)(EarthDeep * EarthWide * EarthTall); bool begun = lies && gone > .02f;
            if (dugOut.gameObject.activeSelf != begun) dugOut.gameObject.SetActive(begun);
            if (begun) dugOut.localScale = Vector3.Scale(heapSize, new Vector3(.35f + .65f * gone, .15f + .85f * gone, .4f + .6f * gone));

            // What lies behind the earth is not drawn before one can see past it.
            bool past = lies && !boarded && gone > .4f; if (beyond[0].activeSelf != past) foreach (var part in beyond) part.SetActive(past);
            // Cold: a few flakes out of the joint, more of them the thinner the earth, and the blue of the yard behind it.
            if (wayOn && !boarded && t > flakesAt) { flakesAt = t + (open ? .10f : tugged == 0 ? .30f : .45f - .3f * gone); Flakes(open ? 2 : 1, open ? 1.5f : tugged == 0 ? .8f : .6f); }
            Volume(ref draught, "prison-draught", Hole, 6, wayOn && !boarded ? open ? .7f : .28f + .3f * gone : 0, dt);
            mouthLight.intensity = Mathf.MoveTowards(mouthLight.intensity, open ? .95f : lies && !boarded ? .15f + .6f * gone * gone : 0, dt * 1.5f);
            // What little light there is by the bunks: enough to see one's hands by, and a pale seam round the stone before that.
            handLight.intensity = Mathf.MoveTowards(handLight.intensity, !wayOn || boarded ? 0 : lies ? .95f : .26f + .05f * Mathf.Sin(t * 1.7f), dt * 1.2f);
            handLight.color = lies ? new Color(1, .74f, .48f) : new Color(.62f, .78f, 1);
            Under(open ? (ulong?)way["gather"] ?? 0 : 0, open, now, hz, t, dt);
        }
        Vector3? stoneHome, boardHome;
        void Boarding(float t)
        {
            if (board.gameObject.activeSelf != boarded) { board.gameObject.SetActive(boarded); if (!boarded) { Play("break", Hole, .5f, 1.3f); Dust(Hole + Vector3.right * .2f, Vector3.right * .3f, 5, .2f, .3f, Powder, .3f, 1.4f); } }
            if (!boarded) return;
            float age = t - boardAt;
            if (!planks[0]) { float k = Mathf.Clamp01(age / .16f), rung = 0; foreach (float at in Hammer) if (age > at) rung += Mathf.Exp(-(age - at) * 20) * Mathf.Cos((age - at) * 90);
                board.localPosition = (boardHome ??= board.localPosition) + new Vector3(.32f * (1 - k) * (1 - k) + .010f * rung, 0, 0); board.localRotation = Quaternion.Euler(1.1f * rung, 0, 0); return; }
            // One after another they are clapped on.
            for (int i = 0; i < 3; i++)
            {
                float k = Mathf.Clamp01((age - Hammer[i] + .12f) / .12f); planks[i].gameObject.SetActive(k > 0);
                var at = planks[i].localPosition; at.x = .35f * (1 - k); planks[i].localPosition = at;
            }
        }
        void Volume(ref AudioSource voice, string file, Vector3 at, float far, float wanted, float dt)
        {
            if (!voice) { if (wanted <= 0 || !Have(file)) return; voice = Voice(file, place, far, 0); voice.loop = true; voice.clip = Recording(file); voice.transform.localPosition = at; }
            voice.volume = Mathf.MoveTowards(voice.volume, wanted, dt * .8f);
            if (wanted > 0 && !voice.isPlaying) voice.Play(); else if (voice.volume <= 0 && voice.isPlaying) voice.Stop();
        }
        /// Under the snow: it creaks and gives, more and more; then for a breath it is still, and then it goes.
        void Under(ulong gather, bool open, double now, float hz, float t, float dt)
        {
            float left = gather == 0 ? 99 : (float)((gather - now) / hz), near = gather == 0 ? 0 : 1 - Mathf.Clamp01((left - .5f) / 6), still = gather != 0 && left < .5f ? 1 : 0;
            float pulse = .5f + .5f * Mathf.Sin(t * Mathf.Lerp(1.6f, 9, near));
            coldLight.intensity = Mathf.MoveTowards(coldLight.intensity, !open ? 0 : .16f + .04f * pulse + (.26f * pulse + .14f) * near * (1 - still) + still * .75f, dt * 4);
            roof.localPosition = roofAt + (gather == 0 || still > 0 ? Vector3.zero : new Vector3(Mathf.Sin(t * 53), Mathf.Sin(t * 47), Mathf.Sin(t * 41)) * .009f * near);
            var eye = Camera.main; bool here = eye && eye.transform.position.x - Middle.x < -8.4f;
            Volume(ref under, "prison-under", new Vector3(-13, 1, Hole.z), 7, open ? .35f + .55f * near - .5f * still : 0, dt * 2);
            if (gather == 0 || still > 0 || t < trembled) return;
            trembled = t + Mathf.Lerp(.55f, .07f, near);
            for (int i = 0; i < 2; i++)
                motes.Emit(new ParticleSystem.EmitParams
                {
                    position = Middle + new Vector3(UnityEngine.Random.Range(-14.4f, -11.8f), 1.40f, Hole.z + UnityEngine.Random.Range(-1.3f, 1.3f)), velocity = new Vector3(UnityEngine.Random.Range(-.1f, .1f), -.5f, UnityEngine.Random.Range(-.1f, .1f)),
                    startSize = UnityEngine.Random.Range(.012f, .035f + .03f * near), startLifetime = UnityEngine.Random.Range(1.2f, 2.2f), startColor = new Color(.86f, .93f, 1, 1)
                }, 1);
            if (here && near > .3f) { Kick(.25f + 1.1f * near); if (UnityEngine.Random.value < .3f * near) Play("tug", new Vector3(-13, 1.4f, Hole.z), .3f + .3f * near, 1.5f); }
        }

        // ---- the spoon in people's hands
        /// In the passage nobody carries a pick before them.
        bool Crawls(int actor) => (actor == CabaretNetwork.Actor ? Camera.main ? Camera.main.transform.position : (Vector3?)null : NativeCabaretClient.FindGuest(actor)?.position) is Vector3 at && at.x - Middle.x < (wayOpen && Mathf.Abs(at.z - Middle.z - Hole.z) < .6f ? -7.25f : -8.1f) && at.x - Middle.x > -15.6f;
        bool Spooning(int actor) => wayBuilt && (Crawls(actor) || Nailing(actor) || Stowed(actor) || (actor == CabaretNetwork.Actor ? Time.time - spoonAt < .15f : spooners.TryGetValue(actor, out var s) && Time.time - s.at < 2.4f));
        void Spoons(float t)
        {
            if (!wayBuilt) return;
            bool shown = Time.time - spoonAt < .15f && Camera.main;
            if (ownSpoon.gameObject.activeSelf != shown) ownSpoon.gameObject.SetActive(shown);
            if (shown) OwnSpoon(Camera.main.transform, t);
            foreach (var pair in spooners)
            {
                var s = pair.Value; if (!s.spoon) continue;
                var guest = NativeCabaretClient.FindGuest(pair.Key); bool drawn = guest && t - s.at < 2.4f;
                if (s.spoon.gameObject.activeSelf != drawn) s.spoon.gameObject.SetActive(drawn);
                if (!drawn) continue;
                var view = guest.GetComponent<NativeGuestView>(); var grip = view ? view.FestiveGrip() : guest.TransformPoint(.27f, .45f, .27f);
                float age = t - s.at, k = age < .12f ? age / .12f : Mathf.Clamp01(1 - (age - .12f) / .35f); var goal = Middle + s.place;
                var way = (goal - grip).normalized; if (way.sqrMagnitude < .1f) way = guest.forward;
                s.spoon.SetPositionAndRotation(Vector3.Lerp(grip, goal - way * .30f, k * .8f), Quaternion.LookRotation(way) * Quaternion.Euler(-30 * (1 - k), 0, 0));
                s.full.gameObject.SetActive(age > .12f && age < .5f);
            }
        }
        /// It goes in by itself while the key is held, comes up full when it is let go, and is turned over to the side.
        void OwnSpoon(Transform eye, float t)
        {
            float push = spoon.Raised, age = t - scoopedAt, lift = Mathf.Clamp01(age / .22f), turn = Mathf.SmoothStep(0, 1, (age - .20f) / .14f) * (1 - Mathf.SmoothStep(0, 1, (age - .40f) / .16f)), back = Mathf.SmoothStep(0, 1, (age - .34f) / .22f);
            float sway = Mathf.Sin(t * 1.9f) * .004f;
            var restAt = eye.TransformPoint(.20f, -.21f + sway, .42f); var rest = eye.rotation * Quaternion.Euler(8, -10, 0);
            var goal = Middle + into; var from = eye.TransformPoint(.24f, -.26f, .16f); var way = (goal - from).normalized;
            float deep = 1 - (1 - push) * (1 - push);
            // In the earth: the bowl a hand deep, the wrist working it in with a small turn.
            var workAt = goal + way * (-.04f + .13f * deep) - way * .30f; var work = Quaternion.LookRotation(way, eye.up) * Quaternion.Euler(-6 * deep, 0, 9 * Mathf.Sin(push * 11) * (1 - push * .6f));
            Vector3 at; Quaternion q;
            if (age < .56f)
            {
                // Up out of the hole, over to the right, tipped, and home.
                var sideAt = eye.TransformPoint(.34f, -.16f, .46f); var side = eye.rotation * Quaternion.Euler(-14, 26, 0);
                float up = Mathf.SmoothStep(0, 1, lift); var start = goal + way * .09f - way * .30f; var startTurn = Quaternion.LookRotation(way, eye.up) * Quaternion.Euler(-6, 0, 0);
                at = Vector3.Lerp(start, sideAt, up) + eye.up * .05f * Mathf.Sin(up * Mathf.PI); q = Quaternion.Slerp(startTurn, side, up) * Quaternion.Euler(0, 0, -118 * turn);
                at = Vector3.Lerp(at, restAt, back); q = Quaternion.Slerp(q, rest, back);
            }
            else { at = restAt; q = rest; }
            float hold = Mathf.SmoothStep(0, 1, push / .18f);
            at = Vector3.Lerp(at, workAt, hold); q = Quaternion.Slerp(q, work, hold);
            ownSpoon.SetPositionAndRotation(at, q);
            bool loaded = age < .29f && push <= 0; if (ownScoop.gameObject.activeSelf != loaded) ownScoop.gameObject.SetActive(loaded);
            ownScoop.localScale = Vector3.one * (heavy ? 1 : .7f) * (props.ContainsKey("Scoop") ? 1 : .09f);
            if (!tossed && age > .27f)
            {
                tossed = true; var place = ownSpoon.TransformPoint(0, 0, .23f) - Middle; Play("toss", place, .5f);
                for (int i = 0; i < (heavy ? 16 : 8); i++)
                    clay.Emit(new ParticleSystem.EmitParams { position = Middle + place + Scatter(.03f), velocity = eye.right * UnityEngine.Random.Range(.5f, 1.3f) + Vector3.up * UnityEngine.Random.Range(.1f, .7f) + Scatter(.25f), startSize = UnityEngine.Random.Range(.010f, .032f), startLifetime = UnityEngine.Random.Range(2.5f, 5), startColor = Color.white, rotation3D = Scatter(180) }, 1);
                Dust(place, eye.right * .5f, 3, .13f, .22f, Powder, .04f, 1.2f);
            }
        }
        static readonly (string kind, string file, int most, string like, float pitch, float loud)[] EscapeFamilies =
        {
            ("scoop", "prison-scoop", 6, "crumbs", .8f, 1.4f), ("toss", "prison-toss", 4, "crumbs", 1.1f, 1), ("tug", "prison-tug", 3, "chute", 1.9f, .5f), ("stoneout", "prison-stoneout", 1, "stop", .8f, .8f),
            ("board", "prison-board", 1, "thud", 1.2f, .8f), ("through", "prison-through", 1, "break", .7f, 1),
            ("latch", "prison-shelf-latch", 1, "stone", 1.7f, .7f), ("swing", "prison-shelf-swing", 1, "stop", .55f, .8f), ("nailout", "prison-nail-out", 4, "stone", 2.2f, .6f), ("nailfloor", "prison-nail-floor", 1, "stone", 2.4f, .5f), ("boardoff", "prison-board-off", 3, "break", 1.3f, .7f),
            ("ridein", "prison-ride-in", 2, "crumbs", .7f, 1.2f), ("ridedrop", "prison-ride-drop", 1, "chute", .8f, 1), ("bump", "prison-truck-bump", 1, "stop", .7f, 1), ("hoiststop", "prison-hoist-stop", 1, "stop", .9f, .9f)
        };
        IEnumerable EscapeSounds()
        {
            foreach (var (kind, file, most, _, _, _) in EscapeFamilies)
            {
                var of = new List<AudioClip>();
                for (int n = 1; n <= most; n++) { string one = most == 1 ? file : file + "-" + n; if (Have(one)) { of.Add(Recording(one)); yield return null; } }
                if (of.Count > 0) takes[kind] = of.ToArray();
            }
        }
        /// Until the art has brought its sound something near it is heard.
        bool Likened(ref string what, ref float pitch, ref float loud)
        {
            foreach (var (kind, _, _, like, higher, louder) in EscapeFamilies) if (kind == what && !takes.ContainsKey(kind)) { what = like; pitch *= higher; loud *= louder; return true; }
            return false;
        }
    }
}
