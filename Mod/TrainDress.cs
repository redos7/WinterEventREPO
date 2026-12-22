using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    // The carriages dressed for a winter night (2.25): a canopy on brass posts over each open coach with the night's
    // snow lying on it, a lantern hung from its ridge that swings as the train pulls, brakes and takes the curves, a
    // brass luggage rack with parcels, curtains tied back at the posts, a lit board on each side with the train's name,
    // a samovar on the front coach's end wall and a coupling to the next coach. Built once on the first carriage before
    // the others are copied from it (ExcursionTrain.Couple). All share the same meshes. The trim follows
    // existing surfaces and leaves the open doorway, aisle and all four boarding positions clear.
    internal sealed partial class TrainDress : MonoBehaviour
    {
        // Keep the corners just beyond the posts so adjacent eaves can pass on the bend south of the yard.
        internal const float Eave = 3.55f, Crown = 3.85f, HalfWidth = 1.02f, HalfLength = 2.17f;
        // Snow overhangs the fascia by up to 25 mm. Keep the plate proud of it.
        const float BoardDepth = .034f;
        // Instantiate remaps serialized references to each trailing coach's own children.
        [SerializeField] Transform pivot, lamp;
        Vector3 lastPos, lastVel; float swingX, swingZ, rateX, rateZ; bool primed;
        internal static int Triangles { get; private set; }

        internal static void Dress(Transform coach, Transform root, bool frontCoach)
        {
            var palette = new Dictionary<string, Material>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials) if (m && !palette.ContainsKey(m.name)) palette[m.name] = m;
            Material Paint(string name, params string[] instead)
            {
                foreach (var n in new[] { name }.Concat(instead)) if (palette.TryGetValue(n, out var m)) return m;
                return palette.Values.FirstOrDefault();
            }
            var s = new Shape();
            // Posts on the end walls (which stand 1.47 m up), the canopy arched between them, its eaves well over a standing head.
            foreach (float x in new[] { -.80f, .80f }) foreach (float z in new[] { -2.14f, 2.14f })
                {
                    float top = Roof(x) + .01f;
                    s.Box("Brass", new Vector3(x, (1.47f + top) / 2, z), new Vector3(.055f, top - 1.47f, .055f));
                    s.Box("Brass", new Vector3(x, 1.50f, z), new Vector3(.10f, .06f, .10f));
                    // A curtain tied back to the post: gathered cloth, narrow at the tie.
                    s.Block("Wine", new Vector3(x - Mathf.Sign(x) * .05f, 0, z - Mathf.Sign(z) * .09f), new Vector2(.12f, .16f), new Vector2(.05f, .06f), 1.62f, 2.55f);
                    s.Block("Wine", new Vector3(x - Mathf.Sign(x) * .05f, 0, z - Mathf.Sign(z) * .09f), new Vector2(.05f, .06f), new Vector2(.20f, .22f), 2.55f, top);
                    s.Box("Brass", new Vector3(x - Mathf.Sign(x) * .05f, 2.55f, z - Mathf.Sign(z) * .09f), new Vector3(.07f, .03f, .08f));
                }
            const int Across = 10, Along = 14;
            float Roof(float x) { float u = x / HalfWidth; return Eave + (Crown - Eave) * (1 - u * u); }
            // Underside in oak, the top in the train's cranberry, a brass fascia along each side.
            for (int i = 0; i < Across; i++)
            {
                float x0 = -HalfWidth + 2 * HalfWidth * i / Across, x1 = -HalfWidth + 2 * HalfWidth * (i + 1) / Across;
                Vector3 a0 = new Vector3(x0, Roof(x0), -HalfLength), a1 = new Vector3(x1, Roof(x1), -HalfLength), b0 = new Vector3(x0, Roof(x0), HalfLength), b1 = new Vector3(x1, Roof(x1), HalfLength);
                var up = Vector3.up * .05f;
                s.Quad("Cranberry", a0 + up, b0 + up, b1 + up, a1 + up);
                s.Quad("Oak", a0, a1, b1, b0);
                // Ends of the roof.
                s.Quad("Cranberry", a0, a0 + up, a1 + up, a1); s.Quad("Cranberry", b1, b1 + up, b0 + up, b0);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                s.Box("Brass", new Vector3(side * HalfWidth, Eave - .02f, 0), new Vector3(.03f, .09f, HalfLength * 2));
                // The board the train's name is lit on: a dark plate along the fascia.
                s.Box("Iron", new Vector3(side * (HalfWidth + BoardDepth / 2), Eave + .035f, 0), new Vector3(BoardDepth, .17f, 3.95f));
                // Luggage rack: two rails over each bench row, a parcel or a hatbox on it.
                foreach (float y in new[] { 3.27f }) foreach (float dx in new[] { .52f, .78f }) s.Box("Brass", new Vector3(side * dx, y, 0), new Vector3(.025f, .025f, 3.7f));
                foreach (float z in new[] { -1.7f, 0f, 1.7f }) s.Box("Brass", new Vector3(side * .65f, 3.27f, z), new Vector3(.30f, .02f, .02f));
                float rackTop = Roof(.78f) + .01f;
                foreach (float z in new[] { -1.7f, 1.7f })
                    s.Box("Brass", new Vector3(side * .78f, (3.27f + rackTop) / 2, z), new Vector3(.025f, rackTop - 3.27f, .025f));
            }
            s.Box("Cranberry", new Vector3(-.65f, 3.37f, -1.05f), new Vector3(.34f, .18f, .46f)); s.Box("Brass", new Vector3(-.65f, 3.37f, -1.05f), new Vector3(.36f, .03f, .06f));
            s.Block("Emerald", new Vector3(.66f, 0, .95f), new Vector2(.30f, .30f), new Vector2(.30f, .30f), 3.29f, 3.46f); s.Box("Oak", new Vector3(.66f, 3.47f, .95f), new Vector3(.33f, .03f, .33f));
            s.Box("Oak", new Vector3(.62f, 3.35f, -1.25f), new Vector3(.28f, .14f, .55f));
            // The night's snow on the canopy: thicker on the crown, thin and broken at the eaves, a little over the ends.
            var snowTop = new Vector3[Across + 1, Along + 1];
            for (int i = 0; i <= Across; i++) for (int j = 0; j <= Along; j++)
                {
                    float x = (-HalfWidth + .04f) + (2 * HalfWidth - .08f) * i / Across, z = (-HalfLength - .03f) + (2 * HalfLength + .06f) * j / Along;
                    float u = Mathf.Abs(x) / HalfWidth, edge = Mathf.Min(1, Mathf.Min(HalfLength + .03f - Mathf.Abs(z), HalfWidth - Mathf.Abs(x)) * 6);
                    float depth = (.11f - .07f * u * u + .035f * (Mathf.PerlinNoise(x * 2.3f + 7, z * 1.7f) - .5f)) * edge;
                    snowTop[i, j] = new Vector3(x, Roof(x) + .05f + Mathf.Max(.004f, depth), z);
                }
            for (int i = 0; i < Across; i++) for (int j = 0; j < Along; j++) s.Quad("Fresh snow", snowTop[i, j], snowTop[i, j + 1], snowTop[i + 1, j + 1], snowTop[i + 1, j]);
            // Hanging ridge of snow off each eave: a few lumps.
            var rng = new System.Random(225);
            foreach (float side in new[] { -1f, 1f }) for (int k = 0; k < 9; k++)
                {
                    float z = -HalfLength + .25f + k * (2 * HalfLength - .5f) / 8 + (float)rng.NextDouble() * .12f, w = .16f + (float)rng.NextDouble() * .12f, h = .04f + (float)rng.NextDouble() * .05f;
                    s.Block("Fresh snow", new Vector3(side * (HalfWidth - .02f), 0, z), new Vector2(.09f, w), new Vector2(.05f, w * .7f), Eave + .02f - h, Eave + .07f);
                }
            if (frontCoach)
            {
                // A samovar and two tea glasses on the front coach's end wall.
                const float Z = -2.14f, Y = 1.49f;
                s.Block("Brass", new Vector3(0, 0, Z), new Vector2(.20f, .13f), new Vector2(.22f, .14f), Y, Y + .05f);
                s.Block("Brass", new Vector3(0, 0, Z), new Vector2(.15f, .11f), new Vector2(.21f, .13f), Y + .05f, Y + .26f);
                s.Block("Brass", new Vector3(0, 0, Z), new Vector2(.21f, .13f), new Vector2(.09f, .07f), Y + .26f, Y + .34f);
                s.Block("Brass", new Vector3(0, 0, Z), new Vector2(.05f, .05f), new Vector2(.05f, .05f), Y + .34f, Y + .42f);
                s.Block("Cranberry", new Vector3(0, 0, Z), new Vector2(.08f, .08f), new Vector2(.06f, .06f), Y + .42f, Y + .50f);
                s.Box("Brass", new Vector3(.10f, Y + .12f, Z), new Vector3(.09f, .02f, .02f));
                foreach (float x in new[] { -.36f, .36f }) { s.Block("AmberGlass", new Vector3(x, 0, Z), new Vector2(.05f, .05f), new Vector2(.06f, .06f), Y, Y + .09f); s.Block("Brass", new Vector3(x, 0, Z), new Vector2(.065f, .065f), new Vector2(.065f, .065f), Y, Y + .02f); }
            }
            CoachTrim(s);
            var order = s.T.Keys.ToList();
            var mesh = s.Bake("Coach canopy", order);
            var go = new GameObject("Coach canopy"); go.transform.SetParent(coach, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>(); renderer.sharedMaterials = order.Select(n => Paint(n, n == "Fresh snow" ? "Ice blue" : "Oak")).ToArray();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            Triangles = order.Sum(n => s.T[n].Count) / 3;
            // Each coach carries a drawbar to the vehicle ahead. TrainVisuals fits its ends to the two buffers.
            var link = new Shape(); link.Box("Iron", Vector3.zero, new Vector3(.07f, .07f, 1)); link.Box("Iron", Vector3.zero, new Vector3(.16f, .12f, .15f));
            var lmesh = link.Bake("Coach coupling", link.T.Keys.ToList()); var lgo = new GameObject("Coach coupling"); lgo.transform.SetParent(coach, false);
            lgo.AddComponent<MeshFilter>().sharedMesh = lmesh; var lr = lgo.AddComponent<MeshRenderer>(); lr.sharedMaterial = Paint("Iron"); lr.shadowCastingMode = ShadowCastingMode.Off;
            Board(coach, -1); Board(coach, 1);
            // The lantern: hung by a chain from the ridge, swinging. The coach's own lantern light goes into it.
            var dress = coach.gameObject.AddComponent<TrainDress>();
            var pivot = new GameObject("Coach lantern pivot").transform; pivot.SetParent(coach, false); pivot.localPosition = new Vector3(0, Crown, 0); dress.pivot = pivot;
            var lamp = new Shape();
            lamp.Box("Iron", new Vector3(0, -.20f, 0), new Vector3(.015f, .40f, .015f));
            lamp.Block("Brass", Vector3.zero, new Vector2(.16f, .16f), new Vector2(.05f, .05f), -.48f, -.40f);
            lamp.Block("AmberGlass", Vector3.zero, new Vector2(.12f, .12f), new Vector2(.14f, .14f), -.66f, -.48f);
            foreach (float x in new[] { -.07f, .07f }) foreach (float z in new[] { -.07f, .07f }) lamp.Box("Brass", new Vector3(x, -.57f, z), new Vector3(.015f, .19f, .015f));
            lamp.Block("Brass", Vector3.zero, new Vector2(.17f, .17f), new Vector2(.17f, .17f), -.69f, -.66f);
            var lorder = lamp.T.Keys.ToList(); var lampMesh = lamp.Bake("Coach lantern", lorder);
            var lampGo = new GameObject("Coach lantern"); lampGo.transform.SetParent(pivot, false);
            lampGo.AddComponent<MeshFilter>().sharedMesh = lampMesh; var lampR = lampGo.AddComponent<MeshRenderer>(); lampR.sharedMaterials = lorder.Select(n => Paint(n, "Filament honey")).ToArray(); lampR.shadowCastingMode = ShadowCastingMode.Off;
            var light = coach.Find("Express carriage lantern");
            // (The light stays a child of the coach, where the quest's check and the copies look for it, and follows the swinging lamp.)
            if (light) { dress.lamp = light; light.localPosition = new Vector3(0, Crown - .57f, 0); var l = light.GetComponent<Light>(); if (l) { l.range = Mathf.Max(l.range, 3.6f); l.intensity *= .8f; } }
            var glints = dress.FitWelcome(Paint("Filament honey","AmberGlass"),light?light.GetComponent<Light>():null);
            dress.ownedMeshes = new[]{mesh,lmesh,lampMesh,glints};
            Debug.Log("[Starlight Cabaret] Train dress: canopy of " + Triangles + " triangles in " + order.Count + " materials (" + string.Join(",", order.Where(n => !palette.ContainsKey(n))) + " not in the palette), lantern " + (light ? "hung" : "made without the old light"));
        }

        static TMP_FontAsset font;
        static void Board(Transform coach, float side)
        {
            if (!font) font = Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().Select(t => t.font).FirstOrDefault(f => f);
            var text = FestiveLettering.WorldText(coach, "Coach destination board");
            var go = text.gameObject;
            go.transform.localPosition = new Vector3(side * (HalfWidth + BoardDepth + .004f), Eave + .035f, 0);
            go.transform.localRotation = Quaternion.LookRotation(new Vector3(-side, 0, 0));
            if (font) text.font = font;
            text.text = L.T("НОЭЛЬ-ЭКСПРЕСС  •  МОРОЗНАЯ ЛИНИЯ"); text.alignment = TextAlignmentOptions.Center; text.enableAutoSizing = true; text.fontSizeMin = .3f; text.fontSizeMax = 1.3f;
            text.textWrappingMode = TextWrappingModes.NoWrap; text.overflowMode = TextOverflowModes.Truncate; text.margin = Vector4.zero; text.characterSpacing = 4f;
            text.rectTransform.sizeDelta = new Vector2(3.9f, .13f); text.color = new Color(1f, .86f, .55f); text.fontStyle = FontStyles.Bold;
            var r = go.GetComponent<MeshRenderer>(); if (r) r.shadowCastingMode = ShadowCastingMode.Off;
            // The estate's festive lettering (2.25 signs): gilt, as a carriage's board is lettered; the words stay this text's own.
            try { FestiveLettering.Restyle(text, Treatment.Gilt, FestiveLettering.Seed("coach board " + coach.name + " " + side), false); }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] Train dress: board lettering kept plain: " + e.Message); }
        }

        // The lantern swings as a pendulum (0.6 m) driven by what the coach does: it lags when the train pulls away,
        // runs forward when it brakes and leans out on a curve. Measured from the coach's own motion, so a copy swings
        // with its own coach; a jump (the venue moved, a teleport) is not felt.
        void LateUpdate()
        {
            if (!pivot) return;
            BoardPassengers();
            float dt = Time.deltaTime; if (dt <= 0) return;
            var pos = transform.position; var vel = (pos - lastPos) / dt; lastPos = pos;
            if (!primed || vel.sqrMagnitude > 400) { primed = true; lastVel = Vector3.zero; return; }
            // A slow frame should not add energy to the lantern.
            dt = Mathf.Min(dt,.05f);
            var acc = (vel - lastVel) / dt; lastVel = vel; acc = Vector3.ClampMagnitude(acc, 12);
            var local = transform.InverseTransformDirection(acc);
            const float G = 9.81f, L = .6f, Damping = 1.6f;
            // Small-angle pendulum per axis: the lantern leans against the coach's acceleration.
            rateX += (-G / L * swingX - local.z / L - Damping * rateX) * dt; swingX += rateX * dt;
            rateZ += (-G / L * swingZ + local.x / L - Damping * rateZ) * dt; swingZ += rateZ * dt;
            swingX = Mathf.Clamp(swingX, -.5f, .5f); swingZ = Mathf.Clamp(swingZ, -.5f, .5f);
            float idle = .02f * Mathf.Sin(Time.time * 1.7f + transform.GetInstanceID() * .37f) * Mathf.Clamp01(vel.magnitude);
            pivot.localRotation = Quaternion.Euler(swingX * Mathf.Rad2Deg, 0, (swingZ + idle) * Mathf.Rad2Deg);
            if (lamp) lamp.position = pivot.TransformPoint(0, -.57f, 0);
        }
    }
}
