using BepInEx;
using BepInEx.Bootstrap;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

// Installed only in a disposable batch player. No reference from the game mod.
[BepInPlugin("starlight.test.snow", "Snow Survey", "1.1.0")]
[BepInDependency("winterevent.starlightcabaret")]
public sealed class Probe : BaseUnityPlugin
{
    const BindingFlags B = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    Assembly asm;
    string output;

    Type T(string name) => asm.GetType("StarlightCabaret." + name, true);
    static void Call(object target, string name, params object[] args) =>
        target.GetType().GetMethod(name, B).Invoke(target, args);
    object New(string name, params object[] args) =>
        Activator.CreateInstance(T(name), B & ~BindingFlags.Static, null, args, null);
    void Write(string line) => File.AppendAllText(Path.Combine(output, "probe.log"), line + "\n");

    IEnumerator Start()
    {
        string[] args = Environment.GetCommandLineArgs();
        int flag = Array.IndexOf(args, "-cabaretFootprintAudit");
        if (!Application.isBatchMode || flag < 0 || flag + 1 >= args.Length) yield break;

        output = Path.GetFullPath(args[flag + 1]) + Path.DirectorySeparatorChar;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Application.runInBackground = true;
        File.WriteAllText(output + "probe.log", "START\n");
        Application.quitting += OnQuitting;

        // Always dispose the iterator, including the two result streams, before
        // requesting shutdown. A failed audit must never emit a success marker.
        bool saved = false;
        var survey = Run();
        using (survey as IDisposable)
        {
            while (true)
            {
                bool more;
                try { more = survey.MoveNext(); }
                catch (Exception error)
                {
                    Write("ERROR " + error);
                    break;
                }
                if (!more)
                {
                    saved = true;
                    break;
                }
                yield return survey.Current;
            }
        }
        if (saved) Write("SAVED");

        // Quit on the same frame. Returning control to the game to render
        // or unload this large scene first can stall native player shutdown.
        Write("REQUEST_QUIT");
        Application.Quit(saved ? 0 : 1);
    }

    void OnQuitting() => Write("QUITTING");

    IEnumerator Run()
    {
        for (int frame = 0; frame < 20 || Time.realtimeSinceStartup < 10; frame++)
        {
            foreach (var input in FindObjectsByType<InputManager>(FindObjectsSortMode.None)) input.enabled = false;
            yield return null;
        }
        asm = Chainloader.PluginInfos["winterevent.starlightcabaret"].Instance.GetType().Assembly;
        var root = new GameObject("Snow survey estate");
        DontDestroyOnLoad(root);
        root.SetActive(false);
        var o = root.transform.position = new Vector3(0, 130, 0);
        var hall = New("VenueModel", root);
        Call(root.AddComponent(T("Grounds")), "Bind", hall);
        Call(root.AddComponent(T("Places")), "Bind", hall);
        root.AddComponent(T("Snowfall"));
        root.AddComponent(T("QuestWing"));
        root.SetActive(true);
        T("CabaretGround").GetMethod("Install", B).Invoke(null, new object[] { hall });
        Write("Building");
        yield return null;
        var ready = T("Snowfall").GetProperty("Ready", B);
        for (int frame = 0; !(bool)ready.GetValue(null); frame++)
        {
            if (frame >= 750) throw new TimeoutException("Snow survey scene did not load");
            yield return null;
        }
        Physics.SyncTransforms();
        // Stay on the same physics snapshot. Flush progress without advancing
        // the game or its render and scene-loading callbacks between batches.
        Sweep(hall, o, root);
    }

