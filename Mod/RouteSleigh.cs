using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        // (2.34.44, owner: «поправь мужика на повозке который переезжает дорогу») The sleigh of the level crossing, its horse and
        // its coachman: one skinned mesh in the one inlay material, so one draw for all of it (it was some twenty, with the
        // coachman a villager stood upright on the seat). The horse and the sleigh are two bodies: each stands on the road where
        // it is, and the shafts and the reins, weighted to both, stretch between them. In the rig's rest pose z runs forward,
        // y 0 is the road.
        internal sealed class Team
        {
            internal Transform Root, Sleigh, Horse, Head, Tail, Torso, Face, Reins, ArmL, ArmR, HandL, HandR;
            internal readonly Transform[] Hip = new Transform[4], Knee = new Transform[4];
            internal SkinnedMeshRenderer Skin;
            // The four hooves: near and off, fore and hind. A trot moves the diagonal pairs together.
            const float Leg = .98f, Swing = 21;
            float gait, lean, brake, nod, look, lift, greet, wasV; int slot = int.MinValue;
            internal bool Seen => Skin && Skin.isVisible;

            /// <param name="v">metres a second</param><param name="turn">degrees a second, to the right</param>
            /// <param name="gaze">where the coachman looks, in the world</param>
            internal void Move(float t, float dt, float v, float turn, Vector3 gaze, bool person, bool train)
            {
                float pace = Mathf.Clamp01(v / 1.3f), ease = 1 - Mathf.Exp(-5 * dt);
                gait = Mathf.Repeat(gait + v * dt / 1.44f * 2 * Mathf.PI, 2 * Mathf.PI);
                float swing = Swing * Mathf.Deg2Rad * pace;
                for (int k = 0; k < 4; k++)
                {
                    bool front = k < 2, left = k % 2 == 0;
                    // In the first half of its turn the hoof is on the snow and goes back at the horse's own speed; then it is
                    // lifted, bent, and brought forward.
                    float phase = gait + (front == left ? 0 : Mathf.PI), air = Mathf.Max(0, -Mathf.Cos(phase));
                    Hip[k].localRotation = Quaternion.Euler(swing * Mathf.Sin(phase) * Mathf.Rad2Deg - (front ? 10 : 3) * air * pace, 0, 0);
                    Knee[k].localRotation = Quaternion.Euler((front ? 58 : 44) * air * pace, 0, 0);
                }
                // The planted pair carries the body: it sinks as far as their slant shortens them.
                float sink = Leg * (1 - Mathf.Cos(swing * Mathf.Sin(gait)));
                Horse.localPosition -= Horse.localRotation * Vector3.up * sink;
                bool standing = v < .15f;
                nod = Mathf.Lerp(nod, standing && train ? -11 : standing ? 3 : -3, ease * .5f);
                Head.localRotation = Quaternion.Euler(nod + (standing ? 3.2f * Mathf.Sin(t * .8f) : 3.6f * pace * Mathf.Sin(gait * 2 + .6f)), standing ? 7 * Mathf.Sin(t * .31f) * Mathf.Sin(t * .13f) : Mathf.Clamp(turn * .16f, -9, 9), 0);
                Tail.localRotation = Quaternion.Euler(9 * pace + 3 * Mathf.Sin(t * 1.1f), 0, (standing ? 9 : 5) * Mathf.Sin(t * 1.7f) * Mathf.Sin(t * .43f));

                // The coachman gives with the sleigh: outward in a turn, back when it starts, forward when it stops.
                float a = dt > 0 ? Mathf.Clamp((v - wasV) / dt, -2, 2) : 0; wasV = v;
                brake = Mathf.Lerp(brake, -a * 5.5f, ease * .5f); lean = Mathf.Lerp(lean, Mathf.Clamp(turn * v * .075f, -9, 9), ease * .5f);
                float bob = pace * 1.3f * Mathf.Sin(gait * 2);
                Torso.localRotation = Quaternion.Euler(brake + bob + .6f * Mathf.Sin(t * 1.3f), 0, lean);
                var to = gaze - Face.position; to = Torso.InverseTransformDirection(to);
                float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg; bool behind = Mathf.Abs(yaw) > 105; yaw = behind ? 0 : Mathf.Clamp(yaw, -72, 72);
                look = Mathf.LerpAngle(look, yaw, ease * .6f);
                lift = Mathf.Lerp(lift, behind ? 0 : Mathf.Clamp(-Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, -18, 18), ease * .6f);
                Face.localRotation = Quaternion.Euler(lift - brake * .6f, look, -lean * .7f);

                // He raises his hat hand to a guest near by, and waves the train past while he waits for it: at most once in
                // nine seconds, in the clock's own slots.
                int now = Mathf.FloorToInt(t / 9); float into = t - now * 9;
                if (now != slot && into < 1.2f && (person && !behind || train && standing)) { slot = now; }
                bool up = now == slot && into > .1f && into < 3.1f;
                greet = Mathf.MoveTowards(greet, up ? 1 : 0, dt / .55f);
                float g = greet * greet * (3 - 2 * greet), wave = Mathf.Sin(t * 8.5f) * g;
                float rein = 2.2f * pace * Mathf.Sin(gait * 2 + .4f);
                ArmL.localRotation = Quaternion.Euler(rein, 0, 0);
                HandL.localRotation = Quaternion.Euler(-rein * .6f, 0, 0);
                ArmR.localRotation = Quaternion.Slerp(Quaternion.Euler(rein, 0, 0), Quaternion.Euler(-96, 34, 0), g);
                HandR.localRotation = Quaternion.Slerp(Quaternion.Euler(-rein * .6f, 0, 0), Quaternion.Euler(-12, 0, 16 * wave), g);
                Reins.localRotation = Quaternion.Euler(-rein * .7f, 0, 0);
            }
        }

        // Shapes with the bones they hang on, gathered into one skin.
        sealed class Rig
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); readonly List<Vector2> u = new List<Vector2>(); readonly List<int> t = new List<int>();
            readonly List<BoneWeight> w = new List<BoneWeight>(); readonly List<Transform> bones = new List<Transform>(); readonly List<Matrix4x4> rest = new List<Matrix4x4>();
            readonly Transform root; readonly EstateLife craft;
            internal Rig(Transform root, EstateLife craft) { this.root = root; this.craft = craft; }
            internal Transform Bone(string name, Transform parent, Vector3 at)
            {
                var b = new GameObject(name).transform; b.SetParent(parent, false); b.localPosition = root == parent ? at : parent.InverseTransformPoint(root.TransformPoint(at));
                bones.Add(b); rest.Add(b.worldToLocalMatrix * root.localToWorldMatrix); return b;
            }
            /// `share`: how much of a vertex goes with `other` rather than with `bone`.
            internal void Add(Transform bone, float bottom, float top, Shape s, Vector3 offset = default, Transform other = null, Func<Vector3, float> share = null)
            {
                craft.InlayUV(s, bottom, top); int first = v.Count, one = bones.IndexOf(bone), two = other ? bones.IndexOf(other) : 0;
                foreach (var p in s.V)
                {
                    v.Add(p + offset); float k = other ? Mathf.Clamp01(share(p + offset)) : 0; bool most = k > .5f;
                    w.Add(new BoneWeight { boneIndex0 = most ? two : one, weight0 = most ? k : 1 - k, boneIndex1 = most ? one : two, weight1 = most ? 1 - k : k });
                }
                n.AddRange(s.N); u.AddRange(s.U); foreach (int i in s.T[Inlay]) t.Add(first + i);
            }
            internal SkinnedMeshRenderer Bake(string name)
            {
                var mesh = new Mesh { name = name }; craft.owned.Add(mesh);
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, u); mesh.SetTriangles(t, 0); mesh.boneWeights = w.ToArray(); mesh.bindposes = rest.ToArray(); mesh.RecalculateBounds();
                var box = mesh.bounds; box.Expand(1.6f); mesh.UploadMeshData(true);
                var skin = new GameObject(name).AddComponent<SkinnedMeshRenderer>(); skin.transform.SetParent(root, false);
                skin.rootBone = root; skin.bones = bones.ToArray(); skin.sharedMesh = mesh; skin.localBounds = box; skin.quality = SkinQuality.Bone2;
                skin.sharedMaterial = craft.paints[Inlay]; skin.shadowCastingMode = ShadowCastingMode.Off; skin.lightProbeUsage = LightProbeUsage.Off; skin.reflectionProbeUsage = ReflectionProbeUsage.Off;
                return skin;
            }
        }

        internal Team Sleigh(Transform parent)
        {
            MakeEnamel();
            var team = new Team { Root = parent }; var rig = new Rig(parent, this);
            var sleigh = team.Sleigh = rig.Bone("Sleigh", parent, V(0, 0, -1.2f)); var horse = team.Horse = rig.Bone("Horse", parent, V(0, 0, .87f));
            SleighBody(rig, sleigh); Load(rig, sleigh); Horse(rig, team); Tack(rig, team); Coachman(rig, team);
            team.Skin = rig.Bake("Sleigh and coachman");
            return team;
        }

        static void SleighBody(Rig rig, Transform bone)
        {
            var s = new Shape();
            s.Box(Oak, V(0, .46f, -1.23f), V(1.1f, .15f, 1.64f));
            s.Box(Velvet, V(0, .545f, -1.24f), V(1.11f, .088f, 1.64f));
            s.Box(Pine, V(0, .84f, -1.95f), V(1.16f, .66f, .145f));
            s.Box(Gold, V(0, 1.17f, -1.95f), V(1.17f, .057f, .15f));
            // The dashboard curls up before his boots.
            s.Box(Red, V(0, .70f, -.43f), V(1.12f, .40f, .07f)); s.Box(Gold, V(0, .905f, -.43f), V(1.13f, .035f, .09f));
            for (int side = -1; side <= 1; side += 2)
            {
                var runner = X * (side * .47f);
                Rod(s, Gold, runner + V(0, .05f, -2.14f), runner + V(0, .05f, -.22f), .049f);
                var p = runner + V(0, .05f, -.22f);
                for (int j = 1; j <= 10; j++)
                {
                    float a = j * .44f; var q = runner + V(0, .224f - .174f * Mathf.Cos(a), -.22f + .174f * Mathf.Sin(a));
                    Rod(s, Gold, p, q, .048f); p = q;
                }
                for (int j = 0; j < 3; j++) { var foot = runner + V(0, .045f, -.59f - j * .64f); Rod(s, Oak, foot, foot + V(0, .41f, -.13f), .065f); }
                s.Box(Red, V(.537f * side, .68f, -1.21f), V(.117f, .42f, 1.61f));
                for (int j = 0; j < 5; j++) Gem(s, Gold, V(0, .69f, -.6f - .28f * j) + X * .599f * side, .023f, .051f, .051f);
                Rod(s, Gold, V(.54f * side, .89f, -2), V(.54f * side, .89f, -.41f), .044f);
                Lantern(s, V(.54f * side, .924f, -.57f), .33f);
            }
            // The coachman's box.
            s.Box(Oak, V(0, .70f, -1.36f), V(.96f, .22f, .40f)); s.Box(Velvet, V(0, .835f, -1.36f), V(.94f, .06f, .42f));
            rig.Add(bone, 0, 1.2f, s);
        }

        // Presents and the post behind him, and what the evening has snowed on it all.
        static void Load(Rig rig, Transform bone)
        {
            var s = new Shape();
            void Gift(Vector3 at, float w, float h, float d, string paper, string ribbon)
            {
                s.Box(paper, at + Y * (h / 2), V(w, h, d)); s.Box(ribbon, at + Y * (h / 2 + .004f), V(w * .17f, h + .012f, d + .012f)); s.Box(ribbon, at + Y * (h / 2 + .004f), V(w + .012f, h + .012f, d * .17f));
            }
            Gift(V(-.33f, .59f, -1.72f), .34f, .36f, .27f, Pine, Gold); Gift(V(-.30f, .95f, -1.73f), .24f, .17f, .20f, Red, Cream); Gift(V(.02f, .59f, -1.73f), .28f, .25f, .25f, Rose, Cream);
            // A post sack tied at the neck.
            Gem(s, Fleece, V(.34f, .76f, -1.71f), .19f, .21f, .15f, 10); Rod(s, Fleece, V(.34f, .91f, -1.71f), V(.36f, 1.08f, -1.72f), .10f, .045f); Gem(s, Fleece, V(.365f, 1.10f, -1.72f), .075f, .05f, .07f); Rod(s, Gold, V(.352f, 1.005f, -1.716f), V(.357f, 1.035f, -1.718f), .078f);
            rig.Add(bone, .5f, 1.25f, s);
            var snow = new Shape();
            // Soft low banks: along the back board, on the rails behind him, on the topmost parcels.
            Sweep(snow, Hoar, V(-.58f, 1.195f, -1.95f), V(0, .012f, 0), V(.58f, 1.195f, -1.95f), Z, .085f, .038f, .35f, .25f, 12, 8, true);
            foreach (int side in new[] { -1, 1 }) Sweep(snow, Hoar, V(.54f * side, .93f, -1.93f), V(0, .006f, 0), V(.54f * side, .925f, side < 0 ? -1.18f : -1.04f), X, .058f, .026f, .4f, 0, 9, 8, true);
            Gem(snow, Hoar, V(-.30f, 1.122f, -1.73f), .125f, .034f, .105f, 10); Gem(snow, Hoar, V(-.40f, .953f, -1.63f), .09f, .022f, .05f, 8); Gem(snow, Hoar, V(.02f, .845f, -1.75f), .14f, .032f, .115f, 10); Gem(snow, Hoar, V(.37f, 1.142f, -1.72f), .072f, .026f, .066f, 8);
            for (int side = -1; side <= 1; side += 2) Gem(snow, Hoar, V(.54f * side, .924f + .33f, -.57f), .062f, .026f, .062f, 6);
            rig.Add(bone, .8f, 1.27f, snow);
        }

        static void Horse(Rig rig, Team team)
        {
            var body = team.Horse; int k = 0;
            foreach (int j in new[] { 1, -1 }) for (int side = -1; side <= 1; side += 2, k++)
                {
                    var hip = V(side * .181f, 1.01f, .85f + j * .445f + side * .02f); var knee = hip + V(0, -.456f, j == 1 ? .030f : -.115f); var fetlock = hip + V(0, -.892f, j == 1 ? -.010f : -.040f);
                    var upper = team.Hip[k] = rig.Bone("Hip " + k, body, hip); var lower = team.Knee[k] = rig.Bone("Knee " + k, upper, knee);
                    var s = new Shape(); Gem(s, Bay, hip, .174f, .265f, .194f); Rod(s, Bay, hip, knee, .147f, .069f); Gem(s, Bay, knee, .080f); rig.Add(upper, .1f, 1.5f, s);
                    s = new Shape(); Gem(s, Coal, knee, .070f); Rod(s, Bay, knee, fetlock, .070f, .055f); Rod(s, Cream, fetlock + Y * .142f, fetlock, .079f, .068f); Rod(s, Ink, fetlock, fetlock + V(0, -.119f, .028f), .077f, .103f); rig.Add(lower, -.5f, 1.2f, s);
                }
            var b = new Shape();
            Gem(b, Bay, V(0, 1.059f, .87f), .357f, .398f, .827f, 16);
            Gem(b, Bay, V(0, 1.10f, .40f), .315f, .345f, .36f, 14); Gem(b, Bay, V(0, 1.10f, 1.30f), .305f, .36f, .33f, 14);
            rig.Add(body, .55f, 1.55f, b);
            b = new Shape(); Gem(b, Red, V(0, 1.269f, .821f), .363f, .218f, .486f, 14);
            // The girth and the little terrets the reins run through.
            foreach (int side in new[] { -1, 1 }) { Rod(b, Ink, V(.10f * side, 1.475f, 1.02f), V(.10f * side, 1.545f, 1.02f), .014f); Gem(b, Gold, V(.10f * side, 1.55f, 1.02f), .026f); }
            rig.Add(body, .9f, 1.6f, b);
            var tail = team.Tail = rig.Bone("Tail", body, V(0, 1.299f, .20f)); var hair = new Shape();
            Sweep(hair, Coal, V(0, 1.30f, .24f), V(0, .07f, -.10f), V(.03f, .50f, .06f), X, .105f, .085f, .35f, .1f, 9, 8, true); rig.Add(tail, .4f, 1.5f, hair);
            var at = V(0, 1.21f, 1.242f); var head = team.Head = rig.Bone("Horse head", body, at); var h = new Shape();
            Rod(h, Bay, O, V(0, .605f, .211f), .291f, .175f, 14); Rod(h, Red, Y * .146f + Z * .05f, V(0, .24f, .081f), .274f, .259f, 14);
            for (int i = 0; i < 6; i++) Gem(h, Coal, V(0, .16f + i * .11f, -.169f + i * .045f), .108f, .150f, .140f);
            Gem(h, Bay, V(0, .641f, .252f), .202f, .234f, .242f, 12); Rod(h, Bay, V(0, .689f, .305f), V(0, .421f, .677f), .167f, .124f, 12);
            Rod(h, Gold, V(0, .488f, .563f), V(0, .463f, .603f), .153f, .145f); Gem(h, Coal, V(0, .409f, .678f), .141f, .124f, .128f); Rod(h, Cream, V(0, .82f, .421f), V(0, .58f, .624f), .053f, .026f);
            Gem(h, Coal, V(0, .86f, .30f), .07f, .12f, .10f);
            for (int i = -1; i <= 1; i += 2)
            {
                Rod(h, Bay, V(.111f * i, .772f, .176f), V(.152f * i, 1.056f, .119f), .083f, 0, 7);
                Gem(h, Ink, V(.169f * i, .695f, .383f), .043f); Gem(h, Cream, V(.199f * i, .704f, .404f), .012f); Gem(h, Gold, V(.26f * i, .183f, .064f), .055f);
                Rod(h, Ink, V(.192f * i, .766f, .218f), V(.149f * i, .474f, .581f), .017f); Rod(h, Red, V(.192f * i, .766f, .218f), V(.216f * i, .372f, .037f), .017f);
                Hoop(h, Gold, V(.153f * i, .474f, .58f), Y * .043f, Z * .043f, .01f, 12); Gem(h, Ink, V(.081f * i, .449f, .771f), .022f, .035f, .021f);
            }
            rig.Add(head, -.15f, 1.05f, h, at);
        }

        static void Tack(Rig rig, Team team)
        {
            // Shafts and traces: the hind ends are the sleigh's, the fore ends the horse's, and what lies between gives.
            float Along(Vector3 p) => Mathf.InverseLerp(-.40f, 1.0f, p.z); var s = new Shape();
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 Shaft(float f) => Vector3.Lerp(V(.46f * side, .58f, -.51f), V(.40f * side, .91f, 1.35f), f) + X * (side * .035f * Mathf.Sin(f * Mathf.PI));
                for (int i = 0; i < 8; i++) Rod(s, Oak, Shaft(i / 8f), Shaft((i + 1) / 8f), .041f, .041f, 8);
                Rod(s, Ink, V(.40f * side, .91f, 1.35f), V(.246f * side, 1.37f, 1.29f), .030f, .030f, 6);
                Vector3 Trace(float f) => Vector3.Lerp(V(.30f * side, 1.22f, 1.25f), V(.51f * side, .88f, -.45f), f) - Y * (.06f * Mathf.Sin(f * Mathf.PI)) + X * (side * .09f * Mathf.Sin(f * Mathf.PI));
                for (int i = 0; i < 8; i++) Rod(s, Ink, Trace(i / 8f), Trace((i + 1) / 8f), .014f, .014f, 5);
            }
            rig.Add(team.Sleigh, .4f, 1.4f, s, default, team.Horse, Along);
            // The reins: from the bit over the terrets on its back to his hands.
            var hands = V(0, 1.17f, -.88f); team.Torso = rig.Bone("Coachman", team.Sleigh, V(0, .90f, -1.40f)); team.Reins = rig.Bone("Reins", team.Torso, V(0, 1.38f, -1.38f));
            var fore = new Shape(); var aft = new Shape();
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 bit = V(.160f * side, 1.684f, 1.822f), ring = V(.10f * side, 1.555f, 1.02f), hand = hands + X * (.075f * side);
                for (int i = 0; i < 7; i++) { Vector3 P(float f) => Vector3.Lerp(ring, bit, f) - Y * (.07f * Mathf.Sin(f * Mathf.PI)) + X * (side * .16f * Mathf.Sin(f * Mathf.PI)); Rod(fore, Ink, P(i / 7f), P((i + 1) / 7f), .012f, .012f, 5); }
                for (int i = 0; i < 10; i++) { Vector3 P(float f) => Vector3.Lerp(hand, ring, f) - Y * (.075f * Mathf.Sin(f * Mathf.PI)); Rod(aft, Ink, P(i / 10f), P((i + 1) / 10f), .012f, .012f, 5); }
                // The slack hangs over his knees.
                Rod(aft, Ink, hand, hand + V(-.03f * side, -.12f, .02f), .012f, .012f, 5);
            }
            rig.Add(team.Horse, 1, 2, fore, default, team.Head, p => Mathf.InverseLerp(1.05f, 1.80f, p.z));
            rig.Add(team.Reins, 1, 2, aft, default, team.Horse, p => Mathf.InverseLerp(-.86f, .98f, p.z));
        }

        static void Coachman(Rig rig, Team team)
        {
            // His legs under a lap robe: they are the sleigh's.
            var s = new Shape();
            for (int side = -1; side <= 1; side += 2)
            {
                Rod(s, Slate, V(.115f * side, .93f, -1.36f), V(.135f * side, .95f, -.96f), .105f, .088f); Rod(s, Slate, V(.135f * side, .95f, -.96f), V(.135f * side, .70f, -.86f), .088f, .075f);
                Rod(s, Coal, V(.135f * side, .78f, -.885f), V(.135f * side, .63f, -.85f), .088f, .082f); Sweep(s, Coal, V(.135f * side, .635f, -.90f), V(0, .015f, 0), V(.145f * side, .628f, -.66f), X, .075f, .050f, .75f, .45f, 5, 8, true);
            }
            rig.Add(team.Sleigh, .55f, 1.1f, s);
            s = new Shape(); var fold = new List<Vector3[]>();
            foreach (var (y, z) in new[] { (1.06f, -1.30f), (1.075f, -1.12f), (1.055f, -.93f), (.97f, -.845f), (.84f, -.80f) })
            {
                var row = new Vector3[9]; for (int i = 0; i < 9; i++) { float f = i / 4f - 1; row[i] = V(f * (.30f + .02f * Mathf.Sin(z * 40)), y - .13f * f * f * f * f - .012f * Mathf.Cos(f * 9), z); }
                fold.Add(row);
            }
            for (int j = 0; j + 1 < fold.Count; j++) for (int i = 0; i < 8; i++)
                {
                    string cloth = (i + j) % 2 == 0 ? Pine : Red; if (j == fold.Count - 2) cloth = Cream;
                    s.Quad(cloth, fold[j][i], fold[j + 1][i], fold[j + 1][i + 1], fold[j][i + 1]); s.Quad(cloth, fold[j][i + 1], fold[j + 1][i + 1], fold[j + 1][i], fold[j][i]);
                }
            rig.Add(team.Sleigh, .75f, 1.15f, s);
            // A sheepskin coat, its collar and hem of fleece, a red sash and scarf.
            s = new Shape();
            Sweep(s, Fleece, V(0, .86f, -1.40f), V(0, 0, .015f), V(0, 1.50f, -1.415f), X, .245f, .185f, .98f, .56f, 9, 14);
            foreach (int side in new[] { -1, 1 }) Gem(s, Fleece, V(.205f * side, 1.385f, -1.41f), .105f, .10f, .105f, 10);
            Sweep(s, Red, V(0, 1.03f, -1.398f), O, V(0, 1.115f, -1.40f), X, .262f, .202f, .97f, .97f, 2, 14); Rod(s, Red, V(-.15f, 1.07f, -1.22f), V(-.175f, .93f, -1.18f), .030f, .036f, 6);
            Sweep(s, Cream, V(0, 1.115f, -1.215f), V(0, 0, .012f), V(0, 1.42f, -1.275f), X, .034f, .022f, .8f, .8f, 4, 8);
            rig.Add(team.Torso, .75f, 1.6f, s);
            s = new Shape(); Hoop(s, Cream, V(0, 1.475f, -1.40f), X * .135f, Z * .125f, .048f, 14); Hoop(s, Red, V(0, 1.525f, -1.392f), X * .098f, Z * .10f, .044f, 14); Rod(s, Red, V(.05f, 1.50f, -1.285f), V(.075f, 1.27f, -1.205f), .034f, .044f, 6); Rod(s, Cream, V(.074f, 1.285f, -1.21f), V(.077f, 1.255f, -1.20f), .046f, .046f, 6);
            rig.Add(team.Torso, 1.2f, 1.6f, s);
            // His face: weathered, a grey beard, a fur hat with the flaps tied up and a little snow on it.
            var neck = V(0, 1.54f, -1.40f); var face = team.Face = rig.Bone("Coachman's head", team.Torso, neck); s = new Shape();
            Gem(s, Skin, neck + V(0, .125f, .012f), .098f, .130f, .108f, 12); Gem(s, Skin, neck + V(0, .118f, .122f), .021f, .027f, .025f); foreach (int side in new[] { -1, 1 }) { Gem(s, Coal, neck + V(.037f * side, .148f, .106f), .0125f, .015f, .010f, 6); Gem(s, Skin, neck + V(.055f * side, .108f, .088f), .030f, .024f, .024f); }
            rig.Add(face, 1.52f, 1.80f, s);
            s = new Shape(); Gem(s, Hoar, neck + V(0, .040f, .068f), .086f, .082f, .070f, 10); Gem(s, Hoar, neck + V(0, -.035f, .088f), .052f, .068f, .042f, 8);
            foreach (int side in new[] { -1, 1 }) { Rod(s, Hoar, neck + V(.004f * side, .092f, .124f), neck + V(.060f * side, .078f, .104f), .017f, .006f, 6); Gem(s, Hoar, neck + V(.038f * side, .173f, .103f), .024f, .009f, .012f, 6); }
            rig.Add(face, 1.45f, 1.75f, s);
            s = new Shape(); Sweep(s, Slate, neck + V(0, .20f, -.006f), O, neck + V(0, .318f, -.012f), X, .112f, .120f, .98f, .74f, 5, 12); Sweep(s, Fleece, neck + V(0, .172f, 0), O, neck + V(0, .262f, -.002f), X, .134f, .142f, .90f, .94f, 4, 14);
            // The flaps lie up against the crown, tied over it.
            foreach (int side in new[] { -1, 1 }) Sweep(s, Fleece, neck + V(.122f * side, .185f, -.012f), V(.010f * side, 0, 0), neck + V(.090f * side, .325f, -.014f), Z, .066f, .024f, .8f, .55f, 4, 8);
            Gem(s, Gold, neck + V(0, .222f, .140f), .016f, .016f, .007f, 8);
            s = new Shape(); Gem(s, Hoar, neck + V(.004f, .318f, -.014f), .080f, .024f, .086f, 10); rig.Add(face, 1.80f, 1.9f, s);
            // Arms bent to the reins; mittens.
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 shoulder = V(.215f * side, 1.385f, -1.40f), elbow = V(.290f * side, 1.145f, -1.235f), wrist = V(.115f * side, 1.175f, -.965f), palm = V(.080f * side, 1.175f, -.895f);
                var arm = rig.Bone(side < 0 ? "Left arm" : "Right arm", team.Torso, shoulder); var hand = rig.Bone(side < 0 ? "Left hand" : "Right hand", arm, elbow);
                if (side < 0) { team.ArmL = arm; team.HandL = hand; } else { team.ArmR = arm; team.HandR = hand; }
                s = new Shape(); Rod(s, Fleece, shoulder, elbow, .092f, .076f); Gem(s, Fleece, elbow, .076f); rig.Add(arm, .95f, 1.6f, s);
                s = new Shape(); Rod(s, Fleece, elbow, wrist, .075f, .066f); Rod(s, Cream, Vector3.Lerp(elbow, wrist, .84f), wrist, .078f, .078f); Gem(s, Red, palm, .050f, .054f, .062f, 10); Gem(s, Red, palm + V(-.030f * side, .038f, -.004f), .022f, .034f, .024f, 6); rig.Add(hand, .95f, 1.4f, s);
            }
        }
    }
}
