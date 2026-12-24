using UnityEngine;
namespace StarlightCabaret
{
    // The level's stock start room (the truck and what belongs to it) is kept for the
    // game's own services but must not be seen or lit inside the venue. Hiding it once
    // is not enough: its screen is a world-space canvas (which is not a Renderer), and
    // the game enables lights, effects and newly made children as it goes. This looks
    // again a few times a second and puts out whatever has come on.
    internal sealed class StockRoomMute : MonoBehaviour
    {
        float next;
        /// What the last pass had to switch off (for the diagnostics).
        internal static int LastSwitchedOff { get; private set; }
        readonly System.Collections.Generic.List<string> names = new System.Collections.Generic.List<string>();
        // Its door still slams, its healer opens and its screen types messages for the crew. Their sounds are taken from the
        // very things in this room (each has its own copy, gone with the level); every other truck keeps them.
        readonly System.Collections.Generic.HashSet<MonoBehaviour> quiet = new System.Collections.Generic.HashSet<MonoBehaviour>();
        static readonly AudioClip[] Silence = new AudioClip[0];
        internal static int SoundsTaken { get; private set; }
        void Hush()
        {
            foreach (var part in GetComponentsInChildren<MonoBehaviour>(true))
                if (part && part != this && quiet.Add(part) && part.GetType().Assembly == typeof(Sound).Assembly) Hush(part);
        }
        internal static void Hush(MonoBehaviour part)
        {
            foreach (var field in part.GetType().GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
                if (field.FieldType == typeof(Sound) && field.GetValue(part) is Sound sound && sound.Sounds != null && sound.Sounds.Length > 0) { sound.Sounds = Silence; SoundsTaken++; }
        }
        internal int Apply()
        {
            int off = 0; names.Clear(); Hush();
            void Note(Component c) { off++; if (names.Count < 6) names.Add(c.GetType().Name + " «" + c.name + "»"); }
            foreach (var renderer in GetComponentsInChildren<Renderer>(true)) if (!renderer.forceRenderingOff) { renderer.forceRenderingOff = true; Note(renderer); }
            foreach (var light in GetComponentsInChildren<Light>(true)) if (light.enabled) { light.enabled = false; Note(light); }
            foreach (var canvas in GetComponentsInChildren<Canvas>(true)) if (canvas.enabled) { canvas.enabled = false; Note(canvas); }
            foreach (var flare in GetComponentsInChildren<LensFlare>(true)) if (flare.enabled) { flare.enabled = false; Note(flare); }
            foreach (var probe in GetComponentsInChildren<ReflectionProbe>(true)) if (probe.enabled) { probe.enabled = false; Note(probe); }
            LastSwitchedOff = off;
            return off;
        }
        void LateUpdate()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + .35f;
            int off = Apply();
            if (off > 0) Debug.Log("[Starlight Cabaret] Stock start room: " + off + " thing(s) had come on and were put out: " + string.Join(", ", names));
        }
    }
}
