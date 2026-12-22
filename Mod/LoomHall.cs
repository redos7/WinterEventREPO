using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // The weavers' attic. All coordinates below are relative to the centre of its floor.
    // The wing supplies the solid walls. Nothing here adds a collider or runs each frame.
    internal sealed class LoomHall
    {
        readonly Transform root;
        readonly List<Object> owned;
        readonly QuestKit oak = new QuestKit(), enamel = new QuestKit(), panel = new QuestKit();
        readonly QuestKit bronze = new QuestKit(), gold = new QuestKit(), copper = new QuestKit();
        readonly QuestKit opal = new QuestKit(), jade = new QuestKit(), linen = new QuestKit();
        readonly Faces windows = new Faces();
        static readonly Quaternion Up = Quaternion.Euler(-90, 0, 0);
        static readonly Quaternion Along = Quaternion.Euler(0, 90, 0);

        internal static System.Collections.IEnumerator Build(Transform holder, JObject room, List<Object> owned)
        {
            var c = room["center"];
            var hall = new LoomHall(holder, new Vector3((float)c[0], (float)c[1], (float)c[2]), owned);
            hall.Floor(); yield return null;
            hall.ContactShadows((JArray)room["puzzle"]["buttons"]); yield return null;
            hall.Joinery(); yield return null;
            hall.Glazing(); yield return null;
            hall.Lighting(); yield return null;
            hall.Finish(); yield return null;
        }

        LoomHall(Transform holder, Vector3 centre, List<Object> owned)
        {
            this.owned = owned;
            root = new GameObject("Aurora Loom • Weavers' attic").transform;
            owned.Add(root.gameObject);
            root.SetParent(holder, false);
            root.position = centre;
        }

        static Color Tint(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        void Finish()
        {
            // Low self-light keeps the dark wood legible at low dynamic light settings.
            void Batch(QuestKit kit, string name, int rgb, float metallic, float gloss, float light)
            {
                Color c = Tint(rgb);
                var m = QuestReplaceKit.Lit(c, metallic, gloss, c * light, owned);
                m.name = "Loom • " + name;
                kit.Make(root, m, m.name, owned);
            }
            Batch(enamel, "Midnight lacquer", 0x102338, .12f, .24f, .42f);
            Batch(panel, "Blue raised panels", 0x214459, .08f, .28f, .36f);
            Batch(oak, "Smoked oak", 0x593023, .04f, .26f, .42f);
            Batch(bronze, "Antique brass", 0x946139, .42f, .36f, .34f);
            Batch(copper, "Copper bobbins", 0xBF6742, .38f, .37f, .38f);
            Batch(gold, "Gilt edging", 0xE2B469, .48f, .36f, .52f);
            Batch(jade, "Jade silk", 0x42ACA0, .18f, .36f, .44f);
            Batch(linen, "Ivory linen", 0xEBD5AD, .06f, .25f, .28f);
            Batch(opal, "Honey glass", 0xFFD58D, 0f, .18f, 1.28f);
        }

        // A single textured surface per fabric, parquet and all the window scenes.
        sealed class Faces
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> triangles = new List<int>();

            // Convex polygon, counter-clockwise about its inward normal.
            internal void Add(Vector3[] points, Vector2[] coordinates)
            {
                int n = vertices.Count;
                vertices.AddRange(points);
                uv.AddRange(coordinates);
                for (int i = 2; i < points.Length; ++i) {
                    triangles.Add(n); triangles.Add(n+i-1); triangles.Add(n+i);
                }
            }

            internal Mesh Mesh(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                return mesh;
            }
        }

        void Paint(Faces shape, string name, int width, int height, Color32[] pixels, float gloss, float glow, bool pane = false)
        {
            var map = new Texture2D(width, height, TextureFormat.RGBA32, true) {
                name = name, wrapMode = pane ? TextureWrapMode.Clamp : TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear, anisoLevel = 4
            };
            owned.Add(map);
            map.SetPixels32(pixels);
            map.Apply(true, true);
            var m = QuestReplaceKit.Lit(pane ? Color.black : Color.white, 0, gloss, Color.white * glow, owned);
            m.name = name;
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", map);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", map);
            if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", map);
            else
            {
                // A fallback lit shader without a map must not emit an opaque white sheet.
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
                if (pane && m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
                if (pane && m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            }
            Place(shape, name, m);
        }

        void Place(Faces shape, string name, Material m)
        {
            var mesh = shape.Mesh(name);
            owned.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = m;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        // The attic's lamps don't cast realtime shadows. Stretch the centre of
        // the shared soft dot across each plinth, leaving rounded falloff at its feet.
        void ContactShadows(JArray buttons)
        {
            var shade = new Faces();
            float[] x = { -1.52f, -1.04f, 1.04f, 1.52f };
            float[] z = { -.69f, -.21f, .21f, .69f };
            float[] uv = { 0, .5f, .5f, 1 };
            foreach (var button in buttons)
            {
                float cx = (float)button[0]-root.position.x, cz = (float)button[2]-root.position.z+.35f;
                Vector3 P(int u, int v) => new Vector3(cx+x[u],.003f,cz+z[v]);
                Vector2 T(int u, int v) => new Vector2(uv[u],uv[v]);
                for (int i=0; i<3; ++i) for (int j=0; j<3; ++j)
                    shade.Add(new[] { P(i,j),P(i,j+1),P(i+1,j+1),P(i+1,j) },
                              new[] { T(i,j),T(i,j+1),T(i+1,j+1),T(i+1,j) });
            }
            Place(shade, "Loom • Plinth shadows", QuestKit.Particles(new Color32(17,16,29,118),owned));
        }

        void Floor()
        {
            // Oak fingers four times as long as wide. Diagonal bands alternate
            // the end joints so the wood grain turns with every finger.
            const int n = 256;
            var pixels = new Color32[n*n];
            var random = new System.Random(741);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                int k = ((x >> 4) - (y >> 4)) & 7;
                int u = k < 4 ? k*16+(x&15) : (7-k)*16+(y&15);
                int v = k < 4 ? y&15 : x&15;
                int plank = k < 4 ? ((x-u)&255) + 3*(y>>4) : ((y-u)&255) + 5*(x>>4);
                float grain = Mathf.Sin(v*1.31f + .65f*Mathf.Sin(u*.16f+plank) + plank);
                float shade = .78f + (plank*37%11)*.026f + grain*.047f + random.Next(-5,6)*.008f;
                if (u == 0 || v == 0) shade *= .55f;
                else if (u == 1 || v == 1) shade *= 1.11f;
                pixels[y*n+x] = new Color32((byte)(147*shade), (byte)(82*shade), (byte)(48*shade), 255);
            }
            var floor = new Faces();
            var corners = new[] { new Vector3(-7,0,-5), new Vector3(-7,0,5), new Vector3(7,0,5), new Vector3(7,0,-5) };
            var st = new Vector2[4];
            for (int i=0; i<4; ++i)
                st[i] = new Vector2(corners[i].x+corners[i].z, corners[i].x-corners[i].z) * .224f;
            floor.Add(corners, st);
            Paint(floor, "Loom • Oiled parquet", n, n, pixels, .38f, .47f);

            // A seven-repeat runner with a woven eight-point winter star and sawtooth selvedges.
            const int side = 128;
            var wool = new Color32[side*side];
            Color blue = Tint(0x18334A), teal = Tint(0x27696F), thread = Tint(0xDFA660), cream = Tint(0xEBD5AD);
            for (int y=0; y<side; ++y) for (int x=0; x<side; ++x)
            {
                int u = Mathf.Abs(x-64), v = Mathf.Abs(y-64);
                int edge = Mathf.Abs((x&15)-8);
                int star = Mathf.Min(Mathf.Max(u,v)*7, (u+v)*5);
                Color c = blue;
                if (v>60 || v==47 || v==49) c = thread;
                else if (v>49) c = Mathf.Abs(v-51-edge)<2 ? cream : teal;
                else if (u+v>=40 && u+v<=44) c = thread;
                else if (u+v<39) c = star<44 ? cream : star<112 ? teal : star<153 ? thread : blue;
                else if (64-u+v<10) c = cream;
                else if (64-u+v<23) c = teal;
                wool[y*side+x] = c * (.88f+.06f*(y&1)+.045f*(x&1));
            }
            var rug = new Faces();
            rug.Add(new[] { new Vector3(-5.6f,.004f,-2.8f),new Vector3(-5.6f,.004f,-1.2f),
                            new Vector3(5.6f,.004f,-1.2f),new Vector3(5.6f,.004f,-2.8f) },
                    new[] { Vector2.zero,Vector2.up,new Vector2(7,1),new Vector2(7,0) });
            Paint(rug, "Loom • Star runner", side, side, wool, .06f, .48f);
            for (int sign=-1; sign<=1; sign+=2)
            {
                for (int i=0; i<44; ++i)
                    linen.Box(new Vector3(sign*5.643f,.003f,-2.773f+i*.036f), new Vector3(.09f,.004f,.018f));
                foreach (float inset in new[]{.43f,.51f}) {
                    bronze.Box(new Vector3(0,.001f,sign*(5-inset)), new Vector3(14-2*inset,.002f,.02f));
                    bronze.Box(new Vector3(sign*(7-inset),.001f,0), new Vector3(.02f,.002f,10-2*inset));
                }
            }
        }
        void Joinery()
        {
            // The west bay is left clear for the chalkboard and progress rail.
            void Wall(Vector3 basePoint, Vector3 inward, float width, int bays)
            {
                var q = Quaternion.LookRotation(inward);
                Vector3 P(float u, float v, float depth) => basePoint + q*new Vector3(u,v,depth);
                void Rail(QuestKit kit, float y, float height, float depth) =>
                    kit.Box(P(0,y,depth*.5f), new Vector3(width,height,depth), q);
                enamel.Box(P(0,3,-.06f), new Vector3(width,6,.12f), q);
                Rail(oak,.12f,.24f,.105f);
                Rail(bronze,.226f,.032f,.116f);
                Rail(oak,1.13f,.12f,.12f);
                Rail(gold,1.16f,.02f,.129f);
                Rail(panel,5.49f,.64f,.055f);
                Rail(oak,5.16f,.13f,.125f);
                Rail(bronze,5.08f,.038f,.14f);
                Rail(oak,5.84f,.28f,.205f);
                Rail(gold,5.69f,.027f,.215f);
                float w = width / bays;
                for (int i=0; i<bays; ++i)
                {
                    float x = (i+.5f)*w - width/2;
                    panel.Box(P(x,.65f,.025f), new Vector3(w-.14f,.68f,.05f), q);
                    oak.Box(P(x-w/2,.65f,.04f), new Vector3(.082f,.94f,.08f), q);
                    var diamond = q*Quaternion.Euler(0,0,45);
                    bronze.Box(P(x,.65f,.058f), new Vector3(.23f,.23f,.025f), diamond);
                    enamel.Box(P(x,.65f,.076f), new Vector3(.174f,.174f,.017f), diamond);
                    gold.Box(P(x,.65f,.09f), new Vector3(.068f,.068f,.014f), diamond);
                    bronze.Box(P(x,5.456f,.067f), new Vector3(.235f,.235f,.03f), diamond);
                    gold.Box(P(x,5.456f,.086f), new Vector3(.106f,.106f,.02f), diamond);
                }
            }
            Wall(Vector3.left*7, Vector3.right, 10, 10);
            Wall(Vector3.right*7, Vector3.left, 10, 10);
            Wall(Vector3.forward*5, Vector3.back, 14, 14);
            Wall(Vector3.back*5, Vector3.forward, 14, 14);
            enamel.Box(new Vector3(0,6.05f,0), new Vector3(14,.1f,10));
            for (int i=-4; i<=4; ++i)
                panel.Box(new Vector3(i*1.5f,5.965f,0), new Vector3(1.39f,.07f,10));
            foreach (float z in new[]{-4.29f,.08f,4.52f})
            {
                oak.Box(new Vector3(0,5.815f,z), new Vector3(14,.28f,.28f));
                bronze.Box(new Vector3(0,5.67f,z), new Vector3(13.65f,.034f,.115f));
                for (int sign=-1; sign<=1; sign+=2)
                {
                    oak.Box(new Vector3(sign*6.93f,2.9f,z), new Vector3(.22f,5.8f,.28f));
                    foreach (float y in new[]{.27f,1.2f,4.42f,4.6f,5.62f})
                        bronze.Box(new Vector3(sign*6.88f,y,z), new Vector3(.24f,.082f,.315f));
                    var tilt = Quaternion.Euler(0,0,-sign*34);
                    oak.Box(new Vector3(sign*5.99f,5.19f,z), new Vector3(2.08f,.174f,.202f), tilt);
                    gold.Box(new Vector3(sign*5.94f,5.115f,z), new Vector3(2.05f,.03f,.095f), tilt);
                    foreach (float h in new[]{5.49f,5.34f})
                        bronze.Box(new Vector3(sign*6.5f,h,z), new Vector3(.06f,.4f,.25f), tilt);
                }
            }

            // Skeins of dyed yarn on shallow turned spindles, flanking the south window.
            var shades = new[]{jade, panel, linen, copper, enamel};
            for (int sign=-1; sign<=1; sign+=2)
            {
                float x = sign*4.54f;
                panel.Box(new Vector3(x,2.87f,-4.974f), new Vector3(3.83f,2.66f,.05f));
                for (int edge=-1; edge<=1; edge+=2)
                    oak.Box(new Vector3(x+edge*1.93f,2.87f,-4.922f), new Vector3(.1f,2.94f,.155f));
                for (int row=0; row<=3; ++row)
                {
                    float y = 1.49f + row*.92f;
                    oak.Box(new Vector3(x,y,-4.883f), new Vector3(4.04f,.108f,.234f));
                    bronze.Box(new Vector3(x,y+.02f,-4.758f), new Vector3(4.04f,.026f,.027f));
                    if (row==3) continue;
                    for (int j=0; j<8; ++j)
                    {
                        float height = .38f + .067f * ((j+row*3)%5);
                        var foot = new Vector3(x+sign*(j-3.5f)*.464f,y+.094f,-4.865f);
                        var silk = shades[(row*2+j+(sign+1))%shades.Length];
                        silk.Cylinder(foot+Vector3.up*(height*.5f), Up, .126f, height, 10);
                        bronze.Cylinder(foot, Up, .15f, .074f, 10);
                        bronze.Cylinder(foot+Vector3.up*height, Up, .15f, .053f, 10);
                        gold.Cylinder(foot+Vector3.up*(height*.6f), Up, .129f, .018f, 10);
                    }
                }
            }
        }

        // A continuous painted panorama behind four different sections of leaded glass.
        // Paint once by columns, with a soft ribbon of light behind two snowy ridges.
        static Color32[] WinterSky(int width, int height)
        {
            var pixels = new Color32[width*height];
            var random = new System.Random(223);
            Color night=Tint(0x142449), horizon=Tint(0x75B4C2), glow=Tint(0x77F6CA);
            Color ice=Tint(0xBCDBEA), distant=Tint(0x436589), ridge=Tint(0x294466);
            for (int x=0; x<width; ++x)
            {
                float ribbon = 102 + 22*Mathf.Sin(x*.035f)+8*Mathf.Sin(x*.092f);
                float strength = .25f+.15f*Mathf.Sin(x*.072f)+.14f*Mathf.Sin(x*.293f)+.09f*Mathf.Sin(x*.67f);
                float far = 53 + 17*Mathf.Sin(x*.031f) + 7*Mathf.Sin(x*.081f)+2*Mathf.Sin(x*.207f);
                float near = 37 + 9*Mathf.Sin(x*.043f+1.9f)+4*Mathf.Sin(x*.109f);
                for (int y=0; y<height; ++y)
                {
                    float d = y-ribbon;
                    Color c = Color.Lerp(horizon, night, (y-43)*.0086f);
                    float a = Mathf.Max(0, 1 - Mathf.Abs(d)/(d<0 ? 8f : 53f));
                    c = Color.Lerp(c, glow, a*a*(strength+.16f));
                    if (y<far) c = y>far-3 ? ice : distant;
                    if (y<near) c = y>near-2 ? horizon : ridge;
                    pixels[y*width+x] = c;
                }
            }
            void Dot(int x, int y, Color c)
            {
                if ((uint)x<width && (uint)y<height) pixels[y*width+x] = c;
            }
            for (int i=0; i<295; ++i)
            {
                int x=random.Next(width), y=random.Next(76,height);
                Dot(x,y,ice);
                if (i%11!=0) continue;
                Dot(x,y,Color.white);
                for (int s=-1; s<=1; s+=2) {
                    Dot(x+s,y,horizon); Dot(x,y+s,ice); Dot(x,y+2*s,horizon);
                }
            }
            // Tiers of snowy fir boughs. The nearer trees occlude the far ones.
            for (int layer=0; layer<2; ++layer)
            {
                Color branch=Tint(layer==0 ? 0x264059 : 0x12283E);
                Color snow=Tint(layer==0 ? 0x769BB8 : 0xACCAD8);
                for (int x=0; x<width; x+=random.Next(8,24))
                {
                    int baseY = layer==0 ? 21 : 0;
                    int tip = baseY+random.Next(24, layer==0 ? 53 : 87);
                    for (int y=tip; y>=baseY; --y)
                    {
                        int span = (tip-y)*3/16+(tip-y)%9/3;
                        for (int k=-span; k<=span; ++k)
                            Dot(x+k,y,Mathf.Abs(k)>=span-1 && (tip-y)%9<6 ? snow : branch);
                    }
                }
            }
            for (int i=0; i<450; ++i) Dot(random.Next(width), random.Next(88), ice);
            return pixels;
        }

        void Glazing()
        {
            const int width=640, height=192;
            void Window(Vector3 at, Vector3 inward, float radius, int start)
            {
                const int segments=20;
                float spring = 4.98f-radius;
                var q = Quaternion.LookRotation(inward);
                Vector3 P(float x, float y, float z) => at+q*new Vector3(x,y,z);
                void Bar(QuestKit frame, float x, float y, float z, float w, float h, float depth) =>
                    frame.Box(P(x,y,z),new Vector3(w,h,depth),q);
                var rim = new List<Vector3>();
                var inner = new List<Vector3>();
                var glass = new Vector3[segments+3];
                var st = new Vector2[glass.Length];
                void Glass(int i, float x, float y)
                {
                    glass[i] = P(x,y,.022f);
                    st[i] = new Vector2((start+radius*50+x*50)/width,(y-1.36f)/3.64f);
                }
                Glass(0,-radius,1.36f);
                Glass(1, radius,1.36f);
                for (int i=0; i<=segments; ++i)
                {
                    float a=i*Mathf.PI/segments;
                    float x=radius*Mathf.Cos(a), y=radius*Mathf.Sin(a);
                    Glass(i+2,x,spring+y);
                    rim.Add(P(x,spring+y,.069f));
                    inner.Add(P(x*.942f,spring+y*.942f,.073f));
                    if (i%4==0 && i>0 && i<segments)
                        bronze.Tube(new[]{P(0,spring,.061f),P(x,spring+y,.061f)},.025f,6);
                }
                windows.Add(glass,st);
                oak.Tube(rim,.102f,8);
                gold.Tube(inner,.022f,6);
                float span=spring-1.36f;
                for (int s=-1; s<=1; s+=2)
                {
                    Bar(oak,radius*s,spring-span/2,.078f,.18f,span,.14f);
                    Bar(gold,radius*s*.942f,spring-span/2,.092f,.034f,span,.06f);
                    Bar(bronze,radius*s*.5f,spring-span/2,.065f,.058f,span,.07f);
                }
                Bar(bronze,0,spring-span/2,.065f,.064f,span,.07f);
                Bar(bronze,0,spring,.076f,2*radius,.085f,.075f);
                Bar(bronze,0,spring-span*.55f,.055f,2*radius,.046f,.044f);
                Bar(oak,0,1.33f,.092f,2*radius+.42f,.154f,.19f);
                Bar(gold,0,1.38f,.19f,2*radius+.4f,.023f,.025f);
                gold.Ring(P(0,spring,.116f),q,.184f,.024f);
                jade.Cylinder(P(0,spring,.127f),q,.145f,.05f,8);
                gold.Box(P(0,spring,.165f),new Vector3(.13f,.13f,.038f),q*Quaternion.Euler(0,0,45));
            }
            Window(new Vector3(-7,0,2.18f),Vector3.right,1.55f,12);
            Window(new Vector3(7,0,2.18f),Vector3.left,1.55f,181);
            Window(new Vector3(7,0,-2.15f),Vector3.left,1.55f,329);
            Window(new Vector3(0,0,-5),Vector3.forward,1.89f,444);
            Paint(windows,"Loom • Winter treeline",width,height,WinterSky(width,height),.06f,1f,true);
        }

        void Lighting()
        {
            void Pool(Vector3 at, int tint, float intensity, float range)
            {
                var light = new GameObject("Loom • Pool of light").AddComponent<Light>();
                light.transform.SetParent(root,false);
                light.transform.localPosition = at;
                light.type = LightType.Point;
                light.color = Tint(tint);
                light.range = range;
                light.intensity = intensity;
                light.shadows = LightShadows.None;
            }
            // Faceted milk glass pendants with a copper shade and a pierced brass cage.
            void Pendant(float x, float z)
            {
                var at = new Vector3(x,4.39f,z);
                void Turn(QuestKit kit, float y, float r, float h) =>
                    kit.Cylinder(at+Vector3.up*y,Up,r,h,8);
                Turn(bronze,.99f,.022f,.77f);
                Turn(gold,.63f,.073f,.128f);
                Turn(copper,.49f,.19f,.19f);
                Turn(bronze,.37f,.32f,.12f);
                Turn(gold,.30f,.375f,.045f);
                Turn(opal,0,.277f,.59f);
                Turn(bronze,-.30f,.309f,.066f);
                Turn(copper,-.375f,.206f,.09f);
                Turn(gold,-.452f,.074f,.122f);
                for (int k=0; k<8; ++k)
                {
                    float angle=k*Mathf.PI/4;
                    bronze.Box(at+new Vector3(Mathf.Cos(angle)*.277f,0,Mathf.Sin(angle)*.277f),
                        new Vector3(.028f,.59f,.028f));
                }
                gold.Ring(at,Up,.272f,.016f,16,5);
            }
            for (int sign=-1; sign<=1; sign+=2)
            {
                Pendant(sign*4.84f,.08f);
                Pendant(sign*4.84f,-4.29f);
                Pool(new Vector3(sign*4.35f,3.78f,-.39f),0xFFCA8A,2.5f,8.2f);
                // The high swag clears the tapestry, even where it sags.
                var wire=QuestKit.Sag(new Vector3(0,5.75f,3.19f),new Vector3(sign*6.5f,5.75f,3.19f),
                    .304f,Vector3.zero,32);
                bronze.Tube(wire,.012f,5);
                for (int i=1; i<wire.Count; i+=2)
                {
                    bronze.Box(wire[i]-Vector3.up*.027f,new Vector3(.053f,.055f,.053f));
                    opal.Cylinder(wire[i]-Vector3.up*.082f,Up,.038f,.075f,6);
                }
            }
            Pool(new Vector3(0,3.39f,2.09f),0x93F6DF,1.72f,7.6f);
        }
    }
}
