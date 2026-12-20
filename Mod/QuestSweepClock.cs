using System;

namespace StarlightCabaret
{
    // Presentation only. Never advances the server tick used to accept packets.
    internal struct QuestSweepClock
    {
        ulong latest;
        double sampled, shown, transit;
        bool ready;

        public void Observe(ulong tick, double now, double hz, double horizon, int roundTripMs)
        {
            if(ready && tick<=latest)return;
            // A cue travels server -> player and the press must travel back.
            // Estimate the arrival tick using the peer's smoothed RTT. Limit
            // the lead so a spike cannot skip a band or extend a grace period.
            double lead=Math.Min(.16,Math.Max(0,roundTripMs)*.001)*hz;
            shown=Math.Max(tick+lead,Read(now,hz,horizon));
            transit=lead;
            sampled=now;
            latest=tick;
            ready=true;
        }

        public double Read(double now, double hz, double horizon)
        {
            if(!ready)return 0;
            double elapsed=Math.Max(0,now-sampled)*hz;
            // A delayed sample can lie behind the last displayed position.
            // Ease the lead away at 6% until the fresh timeline catches up.
            // A sustained outage holds the pointer at the extrapolation limit.
            return Math.Min(latest+horizon*hz,Math.Max(latest+transit+elapsed,shown+.94*elapsed));
        }
    }
}
