using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    /// Дед Мороз and Снегурочка (HostSuits.cs): two costumes for every guest. Coats, beard, sack, plait and tassels hang on spring
    /// chains (HostChains.cs, weights in frost_moroz.py and frost_maiden.py). Here is what is only theirs: his staff, held as long
    /// as the hand is free, and her muff, into which both hands go when she stands; the frost about them; and that star and
    /// kokoshnik burn a little brighter when the two are near each other. For the eye only.
    /// Surface: Authoring/HostSuitShader/Assets/HostFrost.shader, Frost.cginc.
    internal abstract class HostFrost : HostSuitPart
    {
        static readonly int FurId = Shader.PropertyToID("_FrostFur"), GlowId = Shader.PropertyToID("_FrostGlow"), RootId = Shader.PropertyToID("_FrostRoot"), ToId = Shader.PropertyToID("_FrostTo"), TurnId = Shader.PropertyToID("_FrostTurn"),
            ChairId = Shader.PropertyToID("_FrostChair"), ChairLayId = Shader.PropertyToID("_FrostChairLay"), ChairRightId = Shader.PropertyToID("_FrostChairRight"), ChairUpId = Shader.PropertyToID("_FrostChairUp"), ChairWayId = Shader.PropertyToID("_FrostChairWay");
        /// How many of the pair were in the picture before this one.
        internal static int Seen { get; private set; } static int counting, countedAt = -1;
        /// The Body Top socket over the floor, as the meshes were made.
        protected const float Origin = .876f;
        protected readonly int kind; protected Transform right, left, headTop, headLow, handRight, handLeft; protected FrostDust dust;
        bool looked, begun; Vector3 press, pressing, was, stood; float wind, asked, near, wantNear, shine = 1;
        Lifted armRight, armLeft; protected float still, bright = 1, open; protected bool arrived;
        /// What they sit on, and how far they are down in it. low: they sit, ride, lie or crawl.
        protected SeatPlace seat; float down; protected bool low, sits;

        protected HostFrost(int kind)
        {
            this.kind = kind; var model = HostSuits.Model(kind); var own = FestiveShaders.Find("StarlightCabaret/HostFrost", null);
            if (own && model.Lit.shader != own && model.Lit.HasProperty("_GlowGain")) model.Lit.shader = own;
        }
        /// Their faces are white as drawn, and not what the hall's low lamps make of white: paint, and a little of the light the costume brings along.
        internal static readonly Color Enamel = new Color32(240, 241, 246, 255);
        readonly FrostFace face = new();
        internal override void Hidden() { face.Off(); begun = false; armRight.Down(); armLeft.Down(); if (dust) dust.Clear(); }
        internal override void Gone() { armRight.Down(); armLeft.Down(); if (dust) Object.Destroy(dust.gameObject); }

        /// Nothing in either hand, no cup, no microphone, no device, nothing held by the beam: things always go first.
        static bool Free(HostSuitDrive d)
        {
            if (d.Shown) return true; if (Low(d)) return false;
            if (d.Guest) return !d.Guest.HandBusy && !(Karaoke.Supported && Karaoke.Singer == d.Guest.Actor);
            var me = PlayerAvatar.instance; if (!me || !me.physGrabber) return true;
            return !me.physGrabber.grabbed && NativeProps.InHand < 0 && !FestiveShop.InHandOf(CabaretNetwork.Actor) && !Karaoke.OnStageMe && !EveningDevice.Open;
        }

        static bool Low(HostSuitDrive d) => d.Gathered || d.Guest && d.Guest.Crawling;

        internal sealed override void Tick(HostSuitDrive d, float dt, MaterialPropertyBlock block)
        {
            if (!looked) Look(d);
            if (countedAt != Time.frameCount) { countedAt = Time.frameCount; Seen = counting; counting = 0; } if (d.Visible && !d.Shown) counting++;
            var here = d.transform.InverseTransformDirection(d.Velocity); if (!begun || d.Fresh) { was = here; press = pressing = default; }
            // One long frame is no arrival: who stood there before it stands there still, hands in the muff.
            arrived = !begun || d.Fresh && (d.Body.position - stood).sqrMagnitude > .16f; begun = true; stood = d.Body.position; if (arrived) still = 0;
            // Fur lies back in the wind of the pace and nods at every start and stop.
            var push = dt > 0 ? Vector3.ClampMagnitude((here - was) / dt, 30) : default; was = here; var to = Vector3.ClampMagnitude(new Vector3(-here.x, -here.y * .8f, -here.z) * .085f - push * .012f, .55f);
            for (float rest = Mathf.Min(dt, .1f); rest > 0; rest -= .01f) { float h = Mathf.Min(rest, .01f); pressing += ((to - press) * 95 - pressing * 9) * h; press += pressing * h; }
            press = Vector3.ClampMagnitude(press, .7f); wind = Mathf.Lerp(wind, .02f + .030f * Mathf.Min(d.Along, 5) + .02f * Mathf.Min(Mathf.Abs(d.Spin), 5), 1 - Mathf.Exp(-5 * dt)); block.SetVector(FurId, new Vector4(press.x, press.y, press.z, wind));
            // The seat they are on, or the one they are just getting up from.
            low = !d.Shown && Low(d); sits = low && d.Gathered && seat.Find(d); if (!sits) seat.Left(); down = arrived ? sits ? 1 : 0 : Mathf.MoveTowards(down, sits ? 1 : 0, dt * 4);
            if (down > 0 && seat.Backed)
            {
                var up = seat.Up; var to_ = seat.Way; var right_ = Vector3.Cross(up, to_); Vector4 Of(Vector3 a) => new(a.x, a.y, a.z, -Vector3.Dot(a, seat.At));
                block.SetVector(ChairRightId, Of(right_)); block.SetVector(ChairUpId, Of(up)); block.SetVector(ChairWayId, Of(to_)); var shape = seat.Shape; shape.x = down * down * (3 - 2 * down); block.SetVector(ChairId, shape); block.SetVector(ChairLayId, seat.Lay);
            }

            // The mouth: how far the upper half of the head stands open. The beard is on the lower one and is shaken by it.
            if (headTop && headLow) { float a = Quaternion.Angle(headTop.rotation, headLow.rotation); open = Mathf.Lerp(open, Mathf.Clamp01(a / 28), 1 - Mathf.Exp(-22 * dt)); d.Stir(open); }

            // Nothing on them may give them away in a game of hiding.
            bool hides = PartyGame.Playing; shine = Mathf.MoveTowards(shine, hides ? 0 : 1, dt * 2);
            if (Time.unscaledTime > asked) { asked = Time.unscaledTime + .3f; wantNear = Together(d) ? 1 : 0; }
            near = Mathf.MoveTowards(near, wantNear, dt * .9f); bright = shine * (1 + .32f * near * near * (3 - 2 * near) + .06f * Mathf.Sin(d.Clock * 1.3f) + .10f * open);
            still = d.Along < .28f && Mathf.Abs(d.Up) < .3f && !d.Gathered ? still + dt : 0;

            Hands(d, dt, block, Free(d)); face.Tick(d, shine);
            block.SetVector(GlowId, new Vector4(Mathf.Lerp(.25f, bright, shine), shine * (.8f + .3f * near), shine * Mathf.Clamp01(.35f + .22f * Mathf.Abs(d.Spin) + .3f * near), shine));

            bool shown = !d.Shown && !hides && d.Away < 20 && !arrived && d.Visible;
            if (shown && !dust) dust = FrostDust.Make(d);
            if (dust) { if (shown) Air(d, dt); dust.Tick(d, shown, dt); }
        }
        protected abstract void Hands(HostSuitDrive d, float dt, MaterialPropertyBlock block, bool free);
        protected abstract void Air(HostSuitDrive d, float dt);

        void Look(HostSuitDrive d)
        {
            looked = true;
            foreach (var t in d.Body.GetComponentsInChildren<Transform>(true)) switch (t.name) { case "Cosmetic Parent - Arm Right": handRight = t; break; case "Cosmetic Parent - Arm Left": handLeft = t; break; case "Cosmetic Parent - Head Top": headTop = t; break; case "Cosmetic Parent - Head Bottom": headLow = t; break; }
            var arms = d.Body.GetComponentInParent<AvatarArms>(true); if (!arms) arms = d.Body.GetComponentInChildren<AvatarArms>(true);
            if (arms) (right, left) = (arms.Right, arms.Left);
            else { var r = d.Body.GetComponentInChildren<PlayerAvatarRightArm>(true); var l = d.Body.GetComponentInChildren<PlayerAvatarLeftArm>(true); if (r) right = r.rightArmTransform; if (l) left = l.leftArmTransform; }
            // Only a bone that takes the sleeve along is of use.
            if (right && (!handRight || !handRight.IsChildOf(right))) right = null; if (left && (!handLeft || !handLeft.IsChildOf(left))) left = null;
            armRight = new Lifted(right); armLeft = new Lifted(left);
        }
        /// Turns an arm outwards and forwards from where the game has it, degrees, by a share.
        protected void Lift(HostSuitDrive d, bool rightOne, float outwards, float forwards, float share)
        {
            var arm = rightOne ? armRight : armLeft; float side = rightOne ? 1 : -1; var frame = d.transform; share = share * share * (3 - 2 * share);
            arm.Up(share <= 0 ? Quaternion.identity : Quaternion.AngleAxis(-forwards * share, frame.right) * Quaternion.AngleAxis(side * outwards * share, frame.forward), share > 0);
        }
        /// Where the middle of a mitten is, in the body's frame.
        protected Vector3 Mitten(HostSuitDrive d, bool rightOne) { var t = rightOne ? handRight : handLeft; return t ? d.transform.InverseTransformPoint(t.TransformPoint(new Vector3((rightOne ? 1 : -1) * .52f, 0, 0))) : default; }
        /// The one stiff thing they have (staff, muff): root as the mesh has it, where it is now, how it is turned, how large.
        protected static void Place(MaterialPropertyBlock block, Vector3 root, Vector3 at, Quaternion turn, float size) { block.SetVector(RootId, root); block.SetVector(ToId, new Vector4(at.x, at.y, at.z, size)); block.SetVector(TurnId, new Vector4(turn.x, turn.y, turn.z, turn.w)); }

        /// The other of the two within three metres.
        bool Together(HostSuitDrive d)
        {
            if (d.Shown) return false; int other = kind == HostSuits.Moroz ? HostSuits.Frost + 1 : HostSuits.Frost; var at = d.Body.position; var all = NativeCabaretClient.Guests;
            if (all != null) foreach (var g in all.Values) if (g && g != d.Guest && g.Preset == other && g.isActiveAndEnabled && (g.transform.position - at).sqrMagnitude < 9) return true;
            var me = PlayerAvatar.instance; return d.Guest && me && me.playerAvatarVisuals && (CabaretPlugin.Active?.Wardrobe?.Worn ?? 0) == other && (me.playerAvatarVisuals.transform.position - at).sqrMagnitude < 9;
        }

        /// One arm of the avatar, turned a little further than the game turns it. The game poses some arms every frame and some only once.
        sealed class LiftedArm { internal Transform Bone; internal Quaternion Basis, Written; internal bool On; }
        readonly struct Lifted
        {
            readonly LiftedArm a; internal Lifted(Transform bone) => a = bone ? new LiftedArm { Bone = bone } : null;
            internal void Up(Quaternion by, bool on)
            {
                if (a == null || !a.Bone) return; if (!on) { Down(); return; }
                if (!a.On || a.Bone.localRotation != a.Written) a.Basis = a.Bone.localRotation;
                a.On = true; var parent = a.Bone.parent ? a.Bone.parent.rotation : Quaternion.identity; a.Bone.rotation = by * (parent * a.Basis); a.Written = a.Bone.localRotation;
            }
            internal void Down() { if (a == null || !a.On) return; a.On = false; if (a.Bone && a.Bone.localRotation == a.Written) a.Bone.localRotation = a.Basis; }
        }
    }

    /// The robot in the costume: the light on its own white surface (head, eyes, trunk, limbs). By property blocks, as the stock hurt flash
    /// and the snowball's use the same overlay (SnowHits.cs): a flash that is on goes first.
    internal sealed class FrostFace
    {
        static readonly int Overlay = Shader.PropertyToID("_ColorOverlay"), Amount = Shader.PropertyToID("_ColorOverlayAmount"), Albedo = Shader.PropertyToID("_AlbedoColor");
        /// How much of the costume's own light the enamel takes (Frost.cginc gives white fur about three times as much).
        const float Share = .30f;
        static MaterialPropertyBlock block; readonly System.Collections.Generic.List<(Renderer drawn, bool paint)> parts = new(); bool looked, flashing; float told, again;

        internal void Tick(HostSuitDrive d, float shine)
        {
            // A player of the stock game keeps its own hurt flash: that one is written into the material, and a block would lie over it.
            if (looked && !d.Guest && !d.Shown && parts.Count > 0 && parts[0].drawn && parts[0].drawn.sharedMaterial is { } own && own.GetFloat(Amount) is var flash && (flash > .01f || flashing))
            {
                flashing = flash > .01f; told = -1; foreach (var (r, _) in parts) if (r && r.sharedMaterial) { r.GetPropertyBlock(block); block.SetColor(Overlay, r.sharedMaterial.GetColor(Overlay)); block.SetFloat(Amount, r.sharedMaterial.GetFloat(Amount)); r.SetPropertyBlock(block); }
                if (flashing) return;
            }
            if (d.Distant && looked && told > 0 && Time.unscaledTime < again) return;
            var sky = RenderSettings.ambientLight; float want = Share * shine * Mathf.Min(.45f + 1.1f * (sky.r * .3f + sky.g * .5f + sky.b * .2f), 1.2f);
            if (looked && Mathf.Abs(want - told) < .01f && Time.unscaledTime < again) return;
            if (!looked)
            {
                looked = true; foreach (var r in d.Body.GetComponentsInChildren<Renderer>(true)) { var m = r.sharedMaterial; if (r.name.StartsWith("mesh_") && !r.name.StartsWith("mesh_pupil") && !r.name.StartsWith("mesh_health") && m && m.HasProperty(Amount)) parts.Add((r, !d.Guest && !r.name.StartsWith("mesh_eye") && m.HasProperty(Albedo))); }
            }
            block ??= new MaterialPropertyBlock(); again = Time.unscaledTime + .5f;
            foreach (var (r, paint) in parts)
            {
                if (!r) continue; r.GetPropertyBlock(block); if (block.HasFloat(Amount) && block.GetFloat(Amount) > Mathf.Max(want, told) + .04f) continue;
                block.SetColor(Overlay, Color.white); block.SetFloat(Amount, want); if (paint) block.SetColor(Albedo, HostFrost.Enamel); r.SetPropertyBlock(block);
            }
            told = want;
        }
        internal void Off() { if (!looked) return; looked = false; told = 0; foreach (var (r, _) in parts) if (r) r.SetPropertyBlock(null); parts.Clear(); }
    }

    /// What somebody sits on, as clothes have to know it: where its back is and what of the cloth lies on the seat. Measured from the
    /// meshes: the hall's chair (StarlightCabaret.glb), the garden bench (Grounds/Bench.glb), the train's benches (Excursion carriage).
    internal struct SeatPlace
    {
        internal enum Is : byte { Nothing, Other, Chair, Bench, Train }
        internal Is Kind { get; private set; }
        /// In the world: on the seat's surface under the middle of the body; the way the seat faces.
        internal Vector3 At { get; private set; } internal Vector3 Way { get; private set; } internal Vector3 Up { get; private set; }
        /// The ground under it.
        internal float Floor { get; private set; }
        int index; Transform car; Vector3 berth; float asked; bool on;
        internal bool Backed => Kind >= Is.Chair;
        /// For Frost.cginc, FrostSit: y the back's middle at the seat's height, z what it leans by a metre, w how high it is, below 0 without wings.
        internal Vector4 Shape => Kind == Is.Chair ? new Vector4(0, -.285f, -.25f, .47f) : Kind == Is.Bench ? new Vector4(0, -.286f, -.29f, -.51f) : new Vector4(0, -.315f, 0, -.37f);
        /// Beside the chair the coat hangs down to the floor; a bench goes on to both sides, and it hangs over the front edge only.
        internal Vector4 Lay => Kind == Is.Chair ? new Vector4(.22f, .36f, -.20f, -.02f) : Kind == Is.Bench ? new Vector4(9, 10, .17f, .28f) : new Vector4(9, 10, .09f, .21f);
        /// These two are broad behind: on a garden bench they sit a hand's breadth further forward, or its slats would be in their backs.
        internal static Vector3 Forward(int preset, int seat, Vector3 at, Quaternion facing) => HostSuits.Guests(preset) && CabaretPlugin.Active && CabaretPlugin.Active.SeatKind(seat) == "Bench" ? at + facing * Vector3.forward * .05f : at;

        internal void Left() => on = false;
        internal bool Find(HostSuitDrive d)
        {
            var plugin = CabaretPlugin.Active; int actor = d.Guest ? d.Guest.Actor : d.Own ? CabaretNetwork.Actor : 0; if (!plugin || actor <= 0) return false;
            if (!on || Time.unscaledTime > asked)
            {
                asked = Time.unscaledTime + .2f; var row = NativeCabaretClient.PlayerRow(actor); if (row == null || (bool?)row["tumbling"] == true) return on = false;
                index = row["seat"] is JValue at && at.Type == JTokenType.Integer ? (int)at : -1; car = null; Kind = Is.Other;
                if (index >= 0) { var what = plugin.SeatKind(index); Kind = what == "Chair" ? Is.Chair : what == "Bench" ? Is.Bench : Is.Other; }
                else if ((bool?)row["riding"] == true) { if (plugin.TrainBench(actor, out car, out berth)) Kind = Is.Train; }
                else return on = false;
                on = true;
            }
            if (Kind == Is.Train) { if (!car) return on = false; At = car.TransformPoint(berth); Way = car.TransformDirection(new Vector3(-Mathf.Sign(berth.x), 0, 0)); Up = car.up; Floor = At.y - .38f; }
            else if (index >= 0) { if (!plugin.SeatPose(index, out var mark, out var facing, out float surface)) return on = false; mark = Forward(HostSuits.Frost, index, mark, facing); Floor = mark.y; At = new Vector3(mark.x, surface, mark.z); Way = facing * Vector3.forward; Up = Vector3.up; }
            return true;
        }
    }

    /// Which bones the arms of a copied avatar hang on: its own scripts, which knew it, are gone (NativeGuestView.PrepareVisual).
    internal sealed class AvatarArms : MonoBehaviour
    {
        internal Transform Right, Left;
        internal static (Transform right, Transform left) Read(GameObject visual) { var r = visual.GetComponentInChildren<PlayerAvatarRightArm>(true); var l = visual.GetComponentInChildren<PlayerAvatarLeftArm>(true); return (r ? r.rightArmTransform : null, l ? l.leftArmTransform : null); }
        internal static void Keep(GameObject visual, (Transform right, Transform left) arms) { var k = visual.AddComponent<AvatarArms>(); k.Right = arms.right && arms.right.IsChildOf(visual.transform) ? arms.right : null; k.Left = arms.left && arms.left.IsChildOf(visual.transform) ? arms.left : null; }
    }

    /// Дед Мороз. The staff stands in his right hand; when the hand is wanted it goes on his back beside the sack; whoever sits or
    /// falls has none. The sack hangs over his shoulder by its rope; whoever sits on a chair of the hall puts it down at the chair's right
    /// side; on any other seat, and when he lies, it is out of sight until he stands. After a while of standing still he knocks it on the ground, once, and flowers of frost run out from it.
    internal sealed class HostMoroz : HostFrost
    {
        /// As frost_moroz.py has them (STAND, star), over the floor.
        static readonly Vector3 Stand = new(.492f, 0, .262f); const float Star = 1.545f; static readonly Vector3 Palm = new(.039f, 0, .042f);
        float held, away, breath = 3, fall, lean, leaning, tilt, tilting, knock = 9; bool knocked, struck; Vector3 star; bool starShown;

        static readonly int SackRootId = Shader.PropertyToID("_FrostSackRoot"), SackToId = Shader.PropertyToID("_FrostSackTo"), SackTurnId = Shader.PropertyToID("_FrostSackTurn");
        /// The foot of the sack's flat side, and its neck, by which it hangs (frost_moroz.py, sack).
        static readonly Vector3 Foot = new(.055f, .738f - Origin, -.338f), Neck = new(.055f, 1.215f - Origin, -.400f);
        float off, small; bool beside, puts; Vector3 spot, spotWay, spotRight; Quaternion spotTurn = Quaternion.identity; static readonly Collider[] there = new Collider[12];

        internal HostMoroz(int kind) : base(kind) { }

        /// On his back, on the floor beside the chair, or put away. Half a second from the one to the other, round behind the chair's back.
        void Sack(HostSuitDrive d, float dt, MaterialPropertyBlock block)
        {
            bool chair = sits && seat.Kind == SeatPlace.Is.Chair; if (chair && !beside) puts = Room(); beside = chair; bool stands = chair && puts;
            var frame = d.transform; var up = frame.InverseTransformDirection(d.Body.up); float ground = Vector3.Dot(frame.InverseTransformPoint(d.Body.position), up), foot = Vector3.Dot(Foot, up) - ground, neck = Vector3.Dot(Neck, up) - ground;
            // Bent low: only as much of it as there is room for over the floor, and less than half of a sack is none.
            float most = d.Shown || neck - foot < .05f ? 1 : Mathf.Clamp01((neck - .03f) / (neck - foot)); bool away = low && !stands || most < .5f;
            off = arrived ? stands ? 1 : 0 : Mathf.MoveTowards(off, stands ? 1 : 0, dt * 2); small = arrived ? away ? 1 : 0 : Mathf.MoveTowards(small, away ? 1 : 0, dt * (away ? 4 : 3));
            float k = off * off * (3 - 2 * off), whole = Mathf.Min(1 - small * small * (3 - 2 * small), Mathf.Lerp(most, 1, k * 4)); if (k <= 0 && whole >= 1) return;
            var at = Foot + (Neck - Foot) * ((1 - whole) * (1 - k)); var turn = Quaternion.identity;
            if (k > 0) { at = Vector3.Lerp(at, frame.InverseTransformPoint(spot), k) + frame.InverseTransformVector(spotRight * .10f - spotWay * .24f) * Mathf.Sin(k * Mathf.PI); turn = Quaternion.Slerp(turn, Quaternion.Inverse(frame.rotation) * spotTurn, k); }
            block.SetVector(SackRootId, new Vector4(Foot.x, Foot.y, Foot.z, k)); block.SetVector(SackToId, new Vector4(at.x, at.y, at.z, Mathf.Max(whole, .001f))); block.SetVector(SackTurnId, new Vector4(turn.x, turn.y, turn.z, turn.w));
        }
        /// Behind his right arm, its flat side leaning at the chair. Not where another chair, a wall or a table is.
        bool Room()
        {
            var up = Vector3.up; spotWay = seat.Way; spotRight = Vector3.Cross(up, spotWay); var outwards = (spotRight * .906f - spotWay * .423f).normalized; spot = new Vector3(seat.At.x, seat.Floor + .012f, seat.At.z) + spotRight * .385f - spotWay * .42f;
            spotTurn = Quaternion.AngleAxis(7, Vector3.Cross(up, -outwards)) * Quaternion.LookRotation(-outwards, up);
            int n = Physics.OverlapSphereNonAlloc(spot + outwards * .15f + up * .33f, .19f, there, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore); for (int i = 0; i < n; i++) if (!there[i].attachedRigidbody && !there[i].GetComponentInParent<NativeGuestView>()) return false; return true;
        }

        protected override void Hands(HostSuitDrive d, float dt, MaterialPropertyBlock block, bool free)
        {
            Sack(d, dt, block);
            if (arrived) { held = free ? 1 : 0; away = low ? 1 : 0; } else { held = Mathf.MoveTowards(held, free ? 1 : 0, dt * 2.4f); away = Mathf.MoveTowards(away, low ? 1 : 0, dt * 4); }
            if (still < .1f) { knocked = false; if (knock < 1) knock = 9; }
            if (!knocked && still > 7 && held >= 1) { knocked = true; struck = false; knock = 0; }
            knock += dt; float raise = knock < .62f ? Mathf.Sin(Mathf.Clamp01(knock / .62f) * Mathf.PI * .5f) : knock < .74f ? 1 - Mathf.Pow((knock - .62f) / .12f, 2) : 0; bool hits = !struck && knock >= .74f && knock < 2; if (hits) struck = true;
            float walk = Mathf.Clamp01(d.Along / 2.2f); Lift(d, true, 7, 27 + 7 * raise, held * (1 - .35f * walk));

            // In the body's frame: up is the figure's own, the floor is where the feet are.
            var frame = d.transform; float size = Mathf.Max(frame.lossyScale.y, .05f); var up = frame.InverseTransformDirection(d.Body.up); float floor = Vector3.Dot(frame.InverseTransformPoint(d.Body.position), up);
            var here = frame.InverseTransformDirection(d.Velocity);
            for (float rest = Mathf.Min(dt, .1f); rest > 0; rest -= .01f) { float h = Mathf.Min(rest, .01f); leaning += ((Mathf.Clamp(here.z * .045f, -.16f, .20f) - lean) * 60 - leaning * 9) * h; lean += leaning * h; tilting += ((Mathf.Clamp(-here.x * .04f - d.Spin * .012f, -.16f, .16f) - tilt) * 60 - tilting * 9) * h; tilt += tilting * h; }
            var stands = Quaternion.FromToRotation(Vector3.up, up); var palm = Mitten(d, true) + stands * Palm; if (palm.sqrMagnitude < 1e-4f) palm = Stand + Vector3.up * (.70f - Origin);
            var turnHand = stands * Quaternion.Euler(lean * Mathf.Rad2Deg, 0, tilt * Mathf.Rad2Deg); var pole = turnHand * Vector3.up;
            // It goes through the hand, wherever that is, and its foot is on the ground, or a hand's breadth over it when he walks.
            float over = Vector3.Dot(palm, up) - floor - .055f * raise - .030f * walk; var foot = palm - pole * (over / Mathf.Max(Vector3.Dot(pole, up), .5f));
            // On his back: beside the sack, its star behind his right shoulder.
            var turnBack = Quaternion.Euler(-6, 0, -4); var back = new Vector3(.330f, .10f - Origin, -.370f); float k = held * held * (3 - 2 * held);
            // (Bent low he carries it higher, or its end would be in the floor.)
            back += up * Mathf.Max(0, .05f - (Vector3.Dot(back, up) - floor));
            var at = Vector3.Lerp(back, foot, k); at += new Vector3(.36f, .10f, 0) * Mathf.Sin(k * Mathf.PI); var turn = Quaternion.Slerp(turnBack, turnHand, k); float whole = 1 - away * away;
            Place(block, Stand - Vector3.up * Origin, at, turn, Mathf.Max(whole, .001f));
            starShown = whole > .5f; star = frame.TransformPoint(at + turn * (Vector3.up * (Star * whole)));
            if (hits && dust && d.Away < 16) dust.Ring(frame.TransformPoint(foot) + d.Body.up * (.15f * size), d.Body.up, size);
        }
        protected override void Air(HostSuitDrive d, float dt)
        {
            float size = Mathf.Max(d.Body.lossyScale.y, .05f);
            if (starShown)
            {
                dust.Star(star, size * .30f, bright);
                // Grains of light loosen from the star, more of them while he walks.
                fall -= dt * (1 + .8f * Mathf.Clamp01(d.Along)); if (fall < 0) { fall = .26f + .30f * Random.value; dust.Grain(star + Random.insideUnitSphere * (.10f * size), d.Velocity * .15f, size); }
            }
            // His breath in the cold: a little white, now and then, and when he speaks.
            breath -= dt * (1 + 2.2f * open); if (breath < 0 && headLow && d.Away < 10) { breath = 4.2f + 1.6f * Random.value; var from = headLow.position + d.transform.forward * (.36f * size) + d.Body.up * (.10f * size); for (int i = 0; i < 3; i++) dust.Breath(from, d.transform.forward * (.34f + .10f * i) + d.Body.up * (.08f + .05f * i) + d.Velocity * .5f, size); }
        }
    }

    /// Снегурочка. When she stands, both hands go into the muff before her; when she walks or takes something it hangs at her belt.
    /// Single flakes come down about her and melt before they reach the ground.
    internal sealed class HostMaiden : HostFrost
    {
        /// As frost_maiden.py has it (MUFF_AT).
        static readonly Vector3 Muff = new(0, .802f, .418f), Belt = new(.205f, .715f, .350f);
        float inside, away, flake = .5f; Vector3 swing, swinging;

        internal HostMaiden(int kind) : base(kind) { }

        protected override void Hands(HostSuitDrive d, float dt, MaterialPropertyBlock block, bool free)
        {
            bool rests = free && left && right && (d.Shown || still > .45f); inside = arrived ? rests ? 1 : 0 : Mathf.MoveTowards(inside, rests ? 1 : 0, dt * (rests ? 1.9f : 3.2f)); away = arrived ? d.Gathered ? 1 : 0 : Mathf.MoveTowards(away, d.Gathered ? 1 : 0, dt * 4);
            Lift(d, true, -24, 50, inside); Lift(d, false, -24, 50, inside);
            var here = d.transform.InverseTransformDirection(d.Velocity); var pull = Vector3.ClampMagnitude(new Vector3(-here.x * .05f - d.Spin * .02f, -here.y * .03f, -here.z * .045f), .12f); float k = inside * inside * (3 - 2 * inside), loose = 1 - .85f * k;
            for (float rest = Mathf.Min(dt, .1f); rest > 0; rest -= .01f) { float h = Mathf.Min(rest, .01f); swinging += ((pull * loose - swing) * 55 - swinging * 6.5f) * h; swing += swinging * h; } if (arrived) swing = swinging = default; swing = Vector3.ClampMagnitude(swing, .14f);
            // Never into her: what swings back is stopped by the coat.
            var at = Vector3.Lerp(Belt, Muff, k) + new Vector3(swing.x, swing.y, Mathf.Max(swing.z, -.02f)); at += new Vector3(0, .012f * Mathf.Sin(d.Clock * 1.1f) * k, .05f * Mathf.Sin(k * Mathf.PI));
            var turn = Quaternion.Slerp(Quaternion.Euler(swing.z * 120, 30, -8 + swing.x * 160), Quaternion.Euler(0, 0, swing.x * 40), k); Place(block, Muff - Vector3.up * Origin, at - Vector3.up * Origin, turn, Mathf.Max((1 - away * away) * Mathf.Lerp(.80f, 1, k), .001f));
        }
        protected override void Air(HostSuitDrive d, float dt)
        {
            float size = Mathf.Max(d.Body.lossyScale.y, .05f); flake -= dt * (1 + .12f * Mathf.Abs(d.Spin)); if (flake > 0) return; flake = .34f + .28f * Random.value;
            float a = Random.value * 6.283f, r = .50f + .38f * Random.value; var way = d.transform.right * Mathf.Cos(a) + d.transform.forward * Mathf.Sin(a); dust.Flake(d.Body.position + d.Body.up * ((1.15f + .85f * Random.value) * size) + way * (r * size), d.Velocity * .35f, size);
            if (headTop && Mathf.Abs(d.Spin) > 1.6f) dust.Grain(headTop.TransformPoint(new Vector3(.24f * (Random.value * 2 - 1), .30f + .16f * Random.value, .42f)), d.Velocity * .2f, size);
        }
    }

    /// Frost in the air about one of them: the star's halo, grains of light, flakes, breath, flowers of frost on the ground.
    /// One mesh for all of them, drawn with the suits' glow (HostSuitGlow.shader).
    internal sealed class FrostDust : MonoBehaviour
    {
        const int Slots = 36;
        enum Is : byte { Nothing, Grain, Flake, Breath, Flower }
        struct Bit { internal Is Kind; internal Vector3 At, Speed, Side, Up; internal float Born, Life, Size, Seed; }
        readonly Bit[] bits = new Bit[Slots]; int next = 1, alive; readonly Vector3[] points = new Vector3[Slots * 4]; readonly Color32[] colours = new Color32[Slots * 4]; readonly Vector4[] uv = new Vector4[Slots * 4];
        static readonly RaycastHit[] hits = new RaycastHit[8]; Mesh mesh; MeshRenderer drawn; Vector3 star; float starSize, starBright; int starAt = -9;

        internal static FrostDust Make(HostSuitDrive d)
        {
            var go = new GameObject("Host suit trail") { layer = d.gameObject.layer }; var t = go.AddComponent<FrostDust>(); t.mesh = new Mesh { name = "Frost dust" }; t.mesh.MarkDynamic(); t.mesh.vertices = t.points; var index = new int[Slots * 6];
            for (int i = 0; i < Slots; i++) { int v = i * 4, k = i * 6; index[k] = v; index[k + 1] = v + 1; index[k + 2] = v + 2; index[k + 3] = v; index[k + 4] = v + 2; index[k + 5] = v + 3; }
            t.mesh.triangles = index; go.AddComponent<MeshFilter>().sharedMesh = t.mesh; t.drawn = go.AddComponent<MeshRenderer>(); t.drawn.sharedMaterial = HostSuits.Model(d.Kind).Glow; t.drawn.shadowCastingMode = ShadowCastingMode.Off; t.drawn.receiveShadows = false; t.drawn.enabled = false; return t;
        }
        void OnDestroy() { if (mesh) Destroy(mesh); }
        internal void Clear() { for (int i = 0; i < Slots; i++) bits[i].Kind = Is.Nothing; alive = 0; starAt = -9; if (drawn) drawn.enabled = false; }
        /// (The first place is the star's.)
        void Add(Bit b) { b.Born = Time.unscaledTime; b.Seed = Random.value; bits[next] = b; next = next + 1 < Slots ? next + 1 : 1; alive = Slots; }

        internal void Star(Vector3 at, float size, float bright) { star = at; starSize = size; starBright = bright; starAt = Time.frameCount; }
        internal void Grain(Vector3 at, Vector3 speed, float size) => Add(new Bit { Kind = Is.Grain, At = at, Speed = speed + Random.insideUnitSphere * .10f, Life = 1.1f + .8f * Random.value, Size = size * (.012f + .012f * Random.value) });
        internal void Flake(Vector3 at, Vector3 speed, float size) => Add(new Bit { Kind = Is.Flake, At = at, Speed = speed, Life = 3.2f + 1.4f * Random.value, Size = size * (.020f + .018f * Random.value) });
        internal void Breath(Vector3 at, Vector3 speed, float size) => Add(new Bit { Kind = Is.Breath, At = at, Speed = speed + Random.insideUnitSphere * .05f, Life = 1.5f + .5f * Random.value, Size = size * .085f });
        /// The staff struck the ground: a ring of flowers opens outwards from it, on snow and on any other floor.
        internal void Ring(Vector3 from, Vector3 up, float size)
        {
            int n = Physics.RaycastNonAlloc(from, -up, hits, .8f * size, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), best = -1; for (int i = 0; i < n; i++) if (!hits[i].rigidbody && (best < 0 || hits[i].distance < hits[best].distance)) best = i;
            if (best < 0 || Vector3.Dot(hits[best].normal, up) < .6f) return; var plane = hits[best].normal; var middle = hits[best].point + plane * .012f; var x = Vector3.Cross(plane, Mathf.Abs(plane.x) > .7f ? Vector3.forward : Vector3.right).normalized; var z = Vector3.Cross(plane, x); float turn = Random.value * 6;
            for (int ring = 0; ring < 3; ring++) for (int i = 0, m = 1 + ring * 5; i < m; i++) { float a = turn + ring * .5f + i * 6.283f / m, r = ring * .25f * size, s = (.135f - .022f * ring) * (.8f + .45f * Random.value) * size, b = Random.value * 6.283f; var side = x * Mathf.Cos(b) + z * Mathf.Sin(b); Add(new Bit { Kind = Is.Flower, At = middle + (x * Mathf.Cos(a) + z * Mathf.Sin(a)) * r, Side = side * s, Up = Vector3.Cross(plane, side) * s, Speed = new Vector3(ring * .11f + .04f * Random.value, 0, 0), Life = 4.2f }); }
            for (int i = 0; i < 6; i++) { float a = turn + i * 1.047f; var way = x * Mathf.Cos(a) + z * Mathf.Sin(a); Add(new Bit { Kind = Is.Grain, At = middle + way * (.04f * size), Speed = way * (.7f + .4f * Random.value) + plane * (.5f + .4f * Random.value), Life = .9f, Size = size * .016f }); }
        }

        internal void Tick(HostSuitDrive d, bool shown, float dt)
        {
            bool lit = Time.frameCount - starAt < 2; if (!shown || alive <= 0 && !lit) { if (drawn.enabled) { drawn.enabled = false; if (!shown) Clear(); } return; }
            if (gameObject.layer != d.gameObject.layer) gameObject.layer = d.gameObject.layer;
            float now = Time.unscaledTime; var up = d.Body.up; var eye = Camera.main; var right = eye ? eye.transform.right : Vector3.right; var top = eye ? eye.transform.up : Vector3.up; alive = 0; var middle = d.Body.position; Vector3 low = middle, high = middle;
            for (int i = 0; i < Slots; i++)
            {
                ref var b = ref bits[i]; int v = i * 4; Vector3 x, y, at; Color c; float sort, seed;
                if (i == 0)
                {
                    if (!lit) { for (int q = 0; q < 4; q++) { points[q] = middle; colours[q] = default; } continue; }
                    at = star; x = right * starSize; y = top * starSize; c = new Color(.62f, .82f, 1, Mathf.Clamp01(.26f * starBright)); sort = 0; seed = .5f;
                }
                else
                {
                    float age = now - b.Born, k = b.Life > 0 ? age / b.Life : 1; if (b.Kind == Is.Nothing || k >= 1 || k < 0) { b.Kind = Is.Nothing; for (int q = 0; q < 4; q++) { points[v + q] = middle; colours[v + q] = default; } continue; }
                    alive++; seed = b.Seed;
                    switch (b.Kind)
                    {
                        case Is.Grain:
                            b.Speed += (-up * .55f - b.Speed * 1.5f) * dt; b.At += b.Speed * dt; float s = b.Size * (1 - .5f * k) * (.65f + .35f * Mathf.Sin(now * 13 + b.Seed * 40)); x = right * s * 2.4f; y = top * s * 2.4f; c = new Color(.80f, .92f, 1, (1 - k * k) * .9f); sort = 6; break;
                        case Is.Flake:
                            b.Speed = Vector3.Lerp(b.Speed, -up * .26f + right * (Mathf.Sin(now * 1.3f + b.Seed * 9) * .10f) + top * 0, 1 - Mathf.Exp(-1.6f * dt)); b.At += b.Speed * dt; float a = now * (.5f + b.Seed) * (b.Seed > .5f ? 1 : -1) + b.Seed * 6, w = b.Size * (k > .7f ? 1 - .6f * (k - .7f) / .3f : 1);
                            x = (right * Mathf.Cos(a) + top * Mathf.Sin(a)) * w; y = (top * Mathf.Cos(a) - right * Mathf.Sin(a)) * w; c = new Color(.92f, .97f, 1, .85f * Mathf.Min(1, k * 6) * Mathf.Min(1, (1 - k) * 3)); sort = 4; break;
                        case Is.Breath:
                            b.Speed *= 1 - Mathf.Min(1, 1.6f * dt); b.At += (b.Speed + up * .03f) * dt; float g = b.Size * (.5f + 1.7f * k); x = right * g; y = top * g; c = new Color(.90f, .95f, 1, .22f * Mathf.Min(1, k * 5) * (1 - k)); sort = 2; break;
                        default:
                            // It opens from its middle, a little later the further out it lies, stays, and thaws.
                            float grown = Mathf.Clamp01((age - b.Speed.x) * 3.4f); grown = 1 - (1 - grown) * (1 - grown); x = b.Side * Mathf.Max(grown, .001f); y = b.Up * Mathf.Max(grown, .001f); c = new Color(.84f, .94f, 1, .95f * grown * Mathf.Clamp01((1 - k) * 2.2f)); sort = 5; break;
                    }
                    at = b.At;
                }
                points[v] = at - x - y; points[v + 1] = at - x + y; points[v + 2] = at + x + y; points[v + 3] = at + x - y; uv[v] = new Vector4(0, 0, sort, seed); uv[v + 1] = new Vector4(0, 1, sort, seed); uv[v + 2] = new Vector4(1, 1, sort, seed); uv[v + 3] = new Vector4(1, 0, sort, seed);
                colours[v] = colours[v + 1] = colours[v + 2] = colours[v + 3] = c; low = Vector3.Min(low, at); high = Vector3.Max(high, at);
            }
            bool any = alive > 0 || lit; if (drawn.enabled != any) drawn.enabled = any; if (!any) return;
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); mesh.vertices = points; mesh.SetUVs(0, uv); mesh.colors32 = colours; var box = new Bounds(); box.SetMinMax(low - Vector3.one * .5f, high + Vector3.one * .5f); mesh.bounds = box;
        }
    }
}
