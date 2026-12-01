namespace StarlightCabaret
{
    internal static class PostRules
    {
        // The chest's three buttons are pine, bell and moon. The dated dispatches
        // identify the noon sack, dawn delivery and midnight observation respectively.
        public static int Stamp(int progress,int button)
        {
            if(progress>=3 || progress<0 || button<0 || button>2)return progress;
            int correct=progress==0?1:progress==1?0:2;
            return button==correct?progress+1:0;
        }

        // Photon timestamps are signed counters that wrap. A short interval remains
        // meaningful on either side of wraparound.
        public static float Age(int now,int start)
        {
            if(start==0)return float.PositiveInfinity;
            int elapsed=unchecked(now-start);
            return elapsed<0?0:elapsed*.001f;
        }
    }
}
