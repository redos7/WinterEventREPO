using UnityEngine;
using Pose = StarlightCabaret.StallCatRoute.Pose;
using static StarlightCabaret.StallCatRoute;

namespace StarlightCabaret
{
    // Contact events use the room's route clock. Expressions and voice cooldowns keep
    // running while somebody is petting the cat and the route clock is stopped.
    internal sealed class StallCatCues
    {
        internal enum Sound { Snow1, Snow2, Wood1, Wood2, LandSnow, LandWood, Charm, Brush, Hi, Rub, Chirp, Yawn }
        internal System.Action<Sound, float> Play;
        // Consume after posing the rig, so effects use this frame's contacts.
        internal int SnowPaws { get; private set; }
        internal bool SnowLanding { get; private set; }
        internal bool OnSnow { get; private set; }
        internal float Time { get; private set; }
        internal bool Heart { get; private set; }
        internal bool Thrown { get; private set; } // Snow flung back by a digging paw.
        internal bool Shaken { get; private set; } // Snow leaving the coat.
        internal bool YarnHit { get; private set; }
        internal static string Resource(Sound s) => "stall-cat-" + (s switch
        {
            Sound.LandSnow => "land-snow",
            Sound.LandWood => "land-wood",
            _ => s.ToString().ToLowerInvariant()
        });
        Pose last;
        bool ready, guest, pet, sale;
        double previous;
        float nextCall, nextGreeting, nextFoot, voiceStart = -10, rubUntil = -10;
        Sound voice;
        StallCatReaction prior;

        internal void Hide() { ready = false; voiceStart = rubUntil = -10; }

        // Yawn on waking, and a tired cat also does as it settles down.
        static float YawnAge(Pose p) => p.Act == Activity.Blanket ? 3.45f - p.Remaining
            : (p.Act == Activity.Loaf || p.Act == Activity.Greet && p.Mode != StallCatRoam.Intent.Follow) && p.Mood.Weary > .35f
                && p.Elapsed + p.Remaining > 4.4f ? p.Elapsed - 2.1f : -1;
        internal static float Yawn(Pose p)
        {
            float age = YawnAge(p);
            return Ease(age / .47f) * Ease((1.47f - age) / .46f);
        }
        // When the paw reaches the snow in a sniff, and never on some days.
        internal static float Scoop(Pose p) => p.Beat < .3f ? 99 : 1.01f + 1.3f * Mathf.Abs(p.Beat - .5f);
        internal static float Stroke(float time, float beat) => Mathf.Max(0, time - .42f) / (.34f + .1f * beat);
        // Now and then something catches its ear half way through. It stops
        // with a paw in the air, listens and carries on where it left off.
        internal static float Clock(Pose p,out float held)
        {
            float scale=p.Act==Activity.Wash ? 1 : p.Act==Activity.Groom ? .8f : p.Act==Activity.Dig || p.Act==Activity.Scratch ? .55f : 0;
            held=0;
            if (scale==0 || p.Beat<.58f) return p.Elapsed;
            float stop=1.1f+scale*(.5f+1.8f*Mathf.Repeat(p.Beat*7.3f,1)), wait=scale*(.6f+.9f*Mathf.Repeat(p.Beat*3.1f,1)), x=p.Elapsed-stop;
            held=Ease(x/.2f)*Ease((wait+.3f-x)/.34f);
            const float ramp=.14f;
            float lost=x<=0 ? 0 : x<ramp ? x*x/(2*ramp) : x<wait ? x-.5f*ramp : x<wait+ramp ? wait-(wait+ramp-x)*(wait+ramp-x)/(2*ramp) : wait;
            return p.Elapsed-lost;
        }
        // A cat with time on its hands treads the blanket before it lies down.
        internal static float Bedding(Pose p) =>
            p.Act==Activity.Blanket && p.Beat>.5f ? 1.1f+3*(p.Beat-.5f) : 0;
        internal static float Groom(Pose p) => Groom(Clock(p,out _),p.Rhythm);
        internal static float Groom(float time,float rhythm) => Mathf.Repeat(Mathf.Max(0,time-1.15f)/(1.38f+.34f*rhythm),1);

