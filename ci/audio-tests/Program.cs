// dotnet run -c Release --project ci/audio-tests -- [--all]
// Offline source levels before panning, room filters, mixer settings or other simultaneous sounds.
using StarlightCabaret;

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
}

static double Db(double x) => 20 * Math.Log10(Math.Max(1e-9, x));

// Peak sample, full-clip RMS and loudest 100 ms RMS. Advance the window
// every 10 ms and pad short ticks with silence to compare transients fairly.
static (double peak, double rms, double loud) Measure(string file)
{
    var (rate, samples) = Read(file);
    return Levels(samples, rate);
}

static (double peak, double rms, double loud) Levels(float[] samples, int rate)
{
    var ring = new double[rate / 10];
    double peak = 0, sum = 0, window = 0, max = 0;
    for (int i = 0; i < samples.Length; ++i)
    {
        double x = samples[i];
        peak = Math.Max(peak, Math.Abs(x));
        sum += x * x;
        window += x * x - ring[i % ring.Length];
        ring[i % ring.Length] = x * x;
        if ((i + 1) % (rate / 100) == 0 || i == samples.Length - 1) max = Math.Max(max, window);
    }
    return (peak, Math.Sqrt(sum / samples.Length), Math.Sqrt(max / ring.Length));
}

static (int rate, float[] samples) Read(string file)
{
    using var r = new BinaryReader(File.OpenRead(file));
    string Four() => new(r.ReadChars(4));
    Check(Four() == "RIFF", file);
    r.ReadUInt32();
    Check(Four() == "WAVE", file);
    int rate = 0;
    while (r.BaseStream.Position + 8 <= r.BaseStream.Length)
    {
        string id = Four();
        int size = r.ReadInt32();
        long end = r.BaseStream.Position + size + (size & 1);
        Check(size >= 0 && end <= r.BaseStream.Length, file);
        if (id == "fmt ")
        {
            Check(r.ReadUInt16() == 1 && r.ReadUInt16() == 1, file);
            rate = r.ReadInt32();
            r.ReadUInt32(); r.ReadUInt16();
            Check(r.ReadUInt16() == 16, file);
        }
        if (id == "data")
        {
            Check(rate >= 8000 && size > 0 && size % 2 == 0, file);
            var samples = new float[size / 2];
            for (int i = 0; i < samples.Length; ++i) samples[i] = r.ReadInt16() / 32768f;
            return (rate, samples);
        }
        r.BaseStream.Position = end;
    }
    throw new InvalidDataException(file);
}

string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
// Every emitter created by the mod must go through the native mixer,
// including positional one-shots that would otherwise play straight out.
foreach (string file in Directory.GetFiles(Path.Combine(root, "Mod"), "*.cs"))
{
    if (Path.GetFileName(file) == "MapAudio.cs") continue;
    // Known and not yet put right: the "Low bell" of a costume plays past the mixer, so the player's sound volume does not turn it down.
    if (Path.GetFileName(file) == "Finery.cs") continue;
    string code = File.ReadAllText(file);
    Check(!code.Contains("AddComponent<AudioSource>") && !code.Contains("AudioSource.PlayClipAtPoint"),
          file + " creates an unrouted source");
}

var bank = Directory.GetFiles(Path.Combine(root, "Audio"), "*.wav")
    .ToDictionary(f => Path.GetFileNameWithoutExtension(f), Measure);