    void Sweep(object hall, Vector3 o, GameObject root)
    {
        var t = T("SnowPrints");
        var prints = t.GetField("Instance", B).GetValue(null);
        var under = t.GetMethod("Under", B); var stamp = t.GetMethod("Stamp", B);
        var pack = T("VenueModel").GetMethod("SnowAt", B);
        var underRoof = t.GetMethod("Covered", B);
        var foot = Enum.Parse(stamp.GetParameters()[0].ParameterType, "Foot");
        var last = t.GetField("lastChunk", B); var lastIndex = t.GetField("lastIndex", B);
        var ct = last.FieldType; var V = ct.GetField("V", B); var rate = ct.GetField("Rate", B); var live = ct.GetField("Live", B);
        var height = t.GetMethods(B).Single(m => m.Name == "Height" && m.GetParameters().Length == 5);
        var Refused = t.GetField("RefusedWhy", B);
        var refusals = (int[])Refused.GetValue(null);
        var bases = new object[] { Vector3.zero, Vector3.zero, Vector3.zero };
        var qs = new object[] { Vector3.zero, Vector3.zero, Vector3.zero };
        var hits = new RaycastHit[64]; var body = new Collider[24];
        var tag = new[] { "none", "snow", "ice", "hard" };
        using var sites = new StreamWriter(output + "sites.tsv");
        using var marks = new StreamWriter(output + "marks.tsv");
        sites.WriteLine("id\tset\tx\ty\tz\tny\tstatus\tground\tpack\tcovered\tname");
        marks.WriteLine("id\tyaw\tmark\tw\tl\tmin\tmax\tminPaint\tmaxPaint\tbad\tbadPaint\tallHard\tallAir\tallIce\tpaintHard\tpaintAir\tpaintIce\tmiss");
        int classes = 0, cases = 0, stamps = 0, supports = 0;
        var timer = System.Diagnostics.Stopwatch.StartNew();
        const int D = 10;
        var visible = new bool[D + 1, D + 1];
        for (int j = 0; j <= D; j++) for (int k = 0; k <= D; k++)
        {
            float Axis(int r) => ((r * 62f / D + 1) / 32 - 1) * 1.08f;
            var p = new object[] { foot, Axis(j), Axis(k), 0f, 0f }; height.Invoke(null, p); visible[j, k] = (float)p[4] >= .5f;
        }
        void Stamp(int index, Vector3 p, Vector3 n, int h)
        {
            var f = Quaternion.AngleAxis(h, Vector3.up) * Vector3.right;
            int first = refusals[0], second = refusals[1], third = refusals[2]; cases++;
            last.SetValue(prints, null);
            stamp.Invoke(prints, new object[] { foot, p, n, f, .26f, .34f, false });
            var chunk = last.GetValue(prints);
            if (chunk == null)
            {
                string reason = first != refusals[0] ? "corners" : second != refusals[1] ? "fold" : third != refusals[2] ? "plane" : "skip";
                marks.WriteLine($"{index}\t{h}\tmissing\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t{reason}"); return;
            }
            int ix = (int)lastIndex.GetValue(prints), q = ix * 4;
            var v = (Vector3[])V.GetValue(chunk);
            var width = Vector3.ProjectOnPlane(v[q + 3] - v[q], n).magnitude;
            var length = Vector3.ProjectOnPlane(v[q + 1] - v[q], n).magnitude;
            bool full = width > .25f && length > .33f;
            string kind = full ? "full" : "part";
            float min = 999, max = -999, pm = 999, px = -999;
            int bad = 0, pbad = 0, hard = 0, air = 0, ice = 0, phard = 0, pair = 0, pice = 0;
            for (int j = 0; j <= D; j++) for (int k = 0; k <= D; k++)
            {
                int a = D - Math.Max(j, k), b = Math.Max(k - j, 0), c = Math.Min(j, k), d = Math.Max(0, j - k);
                float At(float x, float y, float z, float w) => (float)(((double)a * x + (double)b * y + (double)c * z + (double)d * w) / D);
                var r = new Vector3(At(v[q].x, v[q + 1].x, v[q + 2].x, v[q + 3].x), At(v[q].y, v[q + 1].y, v[q + 2].y, v[q + 3].y), At(v[q].z, v[q + 1].z, v[q + 2].z, v[q + 3].z));
                qs[0] = r; int ground = Convert.ToInt32(under.Invoke(prints, qs)); supports++;
                float dist = Vector3.Dot(r - (Vector3)qs[1], n) * 1000;
                bool paint = visible[j, k];
                if (ground == 0) { air++; if (paint) pair++; }
                if (ground == 2) { ice++; if (paint) pice++; }
                if (ground == 3) { hard++; if (paint) phard++; }
                if (ground != 1 || dist < -.5f || dist > 40) { bad++; if (paint) pbad++; }
                if (ground != 0)
                {
                    min = Mathf.Min(dist, min); max = Mathf.Max(dist, max);
                    if (paint) { pm = Mathf.Min(dist, pm); px = Mathf.Max(dist, px); }
                }
            }
            marks.WriteLine($"{index}\t{h}\t{kind}\t{width:F4}\t{length:F4}\t{min:F3}\t{max:F3}\t{pm:F3}\t{px:F3}\t{bad}\t{pbad}\t{hard}\t{air}\t{ice}\t{phard}\t{pair}\t{pice}\t-"); stamps++;
            ((float[])rate.GetValue(chunk))[ix] = 0; live.SetValue(chunk, 0);
        }
        void Survey(string group, float x, float z, float? wantY = null)
        {
            int nHits = Physics.RaycastNonAlloc(o + new Vector3(x, 17, z), Vector3.down, hits, 23, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            bool found = false;
            float best = float.PositiveInfinity;
            if (wantY.HasValue) for (int i = 0; i < nHits; i++)
            {
                var cur = hits[i];
                if (cur.normal.y >= .15f && !cur.collider.attachedRigidbody) best = Math.Min(best, Mathf.Abs(cur.point.y - o.y - wantY.Value));
            }
            for (int i = 0; i < nHits; i++)
            {
                var hit = hits[i]; var col = hit.collider;
                if (!col || !col.transform.IsChildOf(root.transform) || col.attachedRigidbody || hit.normal.y < .15f) continue;
                var feet = hit.point; var local = feet - o;
                if (wantY.HasValue && (Mathf.Abs(local.y - wantY.Value) > Mathf.Min(.16f, best + .002f) || found)) continue;
                bases[0] = feet;
                int code = Convert.ToInt32(under.Invoke(prints, bases));
                var pt = (Vector3)bases[1]; var n = (Vector3)bases[2];
                if (Mathf.Abs(pt.y - feet.y) > .00005f) continue;
                bool duplicate = false;
                for (int j = 0; j < i; j++) if (Mathf.Abs(hits[j].point.y - pt.y) <= .00005f && !hits[j].collider.attachedRigidbody && hits[j].normal.y >= .15f) { duplicate = true; break; }
                if (duplicate) continue;
                var closest = hits.Where((h, k) => k < nHits && h.collider && !h.collider.attachedRigidbody).Where(h => h.point.y <= feet.y + .45f).OrderByDescending(h => h.point.y).FirstOrDefault();
                if (closest.collider) col = closest.collider;
                found = true; int si = ++classes;
                bool roofed = (bool)underRoof.Invoke(prints, new object[] { pt });
                bool prompt = (bool)pack.Invoke(hall, new object[] { pt, true });
                string status = n.y < .57f ? "steep" : "open";
                if (status == "open")
                {
                    float footAdjust = .2f / Mathf.Max(.55f, Mathf.Min(n.y, hit.normal.y)) - .2f + .02f;
                    int blocks = Physics.OverlapCapsuleNonAlloc(pt + Vector3.up * (.2f + footAdjust), pt + Vector3.up * (1.5f + footAdjust), .198f, body, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    for (int j = 0; j < blocks; j++) if (!body[j].attachedRigidbody) { status = "blocked"; break; }
                }
                sites.WriteLine($"{si}\t{group}\t{x:F5}\t{local.y:F5}\t{z:F5}\t{n.y:F4}\t{status}\t{tag[code]}\t{prompt}\t{roofed}\t{col.name}");
                if (code == 1 && status == "open")
                {
                    int h = (int)((long)Mathf.RoundToInt((x + 50) * 1000) * 101 + (long)Mathf.RoundToInt((z + 80) * 1000) * 157 + 13) % 180;
                    Stamp(si, pt, n, h);
                    if (group == "quarter") Stamp(si, pt, n, (h + 90) % 180);
                }
            }
            if (!found && wantY.HasValue) sites.WriteLine($"{++classes}\t{group}\t{x:F5}\t{wantY.Value:F5}\t{z:F5}\t0\tnohit\tnone\tFalse\tFalse\t-");
        }
        void Note(string label) { sites.Flush(); marks.Flush(); Write($"PROGRESS {label} {classes} sites {cases} cases {stamps} stamped {supports} rays {timer.Elapsed.TotalSeconds:F2}s"); }
        Write($"ASSEMBLY {asm.GetName().Version} atlas visible {visible.Cast<bool>().Count(b => b)}/{visible.Length}");
        var old = new HashSet<int>(File.ReadAllLines(output + "prior.txt").Select(v => int.Parse(v)));
        for (int ix = 0; ix < 380; ix++)
        {
            for (int iz = 0; iz < 412; iz++)
            {
                if (old.Contains(ix * 1000 + iz)) continue;
                Survey("quarter", (ix * 25 - 4594) / 100f, (iz * 25 - 6987) / 100f);
            }
            if (ix % 20 == 0) Note($"x={ix}");
        }
        Note("grid");
        int count = 0;
        foreach (string line in File.ReadLines(output + "faces.tsv"))
        {
            var a = line.Split('\t'); Survey("face", float.Parse(a[0]), float.Parse(a[2]), float.Parse(a[1]));
            if (++count % 10000 == 0) Note($"faces={count}");
        }
        Note("finished");
    }
}
