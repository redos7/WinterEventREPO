using UnityEngine;

namespace StarlightCabaret
{
    // A jump scatters the Firebird's feathers. A short-lived burst at takeoff,
    // visible even to the wearer looking back, without changing their jump.
    internal sealed partial class Passives
    {
        const int Plume = 7, PlumeSlot = 6, Vanes = 12, Sparks = 24;
        const float LiftTime = 1.55f;
        MeshRenderer embers;
        Mesh feathers;
        Vector3[] sparks;
        Color32[] fire;
        Owner bird;
        float lifted = -99;

        void Scatter(Owner o)
        {
            // When the wearer changes, leaves, or hides, even a burst already
            // in progress must go away rather than betray their position.
            if (bird != o || o == null || !o.Body || !o.Body.gameObject.activeInHierarchy || o.Low)
            {
                bird = o;
                lifted = -99;
                if (embers && embers.enabled) embers.enabled = false;
                return;
            }
            if (o.Rise < 1) o.Leapt = false;
            if (!o.Leapt && o.Rise > 4)
            {
                o.Leapt = true;
                if (!embers) MakeFeathers();
                lifted = Time.unscaledTime;
                embers.transform.SetPositionAndRotation(o.At, Quaternion.FromToRotation(Vector3.up, o.Up));
            }
            if (!embers) return;
            float age = (Time.unscaledTime - lifted) / LiftTime;
            var eye = Camera.main;
            bool near = age < 1 && eye && (eye.transform.position - embers.transform.position).sqrMagnitude < 28 * 28;
            if (embers.enabled != near) embers.enabled = near;
            if (!near) return;

            Vector3 camera = embers.transform.InverseTransformPoint(eye.transform.position);
            for (int i = 0; i < Vanes + Sparks; i++)
            {
                bool spark = i >= Vanes;
                float t = Mathf.Clamp01((age - .12f * Hash(i, 2)) * 1.15f), a = 2.39996f * i + t * (.4f + Hash(i, 1));
                Vector3 radial = new(Mathf.Sin(a), 0, Mathf.Cos(a)), tangent = new(radial.z, 0, -radial.x);
                float lift = Mathf.Sin(t * Mathf.PI), radius = .21f + (1 - (1 - t) * (1 - t)) * (.59f + .62f * Hash(i, 3));
                var at = radial * radius + Vector3.up * (.035f + lift * (.41f + .53f * Hash(i, 4)) + (spark ? .86f * t : 0));
                float size = (spark ? .032f : .139f) * (.72f + .38f * Hash(i, 5)) * lift;
                var axis = (Vector3.up * (1 - t * 1.68f) + tangent * .65f + radial * .35f).normalized;
                var width = Vector3.Cross(axis, camera - at).normalized * size * (spark ? .54f : .28f);
                var length = axis * size;
                float alpha = Mathf.Clamp01(lift * 1.76f) * Mathf.Clamp01(((camera - at).magnitude - .53f) * 3);
                Color hot = new(1, .92f, .48f, alpha);
                Color edge = i % 5 == 0 ? new(.1f, .85f, .85f, alpha * .48f) : new(1, .17f, .015f, alpha * .66f);
                int k = i * 5;
                sparks[k] = at - length; sparks[k+1] = at - width; sparks[k+2] = at;
                sparks[k+3] = at + width; sparks[k+4] = at + length + radial * size * .22f;
                fire[k] = fire[k+1] = fire[k+3] = edge;
                fire[k+2] = fire[k+4] = hot;
            }
            feathers.vertices = sparks;
            feathers.colors32 = fire;
            feathers.bounds = new Bounds(Vector3.up, new Vector3(4, 2.6f, 4));
        }

        void MakeFeathers()
        {
            var go = new GameObject("Firebird • falling feathers");
            go.transform.SetParent(transform, false);
            feathers = Keep(new Mesh { name = "Firebird • falling feathers" });
            feathers.MarkDynamic();
            sparks = new Vector3[(Vanes + Sparks) * 5];
            fire = new Color32[sparks.Length];
            int[] one = { 0, 1, 2, 0, 2, 3, 1, 4, 2, 2, 4, 3 };
            var idx = new int[(Vanes + Sparks) * one.Length];
            for (int i = 0; i < idx.Length; i++) idx[i] = i / one.Length * 5 + one[i % one.Length];
            feathers.vertices = sparks; feathers.triangles = idx;
            go.AddComponent<MeshFilter>().sharedMesh = feathers;
            embers = go.AddComponent<MeshRenderer>();
            embers.sharedMaterial = Bright();
            Plain(embers);
        }
    }
}
