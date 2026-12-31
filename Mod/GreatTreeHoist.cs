using System;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Shape = StarlightCabaret.GreatTreeStand.Shape;

namespace StarlightCabaret
{
    // The basket on a rope on the great tree's side of the pond, for its upper boughs (Server/src/great_tree.rs holds whoever stands in
    // it). The world tells only how high it was, how fast it goes and since when: everybody works out the same way of it. A drum
    // with a crank stands on the snow below, so that a friend can wind; a sack of sand on the other end lets one do it alone.
    internal sealed class GreatTreeHoist
    {
        internal const float Low = .02f, Top = 12.4f; /// In the basket's own frame, whose -x goes away from the trunk: it is turned towards the pond (the plan's `hoist`).
        static readonly Vector3 crankAt = new Vector3((float)GreatTreeStand.Plan["own"][0], 0, (float)GreatTreeStand.Plan["own"][1]); const float Reach = 1.9f;
        readonly Transform basket, drum, sack; readonly LineRenderer rope, fall; readonly Transform tree; AudioSource creak; JToken from; float was = Low, pace; ulong since; float height = Low, swing, swingSpeed, before = Low; int hands;
        internal int Rider { get; private set; } internal float Height => height; internal bool Down => height < Low + .04f;

        /// As hoist_out in the world: clear of the boughs, closer to the trunk the higher it is.
        static float Out(float h) { float k = Mathf.Clamp01(h / 1.5f); return Mathf.Lerp(GreatTreeStand.Radius - .17f, Mathf.Max(GreatTreeForm.Envelope(h), GreatTreeForm.Envelope(h + .9f)) + .72f, k * k * (3 - 2 * k)); }
        static Vector3 Floor(float h) => new Vector3(-Out(h), h, 0);

        internal GreatTreeHoist(Transform root, Material solid, Material cord, Action<UnityEngine.Object> own)
        {
            var frame = new GameObject("Basket, rope and drum") { layer = root.gameObject.layer }.transform; frame.SetParent(root, false); frame.localRotation = Quaternion.Euler(0, 180 - GreatTreeStand.Size("hoist"), 0); root = tree = frame; GameObject Part(string n, Transform under, Shape s) { var m = s.Bake(n); own(m); var go = new GameObject(n) { layer = root.gameObject.layer }; go.transform.SetParent(under, false); go.AddComponent<MeshFilter>().sharedMesh = m; go.AddComponent<MeshRenderer>().sharedMaterial = solid; return go; }
            basket = Part("Basket on the rope", root, Woven()).transform; Part("Drum's stand", root, Stand()).transform.localPosition = crankAt; drum = Part("Drum and crank", root, Drum()).transform; drum.localPosition = crankAt + Vector3.up * .92f; sack = Part("Counterweight", root, Sack()).transform;
            LineRenderer Line(string n, int points) { var go = new GameObject(n) { layer = root.gameObject.layer }; go.transform.SetParent(root, false); var l = go.AddComponent<LineRenderer>(); l.useWorldSpace = false; l.sharedMaterial = cord; l.positionCount = points; l.startWidth = l.endWidth = .030f; l.numCapVertices = 2; l.startColor = l.endColor = new Color(.62f, .47f, .29f); return l; }
            rope = Line("Rope", 9); fall = Line("Rope to the drum", 12);
        }

