using System;
using UnityEngine;

namespace StarlightCabaret
{
    /// Where a glass out of the bag hangs while the use key would set it down on the counter (2.38.1; V, 31 Dec: 4 of 10 times it had knocked a tall one over before the key was even pressed).
    /// The game's grabber holds a thing 1.1 m before the eyes, and that is over the row of glasses: it swept through them with every look. Nobody holds it there with the mouse, so it is drawn
    /// in: nearer to its holder than 70 cm it touches nothing loose in the world (Server/src/drinks.rs, CUP_CLOSE), and for all but who leans on the wood that is this side of the row as well. Taken with the mouse button it hangs where the game has it,
    /// and pushes over what it meets. Arithmetic only: ci/glass-tests, and Server/src/bar_glasses_tests.rs reads the two numbers.
    internal static class GlassHold
    {
        /// So far from the eyes at the most (m, flat), and so far over the wood with its foot.
        internal const float Near = .56f, Over = .03f;
        /// `pull`: where the grabber would have it; `much`: 0 there, 1 drawn in.
        internal static Vector3 Clear(Vector3 eye, Vector3 pull, float wood, float half, float much)
        {
            var way = pull - eye; float flat = (float)Math.Sqrt(way.x * way.x + way.z * way.z); if (much <= 0 || flat <= Near) return pull;
            var to = eye + way * (Near / flat); to.y = Math.Max(to.y, wood + half + Over); return pull + (to - pull) * Math.Min(1, much);
        }
    }
}