        internal float Step(Pose p, double clock, float t, bool visitor, bool attentive, bool stroke, bool sold, bool startled,
                            StallCatReaction reaction = default)
        {
            // Never catch up on missed sounds after a join, a clock correction or a hidden shop.
            SnowPaws=0;
            SnowLanding=Heart=YarnHit=Thrown=Shaken=false;
            Time=t;
            OnSnow=!p.Jumping && !p.OnCounter && !p.Inside && p.Act!=Activity.Blanket;
            if (ready && clock >= previous && clock - previous < .25)
            {
                // One soft impact per change of direction. An age discontinuity
                // means a late snapshot, so never replay the preceding contacts.
                bool Passed(float at) => prior.Event==reaction.Event && prior.Age<at && reaction.Age>=at
                    && reaction.Age-prior.Age<.17f;
                if (reaction.Event==StallCatReaction.Kind.Play)
                {
                    bool bat=Passed(StallCatReaction.First) || Passed(StallCatReaction.Second);
                    bool caught=Passed(StallCatReaction.Catch);
                    YarnHit=bat || caught;
                    if (Passed(.367f) || bat) Play?.Invoke(Sound.Brush,.23f);
                    if (caught) Play?.Invoke(Sound.Charm,.24f);
                    if (Passed(StallCatReaction.Release)) Play?.Invoke(Sound.Brush,.17f);
                }
                Heart=(stroke && reaction.Event==StallCatReaction.Kind.Stroke && Passed(.39f))
                    || (reaction.Event==StallCatReaction.Kind.Treat && Passed(1.68f))
                    || (reaction.Event==StallCatReaction.Kind.Nuzzle && Passed(.42f));
                if (reaction.Event==StallCatReaction.Kind.Snow && Passed(.42f)) Play?.Invoke(Sound.Brush,.28f);
                if (reaction.Event==StallCatReaction.Kind.Flakes && Passed(1.13f) && p.Rest>.7f)
                    Play?.Invoke(Sound.Brush,.13f);
                if (reaction.Event==StallCatReaction.Kind.Pop && Passed(.29f) && p.Rest>.7f)
                    Play?.Invoke(Sound.Charm,.12f);
                bool snow = OnSnow;
                if (p.Jumping && !last.Jumping) Play?.Invoke(Sound.Charm, .19f);
                if (!p.Jumping && last.Jumping)
                {
                    if (snow) { SnowPaws=3; SnowLanding=true; }
                    if (p.Act == Activity.Blanket) Play?.Invoke(Sound.Brush, .26f);
                    else Play?.Invoke(snow ? Sound.LandSnow : Sound.LandWood, .38f);
                }
                // A trot can land both diagonal paws on one beat. Give each
                // pad its own puff of snow, even during the sound cooldown.
                if (!stroke && p.Act != Activity.Hop && p.Walk > .3f && p.Stride > last.Stride)
                {
                    for (int i=0; i<4; i++)
                    {
                        if (p.Gait!=null ? (p.Falls & (1<<i))==0 : p.Steps.Contacts(i)<=last.Steps.Contacts(i)) continue;
                        if (snow) SnowPaws |= 1<<i;
                        if (t < nextFoot) continue;
                        bool second = i%2 == 1;
                        var sound = snow ? (second ? Sound.Snow2 : Sound.Snow1) : (second ? Sound.Wood2 : Sound.Wood1);
                        Play?.Invoke(sound, (i<2 ? .175f : .076f) * p.Walk);
                        nextFoot = t+.04f;
                    }
                }
                if (p.Mode==StallCatRoam.Intent.Rub && last.Mode==p.Mode && p.Progress>=.26f && last.Progress<.26f)
                    Play?.Invoke(Sound.Brush,.26f);
                if (p.Mode==StallCatRoam.Intent.Pounce && last.Mode==p.Mode && p.Elapsed>=.55f && last.Elapsed<.55f)
                {
                    if (snow) { SnowPaws=3; SnowLanding=true; }
                    Play?.Invoke(Sound.LandSnow,.32f);
                }
                bool Reached(float at) => last.Act == p.Act && last.Elapsed < at && p.Elapsed >= at;
                int near = p.Side > 0 ? 1 : 0;
                if (!attentive && !stroke && p.Act == Activity.Sniff && !p.Inside && Reached(Scoop(p)))
                {
                    if (snow) SnowPaws |= 1<<near;
                    Play?.Invoke(Sound.Snow2, .14f);
                }
                if (!stroke && p.Act == Activity.Dig && last.Act == p.Act && p.Remaining > .5f)
                    for (int i=0; i<2; i++)
                    {
                        float half = i*.5f-.2f;
                        if (Mathf.Floor(Stroke(Clock(p,out _),p.Beat)+half) <= Mathf.Floor(Stroke(Clock(last,out _),p.Beat)+half)) continue;
                        if (snow) { SnowPaws |= 1<<(near^i); Thrown = true; }
                        Play?.Invoke(i==0 ? Sound.Snow1 : Sound.Snow2, .15f);
                    }
                if (!stroke && p.Act == Activity.Shake && Reached(.36f))
                {
                    Shaken = snow;
                    Play?.Invoke(Sound.Charm, .2f);
                    Play?.Invoke(Sound.Brush, .17f);
                }
                if (!stroke && p.Act == Activity.Scratch && p.Remaining > .7f &&
                    Mathf.Floor((Clock(p,out _)-.6f)/.31f) > Mathf.Floor((Clock(last,out _)-.6f)/.31f) && p.Elapsed > .7f)
                    Play?.Invoke(Sound.Brush, .075f);
                if (!stroke && p.Act == Activity.Sneeze && (Reached(.62f) || p.Beat > .55f && Reached(1.07f)))
                {
                    Play?.Invoke(Sound.Brush, .2f);
                    Play?.Invoke(Sound.Charm, .1f);
                }
                if (!attentive && !stroke && p.Act == Activity.Watch && p.Beat > .4f && Reached(1.2f+p.Beat)) Play?.Invoke(Sound.Chirp, .17f);
                if (!attentive && !stroke && p.Act == Activity.Groom && p.Remaining > .8f && p.Elapsed > 1 &&
                    Mathf.Floor((Clock(p,out _)-1.05f)/.62f) > Mathf.Floor((Clock(last,out _)-1.05f)/.62f)) Play?.Invoke(Sound.Brush, .07f);
                if (p.Act == Activity.Roll)
                {
                    if (Reached(.95f)) { Shaken = snow; Play?.Invoke(Sound.Brush, .24f); }
                    if (p.Beat >= .3f && p.Elapsed > 1.8f && p.Remaining > 1.4f && Mathf.Floor(p.Elapsed/.6f) > Mathf.Floor(last.Elapsed/.6f))
                        Play?.Invoke(Sound.Brush, .08f);
                    if (last.Act == p.Act && last.Remaining > .6f && p.Remaining <= .6f) Play?.Invoke(Sound.Charm, .13f);
                }
                if (!stroke && p.Act == Activity.Rise && last.Act == p.Act && last.Remaining > .22f && p.Remaining <= .22f)
                {
                    if (snow) SnowPaws |= 3;
                    Play?.Invoke(snow ? Sound.Snow1 : Sound.Wood1, .16f);
                }
                if (!stroke && p.Act == Activity.Offer)
                {
                    if (Reached(.44f)) Play?.Invoke(snow ? Sound.Snow2 : Sound.Wood2, .12f);
                    if (Reached(3.45f)) Play?.Invoke(Sound.Brush, .13f);
                }
                if (p.Act == Activity.Hop && last.Act != p.Act) Play?.Invoke(Sound.Charm, .17f);
                if (last.Act == Activity.Hop && last.Progress < 1 && (p.Act != Activity.Hop || p.Progress >= 1))
                {
                    if (snow) { SnowPaws = 15; SnowLanding = true; }
                    Play?.Invoke(Sound.LandSnow, .28f);
                }
                if (!stroke && p.Act == Activity.Flick && Reached(.5f)) Play?.Invoke(Sound.Brush, .09f);
                if (!attentive && !stroke && p.Act == Activity.Swat && Reached(1.02f+.45f*p.Beat)) Play?.Invoke(Sound.Brush, .11f);
                if (!attentive && !stroke && p.Act == Activity.Wash &&
                    p.Remaining > 1.65f && Groom(last) < .56f && Groom(p) >= .56f)
                    Play?.Invoke(Sound.Brush, .1f);
                // A fast pet can arrive mid-meow. Allow a short reply once the greeting ends.
                if (stroke && !pet) rubUntil = t + 1.35f;
                if (t >= nextCall && !p.Jumping)
                {
                    // A visitor can advance the blanket pose straight to waking.
                    // Skip the missed yawn and wait for a pause to greet outdoors.
                    bool waking = p.Act == Activity.Blanket && last.Act == p.Act
                        && last.Remaining > 3.45f && p.Remaining <= 1.98f;
                    const float settleTime = .82f;
                    bool settled = p.Mode == StallCatRoam.Intent.Rest && last.Mode == p.Mode && p.Mood.Wary < .4f
                        && last.Elapsed < settleTime && p.Elapsed >= settleTime;
                    bool greet = settled || (p.Mode == StallCatRoam.Intent.None && (!guest || waking));
                    if (reaction.Event==StallCatReaction.Kind.Play && Passed(2.22f)) Call(Sound.Chirp,.43f,3,t);
                    else if (reaction.Event==StallCatReaction.Kind.Nuzzle && Passed(.32f)) Call(Sound.Rub,.34f,3,t);
                    else if (stroke && t < rubUntil) Call(Sound.Rub, .59f, 2.8f, t);
                    else if (!stroke && (sold && !sale || startled && reaction.Event!=StallCatReaction.Kind.Steam)) Call(Sound.Chirp, .45f, 4, t);
                    else if (visitor && greet && !stroke && reaction.Event!=StallCatReaction.Kind.Play && t >= nextGreeting)
                    {
                        Call(Sound.Hi, .52f, 1.25f, t);
                        nextGreeting = t + 19;
                    }
                    else if (!attentive && !stroke && last.Act == p.Act && YawnAge(p) >= 0 && YawnAge(p) < .25f && YawnAge(last) < 0)
                        Call(Sound.Yawn, .39f, 1.8f, t);
                }
            }
            prior = reaction;
            previous = clock; last = p; ready = true; guest = visitor; pet = stroke; sale = sold;
            float age = t - voiceStart;
            if (voice == Sound.Chirp) return .38f * Pulse(age, .035f, .28f) + .57f * Pulse(age, .67f, 1f);
            if (voice == Sound.Hi)
            {
                float vowel = Ease((age-.19f)/.15f) * Ease((.60f-age)/.19f);
                return Ease((age-.055f)/.28f) * Ease((.90f-age)/.27f) * (.46f+.37f*vowel);
            }
            return 0;
        }

        static float Pulse(float t, float start, float end) => Ease((t-start)/.1f) * Ease((end-t)/.16f);

        void Call(Sound sound, float volume, float wait, float t)
        {
            voice = sound; voiceStart = t; nextCall = t + wait;
            Play?.Invoke(sound, volume);
        }
    }
}
