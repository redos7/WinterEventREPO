using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    // One envelope per outfit. Only meshes with emissive palette entries need an override.
    [DefaultExecutionOrder(450)]
    internal sealed class StaffWardrobeGlow : MonoBehaviour
    {
        static readonly int LampTint = Shader.PropertyToID("_Color");
        readonly List<(Renderer Renderer, int LampSlot)> surfaces = new(3);
        MaterialPropertyBlock properties;
        string model;
        NativeGuestView guest;
        float offset;
        DjBeat meter;
        int lastHit;
        float hitAt = float.NegativeInfinity;
        DjLampPalette lamps;
        int[] channels;
        Color32[] lights;
        bool dj;

        internal float Activity { get; private set; }
        internal float PhotoFeed { get; private set; }
        float shutterPhase;

        internal void Configure(string costume, NativeGuestView owner, int[] beatChannels, Color32[] emitters)
        {
            properties = new MaterialPropertyBlock();
            model = costume;
            guest = owner;
            channels = beatChannels;
            lights = emitters;
            dj = model.EndsWith("DJ", System.StringComparison.Ordinal);
            offset = Mathf.Repeat(transform.GetInstanceID() * .031f, 6.28f);
        }

        void OnDestroy() => lamps?.Release();

        internal void Track(Renderer surface, int lampSlot) => surfaces.Add((surface, lampSlot));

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
                    // The first callback may precede the view binding by one frame.
                    hitAt = lastHit == 1 && source.Windows <= 3 ? Time.unscaledTime : float.NegativeInfinity;
                }
                int hit = source?.Hits ?? 0;
                if (hit != lastHit)
                {
                    lastHit = hit;
                    hitAt = Time.unscaledTime;
                }
                float age = Time.unscaledTime - hitAt;
                if (channels != null)
                {
                    lamps ??= new DjLampPalette(channels, lights, properties);
                    lamps.Update(model, source, age, hit);
                }
                return age < .046f ? 1f : 0f;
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
                    // Let the wave keep its brightness after the initial star glint.
                    tint = Color.Lerp(new Color(.68f,1f,.96f), new Color(1f,.89f,.67f), wave)
                        * (1.03f + .54f * Activity);
                    break;
                case "VinylDJ":
                    tint = Color.white * (.98f + .1f * wave + .51f * Activity);
                    break;
                case "PrismDJ":
                    // Two short, differently coloured visor accents over the live spectrum.
                    float echo = Mathf.Clamp01(1f - Mathf.Abs(time - hitAt - .155f) / .065f);
                    tint = Color.Lerp(new Color(.75f, .92f, 1f), new Color(1f, .53f, 1f), echo)
                        * (.88f + 1.15f * Activity + .81f * echo);
                    break;
                case "NyaDJ":
                    tint = new Color(1f, .86f, .98f) * (1.19f + .12f * wave + .43f * Activity);
                    break;
                case "SirenDJ":
                    tint = Color.Lerp(new Color(.64f, 1f, .98f), new Color(1f, .84f, .73f), wave)
                        * (1.32f + .46f * Activity);
                    break;
                case "PunkDJ":
                    // The separate bolt/headphone channels handle beats. A shared
                    // flash would also pulse the lit locks between level changes.
                    tint = Color.white * 1.4f;
                    break;
                case "IrisOperator":
                    // One clock keeps the flash and the print rollers in step.
                    shutterPhase = Mathf.Repeat(shutterPhase + dt * (.265f + .14f * Activity), 1f);
                    float flash = Mathf.Clamp01(1f - Mathf.Abs(shutterPhase - .095f) / .039f);
                    PhotoFeed = Mathf.SmoothStep(0, 1, (shutterPhase - .13f) / .23f)
                        * (1 - Mathf.SmoothStep(0, 1, (shutterPhase - .74f) / .12f));
                    tint = Color.white * (.46f + .55f * Activity + flash * flash * 2.6f);
                    break;
                case "DivaHost":
                    tint = Color.Lerp(new Color(1f, .78f, .57f), new Color(1f, .98f, .89f), Activity)
                        * (.81f + .42f * wave * wave + 1.76f * Activity);
                    break;
                case "PolarOperator":
                    tint = new Color(.83f, .96f, 1f) * (.56f + .25f * wave + 1.35f * Activity);
                    break;
                case "SignalOperator":
                    tint = Color.white * (.52f + .25f * wave + Activity * (1.1f + .33f * Mathf.Sin(time * 8)));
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
            foreach (var (surface, lampSlot) in surfaces)
            {
                if (!surface) continue;
                surface.SetPropertyBlock(properties, lampSlot);
            }
        }
    }
}
