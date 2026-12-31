using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // Four costumes of the host's that move: the angel, the demon, the king, the lady (the world's side: Server/src/host_suits.rs).
    // Drawn as the single ones are (FineryModel), but anybody who is the host may have them. Each is read from the disk the
    // first time somebody in the room has it on, or looks at it in the wardrobe. What only one pair of them does is in
    // HostAngel.cs, HostDemon.cs, HostKing.cs and HostGowns.cs. Two more are for every guest: Дед Мороз and Снегурочка (HostFrost.cs).
    internal static class HostSuits
    {
        internal const int First = 54, Count = 4, Angel = 0, Demon = 1, King = 2, Lady = 3;
        /// The prison's robe is made and moves as they do, but is nobody's to choose (PrisonRobe.cs).
        internal const int Robe = 4;
        /// Дед Мороз and Снегурочка: presets of their own, no role needed.
        internal const int Moroz = 5, Maiden = 6, Frost = 62, Pair = 2;
        sealed class Suit { internal FineryModel Model; internal HostChains.Plan Chains; internal Texture2D Portrait; internal readonly List<Texture2D> Pictures = new(); internal bool Failed, Coming; internal FineryModel Making; internal AssetBundleCreateRequest Opening; }
        static readonly Suit[] suits = { new(), new(), new(), new(), new(), new(), new() };
        /// What an older client, or an older server, has instead (HOST_SUIT_COVERS).
        static readonly int[] covers = { 19, 18, 25, 28, 0, 9, 10 };
        static bool shaders;

        internal static bool Is(int preset) => preset >= First && preset < First + Count || Guests(preset);
        internal static bool Guests(int preset) => preset >= Frost && preset < Frost + Pair;
        static int KindOf(int preset) => Guests(preset) ? Moroz + preset - Frost : preset - First;
        internal static bool Known => NativeCabaretClient.Implements("host_suits");
        /// Whether this server lets anybody have it on (their role is another question).
        internal static bool KnownTo(int preset) => Guests(preset) ? !NativeCabaretClient.Active || NativeCabaretClient.Implements("frost_pair") : Known;
        internal static int Cover(int preset) => covers[KindOf(preset)];
        /// The preset of the one somebody has on, or 0.
        internal static int On(JObject row) { int k = Known ? (int?)row?["host_suit"] ?? 0 : 0; return k > 0 && k <= Count && Ready(First + k - 1) ? First + k - 1 : 0; }

        static byte[] Bytes(string name)
        {
            using var s = typeof(HostSuits).Assembly.GetManifestResourceStream("HostSuits." + name);
            if (s == null) return null;
            using var m = new MemoryStream(); s.CopyTo(m); return m.ToArray();
        }
        internal static Texture2D Portrait(int preset)
        {
            var suit = suits[KindOf(preset)];
            if (suit.Portrait) return suit.Portrait;
            suit.Portrait = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = "Host suit portrait", wrapMode = TextureWrapMode.Clamp };
            if (Bytes("portrait" + (KindOf(preset) + 1) + ".png") is { } bytes) ImageConversion.LoadImage(suit.Portrait, bytes, true);
            return suit.Portrait;
        }
        internal static bool IsPortrait(Texture t) { if (t) foreach (var s in suits) if (ReferenceEquals(t, s.Portrait)) return true; return false; }

        internal static FineryModel Model(int kind) => suits[kind].Model;
        /// What to put on somebody just now: its cover until it is there.
        internal static int Drawn(int preset) => Is(preset) && !Ready(preset) ? Cover(preset) : preset;
        /// Whether it is there. Asked for the first time it is sent for, and comes in without holding a single frame up:
        /// everybody in the room sees it for the first time at the same moment.
        internal static bool Ready(int preset)
        {
            var suit = suits[KindOf(preset)]; if (suit.Model != null) return true;
            if (!suit.Failed && !suit.Coming) { suit.Coming = true; Loader.Go(Come(KindOf(preset), suit)); }
            return false;
        }
        /// On its way: whoever shows it in a picture that others will read waits for it (QuestPhoto.cs), or its cover would be taken for it.
        internal static bool Awaited(int preset) => Is(preset) && !Ready(preset) && !suits[KindOf(preset)].Failed;
        sealed class Loader : MonoBehaviour
        {
            static Loader one;
            internal static void Go(IEnumerator work) { if (!one) { var go = new GameObject("Host suits come in") { hideFlags = HideFlags.HideAndDontSave }; DontDestroyOnLoad(go); one = go.AddComponent<Loader>(); } one.StartCoroutine(work); }
            internal static void Stop() { if (one) { one.StopAllCoroutines(); Destroy(one.gameObject); } one = null; }
        }
        static IEnumerator Come(int kind, Suit suit)
        {
            // Off the disk, unpacked and taken apart beside the game.
            var read = Task.Run(() => { using var packed = typeof(HostSuits).Assembly.GetManifestResourceStream("HostSuits.suit" + (kind + 1) + ".bin"); return (Shape: FineryModel.Raw.Read(packed), Art: Bytes("art" + (kind + 1) + ".png"), Pictures: Bytes("tex-" + (kind + 1))); });
            while (!read.IsCompleted) yield return null;
            if (read.IsFaulted) { Fail(suit, read.Exception.GetBaseException()); yield break; }
            bool painted = read.Result.Pictures != null; FineryModel model = null;
            if (painted)
            {
                suit.Opening = AssetBundle.LoadFromMemoryAsync(read.Result.Pictures); yield return suit.Opening;
                var bundle = suit.Opening.assetBundle; if (!bundle) { suit.Opening = null; Fail(suit, new InvalidDataException("pictures")); yield break; }
                var all = bundle.LoadAllAssetsAsync<Texture2D>(); yield return all;
                foreach (var t in all.allAssets) if (t is Texture2D picture) suit.Pictures.Add(picture);
                bundle.Unload(false); suit.Opening = null; yield return null;
            }
            try
            {
                if (!shaders) { shaders = true; FestiveShaders.Late("CabaretShaders.hostSuits"); }
                Shader S(string n) { var s = FestiveShaders.Find("StarlightCabaret/" + n, null); return s ? s : throw new InvalidDataException("surface " + n); }
                model = suit.Making = new FineryModel(read.Result.Shape, painted ? null : read.Result.Art, S(painted ? "HostAtlas" : "HostSuit"), S("HostSuitGlow"), S("HostSuitClear"));
                if (model.Art) { model.Lit.SetTexture("_Art", model.Art); model.Clear.SetTexture("_Art", model.Art); }
                if (painted) Paint(suit, model, kind);
            }
            catch (Exception e) { Fail(suit, e); yield break; }
            foreach (var part in read.Result.Shape.Parts)
            {
                yield return null;
                try { model.Put(part); } catch (Exception e) { Fail(suit, e); yield break; }
            }
            yield return null;
            try { suit.Chains = HostChains.Plan.Read(model); } catch (Exception e) { Fail(suit, e); yield break; }
            model.Whole(); suit.Making = null; suit.Coming = false; suit.Model = model;
        }
        static void Fail(Suit suit, Exception e)
        {
            suit.Failed = true; suit.Coming = false; suit.Making?.Dispose(); suit.Making = null; foreach (var t in suit.Pictures) if (t) Object.Destroy(t); suit.Pictures.Clear(); Debug.LogWarning("[Starlight Cabaret] host suit: " + e.Message);
        }

        internal static HostChains.Plan Chains(int kind) => suits[kind].Chains;
        /// The four atlases of a suit (Authoring/HostSuitShader/Tex), packed for the graphics card already.
        static void Paint(Suit suit, FineryModel model, int kind)
        {
            var lit = model.Lit;
            foreach (var t in suit.Pictures) { var n = t.name; lit.SetTexture(n.EndsWith("_albedo") ? "_Albedo" : n.EndsWith("_normal") ? "_Bump" : n.EndsWith("_mask") ? "_Mask" : "_Glow", t); }
            lit.SetVector("_GlowGain", Vector4.one * (kind == Angel ? HostAngel.Gain : 1.6f)); lit.SetColor("_SheenTint", Color.white); lit.SetColor("_ThroughTint", kind == Angel ? new Color(.50f, .38f, .10f) : Color.black);
            // Wool and soot: nothing of the robe glows.
            // The robe: wool catches the light along its edges, so that a prisoner stands out from a dark wall and from the night. Warm,
            // because the mine's grade takes more of the red than of the blue.
            // Ice: the hall's bloom is quick to burn it white; blue in its depths, and the facets stay to be seen.
            if (kind >= Moroz) { lit.SetVector("_GlowGain", new Vector4(.50f, .78f, 1.05f, 1)); lit.SetVector("_FrostGlow", Vector4.one); }
            if (kind == Robe) { lit.SetTexture("_Glow", Texture2D.blackTexture); lit.SetColor("_SheenTint", new Color(1.35f, 1.05f, .78f)); }
        }

        internal static GameObject[] Attach(int preset, Func<string, Transform> mountFor, Transform body, bool own)
        {
            var near = new List<Renderer>(); var far = new List<Renderer>();
            var roots = suits[KindOf(preset)].Model.Attach(mountFor, LayerMask.NameToLayer("PlayerVisuals"), near, far);
            foreach (var root in roots)
                if (root.transform.parent.name == "Cosmetic Parent - Body Top")
                    root.AddComponent<HostSuitDrive>().Configure(KindOf(preset), body, near, far, own);
            return roots;
        }
        internal static void Dispose()
        {
            Loader.Stop();
            foreach (var s in suits) { if (s.Opening != null) { var b = s.Opening.assetBundle; if (b) b.Unload(true); s.Opening = null; } s.Making?.Dispose(); s.Making = null; s.Coming = false; s.Model?.Dispose(); s.Model = null; s.Chains = null; foreach (var t in s.Pictures) if (t) Object.Destroy(t); s.Pictures.Clear(); s.Failed = false; if (s.Portrait) Object.Destroy(s.Portrait); }
        }
    }

    /// What one pair of suits adds to the common movement. Made with the suit, gone with it.
    internal abstract class HostSuitPart
    {
        /// Every frame the suit is drawn: its own numbers for the shader go into `block`.
        internal abstract void Tick(HostSuitDrive d, float dt, MaterialPropertyBlock block);
        internal virtual void Hidden() { }
        internal virtual void Gone() { }
    }

    /// Keeps one suit going: how its cloth hangs, how much room there is round it, which of its two meshes is drawn.
    [DefaultExecutionOrder(520)]
    internal sealed class HostSuitDrive : MonoBehaviour
    {
        const float FarAt = 7.5f, StillAt = 14;
        static readonly int ClockId = Shader.PropertyToID("_Clock"), SwayId = Shader.PropertyToID("_Sway"), HemId = Shader.PropertyToID("_Hem"), FloorId = Shader.PropertyToID("_Floor"),
            TuckId = Shader.PropertyToID("_Tuck"), LiveId = Shader.PropertyToID("_Live"), FillId = Shader.PropertyToID("_Fill");
        /// How heavy the cloth of each is: how far it trails, and how far it opens in the air.
        static readonly float[] trail = { 1.05f, 1.15f, .62f, .90f, .95f, .75f, .85f }, billow = { 1f, 1f, .55f, .80f, .85f, .6f, .8f };
        List<Renderer> near, far;
        MaterialPropertyBlock block; HostSuitPart part; HostChains chains;
        bool sampled, looked, hidden; float asked, tuck, lag, lagging, bell, belling, rush, seed;
        Vector3 last, sway, swing, hem, trailing, ahead;

        internal int Kind { get; private set; }
        internal Transform Body { get; private set; }
        /// One's own, or a picture of oneself.
        internal bool Own { get; private set; }
        /// In the fitting room: nothing is left behind and nothing is asked of the world.
        internal bool Shown { get; private set; }
        internal NativeGuestView Guest { get; private set; }
        internal bool Distant { get; private set; }
        /// Sitting, riding or fallen: 0..1, eased, and as it is.
        internal float Tuck => tuck * tuck * (3 - 2 * tuck);
        internal bool Gathered { get; private set; }
        /// Metres a second, the world's, and what of it is upwards.
        internal Vector3 Velocity { get; private set; }
        internal float Up { get; private set; }
        internal float Along { get; private set; }
        /// How fast the body turns, radians a second, to the right.
        internal float Spin { get; private set; }
        internal float Away { get; private set; }
        internal float Clock => Time.unscaledTime % 3600 + seed;
        /// The picture just began, or jumped: nothing may trail across the room.
        internal bool Fresh { get; private set; }
        internal List<Renderer> Now => Distant ? far : near;
        /// How far the mouth stands open, for what hangs from the jaw.
        internal void Stir(float open) { if (chains != null) chains.Stir = open; }
        internal bool Visible { get { foreach (var r in Now) if (r) return r.enabled && !r.forceRenderingOff && r.gameObject.activeInHierarchy; return false; } }

        internal void Configure(int kind, Transform wearer, List<Renderer> close, List<Renderer> away, bool own)
        {
            (Kind, Body, near, far, Own) = (kind, wearer, close, away, own);
            block = new MaterialPropertyBlock(); seed = Mathf.Repeat(GetInstanceID() * .37f, 40);
            Shown = GetComponentInParent<CabaretFittingPreview>();
            clear = HostSuits.Model(kind).Clear; Levels();
            chains = HostChains.Make(HostSuits.Chains(kind), wearer, transform);
            part = kind == HostSuits.Angel ? (HostSuitPart)new HostAngel() : kind == HostSuits.Demon ? new HostDemon(kind) : kind == HostSuits.King ? new HostKing() : kind == HostSuits.Robe ? new PrisonRobePart() : kind == HostSuits.Moroz ? new HostMoroz(kind) : kind == HostSuits.Maiden ? new HostMaiden(kind) : new HostGowns(kind);
        }
        Material clear;
        /// The coarse mesh throws the shadow of the fine one too: nobody can tell, and it is a tenth of the work. (One's own is
        /// left as the game keeps it: it is seen in mirrors, and hidden from one's own eyes.)
        void Levels()
        {
            bool shade = !Own && !Shown;
            foreach (var r in near) if (r) { r.enabled = !Distant; if (shade) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            foreach (var r in far) if (r) { bool solid = r.sharedMaterial != clear; r.enabled = Distant || shade && solid; if (shade && solid) r.shadowCastingMode = Distant ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly; }
        }
        /// Somebody sees it, a mirror or a lamp too.
        bool Seen() { foreach (var r in near) if (r && r.isVisible) return true; foreach (var r in far) if (r && r.isVisible) return true; return Guest && Time.frameCount - Guest.SmallAt < 3; }
        float hung; Vector3 gone;
        void OnEnable() => sampled = false;
        void OnDisable() { part?.Hidden(); chains?.Forget(); }
        void OnDestroy() => part?.Gone();

        static void Spring(ref Vector3 at, ref Vector3 speed, Vector3 to, float stiff, float damp, float dt) { speed += ((to - at) * stiff - speed * damp) * dt; at += speed * dt; }

        void LateUpdate()
        {
            if (!Body || block == null) return;
            float dt = Time.unscaledDeltaTime;
            // Twelve in robes stand round the coal: whose cloth is not right before one's eyes swings at every second frame.
            if (Kind == HostSuits.Robe && !Own && sampled && Away > 3.2f) { if ((Time.frameCount + GetInstanceID() & 1) != 0) { owed = Mathf.Min(owed + dt, .1f); return; } dt += owed; }
            owed = 0;
            var at = Body.position; var step = at - last; last = at; var facing = transform.forward;
            Fresh = !sampled || dt <= 0 || dt > .25f || step.magnitude > Mathf.Max(.8f, 14 * dt);
            if (Fresh) { sampled = true; Velocity = default; ahead = facing; dt = Mathf.Clamp(dt, 0, .05f); }
            else Velocity = Vector3.Lerp(Velocity, Vector3.ClampMagnitude(step / dt, 9), 1 - Mathf.Exp(-12 * dt));
            Up = Vector3.Dot(Velocity, Body.up); Along = (Velocity - Body.up * Up).magnitude;
            float spin = dt > 0 ? Vector3.SignedAngle(ahead, facing, transform.up) * Mathf.Deg2Rad / dt : 0; ahead = facing; Spin = Mathf.Lerp(Spin, Fresh ? 0 : spin, 1 - Mathf.Exp(-14 * dt));
            var here = transform.InverseTransformDirection(Velocity); float weight = trail[Kind], open_ = billow[Kind];
            for (float left = dt; left > 0; left -= .012f)
            {
                float h = Mathf.Min(left, .012f);
                var pull = new Vector3(-here.x * .055f, Mathf.Clamp(-here.y * .03f, -.05f, .10f), -here.z * (here.z > 0 ? .115f : .05f)) * weight; pull = Vector3.ClampMagnitude(pull, .38f);
                float open = Gathered ? 0 : here.y > .6f ? Mathf.Min((here.y - .6f) * .16f, .40f) * open_ : here.y < -.6f ? Mathf.Min((-here.y - .6f) * .20f, .62f) * open_ : 0;
                belling += ((open - bell) * (open > bell ? 85 : 62) - belling * (open > bell ? 11 : 7.5f)) * h; bell += belling * h;
                if (here.y > .6f) pull.z -= Mathf.Min(here.y * .05f, .20f) * weight;
                Spring(ref sway, ref swing, pull, 70, 9, h); Spring(ref hem, ref trailing, sway * .75f, 42, 6.5f, h);
                lagging += ((Mathf.Clamp(spin * .16f, -.7f, .7f) * weight - lag) * 60 - lagging * 8) * h; lag += lagging * h;
            }
            bell = Mathf.Clamp(bell, -.3f, .75f); rush = Mathf.Lerp(rush, Gathered ? 0 : Mathf.Clamp01((-here.y - 1.5f) / 5), 1 - Mathf.Exp(-8 * dt));
            sway = Vector3.ClampMagnitude(sway, .44f); hem = Vector3.ClampMagnitude(hem, .32f); lag = Mathf.Clamp(lag, -.8f, .8f);
            if (Time.unscaledTime > asked) { asked = Time.unscaledTime + .2f; Gathered = Low(); } else if (Guest && part is HostFrost) Gathered = Guest.Gathered;
            tuck = Fresh ? Gathered ? 1 : 0 : Mathf.MoveTowards(tuck, Gathered ? 1 : 0, dt * 4);

            var eye = Camera.main; Away = eye ? Vector3.Distance(eye.transform.position, transform.position) : 0;
            // More than four of the frost pair in the picture (a whole table may dress up as them): then the fine mesh is for the nearest.
            bool crowd = part is HostFrost && !Own && HostFrost.Seen > 4, now = !Own && Away > (Kind == HostSuits.Robe ? 5.2f : crowd ? 5 : FarAt) + (Distant ? -1 : 1);
            if (now != Distant) { Distant = now; Levels(); }
            if (Time.frameCount % 5 == 0 || Fresh) unseen = !Own && !Seen();

            var ground = new Vector4(0, 1, 0, 9);
            if (!Gathered) { var n = transform.InverseTransformDirection(Body.up); ground = n; ground.w = -Vector3.Dot(n, transform.InverseTransformPoint(at)); }
            block.Clear();
            block.SetFloat(ClockId, Clock); block.SetFloat(LiveId, 1); block.SetFloat(FillId, 0);
            block.SetVector(SwayId, new Vector4(sway.x, sway.y, sway.z, lag)); block.SetVector(HemId, new Vector4(hem.x, hem.y * .5f, hem.z, .013f + .006f * Mathf.Min(Along, 4)));
            block.SetVector(FloorId, ground); block.SetVector(TuckId, new Vector4(Tuck, bell, .018f * rush, 0));
            // Upright and gathered in: they sit, and the seat is where the trunk ends.
            float over = Vector3.Dot(transform.position - at, Body.up) / Mathf.Max(transform.lossyScale.y, .05f), seat = Gathered && Vector3.Dot(transform.up, Body.up) > .7f ? over - .30f : -1;
            if (chains != null && crowd && !Fresh && !unseen && Away > 3.2f && Away <= StillAt && hung < .06f && (Time.frameCount + GetInstanceID() & 1) != 0) { hung += dt; gone += step; chains.Keep(block); }
            else { chains?.Tick(block, dt + hung, Fresh, step + gone, Gathered, seat, !Own && (unseen || Away > StillAt)); hung = 0; gone = default; }
            part.Tick(this, dt, block);
            foreach (var r in Now) if (r) r.SetPropertyBlock(block);
            if (!Distant && !Own && !Shown) foreach (var r in far) if (r && r.enabled) r.SetPropertyBlock(block);
            // The fitting room has framed its picture by now: open wings and flying hems may have their room.
            if (worn >= 0 && (worn += dt) > 1) { worn = -1; foreach (var list in new[] { near, far }) foreach (var r in list) if (r && r.transform.IsChildOf(transform)) { var b = r.localBounds; b.Expand(.8f); r.localBounds = b; } }
        }
        float worn, owed; bool unseen;
        bool Low()
        {
            if (!looked) { looked = true; Guest = GetComponentInParent<NativeGuestView>(); }
            if (Guest) return Guest.Gathered;
            if (!Own || !PlayerAvatar.instance || !PlayerAvatar.instance.playerAvatarVisuals || Body != PlayerAvatar.instance.playerAvatarVisuals.transform) return false;
            var row = NativeCabaretClient.PlayerRow(CabaretNetwork.Actor); if (row == null) return false;
            return row["seat"] is JValue seat && seat.Type != JTokenType.Null || (bool?)row["riding"] == true || (bool?)row["tumbling"] == true;
        }
    }
}
