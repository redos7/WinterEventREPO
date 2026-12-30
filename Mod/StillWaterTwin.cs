using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // The guest's own reflection: their robot, in their costume and colours, standing the other way up. It does as they
        // do, a little late. Left alone with somebody who stands still it gets bored of that, and waves first.
        sealed partial class Water
        {
            NativeGuestView twin;
            TwinArm arm;
            readonly NativeAttention nobody = new();
            Light glimmer;
            readonly Queue<(float at, Vector3 pos, float yaw, bool low, Vector3 pace)> before = new();
            float still, stoop, mood, dressedAt = -9, comes;
            Vector3 twinWas;
            int following = -1;
            float approach;
            bool welcome;
            readonly List<Material> twinPaint = new();
            readonly HashSet<int> painted = new();

            /// Seen by the probe and by the hint: what the reflection is about.
            internal bool Welcome => welcome;

            void BuildTwin()
            {
                var template = NativeGuestView.Template(); if (!template) return;
                twin = NativeGuestView.Create(template); if (!twin) return;
                twin.gameObject.name = "Reflection"; twin.transform.SetParent(room.transform, true); made.Add(twin.gameObject);
                foreach (var s in twin.GetComponentsInChildren<AudioSource>(true)) s.enabled = false;
                foreach (var l in twin.GetComponentsInChildren<Light>(true)) l.enabled = false;
                arm = twin.gameObject.AddComponent<TwinArm>();
                var script = template.GetComponentInChildren<PlayerAvatarRightArm>(true);
                if (script && script.rightArmTransform) arm.Bone = twin.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == script.rightArmTransform.name);
                arm.View = twin;
                glimmer = new GameObject("Light under the ice").AddComponent<Light>(); glimmer.transform.SetParent(room.transform, false); made.Add(glimmer.gameObject);
                glimmer.type = LightType.Point; glimmer.range = 4.5f; glimmer.color = new Color(1, .80f, .58f); glimmer.shadows = LightShadows.None; glimmer.enabled = false;
                twin.gameObject.SetActive(false);
            }

            void Dress()
            {
                if (Time.unscaledTime - dressedAt < .7f) return; dressedAt = Time.unscaledTime;
                var row = NativeCabaretClient.PlayerRow(CabaretNetwork.Actor); if (row == null) return;
                twin.Costume(Finery.Shown(row)); twin.Colours((string)row["colors"]);
                // It is drawn after the hole in the ice has been made, and so after everything solid.
                foreach (var r in twin.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    if (!painted.Add(r.GetInstanceID())) { foreach (var m in r.sharedMaterials) if (m && m.renderQueue < 2510) { painted.Remove(r.GetInstanceID()); break; } if (painted.Contains(r.GetInstanceID())) continue; painted.Add(r.GetInstanceID()); }
                    var own = r.sharedMaterials;
                    for (int i = 0; i < own.Length; i++) if (own[i]) { bool clear = own[i].renderQueue > 2500; own[i] = new Material(own[i]) { renderQueue = clear ? 2530 : 2510 }; twinPaint.Add(own[i]); }
                    r.sharedMaterials = own;
                }
                foreach (var l in twin.GetComponentsInChildren<Light>(true)) l.enabled = false;
                foreach (var p in twin.GetComponentsInChildren<ParticleSystem>(true)) p.gameObject.SetActive(false);
            }

            void Mirror(float far, bool here)
            {
                // During a reconnect the local avatar can arrive after the garden has been built.
                if (!twin && here && NativeGuestView.Template()) BuildTwin();
                var pc = PlayerController.instance; if (!twin || !pc || !pc.rb) return;
                float dt = Mathf.Min(Time.deltaTime, .05f);
                if (Inside) { if (glimmer) glimmer.enabled = false; Helper(dt); return; }
                comes = 0;
                bool close = far < 3.4f && !PartyGame.Playing && !NativeCabaretClient.InDoorway;
                if (twin.gameObject.activeSelf != close) { twin.gameObject.SetActive(close); before.Clear(); still = 0; }
                if (far > 7) { welcome = false; mood = 0; }
                opened = Mathf.MoveTowards(opened, way == Way.Down || way == Way.Wait ? 1 : crouched > 0 ? Mathf.Clamp01(crouched / 1.1f) * .7f : 0, dt * 1.6f);
                if (glimmer) glimmer.enabled = close;
                if (!close) return;
                Dress();
                var foot = pc.rb.position; float yaw = NativeCabaretClient.InputYaw; var pace = NativeCabaretClient.OwnVelocity;
                before.Enqueue((Time.time, foot, yaw, pc.Crouching, pace));
                var then = before.Peek(); while (before.Count > 1 && Time.time - before.Peek().at > .34f) then = before.Dequeue();
                bool idle = far < 1.75f && new Vector2(pace.x, pace.z).magnitude < .4f && !pc.Crouching;
                still = idle ? still + dt : 0;
                float wave = 0; bool low = then.low; float turn = then.yaw; float up = 0;
                if (!pc.Crouching && way == Way.None && still > 1.6f)
                {
                    // It looks up by itself, waves, and then crouches down and waits, as if to say: well?
                    mood += dt; float m = mood % 11;
                    up = Mathf.SmoothStep(0, 1, m / .8f) * Mathf.SmoothStep(0, 1, (9.4f - m) / .6f);
                    if (m > 1.1f && m < 4.0f) wave = Mathf.SmoothStep(0, 1, (m - 1.1f) / .4f) * Mathf.SmoothStep(0, 1, (4.0f - m) / .4f);
                    if (m > 1.9f) { if (!welcome) TwinSound(); welcome = true; }
                    low = m > 5.2f && m < 8.6f; if (m > 6 && m < 8.2f) wave = .8f * Mathf.SmoothStep(0, 1, (m - 6) / .3f) * Mathf.SmoothStep(0, 1, (8.2f - m) / .3f);
                }
                else if (still <= 0) mood = 0;
                // Whoever crouches down to it before it has done anything is answered as well.
                stoop = pc.Crouching && far < 1.45f && !welcome ? stoop + dt : 0;
                if (stoop > .8f) wave = Mathf.SmoothStep(0, 1, (stoop - .8f) / .4f);
                if (stoop > 2.4f) { TwinSound(); welcome = true; }
                // Sole to sole through the ice; the world's axes turned over make its forward the guest's own.
                // (A true reflection would hang under the guest's own feet, where nobody looks. It stands across the circle.)
                var hub = CabaretPlugin.Origin + WaterAt; var way2 = Quaternion.Euler(0, turn, 0) * Vector3.forward * 2.3f;
                var spot = new Vector2(then.pos.x - hub.x + way2.x, then.pos.z - hub.z + way2.z); if (spot.magnitude > 1.05f) spot = spot.normalized * 1.05f;
                turn += 180;
                var at = new Vector3(hub.x + spot.x, hub.y - .005f, hub.z + spot.y);
                twin.Look(CabaretNetwork.Actor, NativeCabaretClient.PlayerRow(CabaretNetwork.Actor), nobody, 0);
                twin.Set(at, 180 - turn, new Vector3(-then.pace.x, 0, -then.pace.z), "Reflection", low);
                arm.Wave = wave; arm.LookUp = up;
                // From the guest's side of it, so that it shows its face and not only its soles.
                var towards = new Vector3(foot.x - at.x, 0, foot.z - at.z); glimmer.transform.position = at + Vector3.ClampMagnitude(towards, 1.1f) + Vector3.down * .75f; glimmer.intensity = 1.5f + .5f * up + .8f * wave;
            }

            // Down there, at a lantern with nobody: the winter's own you comes along the ice to stand against your soles.
            void Helper(float dt)
            {
                int k = RingNear(ownAt);
                if (k < 0) k = NearbyAnswer();
                float answer = k >= 0 ? Answer(k) : float.PositiveInfinity;
                bool caught = answer < 1.2f;
                bool on = k >= 0 && (caught || Stamp(BegunRow + k) > 0);
                if (twin.gameObject.activeSelf != on) { twin.gameObject.SetActive(on); comes = 0; }
                if (!on) return;
                Dress();
                // On a catch the reflection skates in from wherever it really was,
                // taps the glass with us and waves before it fades from view.
                float age = Since(BegunRow + k);
                if (following != k) { following = k; approach = 0; comes = 0; }
                if (!caught) approach = Smooth(.8f, 8.2f, age);
                float u = caught ? Mathf.Lerp(approach, 1, Smooth(0, .65f, answer)) : approach;
                var own = new Vector2(ownAt.x, ownAt.z); var out2 = new Vector2(ringAt[k].x, ringAt[k].z).normalized; var start = own + new Vector2(-out2.y, out2.x) * 4.6f + out2 * .6f; var at2 = Vector2.Lerp(start, own, u);
                var at = CabaretPlugin.Origin + new Vector3(WaterAt.x + at2.x, IceTop, WaterAt.z - at2.y);
                var pace = comes > 0 ? (at - twinWas) / Mathf.Max(Time.deltaTime, .001f) : Vector3.zero; pace.y = 0; twinWas = at; comes += dt;
                var ahead = u < .96f && pace.sqrMagnitude > .01f ? pace : new Vector3(own.x - at2.x + .001f, 0, at2.y - own.y) + new Vector3(0, 0, .01f);
                float yaw = Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg;
                twin.Look(CabaretNetwork.Actor, NativeCabaretClient.PlayerRow(CabaretNetwork.Actor), nobody, 0);
                twin.Set(at, yaw, Vector3.ClampMagnitude(pace, 2.4f), "Reflection", caught && answer < .7f);
                arm.Wave = caught ? Smooth(.52f, .84f, answer) : u > .97f ? .6f : 0;
                arm.LookUp = caught ? 1 : 0;
            }

            void ClearTwin() { foreach (var m in twinPaint) if (m) Destroy(m); twinPaint.Clear(); painted.Clear(); before.Clear(); twin = null; arm = null; welcome = false; still = stoop = mood = opened = comes = 0; dressedAt = -9; }
        }

        /// After the guest view has put its arms at rest: the right one goes up and waves.
        [DefaultExecutionOrder(650)]
        sealed class TwinArm : MonoBehaviour
        {
            internal Transform Bone; internal NativeGuestView View; internal float Wave, LookUp;
            Vector3 along; bool known;
            void LateUpdate()
            {
                if (!Bone || !View) return;
                if (!known) { var d = Bone.InverseTransformPoint(View.FestiveGrip()); if (d.sqrMagnitude < 1e-6f) return; along = d.normalized; known = true; }
                if (Wave <= .001f) return;
                // Short arms: it is the whole robot that waves, rocking from foot to foot with the arm out to the side.
                float beat = Time.time * 7.4f; var t = View.transform;
                t.rotation = Quaternion.AngleAxis(9 * Wave * Mathf.Sin(beat), t.forward) * t.rotation;
                var up = t.up; var side = t.right; var ahead = t.forward;
                var now = Bone.TransformDirection(along); float swing = 44 * Mathf.Sin(beat + .5f);
                var want = Quaternion.AngleAxis(swing, ahead) * (up * .62f + side * .78f + ahead * .22f).normalized;
                Bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(now, want), Wave) * Bone.rotation;
            }
        }
    }
}
