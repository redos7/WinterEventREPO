using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // The Mouse King in the game: his skin with two paints out of king.bin, moved by PrisonKingMotion.cs.
    // What he does comes from the world as jail["king"]: [act, from, until, place he comes from, place he goes to, whom he means, line].
    internal sealed class PrisonKing
    {
        internal sealed class Read
        {
            internal byte[] Paint, Small;
            internal WorkerTexture.Prepared PaintReady, SmallReady;
            internal KingMoves Moves;
            internal Vector3[] Points, Normals;
            internal Vector2[] Uv;
            internal BoneWeight[] Weights;
            internal ushort[] Own, New;
            internal readonly List<(string name, ushort[] which, Vector3[] by)> Shapes = new List<(string, ushort[], Vector3[])>();
        }
        static Stream Resource(string name) => typeof(PrisonKing).Assembly.GetManifestResourceStream(name) ?? throw new InvalidDataException("Missing " + name);

        /// No Unity objects: for a worker.
        internal static Read Parse()
        {
            using var file = Resource("Prison.king"); using var r = new BinaryReader(file);
            if (r.ReadUInt32() != 0x31474E4B) throw new InvalidDataException("Invalid KNG1 file");
            int paint = r.ReadInt32(), small = r.ReadInt32(), points = r.ReadInt32(), own = r.ReadInt32(), made = r.ReadInt32(), joints = r.ReadInt32(), shapes = r.ReadInt32();
            var d = new Read { Paint = r.ReadBytes(paint), Small = r.ReadBytes(small), Moves = KingMoves.Joints(r, joints), Points = new Vector3[points], Normals = new Vector3[points], Uv = new Vector2[points], Weights = new BoneWeight[points], Own = new ushort[own], New = new ushort[made] };
            for (int i = 0; i < points; i++)
            {
                d.Points[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                d.Normals[i] = new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()).normalized; r.ReadSByte();
                d.Uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                d.Weights[i] = new BoneWeight
                {
                    boneIndex0 = r.ReadByte(), boneIndex1 = r.ReadByte(), boneIndex2 = r.ReadByte(), boneIndex3 = r.ReadByte(),
                    weight0 = r.ReadByte() / 255f, weight1 = r.ReadByte() / 255f, weight2 = r.ReadByte() / 255f, weight3 = r.ReadByte() / 255f
                };
            }
            for (int i = 0; i < own; i++) d.Own[i] = r.ReadUInt16();
            for (int i = 0; i < made; i++) d.New[i] = r.ReadUInt16();
            for (int n = 0; n < shapes; n++)
            {
                string name = KingMoves.Name(r); var which = new ushort[r.ReadInt32()]; var by = new Vector3[which.Length];
                for (int i = 0; i < which.Length; i++) which[i] = r.ReadUInt16();
                for (int i = 0; i < by.Length; i++) by[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                if (which.Length > 0) d.Shapes.Add((name, which, by));
            }
            using (var moves = Resource("Prison.kingmoves")) d.Moves.Read(moves);
            d.PaintReady = WorkerTexture.Prepare(d.Paint, (w, h) => true, true); d.SmallReady = WorkerTexture.Prepare(d.Small, (w, h) => false, true);
            return d;
        }

        internal readonly Transform Root;
        internal readonly KingMotion Motion;
        readonly Transform[] joints;
        readonly SkinnedMeshRenderer skin;
        readonly int[] rest = { -1, -1 };

        internal PrisonKing(Read d, Transform parent, float glow, List<Object> owned)
        {
            Motion = new KingMotion(d.Moves); Root = new GameObject("Mouse King alive").transform; Root.SetParent(parent, false);
            joints = new Transform[d.Moves.Names.Length]; var binds = new Matrix4x4[joints.Length];
            for (int i = 0; i < joints.Length; i++)
            {
                int up = d.Moves.Up[i]; joints[i] = new GameObject(d.Moves.Names[i]).transform; joints[i].SetParent(up < 0 ? Root : joints[up], false);
                joints[i].localPosition = d.Moves.At[i] - (up < 0 ? Vector3.zero : d.Moves.At[up]); binds[i] = Matrix4x4.Translate(-d.Moves.At[i]);
            }
            var mesh = new Mesh { name = "Mouse King alive", vertices = d.Points, normals = d.Normals, uv = d.Uv, boneWeights = d.Weights, bindposes = binds, subMeshCount = 2 };
            mesh.SetTriangles(d.Own, 0); mesh.SetTriangles(d.New, 1); mesh.RecalculateBounds(); owned.Add(mesh);
            foreach (var (name, which, by) in d.Shapes)
            {
                var move = new Vector3[d.Points.Length]; for (int i = 0; i < which.Length; i++) move[which[i]] = by[i];
                mesh.AddBlendShapeFrame(name, 100, move, null, null); rest[name.EndsWith("L", StringComparison.Ordinal) ? 0 : 1] = mesh.blendShapeCount - 1;
            }
            Material Paint(string name, byte[] jpeg, WorkerTexture.Prepared ready)
            {
                var picture = new Texture2D(2, 2, TextureFormat.RGB24, true) { name = name, filterMode = FilterMode.Trilinear, anisoLevel = 4 }; owned.Add(picture);
                if (ready != null) WorkerTexture.Fill(picture, ready); else HallPictures.Load(picture, jpeg, true);
                var m = QuestReplaceKit.Lit(Color.white, 0, .34f, Color.white * glow, owned); m.mainTexture = picture; if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", picture); return m;
            }
            skin = new GameObject("Skin").AddComponent<SkinnedMeshRenderer>(); skin.transform.SetParent(Root, false);
            skin.sharedMesh = mesh; skin.sharedMaterials = new[] { Paint("Mouse King paint", d.Paint, d.PaintReady), Paint("Mouse King small paint", d.Small, d.SmallReady) }; skin.bones = joints; skin.rootBone = Root; skin.quality = SkinQuality.Bone4;
            var bounds = mesh.bounds; bounds.Expand(bounds.size.y * .9f); skin.localBounds = bounds; skin.shadowCastingMode = ShadowCastingMode.On; skin.receiveShadows = true;
            skin.lightProbeUsage = LightProbeUsage.Off; skin.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        internal Transform this[string joint] => joints[Motion.M[joint]];
        internal bool Shown { get => Root.gameObject.activeSelf; set { if (Root.gameObject.activeSelf != value) Root.gameObject.SetActive(value); } }

        internal void Tick(KingAct act, double seconds, float dt, Vector3? toward)
        {
            Motion.Tick(act, seconds, dt, toward); Root.localPosition = Motion.Root; Root.localRotation = Turns.Yaw(Motion.Yaw);
            var m = Motion.M;
            for (int i = 0; i < joints.Length; i++) { int up = m.Up[i]; joints[i].localRotation = Motion.Turn[i]; joints[i].localPosition = m.At[i] - (up < 0 ? Vector3.zero : m.At[up]) + Motion.Place[i]; if (i >= joints.Length - m.Things) joints[i].localScale = Motion.Shows[i] ? Vector3.one : Vector3.zero; }
            for (int s = 0; s < 2; s++) if (rest[s] >= 0) skin.SetBlendShapeWeight(rest[s], 100 * Mathf.Clamp01(1 - Motion.Strayed[s] / 9));
        }
        /// As the skin was made: for the comparison with the figure he was before.
        internal void Still() { for (int i = 0; i < joints.Length; i++) { int up = Motion.M.Up[i]; joints[i].localRotation = Quaternion.identity; joints[i].localPosition = Motion.M.At[i] - (up < 0 ? Vector3.zero : Motion.M.At[up]); } for (int s = 0; s < 2; s++) if (rest[s] >= 0) skin.SetBlendShapeWeight(rest[s], 100); }
    }

    internal sealed partial class Prison
    {
        /// Places in his cell (x, z, heading), as Server/src/prison_king.rs has them: on the bench, before it, at the bars, there with
        /// his back turned, at the wall he draws on, where he angles from, halfway, along the grate, before the gap between two straight bars.
        static readonly Vector3[] KingPlaces = { new Vector3(6.41f, .95f, -90), new Vector3(6.47f, .95f, -90), new Vector3(5.46f, .10f, -90), new Vector3(5.46f, .10f, 90), new Vector3(7.51f, -.15f, 90), new Vector3(5.50f, -.85f, -140), new Vector3(6.25f, .05f, -90), new Vector3(5.52f, 1.05f, -90), new Vector3(5.46f, .964f, -90) };
        /// The twelve lines there were before him, then crowns, the lump, secrets: by the numbers `mouse` tells them with.
        static int KingLineOf(int old) => old < 0 ? 0 : old < 12 ? new[] { 1, 2, 8, 38, 9, 10, 58, 11, 12, 39, 59, 62 }[old] : 189 + old;
        static readonly float[] LampPulls = { 0, .18f, .20f, .42f, .44f, .66f, .68f, .86f, .88f, 1 };
        PrisonKing king; KingThroat kingThroat; KingVoice kingVoice;
        KingAct kingAct; string kingKey; float kingYaw = -90; bool kingSat;
        int kingLine; double kingSaidAt; float kingWhole; string kingWords; bool kingWaits;
        /// A stand can play the world's part (same shape as jail["king"]); null in every real game.
        internal static JArray Rehearsal;

        void BuildKing(PrisonKing.Read read, KingVoice voice)
        {
            king = new PrisonKing(read, room, .32f, owned) { Shown = false }; kingVoice = voice; if (voice != null) kingThroat = new KingThroat(king["jaw"], voice, owned);
            king.Motion.Heard = (what, loud) =>
            {
                var at = king.Root.localPosition + Vector3.up * .1f; var high = at + Vector3.up * .32f;
                switch (what)
                {
                    case "step": Play("scoop", at, .10f * loud, UnityEngine.Random.Range(1.55f, 1.85f)); break;
                    case "stomp": Play("load", at, .16f * loud, 1.5f); break;
                    case "thud": Play("load", at, .22f * loud, 1.25f); break;
                    case "snowstep": Play("scoop", at, .22f * loud, 1.3f); break;
                    case "nibble": Play("bite", high, .20f * loud, 1.5f); break;
                    case "chalk": Play("chalk", high + king.Root.localRotation * Vector3.forward * .2f, .30f * loud, 1.25f); break;
                    case "crown": Play("drip", high + Vector3.up * .2f, .5f * loud, 1.9f); break;
                    case "tap": Play("load", at, .10f * loud, 2.2f); break;
                    case "clack": Play("clack", high, .22f * loud, 1.5f); break;
                    case "clap": case "paw": case "pat": Play("clap", high, .42f * loud, what == "paw" ? .8f : 1.05f); break;
                    case "bars": Play("bars", high + king.Root.localRotation * Vector3.forward * .2f, .16f * loud, 1.35f); break;
                    case "pop": Play("clap", high, .5f * loud, .55f); break;
                    case "whoosh": Play("toss", high, .30f * loud, 1.3f); break;
                    case "snore": case "chuckle": case "hmph": case "yawn": case "sneeze": if (kingThroat != null && !kingThroat.Speaks) kingThroat.Say(what, 0, 0); break;
                    default: Play("cloth", high, .22f * loud, 1.3f); break;
                }
            };
        }

        /// What he does, out of what the world tells: his duties (`mouse`) first, then his own life (`king`). True: he lives by it;
        /// false: he is the one he was before.
        bool Kinging(string duty, int arg, ulong dutyFrom, ulong dutyUntil, double now, float hz, float dt, Vector3? dutyAt, float into)
        {
            // (the world names it among what it knows only when all of his movements are there)
            var told = Rehearsal ?? (NativeCabaretClient.Implements("king") ? jail["king"] as JArray : null);
            bool lives = king != null && told != null && told.Count >= 7; if (king != null) king.Shown = lives; mouse.Figure.Root.gameObject.SetActive(!lives);
            if (!lives) { kingKey = null; kingDips = 0; if (wordsAsMade != null) { words.transform.localScale = wordsAsMade.Value; wordsAsMade = null; } return false; }
            string act = (string)told[0]; int came = Place(told[3]), at = Place(told[4]), whom = (int)told[5], line = (int)told[6], title = told.Count > 7 ? (int)told[7] : 0; double from = (double)told[1] / hz, until = (double)told[2] / hz, t = now / hz;
            bool sits = at == 0 && act != "walk" && act != "sit", moves = act == "walk" || act == "rise" || act == "sit" || act == "march", scene = act == "angle" || act == "innocent" || act == "giveback";
            // A duty waits until he stands or sits; hiding does not wait, but no walk is broken off for it.
            bool serves = duty != "sit" && now < dutyUntil && !moves && !scene && (duty != "talk" || line == 0); float floor = MouseAt.y; Vector3 On(int i) => new Vector3(KingPlaces[i].x, floor, KingPlaces[i].y);
            string key = serves ? "duty " + duty + arg + dutyFrom + at : told.ToString(Newtonsoft.Json.Formatting.None);
            if (key != kingKey)
            {
                kingKey = key; bool wasLine = kingLine != 0 && t < kingSaidAt + kingWhole; kingAct = serves ? Duty(duty, arg, dutyFrom / (double)hz, dutyUntil / (double)hz, On(at), KingPlaces[at].z, sits, dutyAt) : Living(act, came, at, from, until, title, told, On, sits);
                int says = serves ? duty == "talk" ? KingLineOf(arg) : 0 : line;
                if (says != 0) Speaks(says, (serves ? dutyFrom / (double)hz : from) + Before(act), serves ? 0 : whom, title, t);
                // a shout or a lump of coal breaks off his sentence; anything else he does while he finishes it
                else if (!serves && (act == "loud" || act == "dodge")) { kingLine = 0; kingThroat?.Stop(); } else if (!wasLine) kingLine = 0;
                kingYaw = kingAct.Walk?.YawB ?? kingAct.Yaw; kingSat = sits;
            }
            // A tie: he says so as the cups are taken up again. Every game reads it off the same dice, so all hear it at once.
            if (dice != null && dice[5] is JArray thrown && thrown.Count > 1) { double again = (double)dice[2] / hz + DiceLaid + DiceThrow; if (t >= again && t < again + 1.5 && tiedAt != again) { tiedAt = again; Speaks(22, again, 0, 0, t); } }
            if (kingAct.Clip == "knock" && kingAct.Beat != null) knocks = into;
            Vector3? toward = null; if (whom > 0) toward = Eyes(whom); if (toward == null && (act == "stand" || act == "seat")) toward = Heeds(whom < 0); if (toward == null && whom >= 0) { var eye = Camera.main; if (eye && (eye.transform.position - Middle - MouseAt).magnitude < 7) toward = eye.transform.position - Middle; }
            if (serves && duty == "tease") toward = guard.Figure.Root.localPosition + Vector3.up * 1.2f; else if (serves && dutyAt != null && duty != "talk") toward = dutyAt;
            Handing(act, title, told, t - from); VoiceTick(t, dt, act, at); KingListens(dt);
            king.Tick(kingAct, t, dt, toward); Lantern(told, t, from, act, now, hz); Drawing(act, t - from, dt);
            return true;
            int Place(JToken p) => Mathf.Clamp((int)p, 0, KingPlaces.Length - 1);
        }
        float knocks; double tiedAt;
        readonly Dictionary<int, Vector3> passed = new Dictionary<int, Vector3>(); int heeds; float heedsTill, heedsFrom, noticed, boredTill;
        /// Standing or sitting there he looks at whoever speaks near him; and if nobody has come to him, after whoever walks by, for
        /// a few seconds: then he has seen it.
        Vector3? Heeds(bool nobody)
        {
            float dt = Time.time - noticed;
            if (dt >= .2f)
            {
                noticed = Time.time; var voice = NativeCabaretVoice.Current; int talks = 0, walks = 0; float talker = 6, walker = 5.5f; var him = king.Root.localPosition;
                if (jail["inside"] is JObject inside)
                    foreach (var row in inside)
                    {
                        if (!int.TryParse(row.Key, out int a) || !(Eyes(a) is Vector3 e)) continue;
                        float far = (e - him).magnitude; bool moved = passed.TryGetValue(a, out var was) && dt < .6f && new Vector2(e.x - was.x, e.z - was.z).magnitude > .5f * dt; passed[a] = e;
                        if (voice && far < talker && voice.LevelOf(a) > DjDeck.HostSpeech) { talker = far; talks = a; }
                        if (moved && far < walker) { walker = far; walks = a; }
                    }
                if (talks != 0) { heeds = talks; heedsTill = Time.time + 1.5f; }
                else if (nobody && walks != 0 && Time.time >= boredTill)
                {
                    if (Time.time >= heedsTill) heedsFrom = Time.time;
                    if (Time.time - heedsFrom < 4) { heeds = walks; heedsTill = Time.time + .9f; } else boredTill = Time.time + 5;
                }
            }
            return heeds != 0 && Time.time < heedsTill ? Eyes(heeds) : null;
        }
        /// So long after an act begins its line is said: the knight is told to rise when the spoon has touched him, the crown shines when it is held up.
        static float Before(string act) => act switch { "knight" => 2.8f, "innocent" => 1.3f, "giveback" => .9f, "eat" => 3.2f, "nap" => .3f, "polish" => 6.9f, "draw" => 3.8f, "march" => .6f, "bye" => .5f, _ => 0 };

        /// Stands with his face there; more than a little to the side he first turns, with small steps.
        KingAct Stands(string clip, double from, Vector3 at, float yaw, float little = 24)
        {
            var a = new KingAct { Clip = clip, From = from, At = at, Yaw = yaw };
            if (!kingSat && Mathf.Abs(Turns.Off(kingYaw, yaw)) > little) a.Walk = new KingWalk(king.Motion.M.Clips["walk"], at, kingYaw, at, yaw); else if (Mathf.Abs(Turns.Off(kingYaw, yaw)) <= little && !kingSat) a.Yaw = kingYaw;
            return a;
        }
        KingAct Living(string act, int came, int at, double from, double until, int title, JArray told, Func<int, Vector3> On, bool sits)
        {
            var clips = king.Motion.M.Clips; Vector3 a = KingPlaces[came], b = KingPlaces[at];
            switch (act)
            {
                case "walk": case "march": return new KingAct { Clip = "stand", From = from, At = On(at), Yaw = b.z, Walk = new KingWalk(clips[act], On(came), kingAct == null || came == 0 ? a.z : kingYaw, On(at), b.z) };
                case "rise": return new KingAct { Clip = "rise", From = from, At = On(0), Yaw = b.z };
                case "stand": return Stands("stand", from, On(at), b.z);
                case "talk": { var x = Stands("say_teach", from, On(at), b.z); x.Sits = sits; return x; }
                case "bow": case "knight": case "angle": case "innocent": case "giveback": case "paw": case "trick": case "earmore": { var x = Stands(act, from, On(at), b.z); if (act == "innocent") x.Lasts = until - from; return x; }
                case "ear": case "conduct": case "loud": case "hark": case "peep": case "bye": case "days": case "wave": case "box": case "squeeze": case "ball": case "dodge": case "pose": { var x = Stands(act, from, On(at), b.z); if (clips[act].LoopB > clips[act].LoopA) x.Lasts = until - from; return x; }
                case "face": return Stands("face_" + Mathf.Clamp(title, 1, 6), from, On(at), b.z);
                case "dance": { var x = Stands(act, from, On(at), b.z); double beat = Math.Max(.3, title / 100.0); x.Beat = t => (float)((t - from) / (2 * beat) % 1); return x; }
                case "hands": { int theirs = Hand(told, 0), his = Hand(told, 2); return Stands(his == theirs ? "hands_tie" : (his + 1) % 3 == theirs ? "hands_won" : "hands_lost", from, On(at), b.z); }
            }
            string clip = clips.ContainsKey(act) ? act : at == 0 ? "seat" : "stand";
            return new KingAct { Clip = clip, From = from, At = On(at), Yaw = b.z, Lasts = until > from && !clips[clip].Loop && clip != "sit" ? until - from : 0 };
        }
        static int Hand(JArray told, int i) => told.Count > 10 && told[10] is JArray h && h.Count > i ? (int)h[i] : 0;
        KingAct Duty(string duty, int arg, double from, double until, Vector3 at, float yaw, bool sits, Vector3? toward)
        {
            // as before: his back is never quite turned to the room
            float to = toward is Vector3 w ? yaw + Mathf.Clamp(Turns.Off(yaw, Mathf.Atan2(w.x - at.x, w.z - at.z) * Mathf.Rad2Deg), -75, 75) : yaw; double lasts = until - from;
            KingAct Do(string clip, float turn, bool whole = true, float little = 24) { var a = sits ? new KingAct { Clip = clip, From = from, At = at, Yaw = yaw, Sits = true } : Stands(clip, from, at, turn, little); if (whole) a.Lasts = lasts; return a; }
            switch (duty)
            {
                case "tease": return Do("tease", Mathf.LerpAngle(yaw, to, .4f));
                case "sleep": return Do("doze", yaw);
                // The way of the day, and he alone tells which it is. Stone and shelf lie only 23 degrees apart from his bars, so his whole
                // body turns there and says it as well: down low for the stone, up on his toes for the shelf's latch, level for the cart.
                case "point": return arg < 8 ? Do("point", to, true, 8) : Do(arg == 8 ? "show_low" : arg == 9 ? "show_high" : "show_level", to, true, 3);
                case "clap": return Do("clap", Mathf.LerpAngle(yaw, to, .5f));
                case "hide": { var a = Do("hide", yaw); a.Walk = null; a.Yaw = sits ? yaw : kingYaw; return a; }
                case "talk": return Do("say_teach", yaw, false);
                case "knock":
                    if (arg == KnockDice) { var d = Do("dice", yaw, false); d.Walk = null; d.Skip = king.Motion.M.Clips["dice"].Throw - DiceShake * 30; return d; }
                    { var a = Do("knock", yaw, false); a.Walk = null; a.Yaw = sits ? yaw : kingYaw; a.Sharp = true; a.Beat = t => Knocked(knocks); return a; }
                default: return Do(sits ? "seat" : "stand", yaw, false);
            }
        }
        /// How far into a note (seconds; it lasts PrisonRules.NoteGap) -> how far into his blow: the mug is on the iron at 0 whatever the note's length.
        static float Knocked(float into) => into < 0 ? .55f : into < .12f ? into / .12f * .22f : Mathf.Lerp(.22f, 1, Mathf.Clamp01((into - .12f) / (PrisonRules.NoteGap - .12f)));

        // ---- what he says
        void Speaks(int line, double at, int whom, int title, double t)
        {
            if (KingVoice.Lines == null || !KingVoice.Lines.TryGetValue(line, out var l)) { kingLine = 0; return; }
            bool secret = line >= 210 && line <= 215, mine = !secret || secretFor == CabaretNetwork.Actor; var s = kingVoice?.Of(line.ToString()); kingLine = line; kingSaidAt = at; kingWaits = mine; kingWhole = s?.Whole ?? Mathf.Clamp((L.Ru ? l.ru : l.en).Length * .062f, 1.6f, 5);
            string who = whom > 0 ? NativeCabaretClient.NameFor(whom) ?? "" : ""; int number = whom > 0 ? (int?)StageRoles.Player(whom)?["robe"] ?? 0 : 0;
            string words = !mine ? L.T("(шепчет что-то на ухо)") : (L.Ru ? l.ru : l.en).Replace("{номер}", number > 0 ? "№ " + number : "").Replace("{number}", number > 0 ? "No. " + number : "").Replace(", !", "!"); // loc:keep
            // whoever he remembers he names, in writing: a name cannot be spoken
            if (who.Length > 0 && (line >= 31 && line <= 37 || line >= 126 && line <= 143 || line > 300)) words = "<size=72%><color=#ffd76a>" + StageRoles.Clean(who) + (number > 0 ? "  № " + number : "") + "</color></size>\n" + words;
            kingWords = words; kingNumber = line == 31 && number > 0 ? "n" + number : null;
            if (mine && kingVoice != null) { kingVoice.Ready(s); if (kingNumber != null) kingVoice.Ready(kingVoice.Of(kingNumber)); }
            if (kingAct.Clip.StartsWith("say_", StringComparison.Ordinal)) { string way = "say_" + l.way; kingAct.Clip = king.Motion.M.Clips.ContainsKey(way) ? way : "say_teach"; kingAct.First = s?.First ?? kingWhole * .3f; kingAct.Second = s?.Second ?? kingWhole * .7f; kingAct.Whole = kingWhole; }
        }
        string kingNumber, kingShows; float kingDips;
        float Dip => 1 - .29f * kingDips;
        void VoiceTick(double t, float dt, string act, int at)
        {
            float age = (float)(t - kingSaidAt); var ear = Camera.main ? Camera.main.transform.position : Vector3.zero; bool others = Beside(out bool mine);
            if (kingLine != 0 && kingWaits && age >= 0)
            {
                // Somebody at his bars is speaking: he lets them finish, but not for ever.
                if (others && age < 2.2f) { kingSaidAt += dt; if (kingAct.Whole > 0) kingAct.From += dt; age = 0; }
                else if (kingVoice == null || kingVoice.Ready(kingVoice.Of(kingLine.ToString())) & kingVoice.Ready(kingNumber == null ? null : kingVoice.Of(kingNumber))) { kingWaits = false; kingThroat?.Say(kingLine.ToString(), age, KingVoice.Lines[kingLine].force, kingNumber); }
            }
            // to somebody within five metres: the tune and the stove dip by 3 dB, never the picks
            kingDips = Mathf.MoveTowards(kingDips, kingThroat != null && kingThroat.Speaks && kingThroat.Tells && (ear - king.Root.position).magnitude < 5 ? 1 : 0, dt * (kingThroat != null && kingThroat.Speaks ? 4 : 1.2f));
            if (oven) oven.volume = .5f * Dip;
            if (kingThroat != null)
            {
                var e = ear - Middle; bool way = e.x < -7.9f;
                king.Motion.Mouth = kingThroat.Tick(ear, way, false, true, act == "eat" ? .6f : act == "nap" ? .5f : 0, mine || others, dt);
            }
            if (king.Motion.Mouth == Vector3.zero && kingLine != 0 && kingThroat == null && age > 0 && age < kingWhole) king.Motion.Mouth = new Vector3(Mathf.Abs(Mathf.Sin(age * 13) * Mathf.Sin(age * 4.1f)) * .7f, 0, 0);
            if (kingShows != null) { Bubble(kingShows, 1, 9, at); return; }
            Bubble(kingLine != 0 && age >= 0 && age < kingWhole + 1.1f ? kingWords : null, age, kingWhole + 1.1f, at);
        }
        /// Whether a player near his bars is speaking (`mine`: I am the one).
        bool Beside(out bool mine)
        {
            mine = false; var voice = NativeCabaretVoice.Current; if (!voice || !(jail["inside"] is JObject inside)) return false;
            foreach (var row in inside) if (int.TryParse(row.Key, out int actor) && actor != CabaretNetwork.Actor && voice.LevelOf(actor) > DjDeck.HostSpeech && Eyes(actor) is Vector3 e && (e - king.Root.localPosition).magnitude < 3.6f) return true;
            return false;
        }
        void Bubble(string text, float age, float whole, int at)
        {
            bool shown = !string.IsNullOrEmpty(text); if (words.gameObject.activeSelf != shown) words.gameObject.SetActive(shown); if (!shown) { saying = -1; return; }
            if (words.text != text) words.text = text; words.alpha = Mathf.Clamp01(age * 5) * Mathf.Clamp01((whole - age) * 3);
            // over his head, on this side of the grate; at the dice over the box, where one's eyes are
            var over = king.Root.localPosition; var place = new Vector3(Mathf.Min(over.x - .55f, 5.02f), floorOf(over.y) + (dice != null ? .22f : at == 0 ? 1.02f : .92f), over.z);
            // Whoever kneels right before him looks up at him: there the words come down to just above his crown as one sees it, and
            // are no bigger than from a metre and a half (or they hang over the edge of the view, at the very moment one is knighted).
            if (wordsAsMade == null) wordsAsMade = words.transform.localScale; float size = 1;
            if (Camera.main)
            {
                var e = Camera.main.transform.position - Middle; float his = new Vector2(over.x - e.x, over.z - e.z).magnitude, theirs = new Vector2(place.x - e.x, place.z - e.z).magnitude; size = Mathf.Clamp(theirs / 1.5f, .45f, 1);
                float crown = Mathf.Atan2(over.y + (at == 0 ? .74f : .64f) - e.y, Mathf.Max(his, .2f)); place.y = Mathf.Clamp(e.y + theirs * Mathf.Tan(Mathf.Min(crown + .185f, 1.1f)), over.y + .3f, place.y);
            }
            words.transform.localScale = Vector3.Lerp(words.transform.localScale, wordsAsMade.Value * size, saying < 0 ? 1 : 1 - Mathf.Exp(-Time.deltaTime * 5)); words.transform.localPosition = Vector3.Lerp(words.transform.localPosition, place, saying < 0 ? 1 : 1 - Mathf.Exp(-Time.deltaTime * 5)); saying = 1;
            var eye = Camera.main; if (!eye) return; var to = words.transform.position - eye.transform.position; to.y = 0; if (to.sqrMagnitude > .01f) words.transform.rotation = Quaternion.LookRotation(to);
            float floorOf(float y) => y;
        }

        Vector3? wordsAsMade;

        // ---- stone, scissors, paper: what his paw shows
        void Handing(string act, int title, JArray told, double age)
        {
            bool shows = act == "hands" && age > 1.5 && age < 2.55; int hand = -1; if (shows) hand = Hand(told, 1) != Hand(told, 2) && age > 1.98 ? Hand(told, 2) : Hand(told, 1);
            king.Motion.Shown = hand;
            // his fingers are short: the word stands over the paw too
            kingShows = hand < 0 ? null : hand == 0 ? L.T("Камень!") : hand == 1 ? L.T("Ножницы!") : L.T("Бумага!");
        }

        // ---- the lantern on its string
        LineRenderer kingString; int lampWas;
        void Lantern(JArray told, double t, double from, string act, double now, float hz)
        {
            int state = told.Count > 9 ? (int)told[8] : 0; if (!lampBody) return; float since = state == 0 ? 0 : (float)((now - (double)told[9]) / hz); float age = (float)(t - from);
            bool line = act == "angle" && age > 52 / 30f && age < 300 / 30f || state == 3; if (line && !kingString) { kingString = new GameObject("King's string").AddComponent<LineRenderer>(); kingString.transform.SetParent(room, false); kingString.useWorldSpace = false; kingString.widthMultiplier = .006f; kingString.numCapVertices = 2; kingString.sharedMaterial = QuestReplaceKit.Lit(new Color(.62f, .55f, .42f), 0, .1f, new Color(.62f, .55f, .42f) * .25f, owned); kingString.shadowCastingMode = ShadowCastingMode.Off; }
            if (kingString && kingString.gameObject.activeSelf != line) kingString.gameObject.SetActive(line);
            Vector3 Local(Transform j, Vector3 o) => room.InverseTransformPoint(j.TransformPoint(o)); var tip = act == "angle" ? Local(king["spoon"], new Vector3(0, 0, .148f)) : king.Root.localPosition + king.Root.localRotation * new Vector3(0, .35f, .22f); var hand = Local(guard.Hand, Vector3.zero);
            // It goes along the guard's bars and over to the grate, in jerks, as he pulls.
            Vector3 Way(float k) { Vector3 a = hand, b = new Vector3(Mathf.Max(a.x, 1.2f), .75f, -4.05f), c = new Vector3(4.7f, .95f, -2.2f); return k < .45f ? Vector3.Lerp(Vector3.Lerp(a, b, k / .45f), Vector3.Lerp(b, c, k / .45f), k / .45f * .5f) : Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(a, b, 1), Vector3.Lerp(b, c, 1), .5f), tip + Vector3.down * .16f, Mathf.SmoothStep(0, 1, (k - .45f) / .55f)); }
            // its foot does not go through the sill nor through his floor
            Vector3 Stood(Vector3 p) { p.y = Mathf.Max(p.y, Mathf.Lerp(0, king.Root.localPosition.y, Mathf.InverseLerp(4.6f, 5.1f, p.x)) + LampTall); return p; }
            Vector3 place = hand; float near = 0;
            if (state == 0) { if (lampWas != 0) { lampBody.SetParent(guard.Hand, false); lampBody.localPosition = Vector3.zero; lampBody.localRotation = Quaternion.identity; } }
            else if (state == 2)
            {
                // It is more than half as big as he is: it stands on the floor behind his back and shines round him on both sides.
                // Drawn round his side when it has come, and round it again to the bars before he lets it go.
                if (lampBody.parent != room) lampBody.SetParent(room, false); float hid = Mathf.SmoothStep(0, 1, since / .5f); if (act == "giveback") hid *= 1 - Mathf.SmoothStep(0, 1, (age - .85f) / 1.05f);
                place = Stood(Vector3.Lerp(tip + Vector3.down * .16f, king.Root.localPosition + king.Root.localRotation * new Vector3(.02f, LampTall, -.20f), hid) + king.Root.localRotation * new Vector3(.24f * 4 * hid * (1 - hid), 0, 0));
                lampBody.localPosition = place; lampBody.localRotation = Quaternion.Slerp(lampBody.localRotation, Quaternion.Euler(0, 25, 0), 1 - Mathf.Exp(-Time.deltaTime * 9)); near = 1;
            }
            else
            {
                if (lampBody.parent != room) lampBody.SetParent(room, false); float k = Mathf.Clamp01(since / (state == 1 ? 4.4f : 1.6f)); if (state == 1) { int i = 0; while (i + 2 < LampPulls.Length && LampPulls[i + 2] < k) i += 2; k = Mathf.Lerp(LampPulls[i], LampPulls[i + 1], Mathf.SmoothStep(0, 1, Mathf.InverseLerp(LampPulls[i], LampPulls[i + 1], k))) + (k > LampPulls[i + 1] ? 0 : 0); } else k = 1 - Mathf.SmoothStep(0, 1, k);
                place = Stood(Way(k)); near = k; lampBody.localPosition = place; lampBody.localRotation = Quaternion.Euler(16 * Mathf.Sin(since * 7.3f), 0, 22 * Mathf.Sin(since * 5.9f));
            }
            // Seen from six metres in his hand its glass is as it was painted; near by that glow is white, so on its way it turns to a flame's.
            if (lampSkin == null) { lampSkin = lampBody.GetComponent<Renderer>(); var m = lampSkin.sharedMaterial; lampGlow = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black; lampDim = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white; }
            if (near > 0) { lampTint ??= new MaterialPropertyBlock(); var dim = Color.Lerp(lampDim, new Color(lampDim.r, lampDim.g * .74f, lampDim.b * .44f, lampDim.a), near); lampTint.SetColor("_Color", dim); lampTint.SetColor("_BaseColor", dim); lampTint.SetColor("_EmissionColor", Color.Lerp(lampGlow, new Color(.95f, .56f, .19f, 1), near)); lampSkin.SetPropertyBlock(lampTint); }
            else if (lampWas != 0) lampSkin.SetPropertyBlock(null);
            if (lampWas != state && state != 0) Play(state == 2 ? "mug" : "keys", place, .35f, 1.4f); lampWas = state;
            if (line) { const int n = 12; if (kingString.positionCount != n) kingString.positionCount = n; float slack = state == 1 || state == 3 ? .10f : .45f; var end = state == 0 && act == "angle" ? Vector3.Lerp(tip, hand, Mathf.SmoothStep(0, 1, (age - 52 / 30f) / .7f)) : place + Vector3.up * .05f; for (int i = 0; i < n; i++) { float k = i / (n - 1f); kingString.SetPosition(i, Vector3.Lerp(tip, end, k) + Vector3.down * (slack * 4 * k * (1 - k) * Mathf.Min(1, (tip - end).magnitude * .3f))); } }
        }
        Transform lampBody; Renderer lampSkin; Color lampGlow, lampDim; MaterialPropertyBlock lampTint; const float LampTall = .35f;

        // ---- the plan of his escape: it grows while he draws, and stays till the mine is empty
        List<LineRenderer> plans; List<Vector3[]> planLines; float planned, planPoints;
        void Drawing(string act, double age, float dt)
        {
            if (act != "draw" && planned <= 0) return;
            if (plans == null)
            {
                plans = new List<LineRenderer>(); planLines = new List<Vector3[]>(); JArray all; using (var r = new StreamReader(typeof(Prison).Assembly.GetManifestResourceStream("Prison.kingplan"))) all = JArray.Parse(r.ReadToEnd());
                var chalk = QuestReplaceKit.Lit(new Color(.86f, .84f, .78f), 0, 0, new Color(.62f, .60f, .55f) * .55f, owned);
                foreach (var s in all) { var p = ((JArray)s).Select(q => new Vector3((float)q[0], (float)q[1], (float)q[2])).ToArray(); planLines.Add(p); planPoints += p.Length; var l = new GameObject("King's plan").AddComponent<LineRenderer>(); l.transform.SetParent(room, false); l.useWorldSpace = false; l.alignment = LineAlignment.TransformZ; l.transform.localRotation = Quaternion.Euler(0, 90, 0); for (int i = 0; i < p.Length; i++) p[i] = Quaternion.Inverse(l.transform.localRotation) * p[i]; l.widthMultiplier = .0075f; l.numCornerVertices = 2; l.numCapVertices = 2; l.sharedMaterial = chalk; l.shadowCastingMode = ShadowCastingMode.Off; l.positionCount = 0; plans.Add(l); }
            }
            // a time at the wall draws half of it: his strokes are at 1.0-3.3 and 5.5-7.3 s of every round
            if (act == "draw" && planned < 1) { double k = age % 6.4; if (k > .8 && k < 3.4 || k > 5.2) planned = Mathf.Min(1, planned + dt / 16); }
            float left = planned * planPoints; for (int i = 0; i < plans.Count; i++) { int n = Mathf.Clamp(Mathf.CeilToInt(left), 0, planLines[i].Length); left -= planLines[i].Length; if (plans[i].positionCount != n) { plans[i].positionCount = n; for (int j = 0; j < n; j++) plans[i].SetPosition(j, planLines[i][j]); } }
        }

        // ---- his titles: small under the name, only in here; a host's title stays before it
        static readonly (string ru, string en)[] KingTitles = { ("барон Угольный", "Baron Coalbucket"), ("граф Кайла", "Count of the Pickaxe"), ("герцог Левой Вагонетки", "Duke of the Left Cart"), ("маркиз Бункерный", "Marquis of the Hopper"), ("виконт Пыльный", "Viscount Dust"), ("князь Третьей Трубы", "Prince of the Third Pipe"), ("барон Сырная Корка", "Baron Cheeserind"), ("граф Полосатый", "Count Stripes"), ("герцог Гулкий", "Duke of Echo"), ("рыцарь Кривой Ложки", "Knight of the Bent Spoon"), ("маркиз Соломенный", "Marquis of Straw"), ("виконт Свечной Огарок", "Viscount Candle End"), ("князь Перекур", "Prince Teabreak"), ("барон Неподъёмный", "Baron Tooheavy"), ("граф Чихающий", "Count Sneeze"), ("герцог Дальнего Угла", "Duke of the Far Corner"), ("адмирал Сухого Пола", "Admiral of the Dry Floor"), ("хранитель Золотого Ореха", "Keeper of the Golden Nut"), ("лорд Ещё Разок", "Lord Oncemore"), ("кавалер Большой Кружки", "Knight of the Big Mug") }; // loc:keep
        static readonly Dictionary<(int, string, int), Titles.Title> knighted = new Dictionary<(int, string, int), Titles.Title>();
        internal static Titles.Title Knighted(int actor, Titles.Title had)
        {
            if (!(State?["titled"]?[actor.ToString()] is JToken t) || !NativeCabaretClient.Implements("king")) return had; int n = (int)t; if (n < 1 || n > KingTitles.Length) return had;
            var key = (n, had?.Text, had?.Colour ?? 0); if (!knighted.TryGetValue(key, out var title)) { string own = L.Ru ? KingTitles[n - 1].ru : KingTitles[n - 1].en; knighted[key] = title = new Titles.Title { Text = had == null ? own : had.Text + " · " + own, Colour = had?.Colour ?? 0 }; }
            return title;
        }

        // ---- what one can do with him
        float kingHeld = -1; bool kingEar; readonly int[] kingKnows = new int[4]; readonly bool[] kingKeys = new bool[5];
        static readonly List<InputKey> KingOff = new List<InputKey> { InputKey.Inventory1, InputKey.Inventory2, InputKey.Inventory3 };
        /// Looked at from his bars with the use key: a tap is a word, held it is his ear; R a paw (on a pad the trigger one reaches
        /// out with: its top button is the wheel of faces, and he answers those too); 1 2 3 or the D-pad stone, scissors, paper.
        string PlayWith(bool down, KeyCode key)
        {
            if (!NativeCabaretClient.Implements("king") || happens == 3) return null;
            // 1 2 3 are the game's three pockets as well: before him they stay shut (the pad's layer and the bag keep a list of their own)
            if (!Pad.Layer && !EveningDevice.Open && InputManager.instance) InputManager.instance.DisableControlsSpecific(.1f, KingOff);
            if (down && kingHeld < 0) kingHeld = Time.unscaledTime;
            if (down && !kingEar && kingHeld > 0 && Time.unscaledTime - kingHeld > .38f) { kingEar = true; kingKnows[1]++; Send(new JObject { { "op", "ear" }, { "on", true } }); }
            if (!down && kingHeld >= 0) { if (kingEar) Send(new JObject { { "op", "ear" }, { "on", false } }); else if (Time.time >= nextAsk) { nextAsk = Time.time + .82f; kingKnows[0]++; Send(new JObject { { "op", "talk" } }); } kingHeld = -1; kingEar = false; }
            bool Tapped(int i, KeyCode k, bool pad) { bool d = !WorldKeys.Typing && (Input.GetKey(k) || UnityEngine.InputSystem.Keyboard.current is UnityEngine.InputSystem.Keyboard kb && Enum.TryParse(k.ToString().Replace("Alpha", "Digit"), out UnityEngine.InputSystem.Key q) && kb[q].isPressed), was = kingKeys[i]; kingKeys[i] = d; return d && !was || pad; }
            if (Tapped(0, KeyCode.R, Pad.Reach)) { kingKnows[2]++; Send(new JObject { { "op", "paw" } }); }
            for (int i = 0; i < 3; i++) if (Tapped(1 + i, KeyCode.Alpha1 + i, Pad.Slot(i))) { kingKnows[3]++; Send(new JObject { { "op", "hand" }, { "hand", i } }); }
            // told the first few times, then only the first word of it
            string say = key + L.T("   Поговорить с Мышиным королём"); if (kingKnows[1] < 2) say += L.T(" · держать: почесать за ухом"); if (kingKnows[2] < 3) say += "\n" + (Pad.On ? Pad.Word("rightTrigger") : "R") + L.T("   Дать лапу"); if (kingKnows[3] < 3) say += "\n" + (Pad.On ? "◄ ▲ ►" : "1  2  3") + L.T("   Камень, ножницы, бумага"); return say;
        }
        readonly KingEars kingEars = new KingEars(); float kingTold;
        /// Beside his bars: a shout, and he holds his ears; hardly a breath, and he leans over to listen. Only that is told, never
        /// what was said; it is reckoned here and nothing of it is kept.
        void KingListens(float dt)
        {
            bool near = NativeCabaretClient.Implements("king") && king.Shown && Camera.main && (Camera.main.transform.position - Middle - king.Root.localPosition).magnitude < 2.6f;
            int how = kingEars.Hears(near && NativeCabaretVoice.Current ? NativeCabaretVoice.Current.LocalLevel : 0, dt);
            if (!near || how == 0 || Time.time < kingTold) return;
            kingTold = Time.time + .85f; Send(new JObject { { "op", "voice" }, { "loud", how > 0 } });
        }
        void LeaveHim() { if (kingEar) Send(new JObject { { "op", "ear" }, { "on", false } }); kingEar = false; kingHeld = -1; }
    }

    /// How loud somebody speaks, measured by how loud they usually do: every microphone is another. 1 a shout, -1 a whisper, 0 neither.
    internal sealed class KingEars
    {
        float floor = .004f, heard, usual, spoke, high, low;
        internal int Hears(float level, float dt)
        {
            // what is always there (a fan, a street) is no voice; it is learned slowly and forgotten fast
            if (level > 0) floor = level < floor ? Mathf.Lerp(floor, level, 1 - Mathf.Exp(-dt * 6)) : Mathf.Min(.02f, floor + dt * .0006f);
            // between two syllables nobody has stopped speaking
            heard = Mathf.Max(level, heard * Mathf.Exp(-dt / .35f)); bool known = spoke > 4;
            // only plain speech teaches what is usual: neither a whisper nor a shout
            if (heard > Mathf.Max(.012f, floor * 2.5f) && heard < .3f && (!known || heard > usual * .55f && heard < usual * 1.9f)) { usual = spoke < .1f ? heard : Mathf.Lerp(usual, heard, 1 - Mathf.Exp(-dt / Mathf.Clamp(spoke, 1, 20))); spoke += dt; }
            high = heard > Mathf.Max(.09f, known ? usual * 3.3f : .3f) ? Mathf.Min(.6f, high + dt) : Mathf.Max(0, high - dt * 1.5f);
            low = known && heard > floor * 2.2f + .0015f && heard < usual * .42f ? low + dt : heard >= usual * .6f ? 0 : Mathf.Max(0, low - dt);
            return high > .35f ? 1 : low > 1.3f ? -1 : 0;
        }
    }
}
