using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using K = StarlightCabaret.QuestReplaceKit;

namespace StarlightCabaret
{
    // «Живые весы» as a client draws it (2.25; the rules and the beam's motion are the server's, quest_scales.rs).
    // The pans are server props moved up and down by the server; here the beam on its column tilts with them, four
    // chains run from each end to its pan's corners, the pans get brass decks and iron sides, the weights carry what
    // they weigh (hard: «?»), the mail sack and the melting ice sit on the left pan, a basket by the north wall rides up
    // as the right pan goes down (its mark is the lift stage's), and the needle on the gallery shows the difference
    // against the mark to whoever stands up there (easy: also on a dial at the column's foot). A stage done rings a
    // bell; a pan slammed against its stop clangs; the beam creaks as it swings. The end: the gate in the north wall
    // goes up and the basket comes down with a clang.
    internal sealed class QuestScales
    {
        readonly Transform root, beam, needle, basket, gate;
        readonly JObject puzzle;
        readonly List<UnityEngine.Object> owned;
        readonly TMP_FontAsset font;
        readonly int[] props;
        readonly Vector3[] pans;
        readonly Vector3 pivot, gaugeAt, gaugeNormal;
        readonly float arm, size, stroke, full;
        readonly Bounds gallery;
        readonly LineRenderer[] chains = new LineRenderer[8];
        readonly TextMeshPro readout, floorReadout, wobble, mark, cargoSign;
        readonly Dictionary<int, TextMeshPro> marks = new Dictionary<int, TextMeshPro>();
        readonly Transform[] decks = new Transform[2];
        Transform sacks, ice;
        readonly AudioSource voice, gallerySound;
        readonly Transform tolerance;
        readonly Vector3 basketHome, gateHome;
        int lastSerial = -1; string runKey; float endAt = -1, lastCreak; float lastS;
        readonly Material iron, brass;

        static Vector3 V(JToken a) => new Vector3((float)a[0], (float)a[1], (float)a[2]);
        static Bounds Zone(JToken z) { var b = new Bounds(); b.SetMinMax(V(z["min"]), V(z["max"])); return b; }

