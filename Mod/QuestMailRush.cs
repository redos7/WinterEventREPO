using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using K = StarlightCabaret.QuestReplaceKit;

namespace StarlightCabaret
{
    // «Почтовая суматоха» as a client draws it (2.25; the rules are the server's, Server/src/quest_mailrush.rs).
    // The address tags are lettered on the parcels only where they can be read: under the belt's lamp, from close by
    // (or on the desk's scale for the one at the desk). The pigeonholes carry their district numbers big, in the
    // district's colour. The station clock faces the gallery; the night's orders are lettered on the notice behind the
    // desk for whoever stands at it. Every step is heard: a parcel down the chute, out with the mail (a ding and a
    // green light at its pigeonhole), in the wrong place (a buzzer, a red light, back down the chute), broken glass,
    // the stamp, the orders pinned up. The end: the wagon's door slides shut with a slam and the wagon rolls off.
    internal sealed class QuestMailRush
    {
        internal static readonly string[] District = { "1", "2", "3", "4" };
        internal static readonly string[] Street = { L.T("Липовая"), L.T("Соборная"), L.T("Мельничная"), L.T("Вокзальная") };
        internal static readonly Color[] Colour = { new Color(.86f, .2f, .16f), new Color(.24f, .45f, .92f), new Color(.2f, .66f, .32f), new Color(.95f, .76f, .2f) };
        static readonly string[] KindName = { L.T("письма"), L.T("посылка"), L.T("хрупкое"), L.T("шар"), L.T("мешок") };
        readonly Transform root;
        readonly JObject puzzle;
        readonly List<UnityEngine.Object> owned;
        readonly TMP_FontAsset font;
        readonly Bounds lamp, pad, gallery;
        readonly Bounds[] boxes;
        readonly Bounds wagon;
        readonly TextMeshPro[] boxLabels = new TextMeshPro[4];
        readonly TextMeshPro notice, dial, padText, deskClock, wagonSign;
        readonly Dictionary<int, TextMeshPro> tags = new Dictionary<int, TextMeshPro>();
        readonly Transform clockHour, clockMinute;
        readonly AudioSource atBelt, atGallery, atDesk, atWagon;
        readonly Light flash;
        float flashAt = -9; Color flashColour;
        readonly Transform door;
        Vector3 doorOpen, doorShut;
        int lastSerial = -1; string runKey; float endAt = -1; int lastMinute = -1;
        readonly Vector3 noticeAt, noticeNormal;

