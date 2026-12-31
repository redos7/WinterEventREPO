using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // One shared mesh and texture set for both the stall photograph and every fire in the room.
    internal sealed class BonfireArt
    {
        readonly Mesh mesh;
        readonly Material[] finishes;
        internal const int Bark = 0, End = 1, Stone = 2, Coal = 3, Bronze = 4;
        static Shader shader;
        static Shader Surface()
        {
            if (shader) return shader;
            using var stream = typeof(BonfireArt).Assembly.GetManifestResourceStream("CabaretShaders.bonfire");
            using var data = new MemoryStream();
            stream.CopyTo(data);
            var bundle = AssetBundle.LoadFromMemory(data.ToArray());
            if (bundle)
            {
                shader = bundle.LoadAsset<Shader>("Assets/Bonfire.shader");
                bundle.Unload(false);
                if (shader && shader.isSupported) return shader;
            }
            return shader = WardrobeModels.LitShader();
        }

        static readonly string[] Names = { "Charred firewood", "Pine heartwood", "Slate", "Ember skin", "Hammered brass" };
        static readonly Color[] Colours = { new(.37f,.19f,.095f), new(.89f,.59f,.32f), new(.38f,.39f,.44f), new(.19f,.105f,.07f), new(.94f,.59f,.22f) };
        /// One of the set, with textures of its own (the courtyard fire place takes them a step at a time).
        internal static Material Finish(int kind, List<Object> owned)
        {
            var m = new Material(Surface()) { name = Names[kind] };
            owned.Add(m);
            Paint(m, kind, Colours[kind], owned);
            return m;
        }

        public BonfireArt(List<Object> owned)
        {
            finishes = new Material[5];
            for (int k = 0; k < finishes.Length; k++) finishes[k] = Finish(k, owned);
            mesh = Build();
            owned.Add(mesh);
        }

        internal GameObject Model(Transform parent)
        {
            var go = new GameObject("Bonfire");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = finishes;
            return go;
        }

        /// The kit as it is carried (the one bag): seven dry logs tied with a cord, a fist and a half long.
        internal GameObject Bundle(Transform parent)
        {
            var go = new GameObject("Bonfire kit"); go.transform.SetParent(parent, false); var logs = new Lathe(2);
            for (int k = 0; k < 7; k++)
            {
                float a = k * Mathf.PI / 3, r = k == 6 ? 0 : .0385f; var centre = new Vector3(Mathf.Cos(a) * r, .004f * Mathf.Sin(k * 5), Mathf.Sin(a) * r); var turn = Quaternion.Euler(1.6f * Mathf.Sin(k * 3), k * 47, 1.6f * Mathf.Cos(k * 4)); var scale = new Vector3(.0195f, .088f + .006f * Mathf.Sin(k * 7), .0195f);
                logs.Shell(Bark, centre, turn, scale, 12, .06f, (-1, .91f), (-.92f, 1), (-.1f, .94f), (.88f, 1), (1, .91f));
                foreach (int end in new[] { -1, 1 }) logs.Shell(End, true, centre, turn * Quaternion.Euler(end > 0 ? 0 : 180, 0, 0), scale, 12, 0, (1, .91f), (1.005f, 0));
            }
            var body = logs.Bake("Seven dry logs"); go.AddComponent<MeshFilter>().sharedMesh = GoodsArt.Own(body); var wood = go.AddComponent<MeshRenderer>(); wood.sharedMaterials = new[] { finishes[Bark], finishes[End] };
            // (The logs of a fire glow in their cracks; these do not burn yet.)
            var cold = new MaterialPropertyBlock(); cold.SetColor("_EmissionColor", Color.black); wood.SetPropertyBlock(cold);
            var cord = GoodsArt.Plain("kit cord", new Color(.78f, .63f, .40f), .12f);
            foreach (float y in new[] { -.034f, -.027f, .029f, .036f }) { var ring = GoodsArt.Part(go.transform, "Cord", GoodsArt.Mesh("kit cord", () => GoodsArt.Ring(.0605f, .0042f)), cord); ring.transform.localPosition = new Vector3(0, y, 0); }
            return go;
        }

        static void Paint(Material mat, int kind, Color tint, List<Object> owned)
        {
            const int n = 128;
            var albedo = new Color32[n*n];
            var relief = new Color32[n*n];
            float[] height = new float[n*n];
            for (int i = 0; i < height.Length; i++)
            {
                float u = (i % n) / (float)n, v = (i / n) / (float)n;
                float grain = Mathf.PerlinNoise(47*u, 43*v);
                float noise = Mathf.PerlinNoise(9*u, 7*v);
                float bark = Mathf.PerlinNoise(24*u + noise, 3*v);
                float h = kind switch {
                    Bark => bark * .76f + grain * .24f,
                    End => .55f + .19f * Mathf.Sin(68 * new Vector2(u-.5f, v-.5f).magnitude + noise * 2) + .1f * grain,
                    Coal => Mathf.Abs(noise - .5f) * 2 + grain * .17f,
                    _ => noise * .64f + grain * .36f
                };
                height[i] = h;
                Color c = tint * (.42f + h);
                c.a = kind == Bronze ? .72f : .13f + .2f * grain;
                albedo[i] = c;
            }
            for (int i = 0; i < height.Length; i++)
            {
                float h = height[i];
                float x = height[i % n == n-1 ? i : i+1], y = height[i < n*(n-1) ? i+n : i];
                float depth = kind == Bronze || kind == End ? .4f : 1.5f;
                var normal = new Vector3(depth*(h-x),depth*(h-y),1).normalized;
                float heat = kind == Coal ? Mathf.Clamp01(1.7f-5*h) : kind == Bark ? Mathf.Clamp01(2.1f-6*h) : 0;
                relief[i] = new Color(.5f+.5f*normal.x,.5f+.5f*normal.y,.56f+.48f*h,heat);
            }
            Texture2D Map(Color32[] pixels, bool linear)
            {
                var map = new Texture2D(n,n,TextureFormat.RGBA32,true,linear) { name=mat.name+(linear?" relief":" albedo") };
                map.SetPixels32(pixels); map.Apply(true,true); owned.Add(map); return map;
            }
            mat.mainTexture = Map(albedo,false);
            if (mat.HasProperty("_Relief")) mat.SetTexture("_Relief",Map(relief,true));
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic",kind == Bronze ? .82f : 0);
            if ((kind == Bark || kind == Coal) && mat.HasProperty("_EmissionColor"))
                mat.SetColor("_EmissionColor",new Color(3.5f,.52f,.055f) * (kind == Coal ? 1 : .6f));
        }

        /// Shapes revolved round their own Y axis, with irregular stone and bark ridges, and loose faces, in one mesh.
        internal sealed class Lathe
        {
            readonly List<Vector3> positions = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int>[] triangles;
            internal Lathe(int materials)
            {
                triangles = new List<int>[materials];
                for (int i=0;i<triangles.Length;i++) triangles[i] = new List<int>();
            }
            internal void Shell(int material, Vector3 centre, Quaternion rotation, Vector3 scale, int sides,
                                float rough, params (float y, float radius)[] profile) => Shell(material, false, centre, rotation, scale, sides, rough, profile);
            /// `disc`: the texture lies flat across it (cut ends).
            internal void Shell(int material, bool disc, Vector3 centre, Quaternion rotation, Vector3 scale, int sides,
                                float rough, params (float y, float radius)[] profile)
            {
                int first = positions.Count;
                var indices = triangles[material];
                for (int j=0;j<profile.Length;j++)
                for (int i=0;i<=sides;i++)
                {
                    float u = i/(float)sides, a = u*2*Mathf.PI;
                    float r = profile[j].radius * (1 + rough*Mathf.Sin(3*a+first) + rough*.55f*Mathf.Cos(5*a+j));
                    var p = new Vector3(r*Mathf.Cos(a), profile[j].y, r*Mathf.Sin(a));
                    positions.Add(centre + rotation * Vector3.Scale(scale,p));
                    uv.Add(disc ? new Vector2(.5f+.47f*p.x,.5f+.47f*p.z) : new Vector2(u,j/(float)(profile.Length-1)));
                    if (i==sides || j==profile.Length-1) continue;
                    int k=first+j*(sides+1)+i, next=k+sides+1;
                    if (profile[j].radius>0) { indices.Add(k); indices.Add(next); indices.Add(k+1); }
                    if (profile[j+1].radius>0) { indices.Add(k+1); indices.Add(next); indices.Add(next+1); }
                }
            }
            internal void Tri(int material, Vector3 centre, Quaternion rotation, Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Vector3 outward)
            {
                if (Vector3.Dot(Vector3.Cross(b-a,c-a),outward) < 0) { (b,c) = (c,b); (ub,uc) = (uc,ub); }
                int k = positions.Count;
                positions.Add(centre+rotation*a); positions.Add(centre+rotation*b); positions.Add(centre+rotation*c);
                uv.Add(ua); uv.Add(ub); uv.Add(uc);
                triangles[material].Add(k); triangles[material].Add(k+1); triangles[material].Add(k+2);
            }
            internal void Quad(int material, Vector3 centre, Quaternion rotation, Vector3 a, Vector3 b, Vector3 c, Vector3 d,
                               Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector3 outward)
            {
                Tri(material,centre,rotation,a,b,c,ua,ub,uc,outward); Tri(material,centre,rotation,a,c,d,ua,uc,ud,outward);
            }
            internal Mesh Bake(string name)
            {
                var mesh = new Mesh {name=name,subMeshCount=triangles.Length};
                mesh.SetVertices(positions); mesh.SetUVs(0,uv);
                for(int i=0;i<triangles.Length;i++) mesh.SetTriangles(triangles[i],i);
                mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
                return mesh;
            }
        }

        static Mesh Build()
        {
            var kit = new Lathe(5);
            void Shell(int material, Vector3 centre, Quaternion rotation, Vector3 scale, int sides, float rough, params (float y, float radius)[] profile) =>
                kit.Shell(material, material==End, centre, rotation, scale, sides, rough, profile);
            for (int i=0;i<12;i++)
            {
                var q = Quaternion.Euler(0,i*30,0);
                Shell(Stone,q*new Vector3(0,0,.409f),q,new Vector3(.113f,.15f+.018f*Mathf.Cos(7*i),.091f),
                      8,.085f,(-.08f,.78f),(.31f,1),(.8f,.89f),(1,.57f),(1.06f,0));
            }
            for (int i=0;i<21;i++)
            {
                var q = Quaternion.Euler(0,137.5f*i,0);
                Shell(Coal,q*Vector3.forward*(.062f*Mathf.Sqrt(i)),q,new Vector3(.084f,.098f,.076f),
                      7,.18f,(0,.82f),(.64f,1),(1,0));
            }
            for (int row=0;row<3;row++)
            for (int side=-1;side<=1;side+=2)
            {
                var q = Quaternion.Euler(0,18+row*86,0);
                var centre = q*new Vector3(side*(.142f-.026f*row),.123f+row*.12f,0);
                q *= Quaternion.Euler(90+side*2,0,0);
                var scale = new Vector3(.066f,.315f-.013f*row,.066f);
                Shell(Bark,centre,q,scale,16,.06f,(-1,.91f),(-.92f,1),(-.1f,.94f),(.88f,1),(1,.91f));
                foreach (int end in new[]{-1,1})
                {
                    var rot = q*Quaternion.Euler(end>0?0:180,0,0);
                    Shell(End,centre,rot,scale,16,0,(1,.91f),(1.005f,0));
                    if(row==0) Shell(Bronze,centre,rot,scale,16,0,(.77f,1),(.79f,1.11f),(.87f,1.11f),(.89f,1));
                }
            }
            return kit.Bake("Slate hearth and crossed pine");
        }
    }
}