        internal QuestScales(Transform holder, JObject room, List<UnityEngine.Object> owned, TMP_FontAsset font)
        {
            this.owned = owned; this.font = font; puzzle = (JObject)room["puzzle"];
            props = ((JArray)room["props"]).Select(p => (int)p).ToArray();
            pans = ((JArray)puzzle["pans"]).Select(V).ToArray(); pivot = V(puzzle["pivot"]);
            arm = Mathf.Abs(pans[1].x - pans[0].x) / 2; size = (float?)puzzle["size"] ?? 3f;
            stroke = (float?)puzzle["stroke"] ?? .3f; full = (float?)puzzle["full"] ?? 150f;
            gallery = Zone(puzzle["gallery"]);
            var g = (JArray)puzzle["gauge"]; gaugeAt = V(g); float yaw = (float)g[3] * Mathf.Deg2Rad; gaugeNormal = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
            root = new GameObject("Quest scales").transform; root.SetParent(holder, false); owned.Add(root.gameObject);
            iron = K.Lit(new Color(.11f, .11f, .12f), .25f, .45f, Color.black, owned);
            brass = K.Lit(new Color(.78f, .6f, .28f), .25f, .35f, Color.black, owned);
            var dark = K.Lit(new Color(.2f, .19f, .18f), .25f, .3f, Color.black, owned);
            // The beam: a long cast-iron girder with a brass pointer up from its middle and knife-edge ends.
            beam = new GameObject("Scales beam").transform; beam.SetParent(root, false); beam.position = pivot;
            K.Block(beam, PrimitiveType.Cube, Vector3.zero, new Vector3(arm * 2 + .6f, .34f, .26f), Quaternion.identity, iron, "Beam");
            K.Block(beam, PrimitiveType.Cube, new Vector3(0, .5f, 0), new Vector3(.08f, 1.0f, .06f), Quaternion.identity, brass, "Beam pointer");
            K.Block(beam, PrimitiveType.Cylinder, Vector3.zero, new Vector3(.5f, .2f, .5f), Quaternion.Euler(90, 0, 0), brass, "Beam boss");
            foreach (float x in new[] { -arm, arm }) K.Block(beam, PrimitiveType.Cylinder, new Vector3(x, 0, 0), new Vector3(.3f, .18f, .3f), Quaternion.Euler(90, 0, 0), brass, "Beam end");
            // The pans: brass decks with a rim, iron sides; the server's plain box is hidden under them.
            for (int k = 0; k < 2; k++)
            {
                decks[k] = new GameObject("Scales pan").transform; decks[k].SetParent(root, false);
                K.Block(decks[k], PrimitiveType.Cube, new Vector3(0, -.45f, 0), new Vector3(size, .9f, size), Quaternion.identity, dark, "Pan sides");
                K.Block(decks[k], PrimitiveType.Cube, new Vector3(0, -.02f, 0), new Vector3(size - .02f, .05f, size - .02f), Quaternion.identity, brass, "Pan deck");
                for (int e = 0; e < 4; e++)
                {
                    var along = e < 2 ? new Vector3(size, .1f, .08f) : new Vector3(.08f, .1f, size);
                    var at = e == 0 ? new Vector3(0, .03f, size / 2) : e == 1 ? new Vector3(0, .03f, -size / 2) : e == 2 ? new Vector3(size / 2, .03f, 0) : new Vector3(-size / 2, .03f, 0);
                    K.Block(decks[k], PrimitiveType.Cube, at, along, Quaternion.identity, brass, "Pan rim");
                }
            }
            var chainMat = new Material(Shader.Find("Sprites/Default")) { color = new Color(.25f, .23f, .2f) }; owned.Add(chainMat);
            for (int i = 0; i < chains.Length; i++)
            {
                var go = new GameObject("Scales chain"); go.transform.SetParent(root, false); owned.Add(go);
                var l = go.AddComponent<LineRenderer>(); l.useWorldSpace = true; l.positionCount = 2; l.startWidth = l.endWidth = .05f; l.sharedMaterial = chainMat; l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                l.textureMode = LineTextureMode.Tile; chains[i] = l;
            }
            // The gauge on the gallery's rail, its face to the gallery: a dial ±60 kg about the mark, a green band.
            var gauge = new GameObject("Scales gauge").transform; gauge.SetParent(root, false); gauge.position = gaugeAt; gauge.rotation = Quaternion.LookRotation(-gaugeNormal);
            var face = K.Lit(new Color(.95f, .92f, .82f), 0, .25f, new Color(.3f, .27f, .2f), owned);
            K.Block(gauge, PrimitiveType.Cylinder, new Vector3(0, 0, .03f), new Vector3(1.1f, .04f, 1.1f), Quaternion.Euler(90, 0, 0), brass, "Gauge rim");
            K.Block(gauge, PrimitiveType.Cylinder, new Vector3(0, 0, 0), new Vector3(.98f, .03f, .98f), Quaternion.Euler(90, 0, 0), face, "Gauge face");
            K.Block(gauge, PrimitiveType.Cube, new Vector3(0, -.85f, .06f), new Vector3(.12f, .84f, .12f), Quaternion.identity, iron, "Gauge stem");
            for (int t = -6; t <= 6; t++)
            {
                float a = t * 13f * Mathf.Deg2Rad;
                K.Block(gauge, PrimitiveType.Cube, new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0) * .4f + Vector3.back * .025f, new Vector3(t == 0 ? .035f : .018f, t % 3 == 0 ? .09f : .05f, .005f), Quaternion.Euler(0, 0, -t * 13f), iron, "Gauge tick");
            }
            var green = K.Lit(new Color(.3f, .8f, .35f), 0, .2f, new Color(.1f, .45f, .15f), owned);
            tolerance = K.Block(gauge, PrimitiveType.Cube, new Vector3(0, .43f, -.02f), new Vector3(.1f, .07f, .004f), Quaternion.identity, green, "Gauge band").transform;
            needle = new GameObject("Gauge needle").transform; needle.SetParent(gauge, false); needle.localPosition = Vector3.back * .04f;
            K.Block(needle, PrimitiveType.Cube, new Vector3(0, .2f, 0), new Vector3(.025f, .44f, .01f), Quaternion.identity, K.Lit(new Color(.65f, .1f, .08f), .2f, .5f, Color.black, owned), "Needle");
            readout = K.Text(root, "Scales readout", gaugeAt + Vector3.down * .3f + gaugeNormal * .07f, Quaternion.LookRotation(-gaugeNormal), new Vector2(.9f, .22f), .9f, new Color(.15f, .1f, .06f), font, owned);
            wobble = K.Text(root, "Scales wobble", gaugeAt + Vector3.up * .72f + gaugeNormal * .07f, Quaternion.LookRotation(-gaugeNormal), new Vector2(1.2f, .2f), .8f, new Color(1f, .4f, .3f), font, owned);
            // Easy: the needle is also at the column's foot, on the north side.
            var foot = new Vector3(pivot.x, 1.6f, pivot.z + .42f);
            floorReadout = K.Text(root, "Scales floor readout", foot, Quaternion.LookRotation(Vector3.back), new Vector2(1.4f, .3f), 1.2f, new Color(1f, .86f, .5f), font, owned);
            // The basket by the north wall and its mark.
            float north = ((float?)room["center"]?[2] ?? pivot.z) + ((float?)room["size"]?[2] ?? 18f) / 2 - .6f;
            basketHome = new Vector3(pivot.x + 3.2f, 1.8f, north);
            basket = new GameObject("Scales basket").transform; basket.SetParent(root, false); basket.position = basketHome;
            var wicker = K.Lit(new Color(.55f, .38f, .2f), 0, .15f, Color.black, owned);
            K.Block(basket, PrimitiveType.Cylinder, Vector3.zero, new Vector3(.8f, .3f, .8f), Quaternion.identity, wicker, "Basket");
            K.Block(basket, PrimitiveType.Cube, new Vector3(0, 2.5f, 0), new Vector3(.03f, 5f, .03f), Quaternion.identity, iron, "Basket rope");
            mark = K.Text(root, "Scales basket mark", basketHome + Vector3.left * .9f, Quaternion.LookRotation(Vector3.forward), new Vector2(1.2f, .25f), .9f, new Color(1f, .8f, .35f), font, owned);
            cargoSign = K.Text(root, "Scales cargo", pans[0] + Vector3.up * 1.6f, Quaternion.identity, new Vector2(1.4f, .35f), 1f, new Color(1f, .9f, .7f), font, owned);
            // The gate in the north wall: iron bars that go up at the end.
            gateHome = new Vector3(pivot.x - 3.5f, 0, north + .45f);
            gate = new GameObject("Scales gate").transform; gate.SetParent(root, false); gate.position = gateHome;
            for (int b = 0; b < 7; b++) K.Block(gate, PrimitiveType.Cube, new Vector3(-1.35f + b * .45f, 1.6f, 0), new Vector3(.07f, 3.2f, .07f), Quaternion.identity, iron, "Gate bar");
            for (int b = 0; b < 3; b++) K.Block(gate, PrimitiveType.Cube, new Vector3(0, .5f + b * 1.1f, 0), new Vector3(2.96f, .08f, .08f), Quaternion.identity, iron, "Gate rail");
            voice = K.Voice(root, pivot, 28, owned); gallerySound = K.Voice(root, gaugeAt, 16, owned);
            // A work lamp over each pan (no shadows): the pans and whoever stands on them are what the room is about.
            for (int k = 0; k < 2; k++) { var lg = new GameObject("Scales pan lamp"); lg.transform.SetParent(root, false); lg.transform.position = pans[k] + Vector3.up * 3.4f; var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.range = 6.5f; l.intensity = 1.3f; l.color = new Color(1f, .85f, .62f); l.shadows = LightShadows.None; owned.Add(lg); }
            // The hall's big sign over the gate wall.
            var sign = K.Text(root, "Scales hall sign", new Vector3(pivot.x + 2f, 5.6f, north + .5f), Quaternion.LookRotation(Vector3.forward), new Vector2(8f, 1.8f), 6f, new Color(1f, .86f, .5f), font, owned);
            sign.text = L.T("<b>ЖИВЫЕ ВЕСЫ</b>\n<size=55%>робот весит 60 кг · встаньте на чаши, ставьте гири · стрелку видно только с галереи — читающий говорит «легче», «тяжелее», «замри»</size>");
        }

