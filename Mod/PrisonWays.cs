using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    // The two other ways out as they look from inside (Server/src/prison_ways.rs has the rules): the shelf that stands off the
    // wall, the nails behind it, the cleft and the cellar; and the cart one lies down in, the guard's nose over its rim, the
    // truck, the dark line under the hill. What of it the art has not brought is a grey box.
    internal sealed partial class Prison
    {
        const int LooksIn = -2, Listens = -3, LooksRound = -4, NailDeep = 20;
        /// How strict the guard is by now, 0 to 2; so many lumps hide somebody from him, and how many quarters of that lie on him.
        static int Stern => (int?)State?["escape"]?["alarm"] ?? 0;
        static int Quarters(int lumps) => Mathf.Min(4, lumps * 4 / (4 + Stern));
        /// From one end of the mine to the other, slowly, and nobody is left out.
        Vector3 Round(double now, ulong from, ulong until)
        {
            float turn = Mathf.Lerp(-70, 70, S(PrisonRules.Way(now, from, until) * 1.15f - .05f)) * Mathf.Deg2Rad;
            return guard.Figure.Root.localPosition + new Vector3(Mathf.Sin(turn) * 6, 1.35f, Mathf.Cos(turn) * 6);
        }
        static JObject Ways => State?["escape"]?["ways"] as JObject;
        /// Which way it is this evening: 0 the stone, 1 the shelf, 2 the cart; -1 not settled, or a world that knows but the stone.
        internal static int WayNow => (int?)State?["escape"]?["way"] ?? -1;
        static bool WayOn => (bool?)State?["escape"]?["on"] == true && (bool?)State["escape"]["used"] != true;
        static JToken ShelfPlan => WayOut["shelf"];
        static Vector3 Latch => V(ShelfPlan["latch"]);
        static Vector3 ShelfMouth => V(ShelfPlan["mouth"]);

        // ---- what is solid: cleft and cellar, the boards over the cleft, the shelf where it stands
        BoxCollider boardsBox, ajarBox;
        void BuildCellar(Func<string, Vector3, Vector3, global::Materials.Type, BoxCollider> box)
        {
            var rows = (JArray)ShelfPlan["solids"];
            for (int i = 0; i < rows.Count; i++) box("Cellar box " + i, V(rows[i]), new Vector3((float)rows[i][3], (float)rows[i][4], (float)rows[i][5]), global::Materials.Type.Gravel);
            var m = ShelfMouth; float high = (float)ShelfPlan["high"];
            boardsBox = box("Mine box cleft", new Vector3(m.x - .25f, high / 2, m.z), new Vector3(.5f, high, (float)ShelfPlan["wide"]), global::Materials.Type.Wood);
            var size = V(ShelfPlan["size"]); var turn = Quaternion.Euler(0, -(float)ShelfPlan["turn"], 0); var hinge = new Vector3((float)ShelfPlan["hinge"][0], 0, (float)ShelfPlan["hinge"][1]);
            ajarBox = box("Mine box shelf", hinge + turn * new Vector3(size.x / 2, size.y / 2, -size.z / 2), size, global::Materials.Type.Wood);
            ajarBox.transform.localRotation = turn; ajarBox.enabled = false;
        }
        /// Sideways between two walls: the legs get on slower there, in this game and in the world alike (Jail::squeeze).
        internal static float Squeeze(Vector3 world)
        {
            if (WayNow != 1) return 1;
            var p = world - Middle; var bend = ShelfPlan["bend"];
            return p.x < -7.95f && p.x > (float)ShelfPlan["cellar"] && p.z > (float)bend[0] - .1f && p.z < (float)bend[1] + .1f && p.y < 2 && p.y > -1 ? .42f : 1;
        }

        // ---- what is seen
        bool waysBuilt; Transform shelfPivot, shelfFrame, point, hook; readonly Transform[] cleftBoards = new Transform[3], nails = new Transform[6];
        readonly float[] nailShown = new float[6], nailFell = new float[6], boardFell = new float[3];
        readonly List<GameObject> cellar = new List<GameObject>(); Light cellarLight, cleftLight; Transform hatchLeft, hatchRight;
        /// By the sound of it: the hook falls open.
        const float Hook = .42f;
        float swung, latchedAt = -99, shutAt = -99; bool latched, wasAjar;
        AudioSource creak, cleftAir, rideVoice; AudioClip creakMade, screechMade;
        /// What stands on the shelf swings with it.
        Transform ShelfRoom => shelfFrame ? shelfFrame : room;
        void BuildWays()
        {
            if (!NativeCabaretClient.Implements("ways")) return;
            waysBuilt = true;
            for (int i = 0; i < 6; i++) { nailShown[i] = NailDeep; nailFell[i] = -99; } for (int i = 0; i < 3; i++) boardFell[i] = -99;
            var hinge = new Vector3((float)ShelfPlan["hinge"][0], 0, (float)ShelfPlan["hinge"][1]);
            shelfPivot = new GameObject("Shelf on its hinge").transform; shelfPivot.SetParent(room, false); shelfPivot.localPosition = hinge;
            shelfFrame = new GameObject("Shelf's room").transform; shelfFrame.SetParent(shelfPivot, false); shelfFrame.localPosition = -hinge;
            for (int i = 0; i < kept.Length; i++) if (kept[i]) kept[i].SetParent(shelfFrame, false);
            if (parts.TryGetValue("Way.shelf", out var made)) { made.SetParent(shelfPivot, false); made.localPosition = Vector3.zero; if (parts.TryGetValue("Shelf", out var old)) { var gone = old.GetComponent<MeshRenderer>(); if (gone) gone.enabled = false; } }
            else if (parts.TryGetValue("Shelf", out var today)) { var at = today.localPosition; today.SetParent(shelfFrame, false); today.localPosition = at; }
            crownLight.transform.SetParent(shelfFrame, false);
            var wood = QuestReplaceKit.Lit(new Color(.42f, .28f, .16f), 0, .1f, new Color(.13f, .085f, .05f), owned); var iron = QuestReplaceKit.Lit(new Color(.30f, .27f, .25f), .6f, .4f, new Color(.09f, .075f, .065f), owned);
            var gold = QuestReplaceKit.Lit(new Color(.95f, .70f, .25f), .7f, .6f, new Color(.34f, .22f, .06f), owned);
            point = Part("Way.point", () => QuestReplaceKit.Block(room, PrimitiveType.Cube, Latch, new Vector3(.05f, .16f, .05f), Quaternion.Euler(0, 45, 0), gold).transform);
            { var at = point.localPosition; point.SetParent(shelfFrame, false); point.localPosition = at; }
            if (parts.TryGetValue("Way.latch", out hook)) { var at = hook.localPosition; hook.SetParent(shelfFrame, false); hook.localPosition = at; }
            var spots = (JArray)ShelfPlan["nails"];
            for (int i = 0; i < 3; i++) { int n = i; var a = V(spots[i * 2]); cleftBoards[i] = Part("Way.board" + i, () => QuestReplaceKit.Block(room, PrimitiveType.Cube, new Vector3(a.x + .055f, a.y, ShelfMouth.z), new Vector3(.04f, .24f, .80f), Quaternion.Euler(new[] { 3f, -4, 2 }[n], 0, 0), wood).transform); boardHomes[i] = cleftBoards[i].localPosition; boardTurns[i] = cleftBoards[i].localRotation; }
            for (int i = 0; i < 6; i++)
            {
                if (parts.TryGetValue("Way.nail", out var one)) { nails[i] = i == 0 ? one : Instantiate(one.gameObject, room, false).transform; }
                else { nails[i] = new GameObject("Nail").transform; nails[i].SetParent(room, false); QuestReplaceKit.Block(nails[i], PrimitiveType.Cylinder, new Vector3(.045f, 0, 0), new Vector3(.011f, .045f, .011f), Quaternion.Euler(0, 0, 90), iron); QuestReplaceKit.Block(nails[i], PrimitiveType.Cylinder, new Vector3(.09f, 0, 0), new Vector3(.034f, .004f, .034f), Quaternion.Euler(0, 0, 90), iron); }
            }
            // Cleft and cellar in earth and old stone.
            var rows = (JArray)ShelfPlan["solids"]; var stoneGrey = QuestReplaceKit.Lit(new Color(.30f, .27f, .26f), 0, .06f, new Color(.052f, .046f, .044f), owned);
            if (!parts.ContainsKey("Way.passage")) foreach (var row in rows) cellar.Add(QuestReplaceKit.Block(room, PrimitiveType.Cube, V(row), new Vector3((float)row[3], (float)row[4], (float)row[5]), Quaternion.identity, stoneGrey, "Cellar (grey)"));
            foreach (string name in new[] { "Way.passage", "Way.cellar", "Way.flame", "Way.joint" }) if (parts.TryGetValue(name, out var part)) cellar.Add(part.gameObject);
            var cold = QuestReplaceKit.Lit(Color.black, 0, 0, new Color(.45f, .68f, 1.25f), owned);
            Transform Leaf(string name, float side) => Part(name, () =>
            {
                var leaf = new GameObject("leaf").transform; leaf.SetParent(room, false); leaf.localPosition = new Vector3(-13.25f, 1.42f, 4.25f + side * .62f);
                QuestReplaceKit.Block(leaf, PrimitiveType.Cube, new Vector3(0, 0, -side * .30f), new Vector3(1.1f, .05f, .60f), Quaternion.Euler(0, 0, -38), wood); return leaf;
            });
            hatchLeft = Leaf("Way.hatch.L", -1); hatchRight = Leaf("Way.hatch.R", 1); cellar.Add(hatchLeft.gameObject); cellar.Add(hatchRight.gameObject);
            if (!parts.ContainsKey("Way.cellar"))
            {
                cellar.Add(QuestReplaceKit.Block(room, PrimitiveType.Cube, new Vector3(-13.28f, 1.46f, 4.25f), new Vector3(1.1f, .02f, .035f), Quaternion.Euler(0, 0, -38), cold, "Light in the joint"));
                for (int i = 0; i < 3; i++) cellar.Add(QuestReplaceKit.Block(room, PrimitiveType.Cube, new Vector3(-13.05f - .22f * i, .12f + .24f * i, 4.25f), new Vector3(.24f, .24f + .02f * i, 1.2f), Quaternion.identity, wood, "Step"));
                for (int i = 0; i < 4; i++) cellar.Add(QuestReplaceKit.Block(room, PrimitiveType.Cylinder, new Vector3(-11.2f - .34f * i, .16f, 5.38f), new Vector3(.2f, .16f, .2f), Quaternion.identity, i == 2 ? gold : iron, "Jar"));
            }
            foreach (var part in cellar) part.SetActive(false);
            cellarLight = Shine("Light in the cellar", room, new Vector3(-12.6f, 1.2f, 4.25f), new Color(.50f, .68f, 1), 0, 4); cleftLight = Shine("Light in the cleft", room, new Vector3(-8.75f, 1.25f, 4.25f), new Color(1, .74f, .48f), 0, 2.6f);
            BuildLine(wood, iron, stoneGrey, cold);
        }
        readonly Vector3[] boardHomes = new Vector3[3]; readonly Quaternion[] boardTurns = new Quaternion[3];

        // ---- the key
        Transform lever; float levered;
        /// Nobody holds a pick before a nail.
        bool Nailing(int actor) => actor == CabaretNetwork.Actor && waysBuilt && Time.time - pulledAt < .3f;
        readonly PrisonRules.Nail pull = new PrisonRules.Nail(); int pulling = -1; float pulledAt = -9, toldAt = -9; float[] ahead = new float[6]; bool wayDown;
        static float Left(int nail) => (float?)(Ways?["nails"] as JArray)?[nail] ?? NailDeep;
        bool AtWays(Vector3 from, Vector3 way, bool down, bool pressed, KeyCode key, out string hint)
        {
            hint = "";
            if (!waysBuilt || !WayOn || !(Ways is JObject w)) { pull.Drop(); pulling = -1; return false; }
            int me = CabaretNetwork.Actor;
            if (Stowed(me)) return InCart(w, pressed, key, out hint);
            bool shut = (ulong)State["escape"]["board"] > Now;
            if (WayNow == 1 && !shut && NativeProps.InHand < 0) { if (AtShelf(w, from, way, down, pressed, key, out hint)) return true; }
            else { pull.Drop(); pulling = -1; }
            return WayNow == 2 && !shut && NativeProps.InHand < 0 && ByCart(w, from, way, pressed, key, out hint);
        }
        bool AtShelf(JObject w, Vector3 from, Vector3 way, bool down, bool pressed, KeyCode key, out string hint)
        {
            hint = ""; float best = 1;
            if ((bool?)w["latch"] != true)
            {
                if (!On(from, way, Latch, 2.6f, .20f, .34f, ref best)) return false;
                hint = key + "   …";
                if (pressed && Time.time >= nextAsk) { nextAsk = Time.time + .7f; Send(new JObject { { "op", "latch" } }); }
                return true;
            }
            if ((bool?)w["clear"] == true) return false;
            // The nail nearest to where one looks; the one being pulled does not slip away under the hand.
            int which = -1; float least = .975f;
            for (int i = 0; i < 6; i++)
            {
                if (Left(i) - ahead[i] <= 0) continue;
                var to = V(ShelfPlan["nails"][i]) - from; float far = to.magnitude; if (far > 2) continue;
                float dot = Vector3.Dot(to / Mathf.Max(far, .01f), way) + (i != pulling ? 0 : down ? .07f : pull.Pull > .05f || Time.time - toldAt < .8f ? .04f : 0); if (dot > least) { least = dot; which = i; }
            }
            if (which != pulling) { Tell(true); pull.Drop(); pulling = which; }
            // Between two nails nobody swings a pick there by mistake: it would ring through the whole mine.
            if (which < 0) { bool there = from.x < -6.6f && from.z > 2.9f && from.z < 4.7f && way.x < .25f; if (there) pulledAt = Time.time; return there; }
            hint = key + "   …";
            if (!down) wayDown = false;
            float gone = 1 - (Left(which) - ahead[which]) / NailDeep;
            pulledAt = Time.time;
            if (pull.Step(down && !wayDown, Mathf.Min(Time.deltaTime, .05f), which, gone))
            {
                wayDown = true; pull.Drop(); ahead[which] = 0; Send(new JObject { { "op", "screech" }, { "nail", which } }); Screeched(V(ShelfPlan["nails"][which])); return true;
            }
            if (pull.Out * NailDeep >= Left(which) - ahead[which] || Time.time - toldAt > .5f) Tell(false);
            return true;
        }
        /// What has come out since the last word of it.
        void Tell(bool last)
        {
            if (pulling < 0) return;
            int by = Mathf.Min(8, (int)(pull.Out * NailDeep), (int)(Left(pulling) - ahead[pulling])); if (by <= 0 || Time.time - toldAt < .36f) return;
            toldAt = Time.time; pull.Out -= by / (float)NailDeep; ahead[pulling] += by; owed[pulling] = Time.time;
            Send(new JObject { { "op", "pull" }, { "nail", pulling }, { "by", by } });
        }
        readonly float[] owed = new float[6];
        bool ByCart(JObject w, Vector3 from, Vector3 way, bool pressed, KeyCode key, out string hint)
        {
            hint = ""; float best = 1;
            if ((int)w["lies"] != 0 || !wagon || ride.Kind != 0 || !On(from, way, wagon.localPosition + Vector3.up * .62f, 1.9f, .34f, .20f, ref best)) return false;
            hint = key + L.T("   Лечь в тележку");
            if (pressed && Time.time >= nextAsk) { nextAsk = Time.time + .6f; Send(new JObject { { "op", "lie" }, { "on", true } }); }
            return true;
        }
        bool InCart(JObject w, bool pressed, KeyCode key, out string hint)
        {
            hint = ""; if ((int)w["lies"] != CabaretNetwork.Actor || ride.Kind != 0) return true;
            bool lever = (bool?)w["line"] == true && rail != null && ride.At(Now, NativeCabaretClient.TickHz).s > rail.Length - .06f;
            hint = key + (lever ? L.T("   Дёрнуть рычаг") : L.T("   Вылезти"));
            // (The lever has a wait of its own: whoever pulls as soon as he lies there is not kept waiting for having just got in. To climb out by a
            // double press nobody wants.)
            if (!pressed || Time.time < (lever ? nextPull : nextAsk)) return true;
            if (lever) nextPull = Time.time + .6f; else nextAsk = Time.time + .6f;
            Send(lever ? new JObject { { "op", "lever" } } : new JObject { { "op", "lie" }, { "on", false } });
            return true;
        }
        float nextPull;

        // ---- what the server tells of
        bool WaysHappened(string kind, Vector3 at, int actor, int row)
        {
            if (!waysBuilt) return false;
            bool mine = actor == CabaretNetwork.Actor;
            switch (kind)
            {
                case "latch": Play("latch", at, .8f); Soon(Hook, () => { Play("swing", ShelfMouth + Vector3.right * .4f, .9f); Dust(ShelfMouth + Vector3.right * .3f, Vector3.right * .5f, 10, .3f, .35f, Powder, .4f, 2); Tinkle(); }); break;
                case "latch_seen": Play("latch", at, .8f, .8f); break;
                case "nail": { int n = Mathf.Clamp(row, 0, 5); if (nailFell[n] < 0) Falls(n); break; }
                case "cleft": Play("through", ShelfMouth, .7f, 1.1f); Flakes(ShelfMouth + Vector3.right * .05f, 22, 2.2f); KickNear(ShelfMouth, .7f, 4); break;
                case "screech": if (!mine) Screeched(at); break;
                case "lies": Play("ridein", at, .7f); Dust(at + Vector3.up * .2f, Vector3.up * .3f, 5, .25f, .3f, Powder, .3f, 1.6f); break;
                case "found": Play("lump", at, .8f, .8f); Dust(at, Vector3.up * .8f, 16, .45f, .5f, Powder, .4f, 2.2f); for (int i = 0; i < 12; i++) Chip(at + Scatter(.3f), Vector3.up + Scatter(.6f), 1, .05f, 2.4f); KickNear(at, 2, 7); break;
                case "hoist": Play("hoiststop", at, .8f); break;
                case "passes": Play("bars", new Vector3(1.75f, 1.2f, -4.2f), .3f, 1.2f); break;
                case "away": Soon(PrisonRules.Under.Lands, () => { Play("ridedrop", new Vector3(2.7f, .7f, -5.05f), 1); Dust(new Vector3(2.7f, .9f, -5), Vector3.up * .8f, 12, .5f, .5f, Powder, .4f, 2.4f); KickNear(new Vector3(2.7f, .7f, -5), 1.6f, 6); }); break;
                default: return false;
            }
            return true;
        }
        void Screeched(Vector3 at)
        {
            screeched = Time.time; var s = Voice("Screech", room, 26, 1); s.transform.localPosition = at; s.spatialBlend = .8f; s.clip = Have("prison-nail-screech-1") ? Recording("prison-nail-screech-" + UnityEngine.Random.Range(1, 3)) : screechMade ??= Rubbed("Screech", .62f, 96, 210, 3100, .9f); s.pitch = UnityEngine.Random.Range(.94f, 1.08f); s.Play(); Destroy(s.gameObject, 2);
            KickNear(at, 1.1f, 4); Spark(at, Vector3.right, 5, .8f, new Color(1, .8f, .5f), .008f);
        }
        float screeched = -9;
        void Tinkle() { for (int i = 0; i < 4; i++) { int n = i; Soon(.12f + .17f * n, () => Play("glimmer", PlaceOf(3 + 5 * n), .16f, 1.2f + .1f * n)); } }
        void Falls(int n)
        {
            nailFell[n] = Time.time; ahead[n] = 0; var at = V(ShelfPlan["nails"][n]); Play("nailout", at, .5f); Dust(at, Vector3.right * .3f, 2, .09f, .3f, Powder, .03f, 1);
            if (!Have("prison-nail-out-1")) Soon(.42f, () => Play("nailfloor", new Vector3(-7.9f, .03f, at.z), .3f, 1.9f));
        }
        void Flakes(Vector3 at, int count, float pace)
        {
            for (int i = 0; i < count; i++)
                motes.Emit(new ParticleSystem.EmitParams { position = Middle + at + new Vector3(0, UnityEngine.Random.Range(-.8f, .7f), UnityEngine.Random.Range(-.28f, .28f)), velocity = new Vector3(UnityEngine.Random.Range(.35f, 1), UnityEngine.Random.Range(-.15f, .1f), UnityEngine.Random.Range(-.25f, .25f)) * pace, startSize = UnityEngine.Random.Range(.010f, .022f), startLifetime = UnityEngine.Random.Range(1.4f, 3), startColor = new Color(.84f, .92f, 1, .95f) }, 1);
        }
        /// Rust on wood, until the art has brought its own: a hand of short knocks a second, each ringing in two places.
        AudioClip Rubbed(string name, float seconds, float slow, float quick, float ring, float loud)
        {
            const int Rate = 22050; var data = new float[(int)(Rate * seconds)]; double phase = 0; float a = 0, av = 0, b = 0, bv = 0; var random = new System.Random(7); float wa = 2 * Mathf.PI * ring / Rate, wb = wa * .41f;
            for (int i = 0; i < data.Length; i++)
            {
                float k = i / (float)data.Length; phase += Mathf.Lerp(slow, quick, Mathf.Sqrt(k)) / Rate * (1 + .05f * Mathf.Sin(k * 40)); float hit = 0; if (phase >= 1) { phase -= 1; hit = .8f + .4f * (float)random.NextDouble(); }
                av += hit * wa - wa * wa * a - .055f * av; a += av; bv += hit * wb - wb * wb * b - .03f * bv; b += bv;
                data[i] = (a * .5f + b * .4f) * Mathf.Min(1, k * 30) * Mathf.Min(1, (1 - k) * 12);
            }
            float most = 1e-4f; foreach (float v in data) most = Mathf.Max(most, Mathf.Abs(v)); for (int i = 0; i < data.Length; i++) data[i] *= loud / most;
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false); clip.SetData(data, 0); owned.Add(clip); return clip;
        }

        // ---- every frame
        void Waying(double now, float hz, float t, float dt)
        {
            if (!waysBuilt || !(Ways is JObject w)) return;
            bool on = WayOn, shelf = WayNow == 1, used = (bool?)State["escape"]["used"] == true, shut = (ulong)State["escape"]["board"] > now, clear = (bool?)w["clear"] == true;
            if (boardsBox.enabled == clear) boardsBox.enabled = !clear;
            bool ajar = (bool?)w["ajar"] == true; if (ajarBox.enabled != ajar) ajarBox.enabled = ajar;
            Shelving(w, on && shelf, used && shelf, shut, clear, now, hz, t, dt);
            Lying(w, on && WayNow == 2, now, hz, t, dt);
            Line(w, now, hz, t, dt);
        }
        void Shelving(JObject w, bool on, bool used, bool shut, bool clear, double now, float hz, float t, float dt)
        {
            bool turned = (bool?)w["latch"] == true && (on || used); if (turned && !latched) latchedAt = t; latched = turned;
            // It swings out slowly on its old hinge, and claps to at once.
            bool stands = turned && !shut && !used && t - latchedAt > Hook; float goal = stands ? 1 : 0;
            if (!stands && wasAjar) { shutAt = t; Play("slam", ShelfMouth + Vector3.right * .3f, .5f, 1.3f); KickNear(ShelfMouth, 1, 5); Tinkle(); } wasAjar = stands;
            swung = Mathf.MoveTowards(swung, goal, dt * (stands ? 1 / 1.55f : 7));
            float turn = (float)ShelfPlan["turn"], k = Mathf.SmoothStep(0, 1, swung); shelfPivot.localRotation = Quaternion.Euler(0, -turn * k - (stands ? .5f * Mathf.Exp(-(t - latchedAt - 1.97f) * 3) * Mathf.Sin((t - latchedAt) * 14) * (t - latchedAt > 1.97f ? 1 : 0) : 0), 0);
            // The one gold point of the crown that sits loose: it trembles in the draught until somebody turns it.
            float loose = on && !turned && !shut ? Mathf.Max(0, Mathf.Sin(t * .9f)) * Mathf.Sin(t * 23) * 3.5f : 0; point.localRotation = Quaternion.Euler(0, (turned ? 90 * S((t - latchedAt) / .3f) : 0) + loose, loose * .6f); if (hook) hook.localRotation = Quaternion.Euler(0, 0, turned ? 38 * S((t - latchedAt - .3f) / .15f) : 0);
            if (on && !turned && !shut && t > flakesAt2) { flakesAt2 = t + .32f; Flakes(ShelfMouth + new Vector3(.12f, .2f, UnityEngine.Random.value < .5f ? -.62f : 1.5f), 1, .7f); }

            var left = w["nails"] as JArray; bool hand = Time.time - pulledAt < .1f && pulling >= 0;
            for (int i = 0; i < 6; i++)
            {
                int have = left != null ? (int)left[i] : NailDeep; if (ahead[i] > 0 && (have <= nailShown[i] - ahead[i] + .01f || t - owed[i] > 1.2f)) { nailShown[i] = Mathf.Min(nailShown[i], have + (hand && i == pulling ? 0 : 0)); ahead[i] = 0; }
                float want = have - ahead[i] - (hand && i == pulling ? pull.Out * NailDeep : 0); nailShown[i] = Mathf.MoveTowards(nailShown[i], want, dt * 30); if (have > 0) nailFell[i] = -99;
                else if (nailFell[i] < 0) nailFell[i] = t - 9;
                float gone = 1 - nailShown[i] / NailDeep, fell = t - nailFell[i]; var at = V(ShelfPlan["nails"][i]) + Vector3.right * (.085f * gone); var q = Quaternion.identity;
                if (hand && i == pulling) { float near = PrisonRules.Nail.Near(pull.Pull, i, gone); q = Quaternion.Euler(0, Mathf.Sin(t * 61) * 5 * near * near, Mathf.Sin(t * 47) * 9 * near * near - 5 * pull.Pull); }
                if (have <= 0) { float f = Mathf.Min(fell, .42f); at += new Vector3(.18f * f, -4.9f * f * f * (at.y / .86f), 0); at.y = Mathf.Max(.012f, at.y); q = Quaternion.Euler(f * 500, f * 800, f * 300); }
                bool shown = stands || turned || k > .01f; if (nails[i].gameObject.activeSelf != shown) nails[i].gameObject.SetActive(shown); nails[i].localPosition = at; nails[i].localRotation = q;
            }
            for (int i = 0; i < 3; i++)
            {
                bool off = left != null && (int)left[i * 2] == 0 && (int)left[i * 2 + 1] == 0;
                if (off && boardFell[i] < 0) { boardFell[i] = t - latchedAt > 2 ? t : t - 9; if (t - boardFell[i] < 1) { int n = i; Soon(.02f, () => Play("boardoff", boardHomes[n] + Vector3.right * .3f, .5f, 1 + .1f * n)); if (!Have("prison-board-off-1")) Soon(.52f, () => Play("thud", new Vector3(-7.8f, .1f, 3.6f), .35f, 1.5f)); } }
                if (!off) boardFell[i] = -99;
                // Taken down and leant on the wall beside the cleft.
                float f = off ? Mathf.SmoothStep(0, 1, (t - boardFell[i]) / .55f) : 0; var leans = new Vector3(-7.86f + .05f * i, .42f, 3.62f - .07f * i);
                cleftBoards[i].localPosition = Vector3.Lerp(boardHomes[i], leans, f) + Vector3.right * .30f * Mathf.Sin(f * Mathf.PI); cleftBoards[i].localRotation = Quaternion.Slerp(boardTurns[i], Quaternion.Euler(88 - 4 * i, 0, -9), f);
                bool seen = turned || k > .01f; if (cleftBoards[i].gameObject.activeSelf != seen) cleftBoards[i].gameObject.SetActive(seen);
            }
            bool past = turned || k > .01f; if (cellar.Count > 0 && cellar[0].activeSelf != past) foreach (var part in cellar) part.SetActive(past);
            Volume(ref cleftAir, Have("prison-cleft") ? "prison-cleft" : "prison-draught", ShelfMouth, 6, on && !shut ? clear ? .7f : turned ? .45f : .24f : 0, dt);
            Creaks(hand, t, dt);
            // The spoon's bowl under the head of the nail: how far its handle goes down is how hard one pulls.
            if (hand && !lever) { lever = Spoon(out var full); full.gameObject.SetActive(false); }
            if (lever && lever.gameObject.activeSelf != hand) lever.gameObject.SetActive(hand);
            if (hand && Camera.main)
            {
                float p = pull.Pull, near = PrisonRules.Nail.Near(p, pulling, 1 - nailShown[pulling] / NailDeep); var head = nails[pulling].localPosition + Vector3.right * .085f; var eye = Camera.main.transform; var from = eye.position + eye.right * .16f - eye.up * .30f - Middle;
                var way = (head - from).normalized; levered = Mathf.MoveTowards(levered, p, dt * 5); var q = Quaternion.LookRotation(way, eye.up) * Quaternion.Euler(6 - 34 * levered + Mathf.Sin(t * 57) * 2.4f * near * near, 0, Mathf.Sin(t * 43) * 1.6f * near);
                lever.position = Middle + head - q * Vector3.forward * .27f; lever.rotation = q;
            }

            // In the cleft everything scrapes; in the cellar the doors rattle over one's head, more and more.
            ulong gather = on && clear ? (ulong?)State["escape"]["gather"] ?? 0 : 0; float till = gather == 0 ? 99 : (float)((gather - now) / hz), near2 = gather == 0 ? 0 : 1 - Mathf.Clamp01((till - .4f) / 5), rattle = near2 * near2 * (till < .4f ? 0 : 1);
            var run = State["escape"]["run"] as JObject; bool burst = used && run != null && (now - (ulong)run["from"]) / hz < 9;
            hatchOpen = Mathf.MoveTowards(hatchOpen, burst ? 1 : 0, dt * (burst ? 9 : 2)); float flap = 118 * hatchOpen + 5 * rattle * Mathf.Abs(Mathf.Sin(t * 29));
            if (parts.TryGetValue("Way.joint", out var joint) && past && joint.gameObject.activeSelf != hatchOpen < .1f) joint.gameObject.SetActive(hatchOpen < .1f);
            hatchLeft.localRotation = Quaternion.Euler(-flap, 0, 0); hatchRight.localRotation = Quaternion.Euler(flap, 0, 0);
            cellarLight.intensity = Mathf.MoveTowards(cellarLight.intensity, !past ? 0 : burst ? 2.6f : .34f + .05f * Mathf.Sin(t * 1.6f) + .5f * rattle, dt * (burst ? 14 : 3)); cleftLight.transform.localPosition = clear ? new Vector3(-8.75f, 1.25f, 4.25f) : new Vector3(-7.62f, 1.62f, 3.62f); cleftLight.intensity = Mathf.MoveTowards(cleftLight.intensity, clear ? .9f : stands ? 1.15f : 0, dt * 1.4f);
            if (gather != 0 && till > .4f && t > knocked) { knocked = t + Mathf.Lerp(1.1f, .13f, near2); Play("thud", new Vector3(-13.2f, 1.5f, 4.25f), .12f + .5f * near2, 1.6f); Flakes(new Vector3(-13.2f, 1.2f, 4.25f), 1 + (int)(4 * near2), .9f); if (InCellar) Kick(.15f + .9f * near2); }
            Squeezing(t, dt);
        }
        float flakesAt2, hatchOpen, knocked;
        /// Before the doors, with nothing to do but wait: in the cellar, or on the truck where it stands.
        internal static bool Waits
        {
            get
            {
                if (WayNow == 1) return InCellar; if (WayNow != 2 || !(Ways?["rides"]?[CabaretNetwork.Actor.ToString()] is JArray r)) return false;
                return (Now - (ulong)r[0]) / NativeCabaretClient.TickHz >= PrisonRules.Under.Lasts((int)r[1]);
            }
        }
        static bool InCellar => Camera.main && Camera.main.transform.position.x - Middle.x < (float)ShelfPlan["cellar"] && Camera.main.transform.position.z - Middle.z > 2 && Camera.main.transform.position.y - Middle.y > -1;
        float scraped; Vector3 squeezedAt;
        void Squeezing(float t, float dt)
        {
            var pc = PlayerController.instance; if (!pc || !pc.rb || Squeeze(pc.rb.position + Vector3.up * .5f) >= 1) return;
            float moved = (pc.rb.position - squeezedAt).magnitude; squeezedAt = pc.rb.position; if (moved > .5f) return; scraped += moved;
            if (scraped < .22f) return; scraped = 0; var at = pc.rb.position - Middle + Vector3.up * UnityEngine.Random.Range(.5f, 1.3f);
            Play("cloth", at, .5f); if (UnityEngine.Random.value < .5f) Play("stone", at, .16f, 1.4f); Dust(at, Vector3.down * .2f, 2, .12f, .3f, Powder, .22f, 1.4f); Kick(.35f);
        }
        void Creaks(bool hand, float t, float dt)
        {
            if (!creak) { creak = Voice("Nail in old wood", room, 9, 0); creak.loop = true; creak.clip = Have("prison-nail-pull") ? Recording("prison-nail-pull") : creakMade ??= Rubbed("Creak", 1.3f, 24, 31, 900, .8f); }
            float p = hand ? pull.Pull : 0, near = hand ? PrisonRules.Nail.Near(p, pulling, 1 - nailShown[pulling] / NailDeep) : 0;
            creak.volume = Mathf.MoveTowards(creak.volume, p > .12f ? .35f + .65f * p : 0, dt * 6); creak.pitch = Have("prison-nail-pull") ? .80f + .42f * p + .30f * near * near : .62f + .75f * p + .65f * near * near;
            if (hand) creak.transform.localPosition = V(ShelfPlan["nails"][pulling]);
            if (creak.volume > .01f && !creak.isPlaying) creak.Play(); else if (creak.volume <= .01f && creak.isPlaying) creak.Pause();
            if (hand && near > .3f) Kick(.10f * near);
        }

        // ---- lying in the cart
        static bool Stowed(int actor) => Ways is JObject w && ((int)w["lies"] == actor || w["rides"]?[actor.ToString()] != null);
        Vector3 CartNose => tub && wagon ? room.InverseTransformPoint(tub.TransformPoint(0, .75f, 0)) : new Vector3(2.7f, 1.4f, -2);
        /// Where the middle of somebody is whom cart, truck or line carry; false for everybody else.
        internal static bool Rides(int actor, out Vector3 centre)
        {
            centre = default; if (!instance || !instance.waysBuilt || !(Ways is JObject w)) return false;
            double now = Now; float hz = NativeCabaretClient.TickHz; var run = State["escape"]["run"] as JObject; var row = run?["who"]?[actor.ToString()] as JArray;
            if (row != null && row.Count > 5 && (ulong)row[5] != 0)
            {
                float k = Mathf.Clamp01((float)((now - (ulong)row[5]) / hz) / PrisonRules.Under.Rolls); var shed = V(WayOut["cart"]["shed"]);
                centre = CabaretPlugin.Origin + shed + new Vector3(0, 1.08f, .3f + ((float)WayOut["cart"]["buffer"] - .9f) * k); return true;
            }
            if (w["rides"]?[actor.ToString()] is JArray r)
            {
                float t = (float)((now - (ulong)r[0]) / hz), rush = run != null ? (float)((now - (ulong)run["from"]) / hz) : 0; centre = Middle + instance.Ridden(t, (int)r[1], rush); return true;
            }
            if ((int)w["lies"] != actor || !instance.tub || !instance.wagon) return false;
            var tub = instance.tub; var ride = instance.ride; bool own = actor == CabaretNetwork.Actor;
            // Up in the hoist one cannot help but lift one's head: through the slit, over the rim, right into his face.
            float peek = own && ride.Kind == 4 ? S((float)((now - ride.From) / hz) - .35f) : 0; centre = tub.TransformPoint(own ? .22f + .06f * peek : 0, .60f + .27f * peek, 0);   // (one's own eyes are where the head lies)
            if (ride.Kind == 4 && ride.Until != 0 && now > ride.Until) { float q = Mathf.SmoothStep(0, 1, ((float)((now - ride.Until) / hz) - .15f) / .75f); var (x, y, z) = PrisonRules.Under.Fall(0); centre = Vector3.Lerp(centre, Middle + new Vector3(x, y, z), q); }
            return true;
        }
        /// He draws himself up under the coal, or his robe would hang over the rim: the more lies on him, the smaller.
        internal static float Curled(int actor) => !Stowed(actor) ? 1 : (int)Ways["lies"] == actor ? Mathf.Lerp(.92f, .56f, Quarters((State["cart"]?[6] as JArray)?.Count ?? 0) / 4f) : .8f;
        /// On his back, for everybody else to see.
        internal static bool Rests(int actor, out JArray turn)
        {
            turn = null; if (!Stowed(actor) || !instance || !instance.waysBuilt) return false;
            var q = instance.wagon && (int)Ways["lies"] == actor ? instance.wagon.rotation * Quaternion.Euler(0, -90, 0) * Quaternion.Euler(-78, 0, 0) : Quaternion.Euler(0, 90, 0) * Quaternion.Euler(-40, 0, 0);
            turn = new JArray(q.x, q.y, q.z, q.w); return true;
        }
        readonly Transform[] covers = new Transform[4];
        Transform veil; Material veilPaint; Texture2D gap; float blackness, stirredAt = -9; Vector3 lookedFrom;
        /// Under the coal: the more of it, the less one sees; and the guard's ears.
        void Lying(JObject w, bool on, double now, float hz, float t, float dt)
        {
            if (sacking && sacking.activeSelf != on) sacking.SetActive(on);
            bool mine = (int)w["lies"] == CabaretNetwork.Actor; int cover = Quarters((jail["cart"]?[6] as JArray)?.Count ?? 0);   // (his feet stick out until he is hidden from the guard as strict as he is)
            // The art lays the coal over him in four stages, with a slit where he looks out; the lumps themselves are only seen again when they pour.
            bool laid = (int)w["lies"] != 0 && (ride.Kind != 4 || ride.Until == 0); for (int i = 0; i < 4; i++) { if (!covers[i] && parts.TryGetValue("Ride.cover" + (i + 1), out covers[i])) { covers[i].SetParent(tub, false); covers[i].localPosition = Vector3.zero; } if (covers[i] && covers[i].gameObject.activeSelf != (laid && cover > i)) covers[i].gameObject.SetActive(laid && cover > i); }
            if (covers[0]) foreach (var lump in heap) { var r2 = lump ? lump.GetComponent<MeshRenderer>() : null; if (r2 && r2.enabled == laid) r2.enabled = !laid; }
            float want = !mine ? 0 : covers[0] ? .10f * cover : .10f + .20f * cover; var r = w["rides"]?[CabaretNetwork.Actor.ToString()] as JArray; float ridden = r != null ? (float)((now - (ulong)r[0]) / hz) : -1;
            // Black for a breath where the truck goes under the hill.
            if (ridden >= 0) want = ridden < 1.2f ? .85f : ridden < PrisonRules.Under.Dark - .7f ? .42f : ridden < PrisonRules.Under.Dark + .15f ? 1.2f : 0;
            blackness = Mathf.MoveTowards(blackness, want, dt * (want > blackness ? 3.2f : 1.6f)); Veil(blackness);
            if (!mine || ride.Kind != 4 || ride.Until != 0) return;
            // He looks in: who moves now, or is heard, is found.
            var g = jail["guard"] as JArray; if (g == null || (string)g[0] != "look" || (int)g[3] != LooksIn || (now - (ulong)g[1]) / hz < .9f) return;
            bool stirs = NativeVoicePresentation.LocalLevel > .02f || Down(KeyCode.W) || Down(KeyCode.A) || Down(KeyCode.S) || Down(KeyCode.D) || Down(KeyCode.Space);
            if (stirs && t - stirredAt > .5f) { stirredAt = t; Send(new JObject { { "op", "stir" } }); }
        }
        void Veil(float much)
        {
            bool shown = much > .01f && Camera.main; if (veil && veil.gameObject.activeSelf != shown) veil.gameObject.SetActive(shown); if (!shown) return;
            if (!veil)
            {
                // Dark with a crooked chink in it, up and to the right.
                gap = new Texture2D(96, 96, TextureFormat.RGBA32, false) { name = "Chink", wrapMode = TextureWrapMode.Clamp }; owned.Add(gap);
                for (int y = 0; y < 96; y++) for (int x = 0; x < 96; x++) { float u = x / 95f - .56f, v = y / 95f - .55f, edge = .055f * Mathf.PerlinNoise(x * .11f, y * .11f) + .025f * Mathf.PerlinNoise(x * .37f, y * .37f); gap.SetPixel(x, y, new Color(.012f, .010f, .010f, Mathf.SmoothStep(0, 1, (Mathf.Sqrt(u * u * .75f + (v + .25f * u) * (v + .25f * u) * 2.6f) + edge - .15f) / .13f))); }
                gap.Apply(false, true); veilPaint = new Material(Shader.Find("Sprites/Default")) { name = "Chink", mainTexture = gap, renderQueue = 3900 }; owned.Add(veilPaint);
                veil = QuestReplaceKit.Block(place, PrimitiveType.Quad, Vector3.zero, Vector3.one, Quaternion.identity, veilPaint, "Under the coal").transform;
            }
            var eye = Camera.main; float far = eye.nearClipPlane + .06f, high = 2 * far * Mathf.Tan(eye.fieldOfView * .5f * Mathf.Deg2Rad); float open = Mathf.Lerp(3.2f, 1.05f, Mathf.Clamp01(much)); if (much > 1) open = Mathf.Lerp(1.05f, 60, (much - 1) * 5);
            veil.SetPositionAndRotation(eye.transform.position + eye.transform.forward * far, eye.transform.rotation); veil.localScale = new Vector3(high * eye.aspect * open, high * open, 1);
            veilPaint.color = new Color(1, 1, 1, Mathf.Clamp01(much * 1.6f));
        }

        // ---- the line under the hill
        Transform line, truck, doorL, doorR, wheel, load, flaps; readonly List<Transform> turning = new List<Transform>(); readonly List<Transform> lanterns = new List<Transform>(); readonly Light[] passing = new Light[2]; GameObject sacking; float fov, heardFar = -1; int bumps;
        static float S(float k) { k = Mathf.Clamp01(k); return k * k * (3 - 2 * k); }
        /// The middle of the floor so far in: down a drop, round a bend, over a hump, down again, and level before the doors.
        static Vector3 Track(float far) => V(WayOut["cart"]["tunnel"]) + new Vector3(far, -2.6f * S((far - 3) / 8) + 1.1f * S((far - 13) / 5) - 1.7f * S((far - 19) / 6), 1.9f * S((far - 9) / 6) - 3.4f * S((far - 16) / 8) + 1.5f * S((far - 25) / 4));
        static Quaternion Heading(float far) { var way = Track(far + .3f) - Track(far - .3f); float lean = (Track(far + 1).z + Track(far - 1).z - 2 * Track(far).z) * -30; return Quaternion.LookRotation(way) * Quaternion.Euler(0, 0, Mathf.Clamp(lean, -14, 14)); }
        Vector3 Ridden(float t, int nth, float rush)
        {
            float far = PrisonRules.Under.Far(t, nth); if (far < 0) { var (x, y, z) = PrisonRules.Under.Fall(t); return new Vector3(x, y, z); }
            far += 4.6f * rush * rush; return Track(far) + Heading(far) * Vector3.up * (.62f + .42f * S((t - PrisonRules.Under.Dark) / .9f));
        }
        void BuildLine(Material wood, Material iron, Material rock, Material cold)
        {
            if (parts.TryGetValue("Ride.truck", out var below) && parts.TryGetValue("Cart", out var today))
            {
                var gone = today.GetComponent<MeshRenderer>(); if (gone) gone.enabled = false; Darker(below, .62f); below.SetParent(today, true); wheel = parts["Ride.wheel"]; wheel.gameObject.SetActive(false); Wheels(below, turning);
                if (parts.TryGetValue("Ride.load", out load)) { load.SetParent(today, true); load.gameObject.SetActive(false); }
            }
            sacking = parts.TryGetValue("Ride.sack", out var sack) ? sack.gameObject : null;
            if (!sacking && tub) { sacking = new GameObject("Sacking"); sacking.transform.SetParent(tub, false); var straw = QuestReplaceKit.Lit(new Color(.62f, .50f, .30f), 0, .05f, new Color(.20f, .155f, .085f), owned); QuestReplaceKit.Block(sacking.transform, PrimitiveType.Sphere, new Vector3(-.36f, .44f, 0), new Vector3(.30f, .20f, .48f), Quaternion.Euler(0, 0, 12), straw); QuestReplaceKit.Block(sacking.transform, PrimitiveType.Cube, new Vector3(.12f, .36f, 0), new Vector3(.72f, .03f, .46f), Quaternion.Euler(0, 6, 0), straw); }
            else if (sacking && tub) { sacking.transform.SetParent(tub, false); sacking.transform.localPosition = Vector3.zero; }
            if (sacking) sacking.SetActive(false);
            line = new GameObject("Line under the hill").transform; line.SetParent(place, false);
            // The rock round it in one piece along the track, knocked about, with a gauge of rails and a lamp every six metres.
            const int Around = 10; const float Step = .5f; float end = PrisonRules.Under.Long + 2.6f; int rings = (int)(end / Step) + 5; var at = new Vector3[rings * Around]; var uv = new Vector2[at.Length]; var tris = new List<int>();
            for (int i = 0; i < rings; i++)
            {
                float far = i * Step - 2; var c = Track(far); var q = Heading(far);
                for (int k = 0; k < Around; k++)
                {
                    float a = (k / (float)Around - .25f) * Mathf.PI * 2; var rim = new Vector3(Mathf.Cos(a) * 1.05f, Mathf.Max(0, 1.0f + Mathf.Sin(a) * 1.15f), 0); float rough = rim.y > .02f ? .30f * (Mathf.PerlinNoise(far * .8f + k * 3.1f, k * 1.7f) - .4f) : 0;
                    at[i * Around + k] = c + q * (rim * (1 + rough)); uv[i * Around + k] = new Vector2(far * .5f, k * .6f);
                    if (i == 0) continue; int p = (i - 1) * Around + k, p1 = (i - 1) * Around + (k + 1) % Around, n = i * Around + k, n1 = i * Around + (k + 1) % Around; tris.AddRange(new[] { p, p1, n, n, p1, n1 });
                }
            }
            var shape = new Mesh { name = "Line under the hill", vertices = at, uv = uv, triangles = tris.ToArray() }; shape.RecalculateNormals(); shape.RecalculateBounds(); owned.Add(shape); var bare = new Material(rock) { name = "Rock of the line" }; owned.Add(bare); bare.SetColor("_EmissionColor", new Color(.010f, .009f, .010f));
            if (Vector3.Dot(shape.normals[Around * 20 + 2], Track(20 * Step - 2) + Vector3.up - at[Around * 20 + 2]) < 0) { var turned = shape.triangles; Array.Reverse(turned); shape.triangles = turned; shape.RecalculateNormals(); }
            // The art's six metres of it, laid end to end and bent to the track.
            bool built = parts.TryGetValue("Ride.tunnel", out var piece);
            if (built)
            {
                piece.gameObject.SetActive(false); var from = piece.GetComponent<MeshFilter>().sharedMesh; var paint = piece.GetComponent<MeshRenderer>().sharedMaterial; var v = from.vertices; var vn = from.normals;
                for (int n = 0; n < 8; n++)
                {
                    var bent = Instantiate(from); bent.name = "Tunnel " + n; owned.Add(bent); var to = new Vector3[v.Length]; var turned = new Vector3[vn.Length];
                    for (int i = 0; i < v.Length; i++) { float far = n * 6 - 2 + v[i].x; var q = Heading(far); to[i] = Track(far) + q * new Vector3(-v[i].z, v[i].y, 0); if (i < vn.Length) turned[i] = q * new Vector3(-vn[i].z, vn[i].y, vn[i].x); }
                    bent.vertices = to; if (vn.Length > 0) bent.normals = turned; bent.RecalculateBounds(); var part = new GameObject("Tunnel " + n); part.transform.SetParent(line, false); Show(part, bent, paint);
                }
            }
            else { var go = new GameObject("Rock"); go.transform.SetParent(line, false); Show(go, shape, bare); }
            for (float far = -1.5f; !built && far < end - 1.2f; far += .75f) { QuestReplaceKit.Block(line, PrimitiveType.Cube, Track(far) + Vector3.up * .03f, new Vector3(1.0f, .05f, .16f), Heading(far), wood, "Sleeper"); foreach (float side in new[] { -.30f, .30f }) QuestReplaceKit.Block(line, PrimitiveType.Cube, Track(far + .375f) + Heading(far + .375f) * new Vector3(side, .09f, 0), new Vector3(.05f, .06f, .78f), Heading(far + .375f), iron, "Rail"); }
            var lit = Glowing("Glow.lantern");
            for (float far = built ? 1 : 2; far < end - 1; far += 6)
            {
                if (built) { var mark = new GameObject("Lamp").transform; mark.SetParent(line, false); mark.localPosition = Track(far) + Heading(far) * new Vector3(.45f, 1.5f, 0); lanterns.Add(mark); continue; }
                foreach (float side in new[] { -1f, 1 }) QuestReplaceKit.Block(line, PrimitiveType.Cube, Track(far) + Heading(far) * new Vector3(side * .88f, .95f, 0), new Vector3(.14f, 1.95f, .14f), Heading(far), wood, "Prop"); QuestReplaceKit.Block(line, PrimitiveType.Cube, Track(far) + Heading(far) * new Vector3(0, 1.92f, 0), new Vector3(1.95f, .15f, .16f), Heading(far), wood, "Beam");
                lanterns.Add(QuestReplaceKit.Block(line, PrimitiveType.Sphere, Track(far) + Heading(far) * new Vector3(.62f, 1.62f, 0), new Vector3(.12f, .17f, .12f), Quaternion.identity, lit, "Lamp").transform);
            }
            for (int i = 0; i < 2; i++) passing[i] = Shine("Lamp going by " + i, line, Vector3.zero, new Color(1, .70f, .38f), 0, 5.5f);
            // The doors at its end: the yard's cold light stands in the joint.
            Transform Door(float side) { var hinge = new GameObject("Door").transform; hinge.SetParent(line, false); hinge.localPosition = Track(end) + Heading(end) * new Vector3(side * .80f, 0, 0); hinge.localRotation = Heading(end); QuestReplaceKit.Block(hinge, PrimitiveType.Cube, new Vector3(-side * .395f, .95f, 0), new Vector3(.77f, 1.9f, .06f), Quaternion.identity, wood); return hinge; }
            if (parts.TryGetValue("Ride.flaps", out flaps)) { flaps.SetParent(line, false); flaps.localPosition = Track(end); flaps.localRotation = Heading(end) * Quaternion.Euler(0, -90, 0); }
            doorL = Door(-1); doorR = Door(1); if (flaps) { doorL.gameObject.SetActive(false); doorR.gameObject.SetActive(false); } QuestReplaceKit.Block(line, PrimitiveType.Cube, Track(end) + Heading(end) * new Vector3(0, .95f, .16f), new Vector3(1.7f, 1.95f, .02f), Heading(end), cold, "Night behind the doors");
            truck = new GameObject("Truck").transform; truck.SetParent(line, false);
            if (parts.TryGetValue("Ride.truck", out var model)) { var own = Instantiate(model.gameObject, truck, false).transform; own.localPosition = Vector3.zero; own.localRotation = Quaternion.Euler(0, -90, 0); own.gameObject.SetActive(true); Darker(own, .34f); turning.Clear(); Wheels(model, turning); foreach (Transform w in own) turning.Add(w); }
            else foreach (var (p, size) in new[] { (new Vector3(0, .30f, 0), new Vector3(.66f, .06f, 1.06f)), (new Vector3(-.33f, .58f, 0), new Vector3(.05f, .56f, 1.06f)), (new Vector3(.33f, .58f, 0), new Vector3(.05f, .56f, 1.06f)), (new Vector3(0, .58f, -.53f), new Vector3(.70f, .56f, .05f)), (new Vector3(0, .52f, .53f), new Vector3(.70f, .44f, .05f)) }) QuestReplaceKit.Block(truck, PrimitiveType.Cube, p, size, Quaternion.identity, iron);
            for (int i = 0; i < 9; i++) { var lump = Thing("Lump" + i % 3, truck); lump.localPosition = new Vector3(.24f * Mathf.Sin(i * 2.4f), .40f + .03f * (i % 3), .42f * Mathf.Cos(i * 1.7f)); lump.localScale = Vector3.one * (.12f + .015f * (i % 4)); lump.localRotation = Quaternion.Euler(i * 71, i * 133, i * 47); }
            line.gameObject.SetActive(false);
        }
        void Wheels(Transform under, List<Transform> into)
        {
            if (!wheel) return; for (int i = into.Count - 1; i >= 0; i--) if (!into[i]) into.RemoveAt(i); if (under.childCount > 0) { foreach (Transform had in under) if (!into.Contains(had)) into.Add(had); return; }
            for (int i = 0; i < 4; i++) { var one = Instantiate(wheel.gameObject, under, false).transform; one.localPosition = new Vector3(i % 2 == 0 ? -.32f : .32f, .22f, i < 2 ? -.30f : .30f); one.gameObject.SetActive(true); into.Add(one); }
        }
        void Line(JObject w, double now, float hz, float t, float dt)
        {
            // What lies on him in the truck below, as long as it stands and rolls there.
            float fallen = t - pulled; bool full = load && fallen > .75f && fallen < 6; if (load && load.gameObject.activeSelf != full) load.gameObject.SetActive(full);
            if (wheel && parts.TryGetValue("Cart", out var below) && turning.Count > 0) { float at = below.localPosition.x; foreach (var one in turning) if (one && one.parent && one.parent.parent == below) one.localRotation = Quaternion.Euler(0, 0, -at / .135f * Mathf.Rad2Deg); }
            var r = w["rides"]?[CabaretNetwork.Actor.ToString()] as JArray; float ridden = r != null ? (float)((now - (ulong)r[0]) / hz) : -1; int nth = r != null ? (int)r[1] : 0; bool shown = ridden >= PrisonRules.Under.Dark - .5f;
            if (line.gameObject.activeSelf != shown) { line.gameObject.SetActive(shown); heardFar = -1; bumps = 0; }
            if (!shown) { if (rideVoice && rideVoice.isPlaying) rideVoice.Stop(); return; }
            var run = State["escape"]["run"] as JObject; float rush = run != null ? (float)((now - (ulong)run["from"]) / hz) : 0, far = Mathf.Max(0, PrisonRules.Under.Far(ridden, nth)) + 4.6f * rush * rush, pace = PrisonRules.Under.Speed(ridden, nth) + 9.2f * rush, end = PrisonRules.Under.Long + 2.6f;
            foreach (var one in turning) if (one && one.IsChildOf(truck)) one.localRotation = Quaternion.Euler(0, 0, -far / .135f * Mathf.Rad2Deg);
            if (flaps && flaps.gameObject.activeSelf != far < end - 1.1f) flaps.gameObject.SetActive(far < end - 1.1f);
            truck.localPosition = Track(far) + Vector3.up * (.008f * pace * .2f * Mathf.Sin(t * 57)); truck.localRotation = Heading(far) * Quaternion.Euler(Mathf.Sin(t * 41) * .06f * pace, 0, Mathf.Sin(t * 33) * .08f * pace);
            int near = 0; for (int i = 0; i < lanterns.Count; i++) if (Mathf.Abs(1.5f + 6 * i - far - 1) < Mathf.Abs(1.5f + 6 * near - far - 1)) near = i;
            for (int i = 0; i < 2; i++) { int n = Mathf.Clamp(near + i, 0, lanterns.Count - 1); passing[i].transform.localPosition = lanterns[n].localPosition + Vector3.down * .1f; passing[i].intensity = 1.25f + .12f * Mathf.Sin(t * 17 + n); }
            if (!rideVoice) { rideVoice = Voice("Wheels under the hill", line, 30, 0); rideVoice.loop = true; rideVoice.spatialBlend = 0; rideVoice.clip = Have("prison-ride-dark") ? Recording("prison-ride-dark") : Have("prison-roll") ? Recording("prison-roll") : null; }
            rideVoice.volume = Mathf.MoveTowards(rideVoice.volume, Mathf.Clamp01(pace / 6), dt * 5); rideVoice.pitch = .6f + pace * .085f; if (rideVoice.clip && !rideVoice.isPlaying && pace > .1f) rideVoice.Play();
            // A knock at every joint, a beam that goes by a hand over one's head, sparks in the bends.
            if (heardFar < 0) heardFar = far; int joints = (int)(far / 1.5f) - (int)(heardFar / 1.5f), beams = (int)((far + 4) / 6) - (int)((heardFar + 4) / 6); heardFar = far;
            if (joints > 0 && pace > 1) { Play("stop", Track(far), .10f + .02f * pace, 1.7f); Kick(.12f * pace); }
            if (beams > 0 && pace > 2) { Play("toss", Track(far) + Vector3.up * 1.8f, .5f, .6f); Kick(.25f * pace); }
            float bend = Mathf.Abs(Track(far + 1).z + Track(far - 1).z - 2 * Track(far).z); if (bend > .05f && pace > 4 && UnityEngine.Random.value < dt * 60 * bend * 4) Spark(Track(far) + Heading(far) * new Vector3(Track(far + 1).z > Track(far).z ? -.34f : .34f, .12f, .4f), Heading(far) * new Vector3(0, .5f, -1), 4, 3, new Color(1, .72f, .3f), .014f);
            // Against whoever stands there already; and whoever comes next against us.
            float whole = PrisonRules.Under.Lasts(nth); if (ridden >= whole && bumps == 0) { bumps = 1; Bumped(1); }
            int after = 0; if (w["rides"] is JObject all) foreach (var other in all) if ((int)other.Value[1] > nth && (now - (ulong)other.Value[0]) / hz >= PrisonRules.Under.Lasts((int)other.Value[1])) after++;
            if (ridden >= whole && after + 1 > bumps) { bumps = after + 1; Bumped(.7f); }
            ulong gather = (ulong?)State["escape"]["gather"] ?? 0; float left = gather == 0 || run != null ? 99 : (float)((gather - now) / hz), shakes = ridden >= whole && left < 5 ? 1 - left / 5 : 0;
            float open = Mathf.Clamp01((far - end + 1.6f) / 1.1f), chatter = (1.2f + 4 * shakes) * Mathf.Abs(Mathf.Sin(t * (3 + 22 * shakes))) * (run != null ? 0 : 1); var home = Heading(end);
            doorL.localRotation = home * Quaternion.Euler(0, -(105 * open + chatter * .5f), 0); doorR.localRotation = home * Quaternion.Euler(0, 105 * open + chatter * .5f, 0);
            if (shakes > 0 && t > trembled) { trembled = t + Mathf.Lerp(.5f, .08f, shakes); Play("thud", Track(end) + Vector3.up, .1f + .4f * shakes, 1.7f); Kick(.2f + .8f * shakes); }
        }
        void Bumped(float hard) { Play(takes.ContainsKey("bump") ? "bump" : "stop", Track(PrisonRules.Under.Long), hard, .8f); Kick(4.5f * hard, .16f); }
    }
}
