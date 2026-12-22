using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using K = StarlightCabaret.QuestReplaceKit;

namespace StarlightCabaret
{
    // Four shuttles share one escapement. The server sends sweep endpoints and catches;
    // the meter and the HUD use the same fractional server clock between snapshots.
    internal sealed class QuestLoom
    {
        const float Travel = 1.94f;
        static readonly Quaternion Front = Quaternion.identity, Up = Quaternion.Euler(-90, 0, 0),
            Across = Quaternion.Euler(0, 90, 0), Diamond = Quaternion.Euler(0, 0, 45);
        static readonly Color Mint = RGB(0x75f7d3), Gold = RGB(0xffc34d), Ivory = RGB(0xffefd3),
            Coral = RGB(0xff7659), Dim = RGB(0x244155);
        static readonly Color[] Silk = { Mint, RGB(0x81c6ff), RGB(0xd6a6ff), RGB(0xffb67d) };
        static Color RGB(int hex) => new Color((hex >> 16) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f);
        static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
        static Vector3 Point(JToken p) => P((float)p[0], (float)p[1], (float)p[2]);
        static float At(float t) => (t - .5f) * Travel;

        sealed class Station
        {
            internal Vector3 Face, Guide, Eye;
            internal Transform Button, Needle, Band, Core, Pulse, Inlay;
            internal readonly Transform[] Reels = new Transform[2];
            internal TextMeshPro Owner, Prompt;
            internal Material Lamp;
            internal int Assignment = -1, Verdict, Message = -1;
            internal bool Mine;
            internal float Struck = -50;
        }

        // Fixed parts of all four cabinets, the loom and its take-up rollers share
        // six material batches. Moving trim is separate from the fixed paintwork.
        sealed class Casting
        {
            internal readonly QuestKit Blue = new(), Ink = new(), Brass = new(), Edge = new(), Copper = new(), Scale = new();
            internal void Finish(QuestLoom loom)
            {
                void Coat(QuestKit k, string name, int hex, float metal, float glow)
                {
                    Color c = RGB(hex);
                    k.Make(loom.root, K.Lit(c, metal, .49f, c * glow, loom.owned), name, loom.owned);
                }
                Coat(Blue, "Midnight enamel", 0x1c425d, .19f, .42f);
                Coat(Ink, "Inlaid scales", 0x0a1f34, .13f, .29f);
                Coat(Brass, "Hammered brass", 0xc79049, .56f, .28f);
                Coat(Edge, "Burnished edges", 0xf2d395, .49f, .48f);
                Coat(Copper, "Copper shafts", 0xbf6742, .58f, .25f);
                Coat(Scale, "Ivory calibrations", 0xf4ead1, .08f, .59f);
            }
        }

        readonly List<UnityEngine.Object> owned;
        readonly Transform root;
        readonly Station[] stations = new Station[4];
        readonly TMP_FontAsset font;
        readonly Material band, core, jade, ivory, rim, ink;
        readonly Cloth cloth;
        readonly ParticleSystem sparks;
        readonly K.Emitter voice, ticks;
        ulong begun;
        long attempt = -1, eventTick = -1;
        int caught, steps, mark;
        bool live;

        Material Light(Color c)
        {
            return K.Lit(c, .08f, .32f, c * .83f, owned);
        }

        Transform Part(QuestKit mesh, Material material, string name, Vector3 pos)
        {
            var t = mesh.Make(root, material, name, owned).transform;
            t.localPosition = pos;
            return t;
        }

        TextMeshPro Label(Transform parent, string name, Vector3 local, float width, float height, float size)
        {
            var t = K.Text(parent, name, parent.TransformPoint(local), parent.rotation,
                new Vector2(width, height), size, Ivory, font, owned);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.richText = false;
            return t;
        }

        internal QuestLoom(Transform holder, JObject room, List<UnityEngine.Object> owned, TMP_FontAsset font)
        {
            this.owned = owned;
            this.font = font;
            root = new GameObject("Aurora loom").transform;
            root.SetParent(holder, false);
            root.position = Point(room["center"]);
            owned.Add(root.gameObject);
            voice = new K.Emitter(root, root.position, 15);
            ticks = new K.Emitter(root, root.position, 11);
            band = Light(RGB(0xe89c37));
            core = Light(RGB(0xffe7ac));
            jade = Light(Mint);
            ivory = Light(Ivory);
            rim = K.Lit(RGB(0xc79049), .54f, .53f, RGB(0x432615), owned);
            ink = K.Lit(RGB(0x061523), .2f, .32f, Color.black, owned);
            var frame = new Casting();
            for (int i = 0; i < stations.Length; i++)
            {
                var at = Point(room["puzzle"]["buttons"][i]) - root.position;
                var s = stations[i] = new Station { Face = at, Lamp = Light(Dim) };
                Cabinet(frame, s, i);
                Meter(s, i);
            }
            Loom(frame);
            frame.Finish(this);
            cloth = new Cloth(this);
            sparks = MakeSparks();
            Reset();
        }