        /// The board's and the mission line's words.
        internal static string Status(JObject state, string reader)
        {
            int stage = (int?)state["stage"] ?? 0, stages = (int?)state["stages"] ?? 1, kind = (int?)state["kind"] ?? -1;
            if (kind < 0) return L.T("Все этапы пройдены");
            int target = (int?)state["target"] ?? 0;
            string what = kind == 0 ? L.T("уравновесьте мешок почты") : kind == 1 ? L.T("поднимите корзину: правая чаша тяжелее на <b>") + target + L.T(" кг</b>") : L.T("уравновесьте тающий лёд");
            float held = (float?)state["held"] ?? 0; int hold = (int?)state["hold"] ?? 3;
            return L.T("Этап ") + (stage + 1) + L.T(" из ") + stages + ": " + what + "\n" + (held > 0 ? L.T("Держим ") + held.ToString("0.0") + L.T(" из ") + hold + L.T(" с") : L.T("Замрите на ") + hold + L.T(" с, допуск ±") + ((int?)state["tol"] ?? 5) + L.T(" кг")) +
                (string.IsNullOrEmpty(reader) ? "" : L.T("\nСтрелку читает: ") + reader);
        }

        internal void Idle()
        {
            runKey = null; lastSerial = -1; endAt = -1;
            K.Set(readout, ""); K.Set(wobble, ""); K.Set(floorReadout, ""); K.Set(mark, ""); K.Set(cargoSign, "");
            if (sacks) sacks.gameObject.SetActive(false); if (ice) ice.gameObject.SetActive(false);
            if (gate) gate.position = gateHome;
            Follow(null);
        }

