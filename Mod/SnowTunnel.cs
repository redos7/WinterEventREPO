using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The train's snow tunnel south-west of the pond: a boarded hall that begins behind the sleigh's crossing and an arcade past
    // the great tree (Authoring/snow_tunnel.py -> Mod/Grounds/tunnel.json; its posts and walls are the map's own boxes, from
    // Venue/extras.json). It stands in the place of the estate model's short lantern shed. The model itself may not change (its
    // hash is the map's identity), so the shed, two spans of handrail and two lanterns by the line are only switched off, and are
    // there again on a world that does not say it has `snow_tunnel` (VenueModel.ShowTunnel).
    // While the train goes through: a little snow dust sifts from the boards over each coach, the lamps sway and flicker, the
    // engine's smoke rolls along under the roof (TrainVisuals.Puff), everything rings (RouteSights.Shed).
    // Of its lamps at most `Burning` are real lights at once, the nearest to the eye; the shed had eight. Nothing here is told
    // to the server; every client sees it by the train's place.
    [DefaultExecutionOrder(15670)]
    internal sealed class SnowTunnel : MonoBehaviour
    {
        internal const string OldShed = "Lantern snow shed", OldLamp = "Snow shed oil lamp";
        const int Burning = 8; const float LampReach = 38, DustReach = 26;
        static SnowTunnel instance;
        internal static float From { get; private set; } = 59.65f;
        internal static float To { get; private set; } = 99.2f;
        /// Whether it is there: built, and this world has it.
        internal static bool Stands => instance && instance.isActiveAndEnabled && instance.venue?.TunnelShown == true;
        internal static int Lit { get; private set; }
        internal static int Triangles { get; private set; }
        internal static int Dust { get; private set; }

        sealed class Section { internal float S0, S1; internal Vector2[] Roof; internal float[] Ribs; }
        sealed class Lamp { internal Vector3 At; internal float S, Level, Now; internal Light Light; internal bool Wanted; }
        readonly List<Section> sections = new List<Section>(); readonly List<Lamp> lamps = new List<Lamp>();
        VenueModel venue; ScenicTrack track; ParticleSystem dust; Transform root; float nextLook; float[] before;

        // ---- the old shed's surroundings
        /// Takes the bars and posts named in extras.json out of the trestle's mesh; returns them as a mesh of their own.
        internal static Mesh TakeRails(Mesh trestle, Material[] paints, JArray spans, JObject crossing, out Material[] used)
        {
            var at = trestle.vertices; var normals = trestle.normals; var uv = trestle.uv; var taken = new List<List<int>>(); var worn = new List<Material>();
            foreach (var group in spans.GroupBy(q => (int)q["slot"]))
            {
                var all = new List<int>(trestle.GetTriangles(group.Key)); var own = new List<int>();
                // (the bar over the campfire's trail left this slot already: what lay behind it moved up)
                foreach (var span in group.OrderByDescending(q => (int)q["start"]))
                {
                    int start = (int)span["start"], count = (int)span["count"];
                    if (crossing != null && (int)crossing["slot"] == group.Key && start > (int)crossing["start"]) start -= (int)crossing["count"];
                    own.AddRange(all.GetRange(start, count)); all.RemoveRange(start, count);
                }
                trestle.SetTriangles(all, group.Key, false); taken.Add(own); worn.Add(paints[group.Key]);
            }
            var place = new Dictionary<int, int>(); var v = new List<Vector3>(); var n = new List<Vector3>(); var u = new List<Vector2>();
            foreach (var part in taken) for (int k = 0; k < part.Count; k++)
            {
                if (!place.TryGetValue(part[k], out int to)) { place[part[k]] = to = v.Count; v.Add(at[part[k]]); n.Add(normals[part[k]]); u.Add(uv.Length > 0 ? uv[part[k]] : Vector2.zero); }
                part[k] = to;
            }
            var mesh = new Mesh { name = "Old rails by the snow shed" }; mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, u); mesh.subMeshCount = taken.Count;
            for (int k = 0; k < taken.Count; k++) mesh.SetTriangles(taken[k], k);
            mesh.RecalculateBounds(); used = worn.ToArray(); return mesh;
        }
        /// Whether a lantern by the line is one the tunnel takes the place of: its box is among those of the older worlds.
        internal static bool Covers(VenueModel venue, Vector3 foot) => venue != null && venue.TunnelOld.Any(o => o && o.name == "Grounds line lantern collision" && new Vector2(o.transform.localPosition.x - foot.x, o.transform.localPosition.z - foot.z).sqrMagnitude < .04f);

        // ---- building it, a part a step
        static JObject Read(string name)
        {
            using var stream = typeof(SnowTunnel).Assembly.GetManifestResourceStream(name) ?? throw new InvalidDataException("no " + name);
            using var reader = new StreamReader(stream); return JObject.Parse(reader.ReadToEnd());
        }
        sealed class Shape { internal string Name, Paint; internal Vector3[] V, N; internal Vector2[] U; internal int[] T; }
        static Shape Arrays(JToken part)
        {
            Vector3 P(JToken q) => new Vector3((float)q[0], (float)q[1], (float)q[2]);
            var s = new Shape { Name = (string)part["name"], Paint = (string)part["material"], V = part["vertices"].Select(P).ToArray(), T = part["triangles"].SelectMany(q => q.Select(i => (int)i)).ToArray() };
            if (part["normals"] is JArray n && n.Count == s.V.Length) s.N = n.Select(P).ToArray();
            if (part["uv"] is JArray u && u.Count == s.V.Length) s.U = u.Select(q => new Vector2((float)q[0], (float)q[1])).ToArray();
            return s;
        }
        internal static IEnumerator Build(Transform grounds, VenueModel venue, JArray shed, Func<string, Material> paint, MeshRenderer like, MaterialPropertyBlock bounce, List<UnityEngine.Object> owned)
        {
            var reading = System.Threading.Tasks.Task.Run(() => { var d = Read("GroundsTunnel.json"); return (d, d["parts"].Select(Arrays).ToList(), (shed ?? new JArray()).Select(Arrays).ToList()); });
            while (!reading.IsCompleted) yield return null;
            var (data, parts, old) = reading.Result;
            var go = new GameObject("Snow tunnel"); go.transform.SetParent(grounds, false); var self = go.AddComponent<SnowTunnel>(); self.venue = venue; self.root = grounds;
            self.track = new ScenicTrack(venue.ExpressPath, venue.ExpressSouthIndex);
            From = (float)data["span"][0]; To = (float)data["span"][1]; Triangles = 0; Dust = 0;
            foreach (var q in data["sections"])
                self.sections.Add(new Section { S0 = (float)q["s"][0], S1 = (float)q["s"][1], Ribs = q["ribs"].Select(r => (float)r).ToArray(), Roof = q["roof"].Select(r => new Vector2((float)r[0], (float)r[1])).ToArray() });
            Material timber = Timber(paint("Oak"), owned);
            GameObject Draw(Shape s, Transform parent, bool shadows)
            {
                var mesh = new Mesh { name = s.Name, indexFormat = s.V.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; owned.Add(mesh);
                mesh.vertices = s.V; if (s.U != null) mesh.uv = s.U; mesh.SetTriangles(s.T, 0); if (s.N != null) mesh.normals = s.N; else mesh.RecalculateNormals(); mesh.RecalculateBounds();
                var o = new GameObject(s.Name); o.transform.SetParent(parent, false); o.AddComponent<MeshFilter>().sharedMesh = mesh; var r = o.AddComponent<MeshRenderer>();
                r.sharedMaterial = s.Paint == "wood" ? timber : paint(s.Paint);
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off; r.receiveShadows = true; r.lightProbeUsage = like.lightProbeUsage; r.reflectionProbeUsage = like.reflectionProbeUsage;
                if (!bounce.isEmpty) r.SetPropertyBlock(bounce); Triangles += s.T.Length / 3; return o;
            }
            foreach (var part in parts)
            {
                // (Lips and icicles hang on the grounds themselves, where a snowball finds them: SnowSurface.Apply.)
                bool sheds = part.Name.StartsWith("Grounds ", StringComparison.Ordinal);
                var o = Draw(part, sheds ? grounds : go.transform, part.Name == "Tunnel timber" || part.Name == "Tunnel roof snow"); if (sheds) venue.TunnelNew.Add(o);
                if (part.Name == "Tunnel snow between the boards") Snowfall.Also(o.GetComponent<MeshFilter>().sharedMesh, () => Stands);          // (it lies over all of the ceiling)
                yield return null;
            }
            foreach (var part in old) { venue.TunnelOld.Add(Draw(part, grounds, false)); yield return null; }
            foreach (var q in data["lamps"])
            {
                var place = new Vector3((float)q["at"][0], (float)q["at"][1], (float)q["at"][2]); float s = (float)q["s"]; bool portal = s < From, arcade = self.sections.Count > 1 && s > self.sections[1].S0;
                var lamp = new GameObject("Snow tunnel lamp").AddComponent<Light>(); lamp.transform.SetParent(go.transform, false); lamp.transform.localPosition = place;
                lamp.type = LightType.Point; lamp.color = new Color(1f, .61f, .31f); lamp.range = portal ? 6.6f : arcade ? 4.4f : 5.2f; lamp.shadows = LightShadows.None; lamp.enabled = false;
                // (dimmer past the great tree: nothing there outshines it)
                self.lamps.Add(new Lamp { At = place, S = s, Level = (portal ? 2.7f : arcade ? 1.5f : 2.2f) * NightLevels.LampsOutdoors, Light = lamp });
            }
            yield return null;
            foreach (var q in data["names"])
            {
                var out_ = new Vector3((float)q["out"][0], 0, (float)q["out"][2]);
                try { FestiveLettering.Plaque(go.transform, "snow tunnel", Treatment.Carved, new Vector3((float)q["at"][0], (float)q["at"][1], (float)q["at"][2]) + out_ * .005f, out_, new Vector2(2.3f, .34f), L.T("ТУННЕЛЬ «МЕТЕЛИЦА»"), "Snow tunnel lettering"); }
                catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Snow tunnel: no name on its portal: " + e.GetType().Name + " " + e.Message); }
            }
            self.dust = self.Sift(owned);
            instance = self; venue.TunnelNew.Add(go); if (venue.TunnelShown is bool shown) venue.ShowTunnel(shown);
            Debug.Log("[Starlight Cabaret] Snow tunnel: s " + From.ToString("F1") + " to " + To.ToString("F1") + ", " + Triangles + " triangles, " + self.lamps.Count + " lamps, " + Burning + " of them lights at once; old shed: " + venue.TunnelOld.Count + " things kept for an older world");
        }
        // The estate's own oak with the sheet of boards on it (Authoring/snow_tunnel_wood.py).
        static Material Timber(Material oak, List<UnityEngine.Object> owned)
        {
            var m = new Material(oak) { name = "Tunnel timber" }; owned.Add(m);
            using var stream = typeof(SnowTunnel).Assembly.GetManifestResourceStream("GroundsTunnelWood.png"); if (stream == null) return m;
            using var bytes = new BinaryReader(stream);
            var sheet = new Texture2D(2, 2, TextureFormat.RGBA32, true, false) { name = "Tunnel wood", filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            // (along a board it repeats; across it must not run into the next strip)
            sheet.wrapModeU = TextureWrapMode.Repeat; sheet.wrapModeV = TextureWrapMode.Clamp; owned.Add(sheet);
            if (!HallPictures.Load(sheet, bytes.ReadBytes((int)stream.Length), true)) return m;
            foreach (var id in new[] { "_MainTex", "_BaseMap" }) if (m.HasProperty(id)) { m.SetTexture(id, sheet); m.SetTextureScale(id, Vector2.one); }
            foreach (var id in new[] { "_Color", "_BaseColor" }) if (m.HasProperty(id)) m.SetColor(id, Color.white);
            return m;
        }
        ParticleSystem Sift(List<UnityEngine.Object> owned)
        {
            var go = new GameObject("Snow tunnel dust"); go.transform.SetParent(transform, false); var p = go.AddComponent<ParticleSystem>(); p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = p.main; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 260; main.startSpeed = 0; main.gravityModifier = .16f;
            var emission = p.emission; emission.enabled = false; var shape = p.shape; shape.enabled = false;
            var fade = p.colorOverLifetime; fade.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .12f), new GradientAlphaKey(.8f, .6f), new GradientAlphaKey(0, 1) }); fade.color = g;
            var drag = p.limitVelocityOverLifetime; drag.enabled = true; drag.drag = 1.3f; drag.limit = 40;
            var noise = p.noise; noise.enabled = true; noise.strength = .22f; noise.frequency = .7f; noise.quality = ParticleSystemNoiseQuality.Low;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = QuestKit.Particles(new Color(.86f, .91f, 1f, 1f), owned); r.shadowCastingMode = ShadowCastingMode.Off;
            p.Play(); return p;
        }
        void OnDestroy() { if (instance == this) instance = null; Lit = 0; }

        // ---- where things are
        Section At(float s) => sections.Count > 1 && s > sections[1].S0 ? sections[1] : sections[0];
        static float Ceiling(Section q, float o)
        {
            for (int k = 1; k < q.Roof.Length; k++) if (o <= q.Roof[k].x || k == q.Roof.Length - 1) return Mathf.Lerp(q.Roof[k - 1].y, q.Roof[k].y, Mathf.InverseLerp(q.Roof[k - 1].x, q.Roof[k].x, o));
            return 5;
        }
        // `o` beside the rail (positive: the mountain's side), `h` over its bed, in the venue's measure.
        Vector3 Beside(float s, float o, float h) => track.At(s) + track.Frame(s) * new Vector3(o, h, 0);
        /// Under its roof: how much room there is from this point of the world up to the boards.
        internal static bool Room(Vector3 world, out float room)
        {
            room = 0; if (!Stands) return false; var self = instance; var p = self.root.InverseTransformPoint(world);
            if (p.x < -36 || p.x > 9 || p.z > -48 || p.z < -68) return false;
            float best = 1e9f, where = 0;
            for (float s = From; s <= To; s += 1f) { var d = self.track.At(s) - p; d.y = 0; if (d.sqrMagnitude < best) { best = d.sqrMagnitude; where = s; } }
            if (best > 2.4f * 2.4f) return false;
            var local = Quaternion.Inverse(self.track.Frame(where)) * (p - self.track.At(where)); room = Ceiling(self.At(where), local.x) - local.y; return room > 0;
        }

        void Update()
        {
            var sights = RouteSights.Instance; var cam = Camera.main; if (!cam || !root) return;
            var eye = root.InverseTransformPoint(cam.transform.position); bool near = eye.x > -72 && eye.x < 46 && eye.z < -8;
            float speed = sights && sights.train != null ? sights.Speed : 0;
            Lamps(eye, near, sights, speed);
            if (!near || !sights || sights.train == null) { before = null; return; }
            Sift(eye, sights, speed);
        }
        void Lamps(Vector3 eye, bool near, RouteSights sights, float speed)
        {
            if (Time.time >= nextLook)
            {
                nextLook = Time.time + .25f; int left = Burning;
                foreach (var l in lamps) l.Wanted = false;
                if (near) foreach (var l in lamps.OrderBy(l => (l.At - eye).sqrMagnitude)) { if (left-- <= 0 || (l.At - eye).sqrMagnitude > LampReach * LampReach) break; l.Wanted = true; }
            }
            int burning = 0; foreach (var l in lamps) if (l.Now > 0) burning++;
            Lit = 0; float t = Time.time, dt = Time.deltaTime, front = sights && sights.train != null ? sights.train.TravelDistance : -100, tail = sights && sights.train != null ? front - sights.train.TailDistance : -100;
            for (int k = 0; k < lamps.Count; k++)
            {
                // (one that is to burn waits until another has gone out: never more than `Burning` at once)
                var l = lamps[k]; bool on = l.Now > 0; l.Now = Mathf.MoveTowards(l.Now, l.Wanted && (on || burning < Burning) ? 1 : 0, dt * 2.2f); if (!on && l.Now > 0) burning++;
                if (l.Now <= 0) { if (l.Light.enabled) l.Light.enabled = false; continue; }
                // An oil flame: quiet by itself, shaken by the train's wind while it goes by.
                float shaken = speed > .5f && l.S < front + 5 && l.S > tail - 5 ? Mathf.Clamp01(speed / 4.6f) : 0;
                float flame = 1 + .05f * Mathf.Sin(t * 5.1f + k * 2.3f) + shaken * (.16f * (Mathf.PerlinNoise(t * 6.5f, k * 7.1f) - .5f) * 2 - .06f);
                l.Light.enabled = true; l.Light.intensity = l.Level * l.Now * flame; Lit++;
            }
        }
        // Each engine and coach shakes a little snow from between the boards as its middle passes a rib.
        void Sift(Vector3 eye, RouteSights sights, float speed)
        {
            int bodies = 6; bool first = before == null; before ??= new float[bodies];
            for (int k = 0; k < bodies; k++)
            {
                float s = k == 0 ? sights.train.TravelDistance : sights.train.CarPosition(k - 1), last = before[k]; before[k] = s;
                float step = first ? 0 : track.Delta(last, s); if (speed < .6f || step <= 0 || step > 2 || s < From || last > To) continue;
                foreach (var q in sections) foreach (float rib in q.Ribs)
                {
                    if (rib <= last || rib > s || (track.At(rib) - eye).sqrMagnitude > DustReach * DustReach) continue;
                    int flecks = k == 0 ? 11 : 6;
                    for (int n = 0; n < flecks; n++)
                    {
                        float o = Mathf.Lerp(q.Roof[0].x + .6f, q.Roof[q.Roof.Length - 1].x - .7f, UnityEngine.Random.value), along = rib + UnityEngine.Random.Range(-.9f, .9f);
                        var from = Beside(Mathf.Clamp(along, q.S0 + .1f, q.S1 - .1f), o, Ceiling(q, o) - .08f); bool clump = UnityEngine.Random.value < .14f;
                        dust.Emit(new ParticleSystem.EmitParams { position = root.TransformPoint(from), velocity = root.TransformDirection(track.Heading(rib)) * speed * UnityEngine.Random.Range(.05f, .28f) + Vector3.down * UnityEngine.Random.Range(.1f, .5f),
                            startSize = clump ? UnityEngine.Random.Range(.05f, .08f) : UnityEngine.Random.Range(.015f, .036f), startLifetime = UnityEngine.Random.Range(1.5f, 2.8f), startColor = new Color(1, 1, 1, clump ? .85f : UnityEngine.Random.Range(.35f, .7f)) }, 1);
                        Dust++;
                    }
                }
            }
        }
    }
}