        // ---- shapes
        static readonly Color straw = new Color(.46f, .30f, .145f), oak = new Color(.36f, .215f, .115f), brass = new Color(.86f, .60f, .24f), hemp = new Color(.56f, .43f, .26f), red = new Color(.46f, .025f, .040f);
        static float Hash(float p) => GreatTreeLook.GreatHash(p);
        static Shape Woven()
        {
            // Wicker: rings that go before and behind the uprights by turns, a padded rim, four ropes that meet over one's head.
            var s = new Shape(); const int turns = 40; for (int r = 0; r < 15; r++) { float y = .03f + r * .040f, wide = .47f + .055f * Mathf.Sin(r / 14f * 2.1f); var ring = new Vector3[turns + 1]; for (int k = 0; k <= turns; k++) { float a = k * Mathf.PI * 2 / turns, q = wide + .010f * ((k + r) % 2 == 0 ? 1 : -1); ring[k] = new Vector3(Mathf.Cos(a) * q, y, Mathf.Sin(a) * q); } s.Cord(ring, .0205f, 5, straw * (.78f + .36f * Hash(r * 2.3f)), GreatTreeStand.Oak); }
            for (int k = 0; k < turns / 2; k++) { float a = k * Mathf.PI * 4 / turns; Vector3 P(float r, float y) => new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); s.Cord(new[] { P(.47f, .0f), P(.522f, .30f), P(.505f, .60f) }, .012f, 5, straw * .7f, GreatTreeStand.Oak); }
            var rim = new Vector3[33]; for (int k = 0; k < 33; k++) { float a = k * Mathf.PI / 16; rim[k] = new Vector3(Mathf.Cos(a) * .51f, .625f, Mathf.Sin(a) * .51f); } s.Cord(rim, .040f, 9, red, GreatTreeStand.Velvet); s.Turned(Vector3.up * .035f, Quaternion.identity, 24, oak * .9f, GreatTreeStand.Oak, (.485f, 0), (0, .004f));
            for (int k = 0; k < 4; k++) { float a = (k + .5f) * Mathf.PI / 2; var foot = new Vector3(Mathf.Cos(a) * .51f, .63f, Mathf.Sin(a) * .51f); s.Cord(new[] { foot, Vector3.Lerp(foot, Vector3.up * 2.35f, .5f) + new Vector3(foot.x, 0, foot.z) * .04f, Vector3.up * 2.35f }, .013f, 6, hemp, GreatTreeStand.Satin); s.Turned(foot - Vector3.up * .03f, Quaternion.identity, 10, brass, GreatTreeStand.Brass, (.020f, 0), (.034f, .016f), (.034f, .05f), (.018f, .07f)); }
            s.Turned(Vector3.up * 2.30f, Quaternion.identity, 12, brass, GreatTreeStand.Brass, (.018f, 0), (.045f, .025f), (.050f, .06f), (.030f, .10f), (.018f, .13f)); s.Turned(new Vector3(.53f, .34f, 0), Quaternion.identity, 8, new Color(1f, .62f, .24f), GreatTreeStand.Glass, (.028f, 0), (.040f, .05f), (.034f, .10f), (.006f, .13f)); return s;
        }
        static Shape Stand()
        {
            var s = new Shape(); for (int k = -1; k <= 1; k += 2) { s.Box(new Vector3(0, .5f, k * .30f), Quaternion.Euler(12 * k, 0, 0), new Vector3(.05f, .54f, .05f), .012f, oak, GreatTreeStand.Oak, 1, .3f); s.Box(new Vector3(0, .5f, k * .30f), Quaternion.Euler(-14 * k, 0, 0), new Vector3(.045f, .52f, .045f), .012f, oak * .85f, GreatTreeStand.Oak, 1, .6f); s.Turned(new Vector3(-.055f, .92f, k * .30f), Quaternion.Euler(0, 0, -90), 14, brass, GreatTreeStand.Brass, (.06f, 0), (.06f, .02f), (.03f, .03f)); }
            s.Box(new Vector3(0, .06f, 0), Quaternion.identity, new Vector3(.32f, .05f, .52f), .015f, oak * .7f, GreatTreeStand.Oak, 0, .8f); return s;
        }
        static Shape Drum()
        {
            // It turns round z. The rope lies on it in rings; the crank has a grip of red wood.
            var s = new Shape(); var q = Quaternion.Euler(90, 0, 0); s.Turned(Vector3.back * .27f, q, 20, oak * 1.1f, GreatTreeStand.Oak, (.04f, -.06f), (.04f, 0), (.17f, .002f), (.17f, .03f), (.115f, .032f), (.115f, .50f), (.17f, .502f), (.17f, .53f), (.04f, .532f), (.04f, .62f)); for (int k = 0; k < 11; k++) s.Turned(Vector3.back * (.21f - k * .0385f), q, 16, hemp * (.9f + .2f * Hash(k)), GreatTreeStand.Satin, (.112f, -.017f), (.134f, 0), (.112f, .017f));
            s.Box(new Vector3(0, .15f, .37f), Quaternion.identity, new Vector3(.022f, .18f, .014f), .006f, brass, GreatTreeStand.Brass); s.Turned(new Vector3(0, .31f, .37f), q, 12, red, GreatTreeStand.Satin, (.016f, 0), (.027f, .02f), (.030f, .08f), (.024f, .14f), (0, .155f)); return s;
        }
        static Shape Sack()
        {
            var s = new Shape(); s.Turned(Vector3.zero, Quaternion.identity, 16, new Color(.47f, .38f, .26f), GreatTreeStand.Velvet, (0, -.62f), (.13f, -.60f), (.185f, -.48f), (.175f, -.30f), (.12f, -.16f), (.055f, -.11f), (.085f, -.03f), (.07f, .01f), (0, .02f)); s.Turned(Vector3.down * .125f, Quaternion.identity, 12, hemp, GreatTreeStand.Satin, (.055f, 0), (.068f, .012f), (.055f, .026f)); return s;
        }