        /// The beam and chains follow the pans the server moves (also between runs: they come back level on the next start).
        void Follow(JObject state)
        {
            var left = props.Length > 0 ? NativeProps.Claim(props[0], out _) : null;
            var right = props.Length > 1 ? NativeProps.Claim(props[1], out _) : null;
            float s = left ? left.position.y - (pans[0].y - .45f) : 0;
            for (int k = 0; k < 2; k++)
            {
                var p = k == 0 ? left : right;
                decks[k].position = p ? p.position + Vector3.up * .45f : pans[k];
            }
            float angle = Mathf.Asin(Mathf.Clamp(-s / arm, -1, 1)) * Mathf.Rad2Deg;
            beam.rotation = Quaternion.Euler(0, 0, -angle);
            for (int k = 0; k < 2; k++)
            {
                var end = beam.TransformPoint(new Vector3(k == 0 ? -arm : arm, 0, 0));
                for (int c = 0; c < 4; c++)
                {
                    var corner = decks[k].position + new Vector3((c % 2 == 0 ? -1 : 1) * (size / 2 - .1f), .05f, (c < 2 ? -1 : 1) * (size / 2 - .1f));
                    chains[k * 4 + c].SetPosition(0, end); chains[k * 4 + c].SetPosition(1, corner);
                }
            }
            // The basket rides up as the right pan goes down (eight to one through the pulleys).
            basket.position = basketHome + Vector3.up * Mathf.Clamp(s * 8f, -1.4f, 2.6f);
            if (Mathf.Abs(s - lastS) > .06f && Time.time - lastCreak > .9f) { lastCreak = Time.time; K.Play(voice, K.Creak, .6f); }
            lastS = s;
        }

