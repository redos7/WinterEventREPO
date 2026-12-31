using System;

namespace StarlightCabaret
{
    /// What is in a glass of the bar as it is drawn here: it runs out by the same rule as in the world (DrinkPour.cs), the moment one tips it, and the
    /// world's word, which is some hundredths of a second old when it comes, is held against what was drawn then; the difference is made up softly.
    /// (The cups do the same: DrinkLiquid.cs.) Arithmetic only, checked by ci/glass-tests.
    internal sealed class GlassFill
    {
        /// Less than this is a wet bottom, not a drink (pour.rs DREGS); a word that takes away more than this at once, with nothing running, was a gulp.
        internal const float Dregs = .015f, Gulp = .1f;
        float told = 1, owed, ran, lastRun = -9, lastTold = -9; readonly float[] pastRan = new float[64], pastTime = new float[64]; int past, known;
        /// Part of a full glass (1: as served).
        internal float Now { get; private set; } = 1;
        /// The last word was a gulp of whoever holds it. Read once.
        internal bool Sipped;
        /// As the world has it, at once (it has just come).
        internal void Set(float amount) { Now = told = Math.Max(0, amount); owed = 0; Sipped = false; }
        /// The world's word at `time`, as old as `age`.
        internal void Told(float amount, float time, float age)
        {
            if (Math.Abs(amount - told) < 1e-5f) return;
            Sipped |= amount < told && told - amount > Gulp && lastRun < time - 1.5f;
            told = amount; owed = Math.Max(0, told - (ran - RanAt(time - age))) - Now; lastTold = time;
        }
        float RanAt(float when)
        {
            for (int i = 1; i <= known; i++) { int k = (past - i + pastRan.Length) % pastRan.Length; if (pastTime[k] <= when) return pastRan[k]; } return known > 0 ? pastRan[(past - known + pastRan.Length) % pastRan.Length] : ran;
        }
        /// Swallowed here and now by whoever holds it; the world's word comes a moment later.
        internal void Swallow(float part) => owed -= Math.Min(part, Math.Max(0, Now + owed));
        /// Something is poured in here.
        internal void TakeIn(float part) { Now += part; ran -= part; }
        /// One frame. `runs`: so much stands ready to run over the lip in it. Says how much has.
        internal float Step(float dt, float time, float runs)
        {
            // (Nothing has moved for a while and the two still differ: a refused gulp, a drop only one of them saw.)
            if (owed == 0 && Math.Abs(Now - told) > .006f && time - Math.Max(lastRun, lastTold) > 1.6f) owed = told - Now;
            if (owed != 0) { float move = Math.Abs(owed) < .0015f ? owed : owed * (1 - (float)Math.Exp(-dt * 6)); owed -= move; Now = Math.Max(0, Now + move); if (told <= 0 && Now < .004f) Now = owed = 0; }
            runs = Math.Min(Math.Max(0, runs), Now); if (runs > 0) { Now -= runs; ran += runs; lastRun = time; if (Now < Dregs) Now = 0; }
            pastRan[past] = ran; pastTime[past] = time; past = (past + 1) % pastRan.Length; known = Math.Min(known + 1, pastRan.Length); return runs;
        }
        internal bool RanLately(float time) => time - lastRun < 1.6f;
    }
}