        // ---- every frame
        internal void Draw(double now, float dt, float clock)
        {
            var told = NativeCabaretClient.World?["hoist"]; if (!ReferenceEquals(told, from) && told is JArray a && a.Count >= 5) { from = told; was = (float)a[0]; pace = (float)a[1]; since = (ulong)a[2]; Rider = (int)a[3]; hands = (int)a[4]; }
            float gone = Mathf.Max(0, (float)(now - since / (double)NativeCabaretClient.TickHz)), to = Mathf.Clamp(was + pace * gone, Low, Top); height = Mathf.Abs(to - height) > 1.5f ? to : Mathf.Lerp(height, to, 1 - Mathf.Exp(-dt * 14)); float moved = height - before; before = height;
            // It swings a little when it starts and stops, and in the wind up there; on the snow it stands still.
            float free = Mathf.Clamp01((height - Low) * 1.6f); swingSpeed += (-swing * 7 - swingSpeed * .9f + (dt > 0 ? moved / dt * .5f : 0)) * dt; swing = Mathf.Clamp(swing + swingSpeed * dt, -.12f, .12f); basket.localPosition = Floor(height); basket.localRotation = Quaternion.Euler((swing * 26 + Mathf.Sin(clock * .9f) * 1.6f) * free, 0, Mathf.Sin(clock * 1.13f + 1) * 1.4f * free);
            // From the hoop over the basket to a pulley under the star, down behind the boughs to the drum, and the sack of sand that goes the other way.
            var hoop = basket.localPosition + basket.localRotation * Vector3.up * 2.42f; var pulley = new Vector3(-.42f, GreatTreeForm.Tall + .12f, 0); for (int k = 0; k < 9; k++) rope.SetPosition(k, Vector3.Lerp(hoop, pulley, k / 8f));
            var end = crankAt + new Vector3(-.12f, .92f, 0); /* (it hangs on the crank's side) */ float share = Mathf.InverseLerp(Low, Top, height); var weight = Vector3.Lerp(new Vector3(0, 12.2f, 1.0f), new Vector3(0, .9f, .92f), share); weight.x = -Mathf.Lerp(GreatTreeStand.Radius - .55f, GreatTreeForm.Envelope(weight.y - .5f) + .35f, Mathf.SmoothStep(0, 1, (weight.y - .9f) / 1.6f)); weight.z = Mathf.Lerp(crankAt.z, -1.0f, share < .5f ? 1 : 2 - 2 * share); sack.localPosition = weight; sack.localRotation = Quaternion.Euler(Mathf.Sin(clock * .8f + 2) * 2, 0, Mathf.Sin(clock * 1.07f) * 2);
            for (int k = 0; k < 6; k++) fall.SetPosition(k, Vector3.Lerp(pulley, weight, k / 5f)); for (int k = 0; k < 6; k++) { float t = (k + 1) / 6f; var p = Vector3.Lerp(weight + Vector3.down * .62f, end, t); p.y -= Mathf.Sin(t * Mathf.PI) * .12f; fall.SetPosition(6 + k, p); }
            // From afar a rope is a dotted line to the star: at rest it is drawn only for whoever stands by the tree.
            var view = Camera.main; bool seen = height > Low + .05f || view && Vector3.Distance(view.transform.position, tree.position) < 17; if (rope.enabled != seen) rope.enabled = fall.enabled = seen;
            drum.localRotation = Quaternion.Euler(0, 0, height / .125f * Mathf.Rad2Deg);
            if (!creak) { var go = new GameObject("The rope's voice"); go.transform.SetParent(drum, false); creak = go.AddMapSound(); creak.loop = true; creak.playOnAwake = false; creak.spatialBlend = 1; creak.rolloffMode = AudioRolloffMode.Linear; creak.minDistance = 2; creak.maxDistance = 22; creak.volume = 0; }
            bool turns = Mathf.Abs(pace) > .01f && dt > 0 && Mathf.Abs(moved) > 1e-4f; if (turns && !creak.isPlaying) { creak.clip = GoodsStage.Instance ? GoodsStage.Instance.Clip("tree_lever") : null; if (creak.clip) creak.Play(); } creak.pitch = .8f + .25f * Mathf.Abs(pace); creak.volume = Mathf.MoveTowards(creak.volume, turns ? .4f : 0, dt * 3); if (!turns && creak.volume <= 0 && creak.isPlaying) creak.Stop();
        }
        /// The middle of whoever stands in it, in the world (NativeRiderCenter): the very place the world holds him at, on this frame's height.
        internal bool Rides(int actor, out Vector3 center) { center = default; if (actor == 0 || actor != Rider) return false; center = tree.TransformPoint(Floor(height) + Vector3.up * 1.12f); return true; }