        internal void Present(JObject run, bool staff, bool inside, Vector3 body, JArray owners)
        {
            var state = (JObject)run["state"];
            string key = (string)run["team"] + ":" + (string)run["begun"] + ":" + (string)run["started"];
            bool fresh = key != runKey; if (fresh) { runKey = key; lastSerial = -1; endAt = -1; if (gate) gate.position = gateHome; }
            Follow(state);
            var eye = Camera.main ? Camera.main.transform.position : body + Vector3.up * 1.5f;
            int diff = (int?)state["diff"] ?? 0, target = (int?)state["target"] ?? 0, tol = (int?)state["tol"] ?? 5, kind = (int?)state["kind"] ?? -1;
            bool open = (bool?)state["open"] == true;
            // The needle: the difference against the mark, 13° for every 5 kg, pinned at ±80°.
            float off = diff - target;
            needle.localRotation = Quaternion.Euler(0, 0, -Mathf.Clamp(off / 5f * 13f, -80f, 80f));
            tolerance.localScale = new Vector3(Mathf.Max(.03f, tol / 5f * .085f), .07f, .004f);
            bool up = staff || (inside && gallery.Contains(body + Vector3.up * .9f));
            string words = kind < 0 ? "" : Mathf.Abs(off) <= tol ? L.T("на отметке") : (off > 0 ? L.T("справа лишние ") : L.T("справа не хватает ")) + Mathf.Abs(Mathf.RoundToInt(off)) + L.T(" кг");
            K.Set(readout, up ? words : "");
            bool shaking = Mathf.Abs((float?)state["v"] ?? 0) > .035f;
            K.Set(wobble, up && shaking ? L.T("КАЧАЕТ — замрите") : "");
            K.Set(floorReadout, open && kind >= 0 ? words : "");
            // The mark by the basket (the lift stage's).
            K.Set(mark, kind == 1 ? L.T("◄ отметка: +") + target + L.T(" кг") : "");
            if (kind == 1) mark.transform.position = basketHome + Vector3.left * .9f + Vector3.up * Mathf.Clamp(target / full * stroke * 8f, -1.4f, 2.6f);
            // What sits on the left pan: the sack (its weight marked on easy only) and the ice.
            int cargo = (int?)state["cargo"] ?? 0; float iceKg = (float?)state["ice"] ?? 0;
            Load(cargo, iceKg);
            K.Set(cargoSign, kind < 0 ? "" : L.T("Мешок почты: ") + (open ? cargo + L.T(" кг") : L.T("? кг")) + (iceKg > 0 ? L.T("\nЛёд тает") : ""));
            cargoSign.transform.position = decks[0].position + Vector3.up * 1.9f + Vector3.back * 1.2f;
            cargoSign.transform.rotation = Quaternion.LookRotation(cargoSign.transform.position - eye, Vector3.up);
            // What the weights weigh, cast on them (hard: «?»).
            var values = state["values"] as JArray; bool marked = (bool?)state["marked"] != false;
            for (int k = 2; k < props.Length; k++)
            {
                var at = NativeProps.RootOf(props[k]); if (!at) continue;
                if (!marks.TryGetValue(k, out var t) || !t) { t = K.Text(root, "Scales weight mark", at.position, Quaternion.identity, new Vector2(.5f, .25f), 1.1f, new Color(1f, .88f, .55f), font, owned); marks[k] = t; }
                int v = values != null && k - 2 < values.Count ? (int)values[k - 2] : 0;
                K.Set(t, marked && v > 0 ? v + L.T(" кг") : "?");
                t.transform.position = at.position + Vector3.up * .32f; t.transform.rotation = Quaternion.LookRotation(t.transform.position - eye, Vector3.up);
            }
            // Heard: a stage done (a bell), a slam (a clang).
            var events = state["events"] as JArray;
            if (events != null)
            {
                int newest = events.Count > 0 ? (int)events[events.Count - 1][0] : lastSerial;
                if (!fresh && lastSerial >= 0 && (inside || staff))
                    foreach (var e in events)
                    {
                        if ((int)e[0] <= lastSerial) continue;
                        if ((int)e[1] == 1) { K.Play(voice, K.Ding, 1f, pivot); K.Play(gallerySound, K.Ding, .6f); }
                        else if ((int)e[1] == 2) K.Play(voice, K.Clang, 1f, decks[Mathf.Clamp((int)e[2], 0, 1)].position);
                    }
                lastSerial = newest;
            }
            // The end: the gate goes up, the basket comes down with a clang.
            var fin = run["finale"] as JObject;
            if (fin != null && (string)fin["outcome"] == "solved")
            {
                if (endAt < 0) { endAt = Time.time; K.Play(voice, K.Clang, 1f, basket.position); }
                float t = Time.time - endAt;
                gate.position = gateHome + Vector3.up * Mathf.SmoothStep(0, 3.1f, t / 1.6f);
                basket.position = Vector3.Lerp(basket.position, new Vector3(basketHome.x, .2f, basketHome.z), Mathf.Clamp01(t * 3f));
            }
        }

        void Load(int cargo, float iceKg)
        {
            if (!sacks)
            {
                sacks = new GameObject("Scales mail sack").transform; sacks.SetParent(root, false);
                var canvas = K.Lit(new Color(.62f, .55f, .42f), 0, .1f, Color.black, owned);
                for (int i = 0; i < 4; i++) K.Block(sacks, PrimitiveType.Capsule, new Vector3((i % 2) * .62f - .31f, .32f + (i / 2) * .5f, 0), new Vector3(.55f, .4f, .5f), Quaternion.Euler(0, 0, 90), canvas, "Sack");
                ice = K.Block(root, PrimitiveType.Cube, Vector3.zero, Vector3.one, Quaternion.identity, K.Lit(new Color(.75f, .9f, 1f), .1f, .95f, new Color(.08f, .14f, .2f), owned), "Scales ice").transform;
            }
            sacks.gameObject.SetActive(cargo > 0);
            sacks.position = decks[0].position + new Vector3(0, 0, -size / 2 + .45f);
            for (int i = 0; i < sacks.childCount; i++) sacks.GetChild(i).gameObject.SetActive(i < Mathf.Clamp(cargo / 40 + 1, 1, 4));
            ice.gameObject.SetActive(iceKg > .5f);
            float k = Mathf.Pow(Mathf.Max(iceKg, 0) / 60f, 1 / 3f);
            ice.localScale = new Vector3(.7f, .55f, .7f) * Mathf.Max(.05f, k);
            ice.position = decks[0].position + new Vector3(size / 2 - .6f, ice.localScale.y / 2 + .03f, size / 2 - .6f);
        }
    }
}
