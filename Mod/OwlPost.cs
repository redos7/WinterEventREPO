using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        sealed class OwlPost
        {
            internal Transform Head;
            internal Light[] Lamps;
            internal AudioSource Call, Rope, Stove;
            internal float Yaw, Pitch, LastCall = -20, LastCreak = -10, LastStep;
            internal bool InRoom, OnBridge;
        }

        OwlPost BuildOwlPost(Site site, JObject data)
        {
            var root = site.Root.transform;
            var post = new OwlPost();
            post.Head = DrawParts(root, "Snowy owl", data["head"]);
            post.Head.localPosition = V(data["pivot"]);
            post.Stove = root.GetComponentInChildren<AudioSource>();
            post.Call = Emitter(root, post.Head.localPosition, 1.8f, 12);
            post.Rope = Emitter(root, new Vector3(38.85f, 4.3f, -28f), 2.4f, 8f);
            foreach (JObject sign in data["signs"])
                FestiveLettering.Sign(root, new FestiveLettering.SignSpec {
                    Id = "owlpost", T = Treatment.Carved, Text = L.T((string)sign["text"]),
                    At = V(sign["at"]), Normal = V(sign["normal"]), Board = FestiveLettering.Shape.Rounded,
                    Width = (float)sign["width"], Height = (float)sign["height"], Depth = .045f, Lamp = false
                }, "Owl Post lettering");
            post.Lamps = PlaceLights(root, data);
            BuildDelivery(root,post,data["delivery"]);
            return post;
        }

        // The keeper follows the visitor across the counter, calls once on arrival and settles
        // back to sleep. Using the camera also works when reading a letter from a crouch.
        void VisitPost(OwlPost post, Transform eye, float t)
        {
            bool visible = eye && estate.Visible;
            var at = visible ? transform.InverseTransformPoint(eye.position) : Vector3.zero;
            UpdateDelivery(post,at,visible);
            var to = at - mail.Perch;
            bool close = visible && to.sqrMagnitude < 30 * 30;
            foreach (var lamp in post.Lamps) if (lamp.enabled != close) lamp.enabled = close;
            if (post.Stove && post.Stove.mute != !close) post.Stove.mute = !close;
            if (!close)
            {
                if (post.Call.isPlaying) post.Call.Stop();
                if (post.Rope.isPlaying) post.Rope.Stop();
                post.InRoom = post.OnBridge = false;
                return;
            }
            bool flying = mail.Wings[0].gameObject.activeSelf;
            bool inside = !flying && to.z < .2f && to.z > -3.38f && to.x > -2.53f && to.x < 1.65f && Mathf.Abs(to.y) < 1.35f;
            if (inside && !post.InRoom && t - post.LastCall > 12 && clips.TryGetValue("places-owl", out var call))
            {
                post.LastCall = t;
                post.Call.clip = call;
                post.Call.volume = .48f;
                post.Call.Play();
            }
            post.InRoom = inside;
            float yaw = inside ? Mathf.Clamp(Mathf.Atan2(-to.x, -to.z) * Mathf.Rad2Deg, -84, 84) : 9 * Mathf.Sin(t * .78f);
            float pitch = inside ? Mathf.Clamp(Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, -26, 32) : -8;
            post.Yaw = Mathf.MoveTowardsAngle(post.Yaw, yaw, Time.deltaTime * 149);
            post.Pitch = Mathf.MoveTowardsAngle(post.Pitch, pitch, Time.deltaTime * 80);
            float trill = Mathf.Clamp01(1 - (t - post.LastCall) * .61f);
            if (!flying) post.Head.localRotation = Quaternion.Euler(post.Pitch + trill * 6 * Mathf.Sin(t * 14), post.Yaw, inside ? 8 : 0);

            bool crossing = Mathf.Abs(at.x - 38.85f) < .89f && at.z > -32.45f && at.z < -23.5f && at.y > 4.35f && at.y < 7.7f;
            if (crossing && (!post.OnBridge || Mathf.Abs(at.z - post.LastStep) > 2.75f)
                && t - post.LastCreak > 1.35f && clips.TryGetValue("places-door-creak-2", out var creak))
            {
                post.LastCreak = t;
                post.LastStep = at.z;
                post.Rope.transform.localPosition = at - Vector3.up * 1.4f;
                post.Rope.pitch = .78f + .12f * Mathf.Sin(at.z);
                post.Rope.clip = creak;
                post.Rope.volume = .22f;
                post.Rope.Play();
            }
            post.OnBridge = crossing;
        }
    }
}
