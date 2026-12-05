using UnityEngine;

namespace StarlightCabaret
{
    // The costume material and its authored swatches are shared. Only this tiny,
    // point-sampled strip is unique to the performer, even for the 35 spectrum cells.
    internal sealed class DjLampPalette
    {
        readonly int[] channels;
        readonly Color32[] original, pixels;
        readonly float[] heights = new float[7];
        readonly Texture2D strip;
        int lastWindow, litLocks;
        float lastSample, hairLevel, hairPeak, peakUntil;
        DjBeat lastSource;
        const int FirstHairChannel = 6, HairSteps = 7;

        internal DjLampPalette(int[] channels, Color32[] lights, MaterialPropertyBlock block)
        {
            this.channels = channels;
            original = lights;
            pixels = (Color32[])lights.Clone();
            strip = new Texture2D(lights.Length, 1, TextureFormat.RGBA32, false)
            {
                name = "DJ lamp levels", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            Upload();
            block.SetTexture("_MainTex", strip);
        }

        void Upload()
        {
            strip.SetPixels32(pixels);
            strip.Apply(false, false);
        }

        internal void Release() => Object.Destroy(strip);

        // The mixer can stop submitting buffers entirely when both decks pause.
        bool HasAudio(DjBeat source)
        {
            int window = source?.Windows ?? 0;
            if (lastSource != source || window != lastWindow)
            {
                lastSource = source;
                lastWindow = window;
                lastSample = Time.unscaledTime;
            }
            return source != null && window != 0 && Time.unscaledTime - lastSample < .08f;
        }

        void HairMeter(DjBeat source)
        {
            // A sharp attack should light successive locks, even on a jump
            // from silence. Keep a small dead band at each switching point.
            float rms = HasAudio(source) ? source.Rms : 0;
            float db = 20f * Mathf.Log10(Mathf.Max(.00001f, rms));
            float target = HairSteps * Mathf.InverseLerp(-48f, -6f, db);
            // Give short peaks up to 100 ms to travel along the crest.
            if (target >= hairPeak || Time.unscaledTime >= peakUntil || rms == 0)
            {
                hairPeak = target;
                peakUntil = Time.unscaledTime + .1f;
            }
            float rate = hairPeak > hairLevel ? 30f : 17f;
            hairLevel = Mathf.MoveTowards(hairLevel, hairPeak, rate * Time.unscaledDeltaTime);
            if (Mathf.Abs(hairLevel - litLocks) >= .6f)
                litLocks = Mathf.RoundToInt(hairLevel);
        }

        void Spectrum(DjBeat source)
        {
            int levels = HasAudio(source) ? source.Spectrum : 0;
            for (int i = 0; i < heights.Length; i++)
            {
                float target = ((levels >> (i * 4)) & 15) / 3f;
                heights[i] = Mathf.Max(target, heights[i] - Time.unscaledDeltaTime * 14f);
            }
        }

        static float Pulse(float t, float attack, float decay) =>
            t < 0 ? Mathf.Clamp01(1 + t / attack) : Mathf.Exp(-t * decay);

        internal void Update(string model, DjBeat source, float age, int hit)
        {
            if (model == "PrismDJ") Spectrum(source);
            else if (model == "PunkDJ") HairMeter(source);
            bool changed = false;
            for (int i = 0; i < channels.Length; i++)
            {
                int channel = channels[i];
                if (channel < 0) continue;
                Color32 c = original[i];
                float gain;
                if (model == "AuroraDJ")
                {
                    // A soft leading edge and a longer tail travel along both arcs.
                    float t = age - .026f * channel;
                    float wave = Pulse(t, .046f, 13);
                    gain = .38f + .62f * wave;
                }
                else if (model == "VinylDJ")
                {
                    // Alternate the two tape hubs, corresponding earcups and record highlights.
                    float accent = (hit & 1) == channel ? 1f : -.42f;
                    gain = .49f + .51f * accent * Mathf.Exp(-Mathf.Max(0, age - .085f) * 10);
                }
                else if (model == "PunkDJ")
                {
                    // The bolt skips its middle segment, then snaps back.
                    // Reverse the order and switch ears on the following attack.
                    bool reverse = (hit & 1) != 0;
                    if (channel >= FirstHairChannel)
                    {
                        // Reveal the original ink or violet hair under the unlit pass.
                        c.a = (byte)(channel - FirstHairChannel < litLocks ? 210 : 0);
                        gain = 1f;
                    }
                    else if (channel < 3)
                    {
                        int step = channel == 0 ? 0 : 3 - channel;
                        if (reverse) step = 2 - step;
                        gain = .28f + .72f * Pulse(age - step * .065f, .026f, 16f);
                    }
                    else if (channel < 5)
                    {
                        bool lead = (channel == 3) == reverse;
                        gain = .32f + .68f * Pulse(age - (lead ? 0 : .145f), .035f, 11f);
                    }
                    else gain = .4f + .6f * Pulse(age, .02f, 18f);
                }
                else if (model == "NyaDJ")
                {
                    // A heartbeat expands from the centre. The ears answer the second pulse.
                    float t = age - .021f * channel;
                    float beat = channel == 4 ? Pulse(age - .16f, .07f, 9f) :
                        Mathf.Max(Pulse(t, .032f, 19f), .82f * Pulse(t - .145f, .036f, 14f));
                    gain = .36f + .64f * beat;
                }
                else if (model == "SirenDJ")
                {
                    // Shell ribs open in pairs, then a dimmer crest returns to the hinge.
                    float distance = Mathf.Abs(channel - 3);
                    float crest = channel == 7 ? Pulse(age - .17f, .15f, 6f) :
                        Mathf.Max(Pulse(age - .045f * distance, .054f, 9f),
                            .74f * Pulse(age - .33f + .045f * distance, .06f, 11f));
                    gain = .32f + .68f * crest;
                }
                else
                {
                    int column = channel / 5, row = channel % 5;
                    float level = heights[column];
                    float idle = row == 0 ? .54f : .17f;
                    gain = Mathf.Lerp(idle, 1f, Mathf.Clamp01(level - row));
                }

                c.r = (byte)(c.r * gain);
                c.g = (byte)(c.g * gain);
                c.b = (byte)(c.b * gain);
                if (c.r == pixels[i].r && c.g == pixels[i].g && c.b == pixels[i].b && c.a == pixels[i].a) continue;
                pixels[i] = c;
                changed = true;
            }
            if (changed) Upload();
        }
    }
}
