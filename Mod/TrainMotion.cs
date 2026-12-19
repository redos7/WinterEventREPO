using UnityEngine;

namespace StarlightCabaret
{
    internal static class TrainMotion
    {
        public const float Cruise=4.6f, Traction=1.25f, Brake=2.35f;
        // Keep braking capacity in reserve for the step between measuring and applying
        // the force. Match the Event Server's approach curve (Activities::step).
        public const float Approach=1.5f;

        // Speed boards on the Frost Line, in metres along the rail. Brake into
        // the bends on the same curve as a stop, then let traction take over.
        // The hosted train only has one coach. See Track::line_speed in Rust.
        internal static float TargetSpeed(ScenicTrack track,float s,float lastCoach,float toStop)
        {
            // Compare squared speeds so the stop and both bends only need one square root.
            float limit=Mathf.Min(Cruise*Cruise,2*Approach*toStop);
            if(s<track.South+7+lastCoach)
                limit=Mathf.Min(limit,2.65f*2.65f+2*Approach*Mathf.Max(0,track.South+4-s));
            limit=Mathf.Min(limit,3.1f*3.1f+2*Approach*Mathf.Max(0,track.Length-25-s));
            return Mathf.Sqrt(limit);
        }
    }
}