        void Cabinet(Casting f, Station s, int index)
        {
            var a = s.Face;
            Vector3 Q(float x, float y, float z) => a + P(x, y, z);
            // The base sits on the server's 2.45 x .65 footprint. The gauge and
            // numbered hand press are directly above its front edge.
            f.Blue.Box(Q(0, -.765f, .35f), P(2.38f, .84f, .59f));
            f.Ink.Box(Q(0, -.785f, .047f), P(2.08f, .537f, .03f));
            f.Brass.Box(Q(0, -1.197f, .35f), P(2.45f, .106f, .65f));
            f.Brass.Box(Q(0, -.354f, .35f), P(2.45f, .108f, .65f));
            f.Edge.Box(Q(0, -.329f, .024f), P(2.424f, .018f, .013f));
            f.Copper.Box(Q(0, -.446f, .05f), P(2.34f, .035f, .016f));
            var yarn = new QuestKit();
            // The bobbin's silk passes over and under the brass warp on the apron.
            for (int j = -8; j <= 8; j++)
            {
                float h = .096f + .31f * Mathf.Abs(Mathf.Cos(j * .66f));
                f.Brass.Box(Q(j * .109f, -.785f, .018f), P(.019f, h, .021f));
                f.Edge.Box(Q(j * .109f, -.785f + h * .5f, .008f), P(.035f, .035f, .015f), Diamond);
                yarn.Box(Q(j * .109f, -.785f - h * .5f, .008f), P(.036f, .036f, .015f), Diamond);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                var path = new Vector3[33];
                for (int k = 0; k < path.Length; ++k)
                {
                    float j = (k-16)*.5f;
                    path[k] = Q(j*.109f,-.785f+side*.129f*Mathf.Cos(j*.66f),
                        .016f+side*.022f*Mathf.Cos(Mathf.PI*j));
                }
                yarn.Tube(path,.009f,5);
            }

            f.Blue.Box(Q(0, .216f, .252f), P(2.25f, 1.03f, .39f));
            f.Ink.Box(Q(0, .382f, .048f), P(2.076f, .368f, .047f));
            f.Brass.Box(Q(0, .755f, .217f), P(2.14f, .069f, .37f));
            f.Edge.Box(Q(0, .775f, .027f), P(2.12f, .019f, .022f));

            // From behind the loom the spool feeds over a fluted brass backplate.
            // Rivets, vents and the twin doors use the front's existing mesh batches.
            f.Brass.Box(Q(0,.215f,.451f), P(2.13f,.90f,.018f));
            f.Ink.Box(Q(0,.215f,.464f), P(2.06f,.83f,.018f));
            for (int k=-8; k<=8; ++k)
            {
                float height = .28f+.31f*Mathf.Abs(Mathf.Cos(k*.59f));
                f.Copper.Box(Q(k*.105f,.215f,.477f),P(.041f,height,.018f));
                f.Edge.Box(Q(k*.105f,.215f+height*.5f,.489f),P(.044f,.044f,.013f),Diamond);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                f.Brass.Box(Q(side*.566f,-.776f,.65f),P(1.08f,.63f,.019f));
                f.Blue.Box(Q(side*.566f,-.776f,.662f),P(1.012f,.57f,.018f));
                f.Copper.Cylinder(Q(side*.162f,-.776f,.681f),Front,.057f,.034f);
                f.Edge.Cylinder(Q(side*.162f,-.776f,.703f),Front,.029f,.018f,8);
                foreach (float y in new[] { -.128f,.558f })
                    f.Brass.Cylinder(Q(side*.959f,y,.48f),Front,.033f,.025f,8);
                float x = side * 1.097f;
                f.Copper.Cylinder(Q(x, -.775f, .109f), Up, .078f, .74f);
                f.Brass.Cylinder(Q(x, .232f, .132f), Up, .086f, 1.05f);
                f.Edge.Cylinder(Q(x, .804f, .132f), Up, .064f, .07f, 8);
                foreach (float y in new[] { -1.10f, -.49f, -.244f, .008f, .606f, .751f })
                    f.Brass.Cylinder(Q(x, y, .132f), Up, .113f, .056f);
                f.Brass.Box(Q(0, .382f + side * .195f, .034f), P(2.105f, .036f, .063f));
                f.Edge.Box(Q(0, .382f + side * .196f, -.001f), P(2.073f, .011f, .01f));
                f.Brass.Box(Q(side * 1.022f, .382f, .026f), P(.038f, .361f, .042f));
                f.Edge.Box(Q(side * .806f, .656f, .035f), P(.297f, .012f, .018f));
                f.Edge.Box(Q(side * .602f, .656f, .033f), P(.044f, .044f, .022f), Diamond);
                f.Brass.Ring(Q(side * .68f, -.048f, .051f), Front, .145f, .018f, 24);
                f.Ink.Cylinder(Q(side * .68f, -.048f, .047f), Front, .14f, .032f, 24);
                f.Copper.Tube(new[] { Q(side*.167f,0,.045f), Q(side*.39f,0,.045f),
                    Q(side*.47f,-.048f,.045f), Q(side*.526f,-.048f,.045f) }, .018f);
                f.Brass.Cylinder(Q(side*.203f,0,.045f), Across,.032f,.047f,8);
                f.Edge.Cylinder(Q(side*.68f,-.048f,.024f), Front, .035f, .033f, 8);
            }
            for (int j = 0; j <= 40; j++)
            {
                float h = j % 5 == 0 ? .052f : j % 2 == 0 ? .031f : .019f;
                for (int dir = -1; dir <= 1; dir += 2)
                    f.Scale.Box(Q(At(j / 40f), .382f + dir * (.166f - h / 2), .018f), P(.008f, h, .014f));
            }
            f.Brass.Cylinder(Q(0,0,.057f), Front, .181f, .092f, 40);
            f.Ink.Cylinder(Q(0,0,.012f), Front, .167f, .051f, 40);
            f.Edge.Ring(Q(0,0,.004f), Front, .175f, .006f, 40);
            s.Owner = Label(root, "Weaver", Q(0,.656f,.034f), 1.15f,.134f,1.29f);
            s.Prompt = Label(root, "Press cue", Q(0,-.233f,.022f), 1.42f,.100f,1.18f);

            // Each station sends its own colour of silk from a flanged spool
            // over the back of the meter to a brass eye on the crossbeam.
            float spool = index < 2 ? -.82f : .82f;
            s.Guide = Q(spool,.814f,.423f);
            s.Eye = P(a.x, 1.06f, 3.79f);
            f.Copper.Cylinder(s.Guide, Across, .057f, .54f);
            for (int side = -1; side <= 1; side += 2)
            {
                var stop = s.Guide + Vector3.right * (side * .198f);
                f.Brass.Cylinder(stop, Across, .14f, .039f, 20);
                f.Edge.Ring(stop + Vector3.right * (side * .021f), Across, .118f, .009f);
                f.Copper.Cylinder(stop - Vector3.up * .21f, Up, .038f, .42f);
            }
            yarn.Cylinder(s.Guide, Across, .109f, .368f, 20);
            for (int j = -6; j <= 6; j++)
                yarn.Ring(s.Guide + Vector3.right * (j * .027f), Across, .107f, .011f, 16, 4);
            for (int strand = -1; strand <= 1; strand++)
            {
                var path = new Vector3[13];
                for (int j = 0; j < path.Length; j++)
                    path[j] = Thread(s, j / 12f) + Vector3.right * (strand * .092f);
                yarn.Tube(path, strand == 0 ? .012f : .006f, 5);
            }
            Part(yarn, Light(Silk[index] * .68f), "Spun silk", Vector3.zero);
        }

