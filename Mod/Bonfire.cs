using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class FestiveShop
    {
        internal const int Bonfire = 6; // 5 is the train ticket
        internal static int KitPrice => (int?)NativeCabaretClient.Festive?["bonfire_price"] ?? 0;
        internal static Texture2D KitIcon => Picture(Names.Length);
        static int Kits(JToken bag) => (int?)bag?["kits"] ?? 0;
        float placementAt = -1;
        BonfireArt pit;
        BonfireArt Pit => pit ??= new BonfireArt(owned);
        internal static GameObject KitBundle(Transform parent) => shop.Pit.Bundle(parent);

        readonly Dictionary<ulong, (GameObject body, FireFx fx)> burning = new();
        readonly List<ulong> expired = new();
        void SyncBonfires(JObject state, ulong tick)
        {
            if (placementAt >= 0 && (state == null || Time.unscaledTime - placementAt > 4)) placementAt = -1;
            if (placementAt >= 0 && NativeCabaretClient.LastErrorAt >= placementAt)
            {
                switch (NativeCabaretClient.LastError)
                {
                    case "bonfire_outdoors_only":
                        Notice(L.T("Костёр можно развести только на улице"));
                        placementAt = -1;
                        break;
                    case "no_clear_ground":
                        Notice(L.T("Найдите ровное свободное место на улице"));
                        placementAt = -1;
                        break;
                }
            }
            if (burning.Count == 0 && !(state?["bonfires"] is JArray {Count: > 0})) return;
            expired.Clear();
            foreach (var id in burning.Keys) expired.Add(id);
            var cam = Camera.main;
            if (state?["bonfires"] is JArray fires)
            foreach (var entry in fires)
            {
                if (!(entry is JObject f) || !(f["at"] is JArray {Count: 3} xyz)) continue;
                ulong id = (ulong)f["id"], until = (ulong)f["until"];
                if (tick >= until) continue;
                Vector3 at = Vec(xyz);
                if (cam && (cam.transform.position - at).sqrMagnitude > 45 * 45) continue;
                if (!burning.TryGetValue(id, out var view))
                {
                    var body = Pit.Model(transform);
                    body.transform.position = at;
                    var light = new GameObject("Firelight").AddComponent<Light>();
                    light.transform.SetParent(body.transform, false);
                    light.transform.localPosition = Vector3.up * .68f;
                    light.type = LightType.Point; light.range = 4.3f; light.intensity = 1.65f;
                    light.color = FireFx.Firelight; light.shadows = LightShadows.None;
                    var fx = FireFx.Create(body.transform, at + Vector3.up * .14f, FireLook.Campfire, .31f, (int)(id % 8192), pool: light);
                    if (fx) fx.BindFuel(body.GetComponent<Renderer>());
                    burning[id] = view = (body, fx);
                }
                expired.Remove(id);
                if (view.fx) view.fx.Level = Mathf.Clamp01((until - tick) / (2f * NativeCabaretClient.TickHz));
            }
            foreach (var id in expired)
            {
                Destroy(burning[id].body);
                burning.Remove(id);
            }
        }
    }
}
