using UnityEngine;

namespace StarlightCabaret
{
    // A dropped prop may be lit hundreds of times over the life of a lobby.
    // Only materials and recordings belong to the shared kit.
    internal sealed class FireMesh : MonoBehaviour
    {
        Mesh mesh;
        internal static void Attach(GameObject owner, Mesh value)
        {
            owner.AddComponent<MeshFilter>().sharedMesh = value;
            owner.AddComponent<FireMesh>().mesh = value;
        }
        void OnDestroy() { if (mesh) Destroy(mesh); }
    }

    // The shader opens each strip towards the camera. Give it a curved
    // spine in world space, so updrafts travel up the tongue and separate
    // the tips even when viewed end-on. All strips use one material and draw.
    internal sealed class FireRibbons
    {
        const int Rows = 7;
        readonly struct Tongue
        {
            internal readonly Vector3 Root;
            internal readonly float Height, Width, Phase, Gain;
            internal Tongue(Vector3 anchor, float w, float h, float phase, float gain)
                => (Root, Width, Height, Phase, Gain) = (anchor, w, h, phase, gain);
        }
        readonly Tongue[] tongues;
        readonly Vector3[] positions;
        readonly Color32[] colors;
        readonly Mesh mesh;
        float next;

        internal FireRibbons(GameObject holder, FireLook look, float r, float h, int seed)
        {
            bool grate = look == FireLook.Hearth, small = look == FireLook.Torch;
            int n = look switch { FireLook.Hearth => 13, FireLook.Brazier => 11,
                FireLook.Campfire => 12, FireLook.Stove => 6, _ => 3 };
            var random = new System.Random(unchecked(seed * 7919 + 13));
            float F() => (float)random.NextDouble();
            tongues = new Tongue[n];
            positions = new Vector3[n * 2 * Rows];
            colors = new Color32[positions.Length];
            var uv = new Vector2[positions.Length];
            var data = new Vector4[positions.Length];
            var tri = new int[n * 6 * (Rows - 1)];
            int t = 0;
            for (int i = 0; i < n; i++)
            {
                float a = i * 2.39996f, d = Mathf.Sqrt((float)i / n);
                float x = d * Mathf.Cos(a), z = d * Mathf.Sin(a);
                float width = r * (.53f - .2f*d + .13f*F());
                float height = h * (1.23f - .61f*d) * (.87f + .27f*F());
                var root = new Vector3(x, .025f * F(), z) * (r * .83f);
                if (grate)
                {
                    // A broad rear flame behind the logs and a broken row of
                    // shorter flames between the front log and the iron rail.
                    bool front = i >= 8;
                    float lane = front ? (i - 10)*.46f : (i - 3.5f)*.263f;
                    root = new Vector3(lane*r, r*(front ? .09f : .32f), r*(front ? -.57f : .37f*z));
                    height = h * (front ? .34f + .23f*F() : (1.12f - .46f*Mathf.Abs(lane))*(.88f+.32f*F()));
                    width = r * (front ? .34f+.11f*F() : .43f+.17f*F());
                }
                if (small) width = r * (i == 0 ? 1.45f : .97f);
                float phase = F()*21;
                tongues[i] = new Tongue(root, width, height, phase, small ? 1 : .86f+.14f*F());
                for (int j = 0; j < Rows; j++)
                {
                    int k = 2*(i*Rows+j);
                    float y = (float)j/(Rows-1);
                    uv[k] = new Vector2(0,y); uv[k+1] = new Vector2(1,y);
                    if (j == 0) continue;
                    tri[t++] = k-2; tri[t++] = k; tri[t++] = k-1;
                    tri[t++] = k-1; tri[t++] = k; tri[t++] = k+1;
                }
            }
            mesh = new Mesh { name = "Updraft" };
            mesh.MarkDynamic();
            Sample(0, 1, data);
            mesh.uv = uv;
            mesh.SetUVs(1, data);
            mesh.triangles = tri;
            mesh.bounds = new Bounds(Vector3.up*h*.53f, new Vector3(5*r+h, h*3.2f, 5*r+h));
            FireMesh.Attach(holder, mesh);
        }

        internal void Sample(float time, float heat, Vector4[] initial = null)
        {
            if (time < next && initial == null && heat >= .6f) return;
            next = time + 1f/48;
            float gain = Mathf.SmoothStep(0, 1, heat/.63f);
            for (int i = 0; i < tongues.Length; i++)
            {
                var f = tongues[i];
                float p = f.Phase + time*(3.7f+.53f*(i%5));
                float breath = Mathf.Sin(p)*.086f + Mathf.Sin(p*1.79f)*.049f;
                float hot = gain*f.Gain*(.94f+breath);
                // Curve each row before applying camera-facing width on the GPU.
                for (int j = 0; j < Rows; j++)
                {
                    int k = 2*(i*Rows+j);
                    float y = (float)j/(Rows-1), wave = p-5.3f*y;
                    var offset = new Vector3(.46f*Mathf.Sin(wave)+.21f*Mathf.Sin(wave*1.92f),
                        breath*f.Height/f.Width, .34f*Mathf.Cos(wave+.81f*i));
                    positions[k] = positions[k+1] = f.Root + offset*(y*f.Width*Mathf.Min(1,heat));
                    colors[k] = colors[k+1] = new Color32(255,255,255,(byte)Mathf.Min(255,255*hot));
                    if (initial != null)
                        initial[k] = initial[k+1] = new Vector4(f.Phase, f.Width, f.Height, f.Phase*3.7f);
                }
            }
            mesh.SetVertices(positions,0,positions.Length,UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
            mesh.colors32 = colors;
        }
    }
}