        static Vector3 Thread(Station s, float t) =>
            Vector3.Lerp(s.Guide + Vector3.up * .11f, s.Eye, t) - Vector3.up * (.55f * t * (1 - t));

        void Meter(Station s, int index)
        {
            var a = s.Face;
            var cap = new QuestKit();
            cap.Cylinder(Vector3.zero, Front, .132f, .113f, 36);
            cap.Ring(P(0,0,-.058f), Front, .115f, .006f, 36);
            s.Button = Part(cap, rim, "Numbered hand press", a);
            var enamel = new QuestKit();
            enamel.Cylinder(P(0,0,-.059f), Front, .106f, .009f, 32);
            enamel.Make(s.Button,ink,"Enamel inlay",owned);
            var number = Label(s.Button, "Engraving", P(0,0,-.068f), .148f,.189f,2.05f);
            number.text = (index+1).ToString();
            var lamps = new QuestKit();
            lamps.Ring(a + P(0,0,-.015f), Front, .153f, .012f, 40);
            for (int side = -1; side <= 1; side += 2)
            {
                lamps.Box(a + P(side*.943f, .656f, .024f), P(.05f,.05f,.034f), Diamond);
                lamps.Box(a + P(side*.68f,-.048f,.026f), P(.132f,.132f,.01f), Diamond);
                lamps.Box(a + P(side*1.022f,.382f,-.001f), P(.021f,.344f,.015f));
                lamps.Box(a + P(side*.676f,-.326f,.013f), P(.926f,.016f,.012f));
                lamps.Box(a + P(side*.158f,-.326f,.013f), P(.032f,.032f,.012f), Diamond);
            }
            Part(lamps, s.Lamp, "Station lights", Vector3.zero);

            // A parked shuttle leaves a row of embroidered stars on the scale.
            // Withdraw the whole motif on a live sweep so only the target and needle remain.
            var inlay = new QuestKit();
            for (int k = -4; k <= 4; ++k)
            {
                var p = P(k*.212f,0,0);
                if ((k&1)==0)
                {
                    inlay.Box(p, P(.057f,.057f,.01f), Diamond);
                    inlay.Box(p, P(.016f,.159f,.01f));
                    inlay.Box(p, P(.154f,.016f,.01f));
                }
                else
                {
                    inlay.Box(p, P(.029f,.029f,.01f), Diamond);
                    for (int u = -1; u <= 1; u += 2)
                        inlay.Tube(new[] { p+P(-.144f,0,0), p+P(0,u*.061f,0), p+P(.144f,0,0) },.006f,4);
                }
            }
            s.Inlay = Part(inlay,s.Lamp,"Star stitch",a+P(0,.382f,.012f));
            for (int side = -1; side <= 1; side += 2)
            {
                var wheel = new QuestKit();
                for (int j = 0; j < 8; j++)
                {
                    var q = Quaternion.Euler(0,0,j*45);
                    wheel.Box(q * Vector3.up * .101f, P(.012f,.046f,.018f), q);
                }
                s.Reels[(side+1)/2] = Part(wheel, rim, "Reel", a + P(side*.68f,-.048f,.018f));
            }
            var stripe = new QuestKit();
            stripe.Box(Vector3.zero, P(1,.218f,.013f));
            s.Band = Part(stripe, band, "Gold interval", a);
            var bull = new QuestKit();
            bull.Box(Vector3.zero, P(1,.247f,.01f));
            s.Core = Part(bull, core, "Perfect catch", a);
            // Match the centre diamond on the HUD. Its width follows the perfect interval.
            var mark = new QuestKit();
            mark.Cylinder(P(0,0,-.010f),Front,1,.005f,4);
            mark.Make(s.Core,rim,"Centre inlay",owned).transform.localScale=P(.15f,.025f,1);
            var needle = new QuestKit();
            needle.Box(Vector3.zero, P(.024f,.264f,.016f));
            var edge = new QuestKit();
            edge.Box(Vector3.zero, P(.048f,.287f,.017f));
            for (int side = -1; side <= 1; side += 2)
            {
                needle.Box(P(0,side*.133f,0), P(.073f,.073f,.017f), Diamond);
                edge.Box(P(0,side*.133f,0), P(.092f,.092f,.018f), Diamond);
            }
            s.Needle = Part(edge, ink, "Shuttle carriage", a);
            var pin = Part(needle, jade, "Jade needle", a);
            pin.SetParent(s.Needle, false);
            pin.localPosition = P(0,0,-.019f);
            var pulse = new QuestKit();
            pulse.Cylinder(Vector3.zero, Front, .049f, .11f, 6);
            pulse.Ring(Vector3.zero, Front, .088f, .009f, 16);
            s.Pulse = Part(pulse, ivory, "Flying knot", a);
        }

