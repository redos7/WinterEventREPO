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
        readonly Transform root, beam, needle, basket, gate, rope, progress;
        readonly GameObject casting;
        readonly Material gold;
        float shownAngle, lift;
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
        readonly K.Emitter voice, gallerySound;
        readonly Mesh tolerance;
        int toleranceKg = -1;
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
            gold = K.Lit(new Color(.97f,.68f,.31f), .32f, .34f, new Color(.35f,.16f,.04f), owned);
            casting = Casting();
            var dark = K.Lit(new Color(.2f, .19f, .18f), .25f, .3f, Color.black, owned);
            // The beam: a long cast-iron girder with a brass pointer up from its middle and knife-edge ends.
            beam = new GameObject("Scales beam").transform; beam.SetParent(root, false); beam.position = pivot;
            K.Block(beam, PrimitiveType.Cube, Vector3.zero, new Vector3(arm * 2 + .6f, .34f, .26f), Quaternion.identity, iron, "Beam");
            K.Block(beam, PrimitiveType.Cube, new Vector3(0, .5f, 0), new Vector3(.08f, 1.0f, .06f), Quaternion.identity, brass, "Beam pointer");
            K.Block(beam, PrimitiveType.Cylinder, Vector3.zero, new Vector3(.5f, .2f, .5f), Quaternion.Euler(90, 0, 0), brass, "Beam boss");
            foreach (float x in new[] { -arm, arm }) K.Block(beam, PrimitiveType.Cylinder, new Vector3(x, 0, 0), new Vector3(.3f, .18f, .3f), Quaternion.Euler(90, 0, 0), brass, "Beam end");
            // Bright edges let a reader above the pans see which end is rising.
            var edge = new QuestKit();
            foreach (int side in new[] { -1, 1 })
            {
                edge.Box(new Vector3(0,side*.137f,0), new Vector3(arm*2+.58f,.021f,.27f));
                foreach (int end in new[] { -1, 1 })
                    edge.Cylinder(new Vector3(end*arm,0,side*.195f),Quaternion.identity,.106f,.034f,10);
            }
            edge.Make(beam,gold,"Beam edging",owned);
            // The pans: brass decks with a rim, iron sides; the server's plain box is hidden under them.
            for (int k = 0; k < 2; k++)
            {
                decks[k] = new GameObject("Scales pan").transform; decks[k].SetParent(root, false);
                K.Block(decks[k], PrimitiveType.Cube, new Vector3(0, -.45f, 0), new Vector3(size, .9f, size), Quaternion.identity, dark, "Pan sides");
                K.Block(decks[k], PrimitiveType.Cube, new Vector3(0, -.02f, 0), new Vector3(size - .02f, .05f, size - .02f), Quaternion.identity, brass, "Pan deck");
                var trimPan = new QuestKit();
                for (int e = 0; e < 4; e++)
                {
                    var along = e < 2 ? new Vector3(size, .1f, .08f) : new Vector3(.08f, .1f, size);
                    var at = e == 0 ? new Vector3(0, .03f, size / 2) : e == 1 ? new Vector3(0, .03f, -size / 2) : e == 2 ? new Vector3(size / 2, .03f, 0) : new Vector3(-size / 2, .03f, 0);
                    trimPan.Box(at,along);
                    var turn = Quaternion.Euler(0,90*e,0);
                    trimPan.Box(turn * new Vector3(0,-.105f,size/2),new Vector3(size,.023f,.014f),turn);
                    for (int j = -3; j <= 3; j++)
                        trimPan.Box(turn * new Vector3(j*.37f,-.062f,size/2),new Vector3(.022f,.022f,.017f),turn);
                    var corner=turn*new Vector3(size/2-.1f,.06f,size/2-.1f);
                    trimPan.Cylinder(corner,Quaternion.Euler(90,0,0),.094f,.102f,8);
                }
                trimPan.Make(decks[k],gold,"Pan rim and anchors",owned);
            }
            var chainMat = new Material(Shader.Find("Sprites/Default")) { color = new Color(.25f, .23f, .2f) }; owned.Add(chainMat);
            for (int i = 0; i < chains.Length; i++)
            {
                var go = new GameObject("Scales chain"); go.transform.SetParent(root, false); owned.Add(go);
                var l = go.AddComponent<LineRenderer>(); l.useWorldSpace = true; l.positionCount = 2; l.startWidth = l.endWidth = .05f; l.sharedMaterial = chainMat; l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                l.textureMode = LineTextureMode.Tile; chains[i] = l;
            }
            // The gauge on the gallery's rail, its face to the gallery: a dial ±30 kg about the mark, a green band.
            var gauge = new GameObject("Scales gauge").transform; gauge.SetParent(root, false); gauge.position = gaugeAt; gauge.rotation = Quaternion.LookRotation(-gaugeNormal);
            var face = K.Lit(new Color(.95f, .92f, .82f), 0, .25f, new Color(.3f, .27f, .2f), owned);
            K.Block(gauge, PrimitiveType.Cylinder, new Vector3(0, 0, .03f), new Vector3(1.1f, .04f, 1.1f), Quaternion.Euler(90, 0, 0), brass, "Gauge rim");
            K.Block(gauge, PrimitiveType.Cylinder, new Vector3(0, 0, 0), new Vector3(.98f, .03f, .98f), Quaternion.Euler(90, 0, 0), face, "Gauge face");
            K.Block(gauge, PrimitiveType.Cube, new Vector3(0, -.85f, .06f), new Vector3(.12f, .84f, .12f), Quaternion.identity, iron, "Gauge stem");
            // The front of the enamel is at -.030 in gauge coordinates.
            // Keep each layer clear of the next, including from a low viewpoint.
            var ticks = new QuestKit();
            for (int t = -6; t <= 6; t++)
            {
                var turn = Quaternion.Euler(0, 0, -t * 13f);
                ticks.Box(turn * new Vector3(0, .411f, -.044f), new Vector3(t == 0 ? .024f : .012f, t % 3 == 0 ? .092f : .046f, .005f), turn);
            }
            ticks.Cylinder(Vector3.back * .07f, Quaternion.identity, .044f, .028f, 12);
            ticks.Make(gauge, iron, "Dial markings", owned);
            var trim = new QuestKit();
            trim.Ring(Vector3.back * .024f, Quaternion.identity, .493f, .015f, 48);
            trim.Cylinder(Vector3.back * .086f, Quaternion.identity, .026f, .009f, 6);
            trim.Make(gauge, brass, "Gauge bezel", owned);
            var band = new GameObject("Tolerance band"); band.transform.SetParent(gauge, false);
            band.transform.localPosition = Vector3.back * .036f;
            tolerance = new Mesh { name = "Scale tolerance" }; owned.Add(tolerance);
            band.AddComponent<MeshFilter>().sharedMesh = tolerance;
            var ink = new Material(Shader.Find("Sprites/Default")); owned.Add(ink);
            band.AddComponent<MeshRenderer>().sharedMaterial = ink;
            needle = new GameObject("Gauge needle").transform; needle.SetParent(gauge, false); needle.localPosition = Vector3.back * .057f;
            K.Block(needle, PrimitiveType.Cube, new Vector3(0, .18f, 0), new Vector3(.023f, .5f, .01f), Quaternion.identity, K.Lit(new Color(.65f, .1f, .08f), .2f, .5f, new Color(.08f,.01f,.01f), owned), "Needle");
            readout = K.Text(root, "Scales readout", gaugeAt + Vector3.down * .21f + gaugeNormal * .047f, Quaternion.LookRotation(-gaugeNormal), new Vector2(.70f, .19f), .87f, new Color(.15f, .1f, .06f), font, owned);
            readout.textWrappingMode = TextWrappingModes.NoWrap;
            wobble = K.Text(root, "Scales wobble", gaugeAt + Vector3.up * .631f + gaugeNormal * .07f, Quaternion.LookRotation(-gaugeNormal), new Vector2(1.2f, .2f), .8f, new Color(1f, .4f, .3f), font, owned);
            // The reader sees the time actually accepted by the server. Being
            // in range and having completed the hold are different states.
            var holdBar = new QuestKit();
            holdBar.Box(new Vector3(.25f,0,0),new Vector3(.50f,.026f,.007f));
            var track = holdBar.Make(gauge,iron,"Hold track",owned).transform;
            track.localPosition = new Vector3(-.25f,-.323f,-.041f);
            var green = K.Lit(new Color(.12f,.82f,.42f),.04f,.2f,new Color(.03f,.56f,.2f),owned);
            progress = holdBar.Make(track,green,"Hold accepted",owned).transform;
            progress.localPosition = Vector3.back*.009f; progress.localScale = Vector3.zero;
            wobble.textWrappingMode = TextWrappingModes.NoWrap;
            // Easy: the needle is also at the column's foot, on the north side.
            var foot = new Vector3(pivot.x, 1.6f, pivot.z + .42f);
            floorReadout = K.Text(root, "Scales floor readout", foot, Quaternion.LookRotation(Vector3.back), new Vector2(1.4f, .3f), 1.2f, new Color(1f, .86f, .5f), font, owned);
            // The basket by the north wall and its mark.
            float north = ((float?)room["center"]?[2] ?? pivot.z) + ((float?)room["size"]?[2] ?? 18f) / 2 - .6f;
            // Beyond the right edge of the hall sign and the last loose
            // weight. The left-pointing target sits on the basket's right.
            basketHome = new Vector3(pivot.x + 6.55f, 1.8f, north);
            basket = new GameObject("Scales basket").transform; basket.SetParent(root, false); basket.position = basketHome;
            var wicker = K.Lit(new Color(.55f, .38f, .2f), 0, .15f, Color.black, owned);
            K.Block(basket, PrimitiveType.Cylinder, Vector3.zero, new Vector3(.8f, .3f, .8f), Quaternion.identity, wicker, "Basket");
            var hoops = new QuestKit();
            foreach(float y in new[]{-.254f,0,.254f})
                hoops.Ring(Vector3.up*y,Quaternion.Euler(90,0,0),.394f,.024f,24);
            for(int k=0;k<4;k++)
                hoops.Tube(new[]{Quaternion.Euler(0,k*90,0)*new Vector3(.356f,.29f,0),Vector3.up*.78f},.018f);
            hoops.Make(basket,gold,"Basket hoops",owned);
            rope = K.Block(root, PrimitiveType.Cube, Vector3.zero, Vector3.one, Quaternion.identity, iron, "Basket rope").transform;
            var pulley = K.Block(root,PrimitiveType.Cylinder,Vector3.zero,new Vector3(.32f,.18f,.32f),Quaternion.identity,brass,"Pulley mount");
            pulley.transform.position = new Vector3(basketHome.x,7.82f,basketHome.z);
            mark = K.Text(root, "Scales basket mark", basketHome + Vector3.right * 1.38f, Quaternion.LookRotation(Vector3.forward), new Vector2(1.76f, .31f), 1.7f, new Color(1f, .8f, .35f), font, owned);
            cargoSign = K.Text(root, "Scales cargo", pans[0] + Vector3.up * 1.6f, Quaternion.identity, new Vector2(1.4f, .35f), 1f, new Color(1f, .9f, .7f), font, owned);
            // The gate in the north wall: iron bars that go up at the end.
            gateHome = new Vector3(pivot.x - 3.5f, 0, north + .45f);
            gate = new GameObject("Scales gate").transform; gate.SetParent(root, false); gate.position = gateHome;
            for (int b = 0; b < 7; b++) K.Block(gate, PrimitiveType.Cube, new Vector3(-1.35f + b * .45f, 1.6f, 0), new Vector3(.07f, 3.2f, .07f), Quaternion.identity, iron, "Gate bar");
            for (int b = 0; b < 3; b++) K.Block(gate, PrimitiveType.Cube, new Vector3(0, .5f + b * 1.1f, 0), new Vector3(2.96f, .08f, .08f), Quaternion.identity, iron, "Gate rail");
            voice = new K.Emitter(root, pivot, 28); gallerySound = new K.Emitter(root, gaugeAt, 16);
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
            if (toleranceKg >= 0)
            {
                tolerance.Clear(); toleranceKg = -1;
                needle.localRotation = Quaternion.identity;
            }
            K.Set(readout, ""); K.Set(wobble, ""); K.Set(floorReadout, ""); K.Set(mark, ""); K.Set(cargoSign, "");
            progress.localScale = Vector3.zero;
            foreach (var t in marks.Values) if (t) K.Set(t, "");
            if (sacks) sacks.gameObject.SetActive(false); if (ice) ice.gameObject.SetActive(false);
            if (gate) gate.position = gateHome;
            Follow(false);
        }

        /// The beam and chains follow the pans the server moves (also between runs: they come back level on the next start).
        void Follow(bool audible)
        {
            // Use interpolated prop transforms, just like the objects riding
            // them. Ignore the origin of a prop waiting for its first pose.
            float total = 0;
            int valid = 0;
            for (int k = 0; k < 2; k++)
            {
                var pan = NativeProps.Claim(props[k], out float height);
                if (!pan || !pan.gameObject.activeInHierarchy) continue;
                var delta = pan.position + Vector3.up*(height*.5f) - pans[k];
                if (Mathf.Abs(delta.x) > .05f || Mathf.Abs(delta.z) > .05f || Mathf.Abs(delta.y) > stroke+.03f) continue;
                total += k == 0 ? delta.y : -delta.y;
                valid++;
            }
            float s = lift = valid > 0 ? total / valid : 0;
            decks[0].position = pans[0] + Vector3.up*s;
            decks[1].position = pans[1] - Vector3.up*s;
            // A positive lift raises the left end at x = -arm. A positive
            // rotation around Z would raise the right end instead.
            float angle = Mathf.Asin(Mathf.Clamp(-s / arm, -1, 1)) * Mathf.Rad2Deg;
            beam.rotation = Quaternion.Euler(0, 0, angle);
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
            SetBasket(Mathf.Clamp(s * 8f, -1.4f, 2.6f));
            if (!audible) lastS = s;
            else if (Mathf.Abs(s - lastS) > .09f && Time.time - lastCreak > .9f)
            {
                lastS = s; lastCreak = Time.time; K.Play(voice, K.Creak, .50f);
            }
        }

        internal void Present(JObject run, bool staff, bool inside, Vector3 body, JArray owners)
        {
            var state = (JObject)run["state"];
            string key = (string)run["team"] + ":" + (string)(run["begun"] ?? run["started"]);
            bool fresh = key != runKey; if (fresh) { runKey = key; lastSerial = -1; endAt = -1; if (gate) gate.position = gateHome; }
            Follow(!fresh && (inside || staff));
            var eye = Camera.main ? Camera.main.transform.position : body + Vector3.up * 1.5f;
            int diff = (int?)state["diff"] ?? 0, target = (int?)state["target"] ?? 0, tol = (int?)state["tol"] ?? 5, kind = (int?)state["kind"] ?? -1;
            bool open = (bool?)state["open"] == true;
            // The needle: the difference against the mark, 13° for every 5 kg, pinned at ±80°.
            float off = diff - target;
            float desired = -Mathf.Clamp(off / 5f * 13f, -80f, 80f);
            shownAngle = fresh ? desired : Mathf.Lerp(shownAngle, desired, 1-Mathf.Exp(-18*Time.unscaledDeltaTime));
            needle.localRotation = Quaternion.Euler(0, 0, shownAngle);
            if (tol != toleranceKg)
            {
                toleranceKg = tol;
                float sweep = tol * 13f / 5f;
                if (tol == 0) tolerance.Clear();
                else QuestKit.Dial(tolerance, .337f, .459f, -sweep, (sweep, new Color(.13f, .7f, .35f)));
            }
            bool up = staff || (inside && gallery.Contains(body + Vector3.up * .9f));
            string words = kind < 0 ? "" : Mathf.Abs(off) <= tol ? L.T("на отметке") : (off > 0 ? L.T("справа лишние ") : L.T("справа не хватает ")) + Mathf.Abs(Mathf.RoundToInt(off)) + L.T(" кг");
            K.Set(readout, up ? words : "");
            float rest = Mathf.Clamp(diff/full,-1,1)*stroke;
            bool shaking = Mathf.Abs((float?)state["v"] ?? 0) >= .035f || Mathf.Abs(lift-rest) >= .02f;
            float hold = Mathf.Max(1,(float?)state["hold"] ?? 1);
            float fraction = Mathf.Clamp01(((float?)state["held"] ?? 0)/hold);
            progress.localScale = new Vector3(up ? fraction : 0,1,1);
            K.Set(wobble, up && shaking ? L.T("КАЧАЕТ — замрите") : "");
            K.Set(floorReadout, open && kind >= 0 ? words : "");
            // The mark by the basket (the lift stage's).
            K.Set(mark, kind == 1 ? L.T("◄ отметка: +") + target + L.T(" кг") : "");
            if (kind == 1) mark.transform.position = basketHome + Vector3.right * 1.38f + Vector3.up * Mathf.Clamp(target / full * stroke * 8f, -1.4f, 2.6f);
            // What sits on the left pan: the sack (its weight marked on easy only) and the ice.
            int cargo = (int?)state["cargo"] ?? 0; float iceKg = (float?)state["ice"] ?? 0;
            Load(cargo, iceKg);
            K.Set(cargoSign, kind < 0 ? "" : L.T("Мешок почты: ") + (open ? cargo + L.T(" кг") : L.T("? кг")) + (iceKg > 0 ? L.T("\nЛёд тает") : ""));
            cargoSign.transform.position = decks[0].position + Vector3.up * 1.36f + Vector3.back * 1.2f;
            cargoSign.transform.rotation = Quaternion.LookRotation(cargoSign.transform.position - eye, Vector3.up);
            // What the weights weigh, cast on them (hard: «?»).
            var values = state["values"] as JArray; bool marked = (bool?)state["marked"] != false;
            for (int k = 2; k < props.Length; k++)
            {
                var at = NativeProps.RootOf(props[k]); if (!at) continue;
                if (!marks.TryGetValue(k, out var t) || !t)
                {
                    // The collider and hand poses remain on the original prop.
                    // Clones share one set of meshes; no per-frame reparenting.
                    NativeProps.Claim(props[k],out _);
                    var model = UnityEngine.Object.Instantiate(casting,at,false);
                    owned.Add(model); model.SetActive(true);
                    t = K.Text(model.transform,"Scales weight mark",at.position,Quaternion.identity,
                        new Vector2(.53f,.18f),1.39f,new Color(1f,.91f,.63f),font,owned);
                    t.textWrappingMode = TextWrappingModes.NoWrap;
                    marks[k] = t;
                }
                int v = values != null && k - 2 < values.Count ? (int)values[k - 2] : 0;
                K.Set(t, marked && v > 0 ? v + L.T(" кг") : "?");
                t.transform.position = at.position + Vector3.up * .32f; t.transform.rotation = Quaternion.LookRotation(t.transform.position - eye, Vector3.up);
            }
            // Heard: a stage done (a bell), a slam (a clang).
            foreach (var e in K.NewEvents(state["events"] as JArray, ref lastSerial))
            {
                if (!(inside || staff)) continue;
                if ((int)e[1] == 1) K.Play(up ? gallerySound : voice, K.Ding, .66f);
                else if ((int)e[1] == 2) K.Play(voice, K.Clang, .58f, decks[Mathf.Clamp((int)e[2], 0, 1)].position);
            }
            // The end: the gate goes up, the basket comes down with a clang.
            var fin = run["finale"] as JObject;
            if (fin != null && (string)fin["outcome"] == "solved")
            {
                if (endAt < 0)
                {
                    endAt = Time.time;
                    if (!fresh && (inside || staff)) K.Play(voice, K.Clang, .42f, basket.position);
                }
                float t = Time.time - endAt;
                gate.position = gateHome + Vector3.up * Mathf.SmoothStep(0, 3.1f, t / 1.6f);
                SetBasket(Mathf.Lerp(basket.position.y-basketHome.y,.32f-basketHome.y,Mathf.Clamp01(t*3f)));
            }
        }

        void SetBasket(float liftHeight)
        {
            // Only the free end moves. Keep the other end at the ceiling.
            basket.position = basketHome + Vector3.up*liftHeight;
            const float anchor = 7.78f;
            float length = anchor - basket.position.y - .77f;
            rope.localScale = new Vector3(.033f,length,.033f);
            rope.position = basket.position + Vector3.up*(.77f+length*.5f);
        }

        GameObject Casting()
        {
            // Identical silhouettes on hard. Only the server's public value
            // distinguishes the weights. Fit the whole bail in the grab box.
            var model = new GameObject("Cast iron weight");
            model.transform.SetParent(root,false); model.SetActive(false);
            var metal = new QuestKit(); var fittings = new QuestKit();
            var upright = Quaternion.Euler(-90,0,0);
            metal.Cylinder(Vector3.down*.127f,upright,.169f,.046f,8);
            metal.Cylinder(Vector3.down*.051f,upright,.148f,.116f,8);
            metal.Cylinder(Vector3.up*.012f,upright,.128f,.031f,8);
            foreach (float y in new[]{-.102f,-.003f})
                fittings.Cylinder(Vector3.up*y,upright,.155f,.013f,8);
            foreach (int side in new[]{-1,1})
                fittings.Cylinder(new Vector3(side*.078f,.028f,0),upright,.034f,.036f,8);
            var bail = new List<Vector3>();
            for(int i=0;i<=12;i++)
            {
                float a=i*Mathf.PI/12;
                bail.Add(new Vector3(.078f*Mathf.Cos(a),.03f+.096f*Mathf.Sin(a),0));
            }
            fittings.Tube(bail,.023f,8);
            metal.Make(model.transform,K.Lit(new Color(.09f,.23f,.25f),.45f,.4f,new Color(.014f,.047f,.056f),owned),"Cast iron",owned,true);
            fittings.Make(model.transform,gold,"Brass bail",owned);
            return model;
        }

        void Load(int cargo, float iceKg)
        {
            if (!sacks)
            {
                sacks = new GameObject("Scales mail sack").transform; sacks.SetParent(root, false);
                var canvas = K.Lit(new Color(.72f,.52f,.31f),0,.16f,new Color(.16f,.08f,.035f),owned);
                var post = K.Lit(new Color(.8f,.18f,.12f),.04f,.23f,new Color(.25f,.024f,.01f),owned);
                var strap = new QuestKit();
                foreach (int side in new[]{-1,1})
                    strap.Ring(Vector3.right*(side*.08f),Quaternion.Euler(0,90,0),.259f,.012f,20);
                var seal = new QuestKit();
                seal.Cylinder(Vector3.back*.264f,Quaternion.identity,.058f,.018f,10);
                for (int i=0;i<4;i++)
                {
                    var parcel = new GameObject("Canvas mail sack").transform;
                    parcel.SetParent(sacks,false);
                    parcel.localPosition = new Vector3((i%2)*.72f-.36f,.265f+(i/2)*.52f,0);
                    K.Block(parcel,PrimitiveType.Capsule,Vector3.zero,new Vector3(.52f,.35f,.52f),Quaternion.Euler(0,0,90),canvas,"Canvas");
                    strap.Make(parcel,brass,"Straps",owned);
                    seal.Make(parcel,post,"Post seal",owned);
                }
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
