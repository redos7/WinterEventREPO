using System;
using UnityEngine;

namespace StarlightCabaret
{
    // The Mouse King in his cell: Server/src/prison_work.rs says what he does and since when.
    internal sealed class PrisonMouse
    {
        internal struct Now
        {
            internal string State;
            internal ulong From, Until;
            internal int Arg;
        }

        internal readonly PrisonFigure Figure;
        internal readonly Transform Paw;
        internal Action<string, float> Heard = (_, __) => { };
        float yaw = -90, squat;
        int claps;
        ulong from;

        internal PrisonMouse(PrisonFigure figure)
        {
            Figure = figure;
            Paw = new GameObject("Mug paw").transform;
            Paw.SetParent(figure["foreR"], false);
            Paw.localPosition = new Vector3(.048f, -.034f, .045f);
        }

        /// `toward`: where he looks or points, in the mine. `into`: how far into a knock he is, -1 between tunes.
        internal void Tick(Now now, double tick, float hz, Vector3 home, Vector3? toward, float into, float dt)
        {
            var f = Figure;
            float t = Mathf.Max(0, (float)((tick - now.From) / hz)), clock = Time.time;
            bool begun = now.From != from;
            if (begun) { from = now.From; claps = 0; }
            float want = -90, side = 0;
            if (toward is Vector3 at) want = Mathf.Atan2(at.x - home.x, at.z - home.z) * Mathf.Rad2Deg;
            // He is behind the grate: his back is never quite turned to the room.
            want = -90 + Mathf.Clamp(Mathf.DeltaAngle(-90, want), -75, 75);
            yaw = Mathf.MoveTowardsAngle(yaw, now.State == "sleep" ? -60 : want, 260 * dt);

            float breath = Mathf.Sin(clock * 2.3f), low = 0, hop = 0, shake = 0;
            Vector3 spine = new Vector3(3 + 1.2f * breath, 0, 0), head = new Vector3(2, 9 * Mathf.Sin(clock * .7f), 4 * Mathf.Sin(clock * .43f));
            Vector3 armR = new Vector3(-22, 0, 0), foreR = new Vector3(-20, 0, 0), armL = new Vector3(-22, 0, 0), foreL = new Vector3(-20, 0, 0);
            float ear = 5 * Mathf.Sin(clock * 1.1f) + 22 * Mathf.Max(0, Mathf.Sin(clock * 9)) * (Mathf.Repeat(clock, 4.6f) < .35f ? 1 : 0);
            float tail = 16 * Mathf.Sin(clock * 1.3f), legs = 0;
            switch (now.State)
            {
                case "tease":
                    float wag = Mathf.Sin(clock * 21);
                    armR = new Vector3(-30, 0, 118); armL = new Vector3(-30, 0, -118); foreR = new Vector3(0, 0, 46 + 22 * wag); foreL = new Vector3(0, 0, -46 + 22 * wag);
                    head = new Vector3(-6, 0, 13 * Mathf.Sin(clock * 6)); spine.x = 13; hop = .025f * Mathf.Abs(Mathf.Sin(clock * 6)); tail = 40 * Mathf.Sin(clock * 7);
                    if (begun) Heard("squeak", .55f);
                    break;
                case "sleep":
                    low = .32f; breath = Mathf.Sin(clock * 1.2f);
                    spine = new Vector3(27 + 2.4f * breath, 0, 12); head = new Vector3(30, 16, 20); armR.x = armL.x = -44; foreR.x = foreL.x = -50; ear = -16; tail = -12;
                    break;
                case "point":
                    float jab = .5f + .5f * Mathf.Sin(clock * 9);
                    armR = new Vector3(-86 - 8 * jab, 0, 0); foreR = new Vector3(-4, 0, 0); spine.x = 9; head = new Vector3(-7, 0, 0); hop = .03f * jab; tail = 30 * Mathf.Sin(clock * 6);
                    if (begun) Heard("squeak", .6f);
                    break;
                case "clap":
                    float c = Mathf.Abs(Mathf.Sin(t * 11));
                    armR = new Vector3(-62, 0, 0); armL = new Vector3(-62, 0, 0); foreR = new Vector3(0, -58 + 46 * c, 0); foreL = new Vector3(0, 58 - 46 * c, 0);
                    hop = .05f * Mathf.Abs(Mathf.Sin(t * 8)); head = new Vector3(-9, 0, 9 * Mathf.Sin(t * 8)); tail = 34 * Mathf.Sin(clock * 8);
                    if ((int)(t * 11 / Mathf.PI) != claps) { claps = (int)(t * 11 / Mathf.PI); Heard(claps == 1 ? "squeak" : "clap", claps == 1 ? .5f : .25f); }
                    break;
                case "knock":
                    // The mug is on the pipe at the very start of each note.
                    float back = into < 0 ? 1 : into < .1f ? into / .1f : Mathf.Clamp01((PrisonRules.NoteGap - into) / .13f);
                    armR = new Vector3(-58 - 34 * back, 0, 26); foreR = new Vector3(-14 - 40 * back, 0, 0); spine = new Vector3(8, 0, -6); head = new Vector3(-3 + 7 * (1 - back), 12, 0);
                    armL = new Vector3(-10, 0, -10); tail = 22 * Mathf.Sin(clock * 5);
                    break;
                case "talk":
                    float word = Mathf.Sin(t * 13) * Mathf.Sin(t * 4.1f);
                    armR = new Vector3(-48 + 20 * word, 0, 18); foreR = new Vector3(-44 - 16 * word, 0, 0); armL = new Vector3(-30 - 18 * Mathf.Sin(t * 3.1f), 0, -14);
                    head = new Vector3(-7 + 6 * word, 7 * Mathf.Sin(t * 2.3f), 5 * Mathf.Sin(t * 3.7f)); spine.x = 7;
                    if (begun) Heard("squeak", .6f);
                    break;
                case "hide":
                    low = .52f; shake = .006f; spine = new Vector3(38, 0, 0); head = new Vector3(24, 0, 0); armR = new Vector3(-128, 0, 24); armL = new Vector3(-128, 0, -24);
                    foreR.x = foreL.x = -58; ear = -34; tail = 0; legs = -30;
                    if (begun) Heard("squeak", .8f);
                    break;
            }
            squat = Mathf.Lerp(squat, low, 1 - Mathf.Exp(-dt * 9));
            f.Ease = 1 - Mathf.Exp(-dt * (now.State == "knock" || now.State == "clap" ? 40 : 14));
            f.Root.localPosition = home + new Vector3(shake * Mathf.Sin(clock * 47), hop, shake * Mathf.Cos(clock * 53));
            f.Root.localRotation = Quaternion.Euler(0, yaw + side, 0);
            f.Root.localScale = new Vector3(1 + squat * .16f, 1 - squat * .42f, 1 + squat * .16f);
            f.Turn("spine", spine.x, spine.y, spine.z); f.Turn("head", head.x, head.y, head.z);
            f.Turn("armR", armR.x, armR.y, armR.z); f.Turn("foreR", foreR.x, foreR.y, foreR.z);
            f.Turn("armL", armL.x, armL.y, armL.z); f.Turn("foreL", foreL.x, foreL.y, foreL.z);
            f.Turn("earR", 0, 0, ear); f.Turn("earL", 0, 0, -ear); f.Turn("legR", legs); f.Turn("legL", legs);
            f.Turn("tail1", 0, tail * .5f, 0); f.Turn("tail2", 0, tail * .7f, 0); f.Turn("tail3", 0, tail, 0); f.Turn("tail4", 0, tail * 1.2f, 0);
        }
    }
}