        static void Loom(Casting f)
        {
            f.Blue.Box(P(0,2.97f,4.19f), P(11.82f,4.18f,.37f));
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 5.94f;
                f.Blue.Box(P(x,2.49f,4.17f), P(.41f,4.91f,.66f));
                f.Brass.Box(P(x,.16f,4.24f), P(.70f,.32f,.86f));
                f.Edge.Box(P(x,.35f,4.21f), P(.63f,.066f,.79f));
                f.Copper.Cylinder(P(x,2.65f,3.96f), Up, .152f, 4.7f, 14);
                f.Brass.Cylinder(P(x,5.054f,4.10f), Up, .275f,.25f,8);
                f.Edge.Cylinder(P(x,5.227f,4.10f), Up, .15f,.093f,8);
                foreach (var y in new[] {.52f,1.04f,1.34f,4.48f,4.82f})
                    f.Brass.Cylinder(P(x,y,4.01f), Up,.206f,.074f,12);
                f.Brass.Box(P(side*5.6f,3.01f,3.975f), P(.18f,4.00f,.172f));
                f.Edge.Box(P(side*5.522f,3.01f,3.878f), P(.022f,3.96f,.027f));
                for (int j = 0; j < 13; j++)
                    f.Copper.Box(P(side*5.62f,1.32f+j*.279f,3.886f), P(.064f,.064f,.024f), Diamond);
            }
            foreach (float y in new[] {.929f,5.02f})
            {
                f.Copper.Cylinder(P(0,y,4.04f), Across,.185f,12.41f,24);
                f.Brass.Cylinder(P(0,y,4.04f), Across,.207f,11.01f,24);
                for (int j = -17; j <= 17; j++)
                    f.Edge.Ring(P(j*.317f,y,4.04f),Across,.208f,.012f,16,5);
                for (int side = -1; side <= 1; side += 2)
                {
                    f.Brass.Cylinder(P(side*5.54f,y,4.04f),Across,.237f,.11f,16);
                    f.Edge.Cylinder(P(side*6.19f,y,4.04f),Across,.209f,.12f,12);
                }
            }
            for (int j = -18; j <= 18; j++)
            {
                float x = j * .3f;
                f.Brass.Box(P(x,.61f,3.968f), P(.018f,.39f,.025f));
                f.Copper.Box(P(x,.43f,3.951f), P(.114f,.114f,.046f), Diamond);
                f.Edge.Box(P(x,.43f,3.92f), P(.044f,.044f,.022f), Diamond);
            }
            for (int j = 0; j < 4; j++)
                f.Brass.Ring(P(j*3-4.5f,1.06f,3.826f),Front,.14f,.024f);
        }

        // A small, woven panorama. The cloth is painted once, then revealed
        // with a travelling edge by tinting columns of the same mesh.
        internal static object AuroraPixels() => Cloth.PanoramaPixels();
        sealed class Cloth
        {
            const int Columns = 128, W = 768, H = 264;
            readonly Mesh mesh;
            readonly Color32[] colors = new Color32[(Columns+1)*2];
            readonly Transform shuttle;
            float shown = -1, shimmer;