        static Bounds Zone(JToken z) { var lo = V(z["min"]); var hi = V(z["max"]); var b = new Bounds(); b.SetMinMax(lo, hi); return b; }
        static Vector3 V(JToken a) => new Vector3((float)a[0], (float)a[1], (float)a[2]);
        static Vector3 Normal(JToken p) { float yaw = (float)p[3] * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)); }

        internal QuestMailRush(Transform holder, JObject room, List<UnityEngine.Object> owned, TMP_FontAsset font)
        {
            this.owned = owned; this.font = font; puzzle = (JObject)room["puzzle"];
            root = new GameObject("Quest mail rush").transform; root.SetParent(holder, false); owned.Add(root.gameObject);
            lamp = Zone(puzzle["lamp"]); pad = Zone(puzzle["pad"]); gallery = Zone(puzzle["gallery"]); wagon = Zone(puzzle["wagon"]);
            boxes = ((JArray)puzzle["boxes"]).Select(Zone).ToArray();
            // The pigeonholes' numbers face the hall (west), high on the back board where a thrower looks.
            for (int i = 0; i < boxes.Length && i < 4; i++)
            {
                var b = boxes[i];
                boxLabels[i] = K.Text(root, "Mail pigeonhole", new Vector3(b.center.x + .38f, b.max.y + .12f, b.center.z), Quaternion.LookRotation(Vector3.right), new Vector2(1.1f, .5f), 4.5f, Colour[i], font, owned);
            }
            // The orders behind the desk.
            noticeAt = V(puzzle["notice"]); noticeNormal = Normal(puzzle["notice"]);
            notice = K.Text(root, "Mail orders", noticeAt + noticeNormal * .04f, Quaternion.LookRotation(-noticeNormal), new Vector2(1.9f, 1.1f), 1.5f, new Color(.16f, .12f, .08f), font, owned);
            var paper = K.Block(root, PrimitiveType.Quad, Vector3.zero, new Vector3(2.1f, 1.25f, 1), Quaternion.identity, K.Lit(new Color(.92f, .87f, .74f), 0, .1f, Color.black, owned), "Mail orders paper");
            paper.transform.position = noticeAt + noticeNormal * .03f; paper.transform.rotation = Quaternion.LookRotation(-noticeNormal);
            // The desk: the stamp's hour over its two buttons, the scale's slip, and (easy) a clock of its own.
            var buttons = ((JArray)puzzle["buttons"]).Select(V).ToArray();
            var deskFacing = Quaternion.LookRotation(-noticeNormal);
            dial = K.Text(root, "Mail stamp hour", (buttons[0] + buttons[1]) / 2 + Vector3.up * .32f, deskFacing, new Vector2(.9f, .3f), 1.2f, new Color(1f, .86f, .5f), font, owned);
            K.Text(root, "Mail stamp keys", (buttons[0] + buttons[1]) / 2 + Vector3.up * .1f, deskFacing, new Vector2(.9f, .16f), .6f, new Color(.9f, .85f, .7f), font, owned).text = L.T("◀ час        час ▶");
            K.Text(root, "Mail stamp key", buttons[2] + Vector3.up * .14f, deskFacing, new Vector2(.6f, .16f), .6f, new Color(.95f, .5f, .9f), font, owned).text = L.T("ШТАМП");
            padText = K.Text(root, "Mail scale slip", pad.center + Vector3.up * .55f, deskFacing, new Vector2(1.0f, .45f), .9f, new Color(1f, .9f, .7f), font, owned);
            deskClock = K.Text(root, "Mail desk clock", noticeAt + Vector3.up * .82f + noticeNormal * .05f, Quaternion.LookRotation(-noticeNormal), new Vector2(1.2f, .25f), 1f, new Color(1f, .85f, .5f), font, owned);
            wagonSign = K.Text(root, "Mail wagon sign", new Vector3(wagon.center.x, wagon.max.y + .45f, wagon.min.z - .51f), Quaternion.LookRotation(Vector3.forward), new Vector2(3.6f, .5f), 3f, new Color(1f, .88f, .55f), font, owned);
            wagonSign.text = L.T("ПОЧТОВЫЙ ВАГОН · транзит и мешки");
            // The hall's big sign over the belt, readable from the door of every part of the hall.
            var sign = K.Text(root, "Mail hall sign", new Vector3(lamp.center.x, 4.7f, lamp.center.z + 6.9f), Quaternion.LookRotation(Vector3.forward), new Vector2(7.5f, 1.6f), 6f, new Color(1f, .86f, .5f), font, owned);
            sign.text = L.T("<b>НОЧНАЯ ПОЧТА</b>\n<size=55%>экспресс не ждёт · бирки читают под лампой у ленты · ячейки районов — на галерее · хрупкое не бросать</size>");
            var deskSign = K.Text(root, "Mail desk sign", noticeAt + Vector3.up * 1.0f + noticeNormal * .05f, Quaternion.LookRotation(-noticeNormal), new Vector2(2.4f, .35f), 1.6f, new Color(1f, .86f, .5f), font, owned);
            deskSign.text = L.T("ЗАКАЗНОЕ — ШТАМП · час по вокзальным часам");
            // The station clock, facing the gallery.
            var c = V(puzzle["clock"]); var n = Normal(puzzle["clock"]);
            var clock = new GameObject("Mail station clock").transform; clock.SetParent(root, false); clock.position = c; clock.rotation = Quaternion.LookRotation(n);
            var iron = K.Lit(new Color(.12f, .12f, .13f), .25f, .4f, Color.black, owned);
            var face = K.Lit(new Color(.96f, .93f, .84f), 0, .3f, new Color(.25f, .22f, .16f), owned);
            K.Block(clock, PrimitiveType.Cylinder, new Vector3(0, 0, -.02f), new Vector3(1.5f, .05f, 1.5f), Quaternion.Euler(90, 0, 0), iron, "Clock rim");
            K.Block(clock, PrimitiveType.Cylinder, new Vector3(0, 0, .015f), new Vector3(1.34f, .02f, 1.34f), Quaternion.Euler(90, 0, 0), face, "Clock face");
            K.Block(clock, PrimitiveType.Cube, new Vector3(0, 1.05f, -.02f), new Vector3(.06f, 1.4f, .06f), Quaternion.identity, iron, "Clock rod");
            for (int h = 0; h < 12; h++)
            {
                float a = h * 30 * Mathf.Deg2Rad; var at = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0) * .56f;
                K.Block(clock, PrimitiveType.Cube, at + Vector3.forward * .03f, new Vector3(h % 3 == 0 ? .07f : .035f, h % 3 == 0 ? .16f : .1f, .01f), Quaternion.Euler(0, 0, -h * 30), iron, "Clock tick");
            }
            clockHour = new GameObject("Clock hour").transform; clockHour.SetParent(clock, false); clockHour.localPosition = Vector3.forward * .04f;
            K.Block(clockHour, PrimitiveType.Cube, new Vector3(0, .17f, 0), new Vector3(.07f, .38f, .012f), Quaternion.identity, iron, "Hour hand");
            clockMinute = new GameObject("Clock minute").transform; clockMinute.SetParent(clock, false); clockMinute.localPosition = Vector3.forward * .05f;
            K.Block(clockMinute, PrimitiveType.Cube, new Vector3(0, .25f, 0), new Vector3(.04f, .54f, .012f), Quaternion.identity, iron, "Minute hand");
            // Voices and the flash.
            atBelt = K.Voice(root, lamp.center, 22, owned); atGallery = K.Voice(root, gallery.center, 26, owned); atDesk = K.Voice(root, pad.center, 20, owned); atWagon = K.Voice(root, wagon.center, 30, owned);
            var f = new GameObject("Mail flash"); f.transform.SetParent(root, false); flash = f.AddComponent<Light>(); flash.type = LightType.Point; flash.range = 3.5f; flash.intensity = 0; flash.shadows = LightShadows.None; owned.Add(f);
            // The wagon's sliding door: drawn here (it moves), aside of the opening until the end.
            var green = K.Lit(new Color(.16f, .26f, .2f), .25f, .35f, Color.black, owned);
            door = K.Block(root, PrimitiveType.Cube, Vector3.zero, new Vector3(wagon.size.x + .3f, wagon.size.y + .2f, .08f), Quaternion.identity, green, "Mail wagon door").transform;
            doorShut = new Vector3(wagon.center.x, wagon.center.y, wagon.min.z + .02f); doorOpen = doorShut + Vector3.right * (wagon.size.x + .4f);
            door.position = doorOpen;
        }

        static bool Inside(Bounds b, Vector3 p) => p.x >= b.min.x && p.x <= b.max.x && p.y >= b.min.y && p.y <= b.max.y && p.z >= b.min.z && p.z <= b.max.z;

        /// The board's and the mission line's words.
        internal static string Status(JObject state)
        {
            int done = (int?)state["delivered"] ?? 0, total = (int?)state["total"] ?? 0;
            bool orders = (state["orders"] as JArray)?.Count > 0;
            return L.T("Отправлено <b>") + done + L.T(" из ") + total + "</b>" + (orders ? L.T("\nНовое распоряжение — у стола") : "") + ((bool?)state["fast"] == true ? L.T("\nЧасы спешат") : "");
        }
        static string Orders(JArray orders, bool shown)
        {
            if (!shown || orders == null || orders.Count == 0) return L.T("<b>РАСПОРЯЖЕНИЯ</b>\n<size=70%>на эту ночь пока нет</size>");
            var lines = new List<string>();
            foreach (var o in orders)
            {
                if (o["wagon"] != null) lines.Add(L.T("Район <b>") + District[(int)o["wagon"]] + L.T("</b> сегодня — в вагон"));
                if (o["from"] != null) lines.Add(L.T("Ячейка района <b>") + District[(int)o["from"]] + L.T("</b> закрыта: его почта — в ячейку <b>") + District[(int)o["into"]] + "</b>");
            }
            return L.T("<b>РАСПОРЯЖЕНИЕ НА ЭТУ НОЧЬ</b>\n<size=80%>") + string.Join("\n", lines) + "</size>";
        }
        static string Tag(JObject p)
        {
            int to = (int)p["to"]; bool smudged = (bool)p["smudge"] && !(bool)p["weighed"];
            string head = smudged ? L.T("<color=#6b5a44>адрес размыт · на весы</color>") : to >= 4 ? L.T("<b>ТРАНЗИТ</b> · в вагон") : "<b><color=#" + ColorUtility.ToHtmlStringRGB(Colour[to]) + L.T(">РАЙОН ") + District[to] + "</color></b> · " + Street[to];
            if ((int)p["kind"] == 4) head = L.T("<b>МЕШОК</b> · в вагон · вдвоём");
            string extra = (int)p["kind"] == 2 ? L.T("\n<color=#b02020>ХРУПКОЕ — не бросать</color>") : "";
            if ((bool)p["reg"]) extra += (bool)p["stamp"] ? L.T("\n<color=#7a2a8a>заказное ✓ штамп</color>") : L.T("\n<color=#7a2a8a>ЗАКАЗНОЕ — на штамп</color>");
            return head + extra;
        }

        internal void Idle()
        {
            foreach (var t in tags.Values) if (t) t.gameObject.SetActive(false);
            for (int i = 0; i < 4; i++) K.Set(boxLabels[i], boxLabels[i] ? District[i] : "", Colour[i]);
            K.Set(notice, Orders(null, false)); K.Set(dial, ""); K.Set(padText, ""); K.Set(deskClock, "");
            flash.intensity = 0; runKey = null; lastSerial = -1; endAt = -1;
            if (door) door.position = doorOpen;
        }

        internal void Present(JObject run, bool staff, bool inside, Vector3 body)
        {
            var state = (JObject)run["state"];
            string key = (string)run["team"] + ":" + (string)run["started"];
            bool fresh = key != runKey; if (fresh) { runKey = key; lastSerial = -1; endAt = -1; if (door) door.position = doorOpen; }
            var eye = Camera.main ? Camera.main.transform.position : body + Vector3.up * 1.5f;
            bool open = (bool?)state["open"] == true;
            // The pigeonholes' numbers (hard changes them round with the orders).
            var labels = state["labels"] as JArray;
            for (int i = 0; i < 4; i++) { int d = labels != null && i < labels.Count ? (int)labels[i] : i; K.Set(boxLabels[i], "<b>" + District[d] + "</b>", Colour[d]); }
            // The orders: lettered for whoever stands at the desk (easy: also on the room's board, via Status).
            bool atNotice = staff || open || (inside && Vector3.Distance(eye, noticeAt) < 3.6f && Vector3.Dot(eye - noticeAt, noticeNormal) > .2f);
            var orders = state["orders"] as JArray;
            K.Set(notice, atNotice ? Orders(orders, orders != null && orders.Count > 0) : "");
            // The station clock.
            var time = state["clock"] as JArray; int hour = time != null ? (int)time[0] : 0, minute = time != null ? (int)time[1] : 0;
            clockHour.localRotation = Quaternion.Euler(0, 0, -(hour + minute / 60f) * 30f); clockMinute.localRotation = Quaternion.Euler(0, 0, -minute * 6f);
            if (minute != lastMinute) { if (lastMinute >= 0 && inside) K.Play(atGallery, K.Tick, .5f, clockHour.position); lastMinute = minute; }
            int dialHour = (int?)state["dial"] ?? 0;
            K.Set(dial, L.T("Штамп: <b>") + (dialHour == 0 ? 12 : dialHour) + L.T(" ч</b>"));
            K.Set(deskClock, open ? L.T("На часах ") + (hour == 0 ? 12 : hour) + ":" + minute.ToString("00") : "");
            // Tags on the parcels in the hall.
            var parcels = state["parcels"] as JArray ?? new JArray();
            int onPad = (int?)state["pad"] ?? -1;
            for (int i = 0; i < parcels.Count; i++)
            {
                var p = (JObject)parcels[i]; int prop = (int)p["prop"];
                var at = NativeProps.RootOf(prop);
                if (!tags.TryGetValue(prop, out var tag) || !tag)
                {
                    if (!at) continue;
                    tag = K.Text(root, "Mail tag", at.position, Quaternion.identity, new Vector2(1.1f, .42f), .55f, new Color(.12f, .09f, .06f), font, owned);
                    tag.fontSizeMin = .12f; tags[prop] = tag;
                    var card = K.Block(tag.transform, PrimitiveType.Quad, new Vector3(0, 0, .01f), new Vector3(1.15f, .46f, 1), Quaternion.identity, K.Lit(new Color(.93f, .88f, .72f), 0, .1f, new Color(.18f, .16f, .12f), owned), "Tag card");
                }
                if (!at || (int)p["st"] != 1) { tag.gameObject.SetActive(false); continue; }
                var pos = at.position;
                bool read = staff || (Inside(lamp, pos) && Vector3.Distance(eye, pos) < 3.4f) || (i == onPad && Vector3.Distance(eye, pos) < 2.8f);
                tag.gameObject.SetActive(read);
                if (!read) continue;
                K.Set(tag, Tag(p));
                tag.transform.position = pos + Vector3.up * .45f;
                tag.transform.rotation = Quaternion.LookRotation(pos - eye, Vector3.up);
            }
            // The desk's slip: what lies on the scale.
            if (onPad >= 0 && onPad < parcels.Count)
            {
                var p = (JObject)parcels[onPad];
                string w = (int)p["kind"] switch { 0 => "0,4", 1 => "0,9", 2 => "0,7", 3 => "0,6", _ => "5" };
                K.Set(padText, L.T("Весы: ") + w + L.T(" кг · ") + KindName[Mathf.Clamp((int)p["kind"], 0, 4)] + ((bool)p["smudge"] ? L.T("\nпо весу — <b>район ") + District[Mathf.Clamp((int)p["to"], 0, 3)] + "</b>" : "") + ((bool)p["reg"] ? ((bool)p["stamp"] ? L.T("\nштамп стоит") : L.T("\nзаказное: ставьте штамп")) : ""));
            }
            else K.Set(padText, L.T("<size=70%>весы · штамп</size>"));
            // What happened since last time: heard and lit.
            var events = state["events"] as JArray;
            if (events != null)
            {
                int newest = events.Count > 0 ? (int)events[events.Count - 1][0] : lastSerial;
                if (!fresh && lastSerial >= 0)
                    foreach (var e in events)
                    {
                        int serial = (int)e[0]; if (serial <= lastSerial) continue;
                        int what = (int)e[1], which = (int)e[2];
                        var p = which < parcels.Count ? (JObject)parcels[which] : null;
                        Event(what, p, inside || staff);
                    }
                lastSerial = newest;
            }
            if (flash) { float t = Time.time - flashAt; flash.intensity = t < .5f ? 3.5f * (1 - t / .5f) : 0; flash.color = flashColour; }
            // The end: the door slides shut, a slam, and the wagon rolls away.
            var fin = run["finale"] as JObject;
            if (fin != null && (string)fin["outcome"] == "solved")
            {
                if (endAt < 0) { endAt = Time.time; K.Play(atWagon, K.Slam, 1f); K.Play(atGallery, K.Ding, 1f); }
                float t = Time.time - endAt;
                if (door) door.position = Vector3.Lerp(doorOpen, doorShut, Mathf.SmoothStep(0, 1, t / .35f));
                if (t > .5f && t - Time.deltaTime <= .5f) K.Play(atWagon, K.Rumble, .9f);
                if (t > .6f && door) door.position = doorShut + Vector3.right * Mathf.Pow(Mathf.Max(0, t - .6f), 2) * 1.6f;
            }
        }

        void Event(int what, JObject p, bool near)
        {
            if (!near) return;
            Vector3 at = p != null && NativeProps.RootOf((int)p["prop"]) is Transform t && t ? t.position : lamp.center;
            switch (what)
            {
                case 1: K.Play(atBelt, K.Thud, .8f, lamp.center); break;
                case 2: K.Play(atGallery, K.Ding, .9f, at); Flash(at, new Color(.4f, 1f, .5f)); break;
                case 3: K.Play(atGallery, K.Buzz, .8f, at); Flash(at, new Color(1f, .25f, .2f)); break;
                case 4: K.Play(atGallery, K.Glass, 1f, at); Flash(at, new Color(1f, .3f, .2f)); break;
                case 5: K.Play(atDesk, K.Stamp, 1f, pad.center); break;
                case 6: K.Play(atDesk, K.Buzz, .8f, pad.center); break;
                case 7: K.Play(atDesk, K.Paper, 1f, noticeAt); K.Play(atGallery, K.Ding, .5f, noticeAt); break;
                case 8: K.Play(atBelt, K.Thud, .6f, at); break;
                case 9: K.Play(atDesk, K.Tick, .8f, pad.center); break;
            }
        }
        void Flash(Vector3 at, Color colour) { flash.transform.position = at + Vector3.up * .6f; flashAt = Time.time; flashColour = colour; }
    }
}
