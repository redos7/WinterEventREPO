using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    // Where the two other ways come out on the estate (Server/src/prison_ways.rs): an old cellar's doors at the glass wall of the
    // hall, and the mouth of a siding beside the line. They stand there together with the drift for as long as somebody may come
    // out, so nobody outside can tell which it will be.
    internal sealed partial class PrisonEscape
    {
        static JToken Plan(string way, string what) => Prison.WayOut[way][what];
        static Vector3 P(JToken t) => CabaretPlugin.Origin + new Vector3((float)t[0], (float)t[1], (float)t[2]);
        static Vector3 Doors => P(Plan("shelf", "door")) + (Bar.Supported ? Bar.CellarBy : Vector3.zero); // (the bar stands where they were: Server/src/prison_escape.rs does the same)
        static Vector3 Shed => P(Plan("cart", "shed"));
        /// Where they come out this evening.
        static Vector3 Exit => Prison.WayNow == 1 ? Doors + Vector3.up * .5f : Prison.WayNow == 2 ? Shed + new Vector3(0, .8f, .4f) : Drift + Vector3.up * .5f;
        static string Whither => Prison.WayNow == 1 ? L.T("за залом, у стеклянной стены • ловите касанием") : Prison.WayNow == 2 ? L.T("у железной дороги, за рынком • ловите касанием") : L.T("во дворе, под часами • ловите касанием");

        readonly Transform[] yard = new Transform[2]; readonly List<Collider>[] yardSolid = { new List<Collider>(), new List<Collider>() };
        Transform leafL, leafR, lid, flapL, flapR, tub; float opensAt = -99, stirredYard, titleAt; bool outYet, crashed, tipped, warmed;
        /// A part the art has brought for the yard, or a grey one.
        readonly Dictionary<string, Transform> yardParts = new Dictionary<string, Transform>();
        Transform Grey(string name, Transform home, Vector3 at) { var t = new GameObject(name + " (grey)").transform; t.SetParent(home, false); t.localPosition = at; yardParts[name] = t; return t; }
        void BuildYard(Material snow)
        {
            var wood = QuestReplaceKit.Lit(new Color(.30f, .19f, .11f), 0, .12f, new Color(.020f, .013f, .008f), owned); var iron = QuestReplaceKit.Lit(new Color(.17f, .16f, .17f), .6f, .4f, new Color(.010f, .010f, .012f), owned);
            var coal = QuestReplaceKit.Lit(new Color(.05f, .05f, .055f), .1f, .35f, new Color(.006f, .006f, .008f), owned); var black = QuestReplaceKit.Lit(new Color(.02f, .018f, .016f), 0, 0, Color.black, owned);
            void Block(Transform home, Vector3 at, Vector3 size, Material paint, Quaternion? turn = null, PrimitiveType kind = PrimitiveType.Cube) { var g = QuestReplaceKit.Block(home, kind, at, size, turn ?? Quaternion.identity, paint); g.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; }
            for (int i = 0; i < 2; i++) { yard[i] = new GameObject(i == 0 ? "Escape cellar doors" : "Escape siding").transform; yard[i].SetParent(transform, false); yard[i].position = i == 0 ? P(Plan("shelf", "door")) : Shed; yard[i].gameObject.SetActive(false); }
            void Solids(int which, JToken rows)
            {
                foreach (var row in (JArray)rows)
                {
                    var go = new GameObject("Escape yard box"); go.transform.SetParent(yard[which], false); go.transform.position = P(row); go.transform.rotation = Quaternion.Euler(0, 0, (float)row[6]);
                    var box = go.AddComponent<BoxCollider>(); box.size = new Vector3((float)row[3], (float)row[4], (float)row[5]); box.enabled = false; CabaretGround.Mark(box, transform, global::Materials.Type.Wood); yardSolid[which].Add(box);
                }
            }
            Solids(0, Plan("shelf", "door_solids")); Solids(1, Plan("cart", "shed_solids"));
            var ball = new GameObject("Escape heap collision"); ball.transform.SetParent(yard[1], false); ball.transform.position = P(Plan("cart", "heap")); var round = ball.AddComponent<SphereCollider>(); round.radius = (float)Plan("cart", "heap_ball"); round.enabled = false; CabaretGround.Mark(round, transform, global::Materials.Type.Snow); yardSolid[1].Add(round);

            // The cellar: a slanting frame against the wall, two leaves over it, an old snow on them.
            var tilt = Quaternion.Euler(0, 0, -17); var c = yard[0]; var frame = Grey("Cellar.frame", c, Vector3.zero);
            foreach (float z in new[] { -.75f, .75f }) Block(frame, new Vector3(0, .20f, z), new Vector3(1.50f, .42f, .10f), wood, tilt); Block(frame, new Vector3(-.72f, .28f, 0), new Vector3(.10f, .56f, 1.5f), wood); Block(frame, new Vector3(.72f, .08f, 0), new Vector3(.10f, .20f, 1.5f), wood);
            var mouth = Grey("Cellar.mouth", c, new Vector3(0, .17f, 0)); Block(mouth, Vector3.zero, new Vector3(1.36f, .02f, 1.40f), black, tilt);
            Transform Leaf(string name, float side) { var hinge = Grey(name, c, tilt * new Vector3(0, .40f, side * .72f) + new Vector3(0, -.03f, 0)); hinge.localRotation = tilt; Block(hinge, new Vector3(0, 0, -side * .355f), new Vector3(1.42f, .05f, .70f), wood); Block(hinge, new Vector3(.3f, .035f, -side * .35f), new Vector3(.06f, .02f, .62f), iron); Block(hinge, new Vector3(-.3f, .035f, -side * .35f), new Vector3(.06f, .02f, .62f), iron); return hinge; }
            leafL = Leaf("Cellar.leaf.L", -1); leafR = Leaf("Cellar.leaf.R", 1);
            lid = Grey("Cellar.snow", c, tilt * new Vector3(-.05f, .40f, 0)); lid.localRotation = tilt; Block(lid, Vector3.zero, new Vector3(1.15f, .20f, 1.10f), snow, Quaternion.Euler(0, 12, 0), PrimitiveType.Sphere); Block(lid, new Vector3(-.35f, .02f, .34f), new Vector3(.7f, .18f, .6f), snow, null, PrimitiveType.Sphere);

            // The siding: a timber mouth in a bank of snow, two flaps, a few metres of rail, a buffer, a heap of coal under snow.
            var s = yard[1]; var shed = Grey("Siding.shed", s, Vector3.zero);
            Block(shed, new Vector3(-1.05f, .95f, -1.6f), new Vector3(1.9f, 2.0f, 3.4f), snow, null, PrimitiveType.Sphere); Block(shed, new Vector3(1.05f, .95f, -1.6f), new Vector3(1.9f, 2.0f, 3.4f), snow, null, PrimitiveType.Sphere); Block(shed, new Vector3(0, 1.75f, -1.6f), new Vector3(3.2f, 1.0f, 3.3f), snow, null, PrimitiveType.Sphere);
            foreach (float x in new[] { -.85f, .85f }) Block(shed, new Vector3(x, .85f, 0), new Vector3(.20f, 1.75f, .22f), wood); Block(shed, new Vector3(0, 1.72f, 0), new Vector3(2.1f, .22f, .26f), wood); Block(shed, new Vector3(0, .8f, -.9f), new Vector3(1.5f, 1.6f, .05f), black);
            Transform Flap(string name, float side) { var hinge = Grey(name, s, new Vector3(side * .75f, 0, .02f)); Block(hinge, new Vector3(-side * .37f, .82f, 0), new Vector3(.73f, 1.58f, .06f), wood); Block(hinge, new Vector3(-side * .34f, 1.2f, .04f), new Vector3(.6f, .06f, .02f), iron); return hinge; }
            flapL = Flap("Siding.flap.L", -1); flapR = Flap("Siding.flap.R", 1);
            var rails = Grey("Siding.rails", s, Vector3.zero); for (float z = .2f; z < 4.5f; z += .62f) Block(rails, new Vector3(0, .05f, z), new Vector3(1.1f, .08f, .18f), wood); foreach (float x in new[] { -.30f, .30f }) Block(rails, new Vector3(x, .12f, 2.2f), new Vector3(.06f, .08f, 4.6f), iron);
            Block(rails, new Vector3(0, .42f, 4.7f), new Vector3(1.2f, .22f, .22f), wood); foreach (float x in new[] { -.42f, .42f }) Block(rails, new Vector3(x, .25f, 4.8f), new Vector3(.16f, .6f, .16f), wood);
            var heap = Grey("Siding.heap", s, new Vector3(0, 0, 6.5f)); Block(heap, new Vector3(0, -.656f, 0), Vector3.one * 2.9f, snow, null, PrimitiveType.Sphere); for (int i = 0; i < 16; i++) { float a = i * 2.4f, r = .25f + .055f * i; Block(heap, new Vector3(Mathf.Sin(a) * r, .78f - .30f * r * r, Mathf.Cos(a) * r), Vector3.one * (.16f + .05f * (i % 4)), coal, Quaternion.Euler(i * 71, i * 133, i * 47)); }
            tub = Grey("Siding.truck", s, Vector3.zero); foreach (var (at, size) in new[] { (new Vector3(0, .30f, 0), new Vector3(.66f, .06f, 1.06f)), (new Vector3(-.33f, .58f, 0), new Vector3(.05f, .56f, 1.06f)), (new Vector3(.33f, .58f, 0), new Vector3(.05f, .56f, 1.06f)), (new Vector3(0, .58f, -.53f), new Vector3(.70f, .56f, .05f)), (new Vector3(0, .58f, .53f), new Vector3(.70f, .56f, .05f)) }) Block(tub, at, size, iron);
            foreach (float x in new[] { -.3f, .3f }) foreach (float z in new[] { -.32f, .32f }) Block(tub, new Vector3(x, .20f, z), new Vector3(.26f, .03f, .26f), iron, Quaternion.Euler(0, 0, 90), PrimitiveType.Cylinder);
            tub.gameObject.SetActive(false);
            if (Packed.Has("PrisonYard.glb")) StartCoroutine(YardSculpted());
        }
        static readonly Vector3 Slope = new Vector3(.956f, -.294f, 0); bool sculpted; readonly List<Transform> yardWheels = new List<Transform>();
        /// The art's own cellar and siding in place of the grey ones: their sheets hold no light, their snow is the yard's.
        System.Collections.IEnumerator YardSculpted()
        {
            var reading = HallWork.Run(9, () => Prison.Read("PrisonYard.glb"));
            while (!reading.IsCompleted) yield return null;
            if (reading.IsFaulted) { Debug.LogWarning("[Starlight Cabaret] Escape yard: " + reading.Exception?.InnerException?.Message); yield break; }
            var (g, pictures) = reading.Result; var materials = (JArray)g.Document["materials"]; var paints = new Material[materials.Count];
            for (int m = 0; m < paints.Length; m++)
            {
                string name = (string)materials[m]["name"]; int image = (int)g.Document["textures"][(int)materials[m]["pbrMetallicRoughness"]["baseColorTexture"]["index"]]["source"];
                var picture = new Texture2D(2, 2, TextureFormat.RGB24, true) { name = name, filterMode = FilterMode.Trilinear, anisoLevel = 6, wrapMode = TextureWrapMode.Clamp }; owned.Add(picture);
                if (pictures[image] != null) WorkerTexture.Fill(picture, pictures[image]); else HallPictures.Load(picture, g.ImageBytes(g.Document["images"][image]), true);
                paints[m] = QuestReplaceKit.Lit(name.EndsWith("Snow", StringComparison.Ordinal) ? (NightLevels.PackedSnow * 1.45f).gamma : Color.white, 0, .12f, Color.black, owned); paints[m].mainTexture = picture; yield return null;
            }
            var shapes = new List<(string name, Mesh mesh, Material paint)>();
            foreach (var node in (JArray)g.Document["nodes"])
            {
                if (node["mesh"] == null) continue; int mesh = (int)node["mesh"]; var shape = new Mesh { name = (string)node["name"] }; owned.Add(shape); g.FillMesh(shape, mesh, false);
                shapes.Add((shape.name, shape, paints[(int)g.Document["meshes"][mesh]["primitives"][0]["material"]])); yield return null;
            }
            foreach (var grey in yardParts.Values) foreach (Transform piece in grey) Destroy(piece.gameObject);
            Transform Put(Transform home, Mesh mesh, Material paint, Vector3 at, Quaternion turn)
            {
                var part = new GameObject(mesh.name); part.transform.SetParent(home, false); part.transform.localPosition = at; part.transform.localRotation = turn; part.AddComponent<MeshFilter>().sharedMesh = mesh;
                var drawn = part.AddComponent<MeshRenderer>(); drawn.sharedMaterial = paint; drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; drawn.receiveShadows = true; return part.transform;
            }
            foreach (var (name, mesh, paint) in shapes)
            {
                if (name == "Siding.wheel") { for (int i = 0; i < 4; i++) yardWheels.Add(Put(tub, mesh, paint, Quaternion.Euler(0, -90, 0) * new Vector3(i % 2 == 0 ? -.32f : .32f, .22f, i < 2 ? -.30f : .30f), Quaternion.Euler(0, -90, 0))); continue; }
                if (!yardParts.TryGetValue(name, out var home)) { home = new GameObject(name).transform; home.SetParent(yard[name.StartsWith("Cellar", StringComparison.Ordinal) ? 0 : 1], false); }
                else if (name != "Siding.truck") home.localRotation = Quaternion.identity;
                switch (name) { case "Cellar.leaf.L": home.localPosition = new Vector3(.05f, .320f, -.75f); break; case "Cellar.leaf.R": home.localPosition = new Vector3(.05f, .320f, .75f); break; case "Siding.flap.L": home.localPosition = new Vector3(-.75f, .86f, 0); break; case "Siding.flap.R": home.localPosition = new Vector3(.75f, .86f, 0); break; case "Siding.truck": break; default: home.localPosition = Vector3.zero; break; }
                Put(home, mesh, paint, Vector3.zero, name == "Siding.truck" ? Quaternion.Euler(0, -90, 0) : Quaternion.identity);
            }
            var lamp = new GameObject("Lamp of the siding").AddComponent<Light>(); lamp.transform.SetParent(yard[1], false); lamp.transform.localPosition = new Vector3(.63f, 1.30f, .34f); lamp.type = LightType.Point; lamp.color = new Color(1, .70f, .38f); lamp.range = 3.4f; lamp.intensity = .9f; lamp.shadows = LightShadows.None;
            sculpted = true;
        }
        void Yard(JObject way, bool burst, double now, float hz, float t)
        {
            var stands = way["ways"]?["yard"] as JArray; if ((yard[0].position - Doors).sqrMagnitude > 1e-4f) yard[0].position = Doors;
            for (int i = 0; i < 2; i++)
            {
                bool there = stands != null && (bool)stands[i]; if (yard[i].gameObject.activeSelf != there) yard[i].gameObject.SetActive(there);
                foreach (var solid in yardSolid[i]) if (solid.enabled != there) solid.enabled = there;
            }
            if (stands == null) return;
            int which = Prison.WayNow; float age = burst ? t - opensAt : -1; ulong gather = (ulong?)way["gather"] ?? 0;
            // Somebody is behind it: it knocks, a little snow slides, and whoever watches can tell.
            float near = gather == 0 || burst ? 0 : 1 - Mathf.Clamp01((float)((gather - now) / hz) / 6), knock = near * Mathf.Abs(Mathf.Sin(t * 31)) * near;
            if (gather != 0 && !burst && which > 0 && t > stirredYard) { stirredYard = t + Mathf.Lerp(1.1f, .14f, near); if (which == 1) Plume(Doors + Vector3.up * .5f, Vector3.up, 1 + (int)(2 * near), .6f + near, .14f + .1f * near, 1.3f, .35f); else Soot(Shed + new Vector3(0, .7f, .2f), Vector3.forward, 1 + (int)(2 * near), .5f + near, .2f, 1.4f, .3f); }
            if ((bool?)way["on"] != true) warmed = false; else if (!burst && gather != 0 && !warmed && Prison.Waits) { warmed = true; StartCoroutine(Warms(which)); }
            // The leaves: flung open, back against their stops, and clapped to again when all is over.
            float leaf = which == 1 && burst ? 158 * Flung(age, .10f) * (1 - Mathf.SmoothStep(0, 1, (age - 8) / .5f)) : which == 1 ? 7 * knock : 0; var tilt = Quaternion.Euler(0, 0, -17);
            if (sculpted) { leaf *= 165f / 158; leafL.localRotation = Quaternion.AngleAxis(-leaf, Slope); leafR.localRotation = Quaternion.AngleAxis(leaf, Slope); } else { leafL.localRotation = tilt * Quaternion.Euler(-leaf, 0, 0); leafR.localRotation = tilt * Quaternion.Euler(leaf, 0, 0); } bool snowy = !(which == 1 && burst); if (lid.gameObject.activeSelf != snowy) lid.gameObject.SetActive(snowy);
            // (Its sound has the flaps at a tenth of a second and the buffer where the truck meets it.)
            float since = age - PrisonRules.Under.Doors; if (which == 2 && burst && since > -.10f && !crashed) { crashed = true; if (since < 1) Crash(); }
            float flap = which == 2 && burst ? 100 * Flung(since, .13f) * (1 - Mathf.SmoothStep(0, 1, (since - 4) / 1.2f)) : which == 2 ? 6 * knock : 0; flapL.localRotation = Quaternion.Euler(0, -flap, 0); flapR.localRotation = Quaternion.Euler(0, flap, 0);
            bool rolls = which == 2 && burst && since > 0; if (tub.gameObject.activeSelf != rolls) tub.gameObject.SetActive(rolls); if (!rolls) { if (!burst) crashed = tipped = false; return; }
            float k = Mathf.Clamp01(since / PrisonRules.Under.Rolls), hit = since - PrisonRules.Under.Rolls; foreach (var one in yardWheels) one.localRotation = Quaternion.Euler(0, -90, 0) * Quaternion.Euler(0, 0, -k * 3.7f / .135f * Mathf.Rad2Deg); tub.localPosition = new Vector3(0, .04f, .3f + ((float)Plan("cart", "buffer") - .9f) * k - (hit > 0 ? .22f * Mathf.SmoothStep(0, 1, hit / .5f) : 0)); tub.localRotation = Quaternion.Euler(hit > 0 && hit < .7f ? 34 * Mathf.Sin(hit / .7f * Mathf.PI) : 0, 0, 0);
            if (!tipped && hit > 0) { tipped = true; if (hit < 1) Buffer(); }
        }
        static float Flung(float age, float takes) => age <= 0 ? 0 : age < takes ? age / takes : 1 - .07f * Mathf.Exp(-(age - takes) * 7) * Mathf.Abs(Mathf.Sin((age - takes) * 19));
        void Soot(Vector3 at, Vector3 way, int count, float pace, float size, float life, float alpha)
        {
            for (int i = 0; i < count; i++)
            {
                var to = (way + Any(.42f)).normalized * pace * UnityEngine.Random.Range(.25f, 1.1f); float tone = UnityEngine.Random.Range(.04f, .11f);
                plume.Emit(new ParticleSystem.EmitParams { position = at + Any(.4f), velocity = to, startSize = size * UnityEngine.Random.Range(.5f, 1.3f), startLifetime = life * UnityEngine.Random.Range(.6f, 1.25f), startColor = new Color(tone, tone, tone * 1.05f, alpha * UnityEngine.Random.Range(.5f, 1)), rotation = UnityEngine.Random.Range(0, 360f) }, 1);
            }
        }
        /// While one waits in the dark, all that would otherwise be made and drawn for the first time in the moment one flies out:
        /// the sounds, the marks of the landing, powder and lumps, and the yard itself from there, by moonlight.
        System.Collections.IEnumerator Warms(int which)
        {
            yield return new WaitForSeconds(.15f);
            var lands = which == 1 ? Doors + new Vector3(2.25f, .1f, .2f) : Shed + new Vector3(0, .8f, 6.1f); bool Gone() => Run != null || !Camera.main;
            if (Gone()) yield break;
            bool marks = false; if (Physics.Raycast(lands + Vector3.up * 2.5f, Vector3.down, out var ground, 5, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) { lands = ground.point; marks = SnowPrints.Warm(lands); }
            yield return null;
            Plume(Exit, Vector3.up, 2, 1, .3f, 1.2f, .4f); if (which == 2) Soot(Exit, Vector3.up, 2, 1, .3f, 1.2f, .4f); Chunks(Exit, 2, 1);
            var main = Camera.main; var picture = main.targetTexture ? main.targetTexture.descriptor : new RenderTextureDescriptor(480, 270, RenderTextureFormat.ARGB32, 24); picture.width = 480; picture.height = 270;
            var target = RenderTexture.GetTemporary(picture); var go = new GameObject("Escape look ahead"); var ahead = go.AddComponent<Camera>(); ahead.enabled = false;
            foreach (float turn in which == 1 ? new[] { 270f, 90, 0, 180 } : new[] { 0f, 90, 270, 180 })
            {
                yield return null; if (Gone()) break;
                ahead.CopyFrom(Camera.main); ahead.enabled = false; ahead.targetTexture = target; ahead.fieldOfView = 80; ahead.farClipPlane = VenueSky.ViewDistance; go.transform.SetPositionAndRotation(lands + Vector3.up * 1.6f, Quaternion.Euler(4, turn, 0));
                try { MoonLight.Ahead(ahead.Render); } catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Escape look ahead: " + e.Message); break; }
            }
            ahead.targetTexture = null; RenderTexture.ReleaseTemporary(target); Destroy(go); if (marks) SnowPrints.Unwarm(lands, 1.6f);
        }
        /// One is out, behind a white sheet: what would come a second later comes now; and forward stays forward, for the rails
        /// of the siding run another way than the line under the hill.
        void ComesOut()
        {
            whiteAt = Time.unscaledTime; MoonLight.Now();
            if (Prison.WayNow != 2 || !CameraAim.Instance || !Camera.main) return;
            var way = Camera.main.transform.forward; float yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg - 90; CameraAim.Instance.SetPlayerAim(Quaternion.Euler(0, yaw, 0), true);
        }
        /// The burst of the two others; the drift has its own.
        void Opens()
        {
            opensAt = Time.time; bell.transform.position = Exit; boom.transform.position = Exit;
            if (Prison.WayNow == 2) { bell.clip = Clip("prison-alarm", Whistle); bell.volume = .8f; bell.PlayDelayed(PrisonRules.Under.Doors + 1); return; }
            var at = Doors + new Vector3(0, .45f, 0); boom.clip = Clip("prison-hatch-bang", () => QuestReplaceKit.Slam); boom.volume = 1; boom.Play(); bell.clip = Clip("prison-alarm", Whistle); bell.volume = .8f; bell.PlayDelayed(.9f);
            // The snow that lay on it goes up in one sheet, and both ways along the glass.
            Plume(at, new Vector3(.35f, 1, 0), 110, 11, .7f, 2.6f, .85f); foreach (float side in new[] { -1f, 1 }) Plume(at + new Vector3(0, 0, side * .5f), new Vector3(.2f, .55f, side), 46, 7, .7f, 2.4f, .75f); Chunks(at, 34, 8); Glitter(at, 120);
            Shake(at, 8);
        }
        void Crash()
        {
            var at = Shed + new Vector3(0, .8f, .3f); boom.clip = Clip("prison-ride-crash", () => QuestReplaceKit.Rumble); boom.volume = 1; boom.Play();
            Soot(at, new Vector3(0, .35f, 1), 90, 11, .75f, 2.8f, .85f); Plume(at + Vector3.up * .9f, new Vector3(0, 1, .3f), 60, 6, .7f, 2.6f, .7f); foreach (float side in new[] { -1f, 1 }) Plume(at + new Vector3(side * .7f, .2f, 0), new Vector3(side, .4f, .5f), 26, 6, .6f, 2, .7f); Shake(at, 8);
        }
        void Buffer()
        {
            var at = Shed + new Vector3(0, .6f, 4.5f); Soot(at, new Vector3(0, .8f, .7f), 60, 7, .6f, 2.4f, .8f); Plume(Shed + new Vector3(0, .7f, 6.5f), Vector3.up, 40, 5, .6f, 2.2f, .7f); Chunks(Shed + new Vector3(0, .5f, 6.2f), 20, 5); Shake(at, 6);
        }
        static void Shake(Vector3 at, float much) { try { if (GameDirector.instance && GameDirector.instance.CameraImpact) GameDirector.instance.CameraImpact.ShakeDistance(much, 3, 30, at, .22f); } catch (Exception) { } }
    }
}
