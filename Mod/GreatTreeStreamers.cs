using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    // Paper streamers beside the great tree (TreeRibbon.shader): four brass tubes with a bow stand in the snow, two on either side as one sees it from the pond. They
    // burst when the star wakes, with the second and the last of the finale's pictures and, the great ones, with the last chord; in the small show once, with its last chord.
    // Its soft pops are a part of the piece (finale_sounds.py has the same seconds).
    internal sealed partial class GreatTreeLook
    {
        internal const float RibbonStays = 21; const int RibbonJoints = 52; const float Pond = -.26f;
        /// When, which tubes (0 the pair before, 1 the pair behind), how many on either side, which family of tones (0 gold, champagne, ruby; 1 ice, pearl, violet; 2 all the gold with ruby and emerald).
        static readonly (float At, int Pair, int Many, int Family)[] volleys = { (TreeFinale.Star, 0, 19, 0), (TreeFinale.Music + TreeFinale.Part, 1, 16, 1), (TreeFinale.Music + 3 * TreeFinale.Part, 0, 19, 0), (TreeFinale.Last + .5f, 0, 30, 2), (TreeFinale.Last + .62f, 1, 21, 0) };
        static readonly Vector2[] tubes = { new Vector2(7.98f, -.56f), new Vector2(7.47f, 2.87f) };       // metres to the right and behind, seen from the pond; the same to the left: in the snow, three metres from the fountains, before the wall of logs
        static Vector3 TubeAt(int pair, int side) { Vector3 right = new Vector3(-Mathf.Sin(Pond), 0, Mathf.Cos(Pond)), behind = new Vector3(-Mathf.Cos(Pond), 0, -Mathf.Sin(Pond)); return right * (tubes[pair].x * side) + behind * tubes[pair].y + Vector3.down * GreatTreeStand.High; }
        Material ribbon; MeshRenderer ribbons;
        void Streamers()
        {
            var s = new GreatTreeStand.Shape(); Color brass = new Color(.80f, .55f, .20f), dark = new Color(.10f, .06f, .03f), red = new Color(.56f, .030f, .045f);
            for (int pair = 0; pair < 2; pair++) for (int side = -1; side <= 1; side += 2)
            {
                var at = TubeAt(pair, side); var lean = Quaternion.FromToRotation(Vector3.up, (Vector3.up + new Vector3(at.x, 0, at.z).normalized * (pair == 0 ? .05f : .17f)).normalized); var face = Quaternion.LookRotation(new Vector3(at.x, 0, at.z));
                s.Turned(at, Quaternion.identity, 20, brass, GreatTreeStand.Brass, (.135f, 0), (.135f, .025f), (.085f, .060f), (.060f, .085f), (0, .090f));
                s.Turned(at + Vector3.up * .06f, lean, 20, brass, GreatTreeStand.Brass, (.055f, 0), (.066f, .015f), (.062f, .040f), (.062f, .30f), (.072f, .315f), (.072f, .345f), (.062f, .36f), (.064f, .60f), (.082f, .655f), (.082f, .670f), (.064f, .668f)); s.Turned(at + Vector3.up * .06f, lean, 16, dark, GreatTreeStand.Oak, (.062f, .62f), (0, .60f));
                GreatTreeOrnaments.Make(s, 4, 0, at + lean * (Vector3.up * .47f) + face * Vector3.forward * .068f, face, 1.5f);
            }
            Part("Tubes for the streamers", Own(s.Bake("Tubes for the streamers")), solid, true);
            var shade = Shade("TreeRibbon"); if (!shade) { Debug.LogWarning("[Starlight Cabaret] The great tree throws no streamers: their shader is missing"); return; } ribbon = Own(new Material(shade) { name = "Great tree streamers" }); ribbon.SetTexture("_Glow", glow);
            var v = new List<Vector3>(); var a = new List<Vector4>(); var b = new List<Vector4>(); var t = new List<int>(); int number = 0;
            foreach (var y in volleys) for (int side = -1; side <= 1; side += 2) for (int k = 0; k < y.Many; k++)
            {
                float luck = (++number * .61803f) % 1; int start = v.Count; for (int j = 0; j <= RibbonJoints; j++) for (int e = -1; e <= 1; e += 2) { v.Add(Vector3.zero); a.Add(new Vector4(y.At, tubes[y.Pair].x * side, tubes[y.Pair].y, k)); b.Add(new Vector4(j / (float)RibbonJoints, e, luck, y.Family)); }
                for (int j = 0; j < RibbonJoints; j++) { int q = start + j * 2; t.Add(q); t.Add(q + 1); t.Add(q + 2); t.Add(q + 2); t.Add(q + 1); t.Add(q + 3); }
            }
            var m = Simple("Streamers", v, null, a, b, t); m.bounds = new Bounds(Vector3.up * 7, new Vector3(50, 26, 50)); ribbons = Part("Streamers", Own(m), ribbon, false).GetComponent<MeshRenderer>(); ribbons.enabled = false; Vector3 r = new Vector3(-Mathf.Sin(Pond), 0, Mathf.Cos(Pond)), h = new Vector3(-Mathf.Cos(Pond), 0, -Mathf.Sin(Pond)); ribbon.SetVector("_Right", new Vector4(r.x, r.z, h.x, h.z));
        }
        static readonly int VolleyId = Shader.PropertyToID("_Volley");
        /// `f` the finale's seconds, on past its end while paper lies there (0: none); `small`: the small show's own, in which few fly, once.
        internal void Throw(float f, bool small)
        {
            if (!ribbons) return; if (small) f = f > 0 ? f - TreeFinale.ShowEnd + TreeFinale.Last : 0; bool any = false; if (f > 0) foreach (var y in volleys) if ((!small || y.Family == 2) && f > y.At && f < y.At + RibbonStays) any = true; any |= Rehearsing; /* (all of it still in the tubes: nothing is seen) */ if (ribbons.enabled != any) ribbons.enabled = any; if (!any) return;
            ribbon.SetVector(VolleyId, new Vector4(f, small ? 1 : 0, 0, 0)); ribbon.SetVector(FootId, Root.transform.position); ribbon.SetColor(HueId, TreeFinale.Hue(air, .8f));
        }
    }
}