            internal Cloth(QuestLoom loom)
            {
                var tex = Panorama();
                loom.owned.Add(tex);
                var mat = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex };
                loom.owned.Add(mat);
                mesh = new Mesh { name = "Woven night sky" };
                mesh.MarkDynamic();
                loom.owned.Add(mesh);
                var v = new Vector3[colors.Length];
                var uv = new Vector2[v.Length];
                var t = new int[Columns*6];
                for (int j = 0; j <= Columns; j++)
                {
                    float x = j / (float)Columns;
                    int i = 2*j;
                    v[i] = P((x-.5f)*11.04f,1.035f,3.974f);
                    v[i+1] = v[i]+Vector3.up*3.88f;
                    uv[i] = new Vector2(x,0);
                    uv[i+1] = new Vector2(x,1);
                    if (j == Columns) break;
                    int n = 6*j;
                    t[n] = i; t[n+1] = i+1; t[n+2] = i+2;
                    t[n+3] = i+1; t[n+4] = i+3; t[n+5] = i+2;
                }
                mesh.vertices = v; mesh.uv = uv; mesh.triangles = t;
                var go = new GameObject("Northern lights");
                go.transform.SetParent(loom.root,false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = mat;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var reed = new QuestKit();
                reed.Box(Vector3.zero, P(.021f,3.68f,.025f));
                for (int s = -1; s <= 1; s += 2)
                {
                    reed.Box(P(0,s*1.77f,0), P(.128f,.128f,.061f), Diamond);
                    reed.Box(P(0,s*1.60f,0), P(.047f,.047f,.046f), Diamond);
                }
                shuttle = loom.Part(reed,loom.core,"Gilded shuttle",Vector3.zero);
            }

