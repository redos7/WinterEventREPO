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

        internal static float Yawn(Pose p) => p.Act == Activity.Blanket
            ? Ease((p.Elapsed - 6.55f) / .47f) * Ease((8.02f - p.Elapsed) / .46f) : 0;
        internal static float Groom(Pose p) => Mathf.Repeat(Mathf.Max(0, p.Elapsed - 1.15f) / (1.38f+.34f*p.Rhythm), 1);

        internal float Step(Pose p, double clock, float t, bool visitor, bool attentive, bool stroke, bool sold, bool startled,
                            StallCatReaction reaction = default)
        {
            // Never catch up on missed sounds after a join, a clock correction or a hidden shop.
            SnowPaws=0;
            SnowLanding=Heart=YarnHit=false;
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
                if (!stroke && p.Walk > .3f && p.Stride > last.Stride)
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
                if (!attentive && !stroke && p.Act == Activity.Sniff && !p.Inside &&
                    last.Elapsed < 1.01f && p.Elapsed >= 1.01f)
                {
                    if (snow) SnowPaws |= 1;
                    Play?.Invoke(Sound.Snow2, .14f);
                }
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
                        && last.Elapsed < 6.55f && p.Elapsed >= 8.02f;
                    const float settleTime = .82f;
                    bool settled = p.Mode == StallCatRoam.Intent.Rest && last.Mode == p.Mode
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
                    else if (!attentive && !stroke && p.Act == Activity.Blanket && last.Act == p.Act
                        && p.Elapsed >= 6.55f && last.Elapsed < 6.55f && p.Elapsed - last.Elapsed < .25f)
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
