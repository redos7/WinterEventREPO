using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    // The grabber's gameplay scripts belong only to the local player. A guest
    // uses its own arm pivots and the beam style from the installed game.
    internal sealed class NativeGuestGrabber
    {
        readonly Transform root, arm, shoulder, claw, orb, mount, socket, origin;
        readonly Transform[] fingers;
        readonly Quaternion rest, reach;
        readonly Vector3 map;
        float mapBlend, mapPitch;
        /// The device is held up (EveningDeviceGuest): the stock arm's own pose for it, going up and down with half the look.
        internal float? Map;
        readonly AnimationCurve open, flex, pose;
        readonly float poseSpeed, intensity, lightRange;
        readonly Light light;
        readonly SpringQuaternion steer, swing;
        float blend, extension, spin, beamWidth;
        LineRenderer line;
        Material material;
        Vector3[] points;
        Vector3 puller;
        Vector2 scroll;
        int lastProp = -1;

        internal NativeGuestGrabber(Transform root, PlayerAvatarRightArm rig)
        {
            this.root = root;
            if (!rig) return;
            // A reference outside the visual clone can still point into the
            // original prefab or into the local player's live grabber.
            Transform Part(Transform t) => t && t.IsChildOf(root) ? t : null;
            arm = Part(rig.rightArmTransform);
            shoulder = Part(rig.rightArmParentTransform);
            claw = Part(rig.grabberClawParent);
            orb = Part(rig.grabberOrb);
            socket = Part(rig.grabberTransformTarget);
            mount = Part(rig.grabberTransform);
            origin = rig.physGrabBeam ? Part(rig.physGrabBeam.PhysGrabPointOriginClient) : null;
            rest = Quaternion.Euler(rig.basePose);
            reach = Quaternion.Euler(rig.grabberPose);
            map = rig.mapPose;
            fingers = rig.grabberClawChildren;
            steer = rig.grabberSteerSpring;
            swing = rig.grabberClawSpring;
            open = rig.grabberClawHideCurve;
            flex = rig.grabberClawChildCurve;
            pose = rig.poseCurve;
            poseSpeed = Mathf.Max(1, rig.poseSpeed);
            if (rig.grabberLight && Part(rig.grabberLight.transform))
            {
                light = rig.grabberLight;
                intensity = light.intensity;
                lightRange = light.range;
                light.enabled = false;
            }
            if (arm) arm.localRotation = rest;
            if (shoulder) shoulder.localRotation = Quaternion.identity;
            if (claw) claw.gameObject.SetActive(false);
        }

        internal Vector3 Grip => claw ? claw.position : root.TransformPoint(.27f, .45f, .27f);

        internal void Draw(int prop, Vector3 grip, Vector3 head, Vector3 forward, bool festive, float dt, float scale)
        {
            bool held = prop >= 0;
            blend = Mathf.MoveTowards(blend, held || festive ? 1 : 0, dt * poseSpeed);
            if (arm) arm.localRotation = Quaternion.SlerpUnclamped(rest, reach, pose?.Evaluate(blend) ?? blend);
            mapBlend = Mathf.MoveTowards(mapBlend, Map.HasValue ? 1 : 0, dt * poseSpeed);
            mapPitch = Mathf.Lerp(mapPitch, (Map ?? 0) * .5f, 20 * dt);
            if (arm && mapBlend > 0) arm.localRotation = Quaternion.SlerpUnclamped(arm.localRotation, Quaternion.Euler(map.x, map.y + mapPitch, map.z), pose?.Evaluate(mapBlend) ?? mapBlend);

            // Only the contact is shared. Reconstruct the stock puller's control
            // point on this guest's view ray at the held object's depth.
            if (held)
            {
                float depth = Mathf.Clamp(Vector3.Distance(head, grip), .3f, 3f);
                var target = head + forward * depth;
                puller = lastProp != prop || (target - puller).sqrMagnitude > 9
                    ? target : Vector3.Lerp(puller, target, 1 - Mathf.Exp(-10 * dt));
            }
            lastProp = prop;
            if (shoulder && shoulder.parent)
            {
                var aim = Quaternion.identity;
                if (held)
                {
                    Vector3 offset = shoulder.parent.InverseTransformDirection(puller - shoulder.position);
                    offset.x = Mathf.Max(-.2f * scale, offset.x);
                    offset.z = Mathf.Max(.12f * scale, offset.z);
                    aim = Quaternion.LookRotation(offset);
                }
                shoulder.localRotation = SemiFunc.SpringQuaternionGet(steer, aim, dt);
            }
            if (mount && socket)
            {
                mount.position = socket.position;
                mount.localScale = socket.localScale;
                mount.rotation = SemiFunc.SpringQuaternionGet(swing, socket.rotation, dt);
            }

            extension = Mathf.MoveTowards(extension, held ? 1 : 0, dt * 3);
            bool visible = extension > 0;
            if (claw && claw.gameObject.activeSelf != visible) claw.gameObject.SetActive(visible);
            if (light) light.enabled = visible;
            if (visible && claw)
            {
                float size = Mathf.Max(0, open?.Evaluate(extension) ?? extension);
                float pulse = flex?.Evaluate(Time.time % 1f) ?? .5f;
                spin = (spin + (500 - 300 * pulse) * dt) % 360;
                claw.localScale = Vector3.one * size;
                claw.localRotation = Quaternion.Euler(0, 0, spin);
                if (fingers != null)
                    foreach (var part in fingers)
                        if (part && part.IsChildOf(claw)) part.localRotation = Quaternion.Euler(60 + 20 * pulse, 0, 0);
                if (orb) orb.localScale = Vector3.one * (1 + .2f * pulse);
                if (light)
                {
                    light.intensity = intensity * size;
                    light.range = lightRange * scale;
                }
            }
            if (!held)
            {
                if (line) line.enabled = false;
                return;
            }
            if (!line) MakeBeam();
            if (!line) return;
            // World-space line widths don't inherit the rig's uniform scale.
            line.widthMultiplier = beamWidth * scale;
            Vector3 start = origin ? origin.position : orb ? orb.position : Grip;
            // Quadratic curve, pinned to the moving claw and the actual contact.
            for (int i = 0; i < points.Length; ++i)
            {
                float t = (float)i / (points.Length - 1);
                float u = 1 - t;
                points[i] = start * (u * u) + puller * (2 * t * u) + grip * (t * t);
            }
            line.SetPositions(points);
            material.mainTextureOffset = Time.time * scroll;
            line.enabled = true;
        }

        void MakeBeam()
        {
            var grab = PhysGrabber.instance;
            var beam = grab ? grab.physGrabBeamComponent : null;
            var template = beam ? beam.lineRenderer : null;
            var source = grab && grab.physGrabBeamMaterial ? grab.physGrabBeamMaterial : template ? template.sharedMaterial : null;
            if (!source) return;
            var go = new GameObject("Guest grip beam");
            go.transform.SetParent(root, false);
            line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            if (template)
            {
                line.widthCurve = template.widthCurve;
                line.widthMultiplier = template.widthMultiplier;
                line.colorGradient = template.colorGradient;
                line.textureMode = template.textureMode;
                line.alignment = template.alignment;
            }
            else line.startWidth = line.endWidth = .035f;
            beamWidth = line.widthMultiplier;
            material = new Material(source);
            line.sharedMaterial = material;
            scroll = beam ? beam.scrollSpeed : new Vector2(5, 0);
            points = new Vector3[beam ? Mathf.Clamp(beam.CurveResolution, 3, 64) : 20];
            line.positionCount = points.Length;
        }

        internal void Dispose()
        {
            if (material) Object.Destroy(material);
        }
    }
}