            internal static object PanoramaPixels()
            {
                var px = new Color32[W*H];
                var night = RGB(0x0e1741);
                var fjord = RGB(0x305685);
                var dusk = RGB(0x795c99);
                var ice = RGB(0x94d0e8);
                var spruce = RGB(0x0b2541);
                var silk = RGB(0x51f5bc);
                // Use local deterministic noise so room construction never perturbs
                // gameplay or a different room's sparks.
                var random = new System.Random(712);
                // The peaks overlap. Each has its own slope, shaded flank and snow line.
                var peaks = new[] {
                    new Vector2(.018f,.303f), new Vector2(.102f,.356f), new Vector2(.181f,.287f),
                    new Vector2(.257f,.412f), new Vector2(.314f,.345f), new Vector2(.417f,.314f),
                    new Vector2(.488f,.365f), new Vector2(.552f,.326f), new Vector2(.662f,.398f),
                    new Vector2(.726f,.346f), new Vector2(.827f,.275f), new Vector2(.932f,.358f)
                };
                for (int i = 0; i < W; i++)
                {
                    float x = i/(float)W;
                    float curve = Mathf.Sin(x*14+.79f*Mathf.Sin(x*20));
                    float ridge = 0, crest = 0, summit = 0;
                    foreach (var peak in peaks)
                    {
                        float h = peak.y - Mathf.Abs(peak.x-x)*(peak.y*5.7f-.41f);
                        if (h<=ridge) continue;
                        ridge = h; crest = peak.x; summit = peak.y;
                    }
                    ridge += .009f*Mathf.Sin(x*175) + .004f*Mathf.Sin(x*433) + .006f*(float)random.NextDouble();
                    float snow = Mathf.Max(0, .066f - (summit-ridge)*.42f + .014f*Mathf.Sin(x*264));
                    float bank = .093f+.054f*Mathf.Sin(x*17)+.031f*Mathf.Sin(x*5);
                    float hem = .607f + .097f*curve + .056f*Mathf.Cos(x*28) + .021f*Mathf.Cos(x*51);
                    float ray = .67f + .14f*Mathf.Sin(224*x) + .19f*(float)random.NextDouble();
                    float fold = .695f+.081f*Mathf.Sin(x*21-1)+.044f*Mathf.Sin(x*39);
                    float veil = .32f+.11f*Mathf.Sin(x*344)+.07f*Mathf.Sin(x*90);
                    float far = .322f+.034f*Mathf.Sin(37*x)+.024f*Mathf.Cos(84*x)+.006f*Mathf.Sin(x*325);
                    var tint = Color.Lerp(silk, RGB(0x62c6ff), .48f+.48f*curve);
                    var glow = Color.Lerp(RGB(0xb990ff), RGB(0x3377cd), .5f+.5f*Mathf.Sin(x*19));
                    var high = Color.Lerp(RGB(0xc6a4ff), ice, .5f+.5f*Mathf.Sin(x*26));
                    for (int j = 0; j < H; j++)
                    {
                        float y = j/(float)H;
                        float d = y-hem;
                        float arc = y-.67f-.105f*Mathf.Sin(11*x-.67f);
                        var c = Color.Lerp(dusk,night, (y-.24f)*1.78f);
                        c = Color.Lerp(c,glow,Mathf.Clamp01(1-Mathf.Abs(arc)*4.7f)*.66f);
                        // A second, finer curtain folds behind the bright green hem.
                        float back = y-fold;
                        c = Color.Lerp(c, high, Mathf.Clamp01(1-(back>0 ? back*4 : -back*38))*veil);
                        float curtain = Mathf.Clamp01(1-(d>0 ? d*3.1f : -d*18));
                        c = Color.Lerp(c,tint,curtain*ray);
                        c = Color.Lerp(c,IceThread(tint),Mathf.Clamp01(1-Mathf.Abs(d)*67)*.83f);
                        c = Color.Lerp(c,tint,Mathf.Clamp01(1-Mathf.Abs(d+.028f)*122)*.49f);
                        // Glacial ridge, snow caps and dark trees below a crescent.
                        if (y < far) c = Color.Lerp(fjord,high, y>far-.018f ? .84f : .39f);
                        if (y < ridge)
                        {
                            float depth = summit-y;
                            bool lit = x < crest-.12f*depth+.003f*Mathf.Sin(46*depth);
                            float seam = (x-crest)*178 + depth*(lit ? 59 : -42);
                            float facet = Mathf.Sin(seam)+.54f*Mathf.Sin(2.5f*seam);
                            c = y>ridge-snow ? Color.Lerp(ice,Ivory,lit ? .73f : .04f)
                                : Color.Lerp(fjord,night,(lit ? .08f : .55f)+depth);
                            if (y<ridge-snow && facet>.54f)
                                c = Color.Lerp(c,ice,(facet-.54f)*(lit ? .38f : .15f));
                        }
                        if (y < bank) c = spruce;
                        int dx = i-606, dy = j-205;
                        int distance = dx*dx+dy*dy;
                        if (distance < 64*64)
                        {
                            float halo = 1 - Mathf.Sqrt(distance)/64;
                            c = Color.Lerp(c,Ivory,.78f*halo*halo);
                            if (distance < 26*26 && (dx-10)*(dx-10)+(dy-7)*(dy-7)>22*22) c = Ivory;
                        }
                        if (y>.43f && random.NextDouble()<.0016) c = Ivory;
                        px[j*W+i] = c;
                    }
                }
                for (int i = 4; i < W-4; i+=random.Next(4,10))
                {
                    int height = random.Next(26,68);
                    for (int y = 0; y < height; y++)
                    {
                        int half = (int)((height-y)*.19f*(1-.7f*(y%11)/11));
                        for (int x = i-half; x <= i+half; x++)
                            if (x>=0 && x<W) px[y*W+x] = x==i-half && y>23 ? (y%11>6 ? ice : fjord) : spruce;
                    }
                }
                // Cross stitches catch the moonlight. Fix the larger stars in the
                // negative spaces of the design, clear of the crescent and peaks.
                void Star(int x, int y, int radius)
                {
                    for (int v=-radius; v<=radius; ++v)
                    for (int u=-radius; u<=radius; ++u)
                    {
                        float arm = .5f*(Mathf.Abs(u)+Mathf.Abs(v)) + Mathf.Abs(u*v);
                        float light = Mathf.Clamp01(1.32f-2*arm/radius);
                        int n = x+u+(y+v)*W;
                        px[n] = Color.Lerp(px[n], Ivory, light);
                    }
                }
                Star(80,215,8); Star(101,202,4); Star(169,142,6); Star(241,193,4);
                Star(331,222,7); Star(392,146,4); Star(470,152,7); Star(492,163,4);
                Star(635,213,6); Star(702,147,4); Star(731,211,6);
                for (int i = 0; i < px.Length; i++)
                {
                    int x = i%W, y = i/W;
                    Color c = px[i];
                    // Gold thread follows both rollers, with a diamond at each warp crossing.
                    int edge = Mathf.Min(y,H-1-y);
                    int loop = Mathf.Abs(x%32-16);
                    if (edge==9 || edge==19 || loop+Mathf.Abs(edge-14)==4)
                        c = Color.Lerp(c,Gold,.66f);
                    if (loop+Mathf.Abs(edge-14)<=1) c = Ivory;
                    c *= ((x/2+y/2)&1)==0 ? .89f : 1f;
                    if ((y&1)==0) c *= .94f;
                    c.a = 1;
                    px[i] = c;
                }
                return px;
            }
            static Texture2D Panorama()
            {
                var px = HallPixels.Take<Color32[]>("aurora", PanoramaPixels);
                var tex = new Texture2D(W,H,TextureFormat.RGBA32,true) { name = "Silk aurora", wrapMode = TextureWrapMode.Clamp };
                tex.SetPixels32(px); tex.Apply(true,true);
                return tex;
            }

            static Color IceThread(Color c) => Color.Lerp(c,Ivory,.45f);

