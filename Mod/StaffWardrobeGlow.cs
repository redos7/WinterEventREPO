using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    // One envelope per outfit. Only meshes with emissive palette entries need an override.
    [DefaultExecutionOrder(450)]
    internal sealed class StaffWardrobeGlow : MonoBehaviour
    {
        static readonly int LampTint = Shader.PropertyToID("_Color");
        static readonly int ShaderTime = Shader.PropertyToID("_CabaretTime");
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
        bool dj, ambient;

        internal float Activity { get; private set; }
        internal float PhotoFeed { get; private set; }
        float shutterPhase;

        internal void Configure(string costume, NativeGuestView owner, int[] beatChannels, Color32[] emitters, bool guestLights)
        {
            properties = new MaterialPropertyBlock();
            model = costume;
            guest = owner;
            channels = beatChannels;
            lights = emitters;
            ambient = guestLights;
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
            float target = ambient ? 0 : Signal();
            if (dj) Activity = Mathf.Max(target, Activity * Mathf.Exp(-12f * dt));
            else Activity = Mathf.Lerp(Activity, target, 1f - Mathf.Exp(-(target > Activity ? 20f : 4.5f) * dt));
            float time = Time.unscaledTime;
            float wave = .5f + .5f * Mathf.Sin(time * 2.1f + offset);
            Color tint;
            switch (model)
            {
                case "Kitty":
                    tint = new Color(1f, .79f + .21f * wave, .54f + .42f * wave);
                    break;
                case "Pixie":
                    float pulse = .5f + .5f * Mathf.Cos(time * 9.17f + offset);
                    tint = new Color(1f, .58f + .4f * pulse * pulse, .91f);
                    break;
                case "Ruby":
                    tint = Color.Lerp(new Color(1,.55f,.54f), Color.white, wave * wave);
                    break;
                case "Cleo":
                    tint = Color.Lerp(new Color(.85f,1,.92f), new Color(1,.94f,.8f), wave);
                    break;
                case "Nyx":
                    tint = Color.Lerp(new Color(.48f,1,1), new Color(1,.4f,.87f), Mathf.SmoothStep(0,1,wave));
                    break;
                case "Penny":
                    tint = new Color(1f, .82f + .18f * wave, .7f + .24f * wave) * (.92f + .16f * wave);
                    break;
                case "Runa":
                    float drift = Mathf.SmoothStep(0, 1, .5f + .5f * Mathf.Sin(time * .83f + offset));
                    tint = Color.Lerp(new Color(.62f,1f,.86f), new Color(1f,.72f,1f), drift) * (.94f + .2f * wave);
                    break;
                case "Clementine":
                    tint = new Color(1f, .87f + .13f * wave, .72f + .2f * wave) * (.86f + .22f * wave);
                    break;
                case "Bijou":
                    float bulb = .5f + .5f * Mathf.Sin(time * 3.7f + offset);
                    tint = Color.Lerp(new Color(1f,.74f,.8f), Color.white, bulb) * (.74f + .42f * bulb * bulb);
                    break;
                case "Grinch":
                    float glint = .5f + .5f * Mathf.Sin(time * 4.4f + offset);
                    tint = Color.white * (.83f + .38f * glint * glint);
                    break;
                case "Dasha":
                    tint = new Color(1f, .8f + .2f * wave, .6f + .3f * wave) * (.9f + .15f * wave);
                    break;
                case "Pippa":
                    tint = Color.Lerp(new Color(.89f,.62f,1f), new Color(1f,.96f,1f), wave);
                    break;
                case "Odette":
                    tint = Color.Lerp(new Color(.55f,.94f,1f), new Color(.95f,1f,1f), wave);
                    break;
                case "Marta":
                    tint = new Color(1f,.8f+.2f*wave,.62f+.34f*wave);
                    break;
                case "Vesper":
                    tint = Color.Lerp(new Color(.41f,1f,.95f),new Color(.98f,.48f,1f),wave);
                    break;
                case "Belle":
                    tint = Color.white * (.83f + .17f * Mathf.Cos(5f*time + offset));
                    break;
                case "Lumi":
                    tint = Color.white * (1.12f + .12f * wave);
                    break;
                case "Mochi":
                    tint = Color.Lerp(new Color(.53f,.88f,1f), new Color(1f,.75f,.98f), wave);
                    break;
                case "GingerSnap":
                    // Warm candle glow behind the cottage windows.
                    tint = new Color(1f,.88f,.62f) * (.85f + .18f * wave + .07f * Mathf.Sin(time * 9.7f + offset));
                    break;
                case "Spruce":
                    tint = Color.white * (.61f + .76f * wave * wave);
                    break;
                case "Cocoa":
                    tint = Color.Lerp(new Color(1f,.53f,.33f), new Color(1f,.98f,.82f), wave);
                    break;
                case "Bandit":
                    tint = Color.white * (.55f + .68f * Mathf.SmoothStep(0, 1, .5f + .5f * Mathf.Sin(time * 5f + offset)));
                    break;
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
            if (ambient) properties.SetFloat(ShaderTime, time + offset);
            foreach (var (surface, lampSlot) in surfaces)
            {
                if (!surface) continue;
                surface.SetPropertyBlock(properties, lampSlot);
            }
        }
    }
}
