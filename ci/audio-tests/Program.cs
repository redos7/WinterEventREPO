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
            var ring = new double[rate / 10];
            double peak = 0, sum = 0, window = 0, max = 0;
            for (int i = 0; i < size / 2; ++i)
            {
                double x = r.ReadInt16() / 32768.0;
                peak = Math.Max(peak, Math.Abs(x));
                sum += x * x;
                window += x * x - ring[i % ring.Length];
                ring[i % ring.Length] = x * x;
                if ((i + 1) % (rate / 100) == 0 || i == size / 2 - 1) max = Math.Max(max, window);
            }
            return (peak, Math.Sqrt(sum / (size / 2)), Math.Sqrt(max / ring.Length));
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
    Check(m.peak * gain < 1 && m.loud > 0, name + " clipped or silent");
    if (args.Contains("--all") || gain != 1 || name.StartsWith("fireworks_") || name.StartsWith("quest_"))
        Console.WriteLine($"{name,-32} {Db(m.peak),5:F1} {Db(m.rms),5:F1} {Db(m.loud),6:F1} {Db(gain),6:F1} {Db(m.peak * gain),10:F1}");
}
Console.WriteLine($"{bank.Count} WAVs checked, median loudest 100 ms {Db(bank.Values.Select(v => v.loud).Order().ElementAt(bank.Count / 2)):F1} dBFS");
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

foreach (var rate in new[] { 44100, 48000, 96000 })
{
    var mix = new EstateMix(rate);
    var data = new float[1024];
    float prev = 0, jump = 0, peak = 0;
    long t = 0;
    for (int block = 0; block < 600; ++block)
    {
        // Switch from a bright doorway to a distant glass wall several times.
        if ((block / 40) % 2 == 0) mix.Set(1.7f, 0, 0, 9000);
        else mix.Set(.13f, .25f, .045f, 280);
        for (int i = 0; i < data.Length; i += 2)
            data[i] = data[i + 1] = (float)Math.Sin(2 * Math.PI * 220 * t++ / rate);
        mix.Process(data, 2);
        for (int i = 0; i < data.Length; i += 2)
        {
            float x = data[i];
            Check(float.IsFinite(x) && x == data[i + 1], "stereo frame");
            peak = Math.Max(peak, Math.Abs(x));
            jump = Math.Max(jump, Math.Abs(x - prev));
            prev = x;
        }
    }
    Check(peak > .9f && peak <= 1.001f && jump < .04f, "discontinuity in moving listener mix");
    mix.Reset();
    Array.Clear(data);
    mix.Set(.13f, .25f, .045f, 280);
    for (int i = 0; i < 60; ++i)
    {
        mix.Process(data, 1);
        Check(data.All(x => x == 0), "old reflections after pause or re-entry");
    }
    Console.WriteLine($"{rate} Hz outside, peak {peak:F4}, max sample step {jump:F4}, no stale tail");
}
