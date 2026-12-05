using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    // One envelope per outfit. Only meshes with emissive palette entries need an override.
    [DefaultExecutionOrder(450)]
    internal sealed class StaffWardrobeGlow : MonoBehaviour
    {
        static readonly int LampTint = Shader.PropertyToID("_Color");
        readonly List<Renderer> surfaces = new(3);
        MaterialPropertyBlock properties;
        string model;
        NativeGuestView guest;
        float offset;
        DjBeat meter;
        int lastHit;
        float flashUntil;
        bool dj;

        internal float Activity { get; private set; }

        internal void Configure(string costume, NativeGuestView owner)
        {
            properties = new MaterialPropertyBlock();
            model = costume;
            guest = owner;
            dj = model.EndsWith("DJ", System.StringComparison.Ordinal);
            offset = Mathf.Repeat(transform.GetInstanceID() * .031f, 6.28f);
        }

        internal void Track(Renderer surface) => surfaces.Add(surface);

        // Broadcast and microphone belong to a particular actor, not everyone in that role.
        bool Owns(int actor)
        {
            if (actor <= 0 || !NativeCabaretClient.Active) return false;
            return guest ? NativeCabaretClient.FindGuest(actor) == guest.transform : actor == CabaretNetwork.Actor;
        }

        float Signal()
        {
            if (dj)
            {
                var source = guest ? guest.MusicBeat : DjMixer.Live?.Beat;
                if (meter != source)
                {
                    meter = source;
                    lastHit = source?.Hits ?? 0;
                    flashUntil = 0;
                }
                int hit = source?.Hits ?? 0;
                if (hit != lastHit)
                {
                    lastHit = hit;
                    flashUntil = Time.unscaledTime + .046f;
                }
                return Time.unscaledTime < flashUntil ? 1f : 0f;
            }
            var stage = NativeCabaretClient.World?["stage_roles"];
            if (model.EndsWith("Operator", System.StringComparison.Ordinal))
                return Owns((int?)stage?["broadcast"] ?? 0) ? 1f : 0f;
            int speaker = (int?)stage?["microphone"] ?? 0;
            if (!Owns(speaker)) return 0;
            var voice = NativeCabaretVoice.Current;
            return .22f + .78f * Mathf.Clamp01(voice ? voice.LevelOf(speaker) * 5f : 0);
        }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            float target = Signal();
            if (dj) Activity = Mathf.Max(target, Activity * Mathf.Exp(-12f * dt));
            else Activity = Mathf.Lerp(Activity, target, 1f - Mathf.Exp(-(target > Activity ? 20f : 4.5f) * dt));
            float time = Time.unscaledTime;
            float wave = .5f + .5f * Mathf.Sin(time * 2.1f + offset);
            Color tint;
            switch (model)
            {
                case "AuroraDJ":
                    tint = Color.Lerp(new Color(.47f,1f,.93f), new Color(1f,.76f,.46f), wave)
                        * (.68f + 1.85f * Activity);
                    break;
                case "VinylDJ":
                    tint = new Color(.69f,1f,.86f) * (.62f + .24f * wave + 2.05f * Activity);
                    break;
                case "PrismDJ":
                    tint = Color.HSVToRGB(Mathf.Repeat(time / 12f, 1f), .46f, 1f)
                        * (.85f + 1.53f * Activity);
                    break;
                case "FieldOperator":
                    tint = Color.white * (.35f + .66f * wave + Activity);
                    break;
                case "NoirOperator":
                    tint = Color.white * (.42f + .19f * Mathf.Sin(time * 10f) + 1.25f * Activity);
                    break;
                case "BroadcastOperator":
                    tint = Color.white * (.23f + .13f * wave + 1.7f * Activity);
                    break;
                default:
                    // Hold a soft jewel glint between phrases, then follow the host's voice.
                    tint = Color.white * (.65f + .48f * wave * wave * wave + 1.65f * Activity);
                    break;
            }
            tint.a = 1;
            properties.SetColor(LampTint, tint);
            foreach (var surface in surfaces)
            {
                if (!surface) continue;
                surface.SetPropertyBlock(properties, 1);
            }
        }
    }
}