        // ---- keys
        internal bool Mine => Rider != 0 && Rider == CabaretNetwork.Actor; int asked; bool winds; float nextAsk;
        /// Close to it and with one's eyes on it.
        bool Meant { get { var cam = Camera.main; return Near(Floor(Low), 2.4f) && Vector3.Angle(cam.transform.forward, tree.TransformPoint(Floor(Low) + Vector3.up * .5f) - cam.transform.position) < 38; } }
        bool Near(Vector3 at, float reach) { var cam = Camera.main; if (!cam) return false; var to = tree.TransformPoint(at) - cam.transform.position; to.y = 0; return to.magnitude < reach; }
        internal bool AtCrank => !Mine && Near(crankAt, Reach) && Mathf.Abs(Camera.main.transform.position.y - tree.position.y) < 2.2f;
        /// In the basket the keys one walks with wind it: forward up, back down.
        internal void Keys()
        {
            if (!Mine) { asked = 0; if (winds && !AtCrank) { winds = false; GreatTree.Wind(0); } return; }
            winds = false; float y = SemiFunc.InputMovementY(); int way = y > .4f ? 1 : y < -.4f ? -1 : 0; if (way != asked && Time.unscaledTime >= nextAsk) { asked = way; nextAsk = Time.unscaledTime + .12f; GreatTree.Wind(way); }
        }
        internal string Hint()
        {
            if (Mine) return (Down ? L.T("Выйти из корзины") : L.T("Спуститься и выйти")) + " · " + L.T("вперёд — вверх, назад — вниз"); if (Rider == 0 && Down && Meant) return L.T("Встать в корзину: поднимет к верхним веткам");
            return AtCrank && (Rider != 0 || winds) ? winds ? L.T("Отпустить ворот") : height > Top - .1f ? L.T("Крутить ворот: опустить друга") : L.T("Крутить ворот: поднять друга") : null;
        }
        internal bool Press()
        {
            if (Mine) { GreatTree.Alight(); return true; } if (Rider == 0 && Down && Meant) { GreatTree.Board(); return true; }
            if (!AtCrank || Rider == 0 && !winds) return false; winds = !winds; GreatTree.Wind(!winds ? 0 : height > Top - .1f ? -1 : 1); return true;
        }
    }
}