            internal void Draw(float target, bool snap)
            {
                float old = shown;
                shown = snap ? target : Mathf.MoveTowards(shown,target,Time.unscaledDeltaTime*.39f);
                if (!snap && old==shown && Time.unscaledTime<shimmer) return;
                shimmer = Time.unscaledTime+.066f;
                shuttle.gameObject.SetActive(shown>0 && shown<1);
                shuttle.localPosition = P((shown-.5f)*11.04f,2.975f,3.88f);
                for (int j = 0; j <= Columns; j++)
                {
                    float x = j/(float)Columns;
                    float sewn = Mathf.Clamp01((shown-x)*160+1);
                    float wave = .5f+.5f*Mathf.Cos(22*x-Time.unscaledTime*1.7f);
                    var glint = new Color(.86f+.14f*wave,.92f+.08f*wave,1);
                    colors[2*j] = Color.Lerp(new Color(.58f,.54f,.64f),Color.white,sewn);
                    colors[2*j+1] = Color.Lerp(new Color(.24f,.30f,.42f),glint,sewn);
                }
                mesh.colors32 = colors;
            }
        }

        ParticleSystem MakeSparks()
        {
            var emitter = new GameObject("Silk sparks");
            emitter.transform.SetParent(root,false);
            var fx = emitter.AddComponent<ParticleSystem>();
            fx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = fx.main;
            main.loop = false; main.playOnAwake = false; main.maxParticles = 96;
            main.startSize = new ParticleSystem.MinMaxCurve(.018f,.061f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(.22f,.56f);
            main.gravityModifier = .31f;
            var emission = fx.emission; emission.enabled = false;
            var shape = fx.shape; shape.enabled = false;
            var size = fx.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,1),new Keyframe(1,0)));
            emitter.GetComponent<ParticleSystemRenderer>().sharedMaterial = QuestKit.Particles(Color.white,owned);
            return fx;
        }

        void Strike(int i, int verdict)
        {
            var s = stations[i];
            s.Struck = Time.unscaledTime;
            s.Verdict = verdict;
            bool miss = verdict < 0;
            var at = root.TransformPoint(s.Face);
            if (miss)
                voice.Play(K.Take("snip"), .56f, at);
            else
            {
                var bank = CabaretPlugin.Active?.Foley;
                voice.Play(bank?.WinterCue("note-"+i), .85f, at);
                if (verdict == 2) voice.Play(bank?.WinterCue("note-"+((i+2)%4)), .54f, at);
            }
            for (int k = 0; k < (miss ? 7 : verdict==2 ? 31 : 19); k++)
            {
                float t = k*2.4f;
                var spark = new ParticleSystem.EmitParams
                {
                    position = s.Face + P(0,0,-.112f),
                    velocity = P(Mathf.Cos(t)*1.03f, .7f + .82f*Mathf.Sin(t), -.34f - .045f*(k%6)),
                    startColor = miss ? Coral : k%3==0 ? Gold : verdict==2 ? Ivory : Silk[i]
                };
                sparks.Emit(spark,1);
            }
        }

        static float Phase(JObject state, double tick)
        {
            float duration = Mathf.Max(1,(float)state["duration"]);
            float p = Mathf.Clamp01((float)(tick-(double)state["start"])/duration);
            return (bool)state["reverse"] ? 1-p : p;
        }

        internal static float CurrentPhase(JObject run) => Phase((JObject)run["state"],NativeCabaretClient.QuestClock);

        static void Visible(Transform t, bool show)
        {
            if (t.gameObject.activeSelf!=show) t.gameObject.SetActive(show);
        }

        static void Glow(Material lamp, Color c)
        {
            lamp.color = c;
            if (lamp.HasProperty("_EmissionColor")) lamp.SetColor("_EmissionColor", c*.92f);
        }

        void Reset()
        {
            foreach (var s in stations)
            {
                s.Struck = -50;
                s.Assignment = s.Message = -1;
                s.Button.localPosition = s.Face;
                Visible(s.Needle,false); Visible(s.Band,false); Visible(s.Core,false); Visible(s.Pulse,false);
                Visible(s.Inlay,true);
                K.Set(s.Prompt,""); K.Set(s.Owner,"");
                Glow(s.Lamp,Dim);
            }
            sparks.Clear();
            cloth.Draw(0,true);
            live = false;
        }

        internal void Idle()
        {
            if (live) Reset();
        }

        static void Assign(Station s, int actor, bool mine)
        {
            if (s.Assignment==actor && s.Mine==mine) return;
            s.Assignment = actor;
            s.Mine = mine;
            string name = "";
            if (actor>0)
            {
                name = mine ? L.T("Ваш станок") : NativeCabaretClient.NameFor(actor);
                if (string.IsNullOrWhiteSpace(name)) name = L.T("Игрок ")+actor;
                name = name.Replace('\n',' ').Replace('\r',' ').Replace('\t',' ');
                if (name.Length > 16) name = name.Substring(0,15)+"…";
            }
            K.Set(s.Owner,name,mine ? Mint : Ivory);
        }

        static void Message(Station s, int cue)
        {
            if (s.Message == cue) return;
            s.Message = cue;
            string title;
            switch (cue)
            {
                case -2: title = L.T("Мимо"); break;
                case 1: title = L.T("Приготовьтесь"); break;
                case 2: title = L.T("Следите за иглой"); break;
                case 3: title = L.T("Сейчас"); break;
                case 4: title = L.T("Стежок готов"); break;
                case 5: title = L.T("Точно в центр"); break;
                default: title = ""; break;
            }
            K.Set(s.Prompt,title,cue<0 ? Coral : cue==3 || cue==5 ? Gold : cue==4 ? Mint : Ivory);
        }

        internal void Present(JObject run, JObject quest, bool staff, bool inside, Vector3 body)
        {
            if (!(run?["state"] is JObject state)) { Idle(); return; }
            var centre = root.position;
            if (!inside && !QuestKit.Watched(centre-P(7,0,5),centre+P(7,6,5))) { Idle(); return; }
            ulong id = (ulong?)run["begun"] ?? (ulong?)run["started"] ?? 0;
            if (live && begun!=id) Reset();
            bool first = !live;
            live = true; begun = id;
            long serial = (long)state["attempt"];
            long at = (long)state["at"];
            int completed = (int)state["round"], rounds = (int)state["rounds"];
            int by = (int)state["by"];
            bool reset = first || serial!=attempt;
            bool finale = run["finale"] is JObject || completed>=rounds;
            int active = 0, hits = 0;
            var on = (JArray)state["active"];
            for (int i=0; i<on.Count; i++) active |= 1 << (int)on[i];
            for (int i=0; i<4; i++) if ((int)state["hits"][i]>0) hits |= 1<<i;
            // Two catches may be delivered together. The final sweep retains
            // both grades. An ordinary sweep resets its hits immediately.
            if (!first)
            {
                int fresh = hits & ~(reset ? 0 : caught);
                for (int i=0; i<4; i++) if ((fresh & (1<<i))!=0) Strike(i,(int)state["hits"][i]);
                if (by>=0 && by<4 && (fresh & (1<<by))==0 && (at!=eventTick || completed!=steps))
                {
                    string last = (string)state["last"];
                    if (last=="good" || last=="perfect") Strike(by,last=="perfect" ? 2 : 1);
                    if (last=="late" || last=="miss") Strike(by,-1);
                }
            }
            eventTick = at; attempt = serial; steps = completed; caught = hits;
            cloth.Draw(completed/(float)rounds, first || (finale && completed==rounds));

            double now = NativeCabaretClient.QuestClock;
            float phase = Phase(state,now);
            float center = (float)state["center"];
            float window = (float)state["window"]/(float)state["duration"];
            float perfect = (float)state["perfect"]/(float)state["duration"];
            bool ready = now<(double)state["start"];
            bool inBand = !ready && Mathf.Abs(phase-center)<=window+.00001f;
            int beat = ready ? -1 : Mathf.FloorToInt((float)(now-(double)state["start"])*4/(float)state["duration"]);
            if (!reset && !finale && beat>mark && beat<4)
            {
                for (int i=0; i<4; i++)
                    if (((active & ~caught) & (1<<i))!=0)
                    {
                        ticks.Play(K.Take("tick"),beat==0 ? .48f : .29f,root.TransformPoint(stations[i].Face));
                        break;
                    }
            }
            mark = beat;
            int mine = staff ? 0 : CabaretNetwork.Actor;
            for (int i=0; i<4; i++)
            {
                var s = stations[i];
                int actor = (int)state["owners"][i];
                Assign(s,actor,actor>0 && actor==mine);
                int hit = (int)state["hits"][i];
                bool draw = (active & (1<<i))!=0 && !finale && hit==0;
                Visible(s.Needle,draw); Visible(s.Band,draw); Visible(s.Core,draw);
                Visible(s.Inlay,!draw);
                if (draw)
                {
                    s.Needle.localPosition = s.Face + P(At(phase),.382f,-.037f);
                    if (reset)
                    {
                        s.Band.localPosition = s.Face + P(At(center),.382f,.001f);
                        s.Band.localScale = P(Travel*window*2,1,1);
                        s.Core.localPosition = s.Face + P(At(center),.382f,-.012f);
                        s.Core.localScale = P(Travel*perfect*2,1,1);
                    }
                }
                float age = Time.unscaledTime-s.Struck;
                float press = Mathf.Clamp01(1-age/.23f);
                s.Button.localPosition = s.Face + Vector3.forward * (Mathf.Sin(press*Mathf.PI)*.034f);
                bool flight = s.Verdict>0 && age<.63f;
                Visible(s.Pulse,flight);
                if (flight) s.Pulse.localPosition = Thread(s,Mathf.SmoothStep(0,1,age/.63f));
                float rot = (draw ? 315*phase : 0) + (age<.54f ? 180*Mathf.SmoothStep(0,1,age/.54f) : 0);
                for (int j=0; j<2; j++) s.Reels[j].localRotation = Quaternion.Euler(0,0,j==0 ? rot : -rot);
                int verdict = age<.67f ? s.Verdict : hit;
                int cue = verdict<0 ? -2 : verdict>0 ? verdict+3 : !draw ? 0 : ready ? 1 : inBand ? 3 : 2;
                Message(s,cue);
                var colour = cue<0 ? Coral : cue==5 || cue==3 ? Gold : cue==4 ? Mint :
                    draw ? Silk[i] : actor>0 ? Silk[i]*.33f : Dim;
                if (draw && !inBand && verdict==0) colour *= .69f+.24f*Mathf.Cos(Time.unscaledTime*8);
                Glow(s.Lamp,colour);
            }
        }
    }
}