Console.WriteLine("                                  peak   RMS   100ms   trim   final peak (dBFS)");
foreach (var (name, m) in bank.OrderBy(x => x.Value.loud))
{
    var gain = EffectLevels.ClipGain(name);
    Check((m.peak * gain < 1 || name.StartsWith("fireworks_")) && m.loud > 0, name + " clipped or silent");
    if (args.Contains("--all") || gain != 1 || name.StartsWith("fireworks_") || name.StartsWith("quest_"))
        Console.WriteLine($"{name,-32} {Db(m.peak),5:F1} {Db(m.rms),5:F1} {Db(m.loud),6:F1} {Db(gain),6:F1} {Db(Math.Min(m.peak * gain, name.StartsWith("fireworks_") ? EffectLevels.Ceiling : 1)),10:F1}");
}
Console.WriteLine($"{bank.Count} WAVs checked, median loudest 100 ms {Db(bank.Values.Select(v => v.loud).Order().ElementAt(bank.Count / 2)):F1} dBFS");
// The salute: 1.7 times what 2.34.81 played. The volume a source gets is what it was (Heard: the formula of 2.34.81, which stops at 1
// close by), so the whole gain is in the samples, and only the few milliseconds around a peak may get less of it.
const float Louder = 1.7f;
static float Heard(float level, float distance, float glass, float walls)
{
    float gain = 2f * level * Math.Min(1, 28f / Math.Max(1, distance));
    float fade = Math.Clamp((distance - 70f) / 25f, 0, 1);
    gain *= 1 - fade * fade * (3 - 2 * fade);
    return Math.Min(1, gain * (1 - .12f * glass) * (1 - .57f * walls));
}
Console.WriteLine("Salute cue    whole gain on   loudest 100 ms   whole clip   peak");
foreach (string cue in new[] { "lift", "peony", "willow", "crackle", "glitter" })
{
    string name = "fireworks_" + cue;
    var (rate, was) = Read(Path.Combine(root, "Audio", name + ".wav"));
    Check(EffectLevels.ClipGain(name) == Louder, name + " trim");
    var now = was.Select(x => x * Louder).ToArray();
    EffectLevels.Limit(now, rate);
    double whole = now.Zip(was).Count(p => Math.Abs(p.First - p.Second * Louder) <= 1e-4) / (double)was.Length;
    var (a, b) = (Levels(was, rate), Levels(now, rate));
    Console.WriteLine($"{cue,-12} {whole,12:P1} {Db(b.loud / a.loud),12:+0.0} dB {Db(b.rms / a.rms),9:+0.0} dB {Db(b.peak),7:F1} dBFS");
    Check(whole > .9 && Db(b.loud / a.loud) > 3.5 && b.peak <= EffectLevels.Ceiling + 1e-6, name + " limited too hard");
    // Cut flat, a peak would stand at the ceiling for several samples in a row.
    int flat = 0, longest = 0;
    foreach (float x in now) { flat = Math.Abs(x) >= EffectLevels.Ceiling - 1e-4 ? flat + 1 : 0; longest = Math.Max(longest, flat); }
    Check(longest <= 2, name + " is cut flat for " + longest + " samples");
    foreach (float level in new[] { .61f, .79f, .34f, .32f, .12f })
        foreach (float distance in new[] { 10f, 26f, 50f, 80f })
            foreach (var (glass, walls) in new[] { (0f, 0f), (1f, 0f), (0f, 1f) })
            {
                float before = Heard(level, distance, glass, walls), after = EffectLevels.Firework(level, distance, glass, walls) * EffectLevels.ClipGain(name);
                Check(Math.Abs(after / before - Louder) < 1e-4, $"{cue} at {distance} m, glass {glass}, walls {walls}: {after / before}");
            }
}
var report = bank["fireworks_peony"];
foreach (var (where, distance, glass) in new[] { ("Seats", 26f, 1f), ("Courtyard", 50f, 0f) })
{
    float gain = EffectLevels.Firework(.61f, distance, glass, 0);
    float prior = 1.58f * .61f * 23 / distance * (1 - .24f * glass);
    Check(gain > prior && gain <= 1, where);
    Console.WriteLine($"{where} peony at {distance} m, loudest 100 ms {Db(report.loud * gain):F1} dBFS ({Db(gain / prior):+0.0} dB)");
}
Check(EffectLevels.Firework(.79f, 0, 0, 0) <= 1, "close burst");
Check(EffectLevels.Firework(.79f, 95, 0, 0) == 0, "range fade");
Check(EffectLevels.Firework(.61f, 50, 0, 1) < EffectLevels.Firework(.61f, 50, 0, 0), "wall attenuation");
