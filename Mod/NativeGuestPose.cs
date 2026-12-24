using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    // Native guests aren't in GameDirector.PlayerList. Collect just the points the
    // stock PlayerEyes would notice, once per frame, and ignore hidden operators.
    internal sealed class NativeAttention
    {
        readonly List<(int actor, Vector3 point, bool held)> targets = new();

        static Vector3 LocalEye(PlayerAvatar avatar, Transform view) => MoonDoorPlayers.Walking(avatar)
            ? MoonDoor.EyeAt(avatar.transform.position, view.position) : view.position;

        internal void Begin(int actor, PlayerAvatar avatar)
        {
            targets.Clear();
            if (!avatar || OwnShadow.Hidden) return;
            var grab = avatar.physGrabber;
            if (grab && grab.grabbed && grab.physGrabPoint)
                targets.Add((actor, grab.physGrabPoint.position, true));
            if (NativeVoicePresentation.LocalLevel > .005f && avatar.localCamera)
            {
                var view = avatar.localCamera.GetOverrideTransform();
                if (view) targets.Add((actor, LocalEye(avatar, view), false));
            }
        }

        internal void Include(int actor, NativeGuestView guest)
        {
            if (!guest || !guest.isActiveAndEnabled) return;
            if (guest.TryGrip(out var at)) targets.Add((actor, at, true));
            if (guest.Speaking) targets.Add((actor, guest.Head, false));
        }

        // Prefer a nearby moving object, then a speaker. Don't turn the eyes
        // backwards when someone behind the player picks something up.
        internal bool Focus(int actor, Vector3 eye, Vector3 forward, out Vector3 point)
        {
            point = default;
            float best = 72f;
            foreach (var target in targets)
            {
                if (target.actor == actor) continue;
                var delta = target.point - eye;
                float distance = delta.sqrMagnitude;
                if (distance >= 36f || Vector3.Dot(delta, forward) <= 0) continue;
                float score = distance + (target.held ? 0 : 36);
                if (score >= best) continue;
                best = score;
                point = target.point;
            }
            return best < 72f;
        }

        internal void LookLocal(int actor, PlayerAvatar avatar)
        {
            if (!avatar || !avatar.localCamera || !avatar.playerAvatarVisuals) return;
            var eyes = avatar.playerAvatarVisuals.playerEyes;
            var view = avatar.localCamera.GetOverrideTransform();
            if (eyes && view && Focus(actor, LocalEye(avatar, view), view.forward, out var target))
                eyes.OverrideSoft(target, .1f, eyes.gameObject);
        }
    }

    // References are captured from each inactive visual before its networking
    // and input scripts are stripped. Pose only the stock steering pivots.
    internal sealed class NativeGuestPose
    {
        readonly Transform headUp, headSide, bodyUp, bodySide, lean, legs, left, right, root, lookAt;
        readonly SpringQuaternion sideSpring, leanSpring, legSpring, eyeL, eyeR;
        readonly SpringFloat pitchSpring;
        float pitch, steer, previousYaw, hopAt = -1;
        bool started;
        ulong lastHop;

        internal NativeGuestPose(PlayerAvatarVisuals rig)
        {
            root = rig.transform;
            headUp = rig.headUpTransform;
            headSide = rig.headSideTransform;
            bodyUp = rig.bodyTopUpTransform;
            bodySide = rig.bodyTopSideTransform;
            lean = rig.leanTransform;
            lookAt = rig.headLookAtTransform;
            legs = rig.legTwistTransform;
            pitchSpring = rig.lookUpSpring;
            sideSpring = rig.lookSideSpring;
            leanSpring = rig.leanSpring;
            legSpring = rig.legTwistSpring;
            var eyes = rig.playerEyes;
            if (!eyes) return;
            left = eyes.eyeLeft;
            right = eyes.eyeRight;
            eyeL = eyes.springQuaternionLeft;
            eyeR = eyes.springQuaternionRight;
        }

        internal Vector3 Head => left && right ? (left.position + right.position) * .5f : root.TransformPoint(Vector3.up);
        internal Vector3 HeadPivot => headUp ? headUp.position : Head;

        /// The steering joints level until disposed (GuestCrown measures a costume so); the picture is not drawn in between.
        internal Level Rest(Transform jaw) => new Level(new[] { headUp, headSide, bodyUp, bodySide, lean, lookAt, jaw });
        internal readonly struct Level : System.IDisposable
        {
            readonly Transform[] joints;
            readonly Quaternion[] were;
            internal Level(Transform[] joints)
            {
                this.joints = joints;
                were = new Quaternion[joints.Length];
                for (int i = 0; i < joints.Length; i++) if (joints[i]) { were[i] = joints[i].localRotation; joints[i].localRotation = Quaternion.identity; }
            }
            public void Dispose() { for (int i = joints.Length - 1; i >= 0; i--) if (joints[i]) joints[i].localRotation = were[i]; }
        }

        internal void Hop(ulong impulse, ulong tick)
        {
            // Don't replay a previous jump on a whole snapshot, rejoin or warp.
            if (impulse <= lastHop) return;
            lastHop = impulse;
            if (started && tick <= impulse + NativeCabaretClient.TickHz * .4f)
                hopAt = Time.unscaledTime;
        }

        internal void Apply(int actor, float yaw, float aimPitch, Vector3 velocity,
            bool crouched, bool crawl, bool fallen, bool air, bool held, Vector3 grip, NativeAttention attention, float dt)
        {
            if (dt <= 0) return;
            float turn = started ? Mathf.DeltaAngle(previousYaw, yaw) : 0;
            previousYaw = yaw;
            started = true;
            // A moving camera leads the body. The eyes settle before the head,
            // the head before the chest. Keep a seated player's hips on the seat.
            var axes=fallen?Quaternion.identity:LibraryGravity.Frame(root.position);
            float side = Mathf.Clamp(Mathf.DeltaAngle((Quaternion.Inverse(axes)*root.rotation).eulerAngles.y, yaw), -85f, 85f);
            Vector3 eye = Head;
            Vector3 forward = axes*Quaternion.Euler(aimPitch, yaw, 0) * Vector3.forward;
            bool focused = held || attention.Focus(actor, eye, forward, out grip);
            Vector3 target = focused ? grip : eye + forward * 4;
            var ray = target - eye;
            // (2.34.24) As the stock PlayerAvatarVisuals: a held prop or a speaker (PlayerEyes.lookAtActive) turns the
            // head's look-at bone toward it, kept within 40 degrees of the camera, eased at 15 a second; without one it
            // eases back. Its pitch adds to the camera's, its yaw to the head's side turn and the lean.
            float lookUp = 0, lookSide = 0;
            if (lookAt)
            {
                float blend = Mathf.Clamp01(dt * 15f);
                if (focused && ray.sqrMagnitude > .001f)
                    lookAt.rotation = Quaternion.Slerp(lookAt.rotation, Quaternion.LookRotation(SemiFunc.ClampDirection(ray, forward, 40f), axes * Vector3.up), blend);
                else
                    lookAt.localRotation = Quaternion.Slerp(lookAt.localRotation, Quaternion.identity, blend);
                var local = lookAt.localEulerAngles;
                lookUp = Mathf.DeltaAngle(0, local.x);
                lookSide = Mathf.DeltaAngle(0, local.y);
            }
            else if (focused && ray.sqrMagnitude > .001f)
            {
                var look = Quaternion.LookRotation(Quaternion.Inverse(axes)*SemiFunc.ClampDirection(ray, forward, 40f)).eulerAngles;
                lookSide = Mathf.DeltaAngle(yaw, look.y);
            }
            side = Mathf.Clamp(side + lookSide, -85f, 85f);
            // The stock vertical pose: camera pitch x0.4 crawling / x0.75 crouched (0 while down), plus the look-at's,
            // clamped to 40 either way crouched, else 75 up / 85 down.
            float rise = (fallen ? 0 : aimPitch * (crawl ? .4f : crouched ? .75f : 1)) + lookUp;
            rise = crouched ? Mathf.Clamp(rise, -40, 40) : Mathf.Clamp(rise, -75, 85);
            float hop = Mathf.Clamp01((Time.unscaledTime - hopAt) / .28f);
            float recoil = crawl ? -18f * Mathf.Sin(hop * Mathf.PI * 2) * (1 - hop) : 0;
            pitch = SemiFunc.SpringFloatGet(pitchSpring, rise + recoil, dt);
            steer = Mathf.Lerp(steer, Mathf.Clamp(turn / dt * .045f, -28, 28), 20 * dt);
            var twist = SemiFunc.SpringQuaternionGet(sideSpring, Quaternion.Euler(0, fallen ? 0 : (side + steer) * .5f, 0), dt);
            if (headUp) headUp.localRotation = Quaternion.Euler(pitch * .5f, 0, 0);
            if (bodyUp) bodyUp.localRotation = Quaternion.Euler(pitch * .25f, 0, 0);
            if (headSide) headSide.localRotation = twist;
            if (bodySide) bodySide.localRotation = Quaternion.Slerp(Quaternion.identity, twist, .5f);

            Vector3 pace = root.InverseTransformDirection(velocity);
            pace.y = 0;
            if (fallen || pace.sqrMagnitude < .0225f) pace = Vector3.zero;
            var step = pace.normalized;
            if (lean) lean.localRotation = SemiFunc.SpringQuaternionGet(leanSpring,
                Quaternion.Euler(step.z * 3 + rise * .05f + recoil * .3f, 0, -step.x * 3 + lookSide * .03f), dt);
            if (legs) legs.localRotation = SemiFunc.SpringQuaternionGet(legSpring,
                step == Vector3.zero || air ? Quaternion.identity : Quaternion.LookRotation(step), dt);

            // Rotate the eyeballs independently. Pupil size, lid and expression
            // offsets belong to NativeGuestExpression and remain additive.
            AimEye(left, eyeL, target, dt);
            AimEye(right, eyeR, target, dt);
        }

        static void AimEye(Transform eye, SpringQuaternion spring, Vector3 target, float dt)
        {
            if (!eye || !eye.parent) return;
            var direction = eye.parent.InverseTransformDirection(target - eye.position);
            if (direction.sqrMagnitude < .0001f) return;
            var look = Quaternion.LookRotation(direction).eulerAngles;
            float x = Mathf.Clamp(Mathf.DeltaAngle(0, look.x), -50, 50);
            float y = Mathf.Clamp(Mathf.DeltaAngle(0, look.y), -30, 30);
            eye.localRotation = SemiFunc.SpringQuaternionGet(spring, Quaternion.Euler(x, y, 0), dt);
        }
    }
}
