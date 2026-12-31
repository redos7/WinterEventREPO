using System.Collections.Generic;
using Intent = StarlightCabaret.StallCatRoam.Intent;
using Reaction = StarlightCabaret.StallCatReaction.Kind;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    // The room clock drives travel. Attention, ear flicks and contact sounds use the stall's
    // existing observations, so a late join never replays an old sale, stroke or bell tap.
    internal sealed class StallCat
    {
        readonly StallCatRoute route = new StallCatRoute();
        readonly StallCatRig rig;
        readonly StallCatPlayback playback = new StallCatPlayback();
        readonly StallCatRoam roam = new StallCatRoam();
        Vector3? companion, quarry, localGuest;
        Vector3 guestFacing,guestPace;
        double house;
        internal readonly StallCatCues Cues = new StallCatCues();
        internal StallCatEffects Effects;
        readonly RaycastHit[] sight = new RaycastHit[12];
        StallCatRoute.Pose pose;
        Vector3? guest, petter, focus;
        // Some deployed event rooms have no cat in their festive snapshot.
        // Never replace an existing room plan, even during the indoor part.
        static bool RoomCat => NativeCabaretClient.Active && NativeCabaretClient.Festive?["cat"] is JObject;
        float visitorScore, gazeScore, guestSpeed, reactionSide, nextNuzzle, nextEffect, patience;
        ulong? spark;
        bool greeted;
        int preferred, selected;
        float lastFrame, nearbySince, closest, interestedUntil, startledAt = -10, saleAt = -10, requestUntil;
        double localUntil, localDelay, renderTime;
        int actor, nearest, lastGuest, candidate = -1, followed = -1;
        float presentedAge, approach, actionAge, eventTime, nextRush, nextProp, propDistance, lastSeen = -10;
        Vector3 propPoint;
        Reaction propReaction, reaction;
        bool playing, feeding, familiar, canPlay, localPlay;
        Reaction Visit => playing ? Reaction.Play : feeding ? Reaction.Treat : Reaction.Stroke;
        internal StallCatReaction Response { get; private set; }
        bool paused, cooling, ready, tapping, watching;

        internal Transform Root => rig.Root;
        internal float Purr { get; private set; }
        internal StallCat(Transform parent, List<Object> owned) => rig = new StallCatRig(parent, owned);

        internal Vector3 HeadAt => rig.Head.position;
        internal void BeginGuests()
        {
            gazeScore = closest = 2.15f * 2.15f;
            visitorScore = 29;
            preferred = selected;
            selected = -1;
            roam.BeginWalkers();
            guest = petter = companion = localGuest = null;
        }
        internal void See(int id, Vector3 at, Vector3 velocity = default, Vector3 facing = default)
        {
            float d = (Root.position - at).sqrMagnitude;
            if (!RoomCat && d<36 && Mathf.Abs(at.y-Root.parent.position.y)<1.6f)
            {
                var spot=Root.parent.InverseTransformPoint(at);
                roam.Walker(spot,Root.parent.InverseTransformDirection(velocity));
                // Keep a companion through a pass. A spectator joining the
                // room must not steal a step just by being listed last.
                // With the yarn out it has eyes for one friend only.
                float score=roam.Friend==id ? 0 : d*(id==preferred ? .65f : 1);
                if (StallCatRoam.InYard(spot) && (score<visitorScore || score==visitorScore && id<selected))
                {
                    visitorScore=score;
                    selected=id;
                    localGuest=spot;
                    guestFacing=Root.parent.InverseTransformDirection(facing);
                    guestPace=Root.parent.InverseTransformDirection(velocity);
                    companion=at+Vector3.up*(.18f+.54f*(1-Mathf.Clamp01(velocity.magnitude/1.5f)));
                }
            }
            // Keep listening to the same person through a close pass.
            // A fast approach can still take priority over a quiet guest.
            float closing=Vector3.Dot(velocity,(Root.position-at).normalized);
            float rank=d*(watching && id==lastGuest ? .72f : 1)*(closing>2.45f ? .55f : 1);
            if (d < 2.15f*2.15f && (rank < gazeScore || rank==gazeScore && id<nearest))
            {
                gazeScore = rank;
                closest = d;
                nearest = id;
                guestSpeed=velocity.magnitude;
                approach = closing;
                guest = at + Vector3.up * .46f;
            }
            if (roam.Actor!=0 && id==roam.Actor)
            {
                // Follow footfalls, then raise the gaze towards a stationary visitor.
                float stopped=1-Mathf.Clamp01(velocity.magnitude/1.5f);
                companion=at+Vector3.up*(.18f+.54f*stopped);
            }
            if (paused && actor == id && d < 9f) petter = at + Vector3.up * .46f;
        }

        // Sample the props already visited by StallDressing. Only moving objects
        // attract the cat. A little hysteresis keeps two players from stealing focus
        // every frame as they pass one another. The cat never grabs a physics body.
        internal void BeginProps()
        {
            quarry=null;
            propDistance = 1.55f*1.55f;
            candidate = -1;
        }

        internal void Observe(int index, string kind, Vector3 at, Vector3 velocity, bool loose=true)
        {
            if (!RoomCat && loose && (kind=="snowball" || kind=="snow_lump") && NativeProps.InHand!=index)
                roam.Rolling(index,Root.parent.InverseTransformPoint(at),Root.parent.InverseTransformDirection(velocity));
            if (roam.Hunting && roam.Prop==index) quarry=at;
            float speed = velocity.sqrMagnitude;
            if (!ready || paused || speed < .009f || speed > 225) return;
            bool cup = kind == "stall_mug" || kind == "stall_cocoa" || kind == "drink_cocoa" || kind == "drink_latte" || kind == "drink_tea";
            if (!cup && kind != "gift" && kind != "snow_lump" && kind != "snowball") return;
            var delta = at-Root.position;
            float distance = delta.sqrMagnitude;
            if (distance > propDistance || (cup && distance>.64f) || Vector3.Dot(delta,Root.forward)<-.08f) return;
            candidate = index;
            propDistance = distance*(index==followed?.72f:1);
            propPoint = at+.058f*velocity;
            propReaction = cup ? Reaction.Scent : kind=="gift" ? Reaction.Gift : Reaction.Track;
        }

        void Attend(Reaction kind, Vector3 at, float t, float duration)
        {
            reaction = kind;
            reactionSide=Vector3.Dot(at-Root.position,Root.right)<0 ? -1 : 1;
            eventTime = t;
            interestedUntil = t + duration;
            focus = at;
        }

        // The shop reports the actual outlet of a fresh burst and the
        // moving tip of a lit sparkler. Only the selected tip may steer
        // this glance. The rest of its burn must not restart the reaction.
        internal void FestiveEffect(Reaction kind, Vector3 at, ulong id, float t)
        {
            if (!ready || paused || pose.Jumping || roam.Hunting || pose.Mode==Intent.Rub || pose.Mode==Intent.Follow) return;
            bool light=kind==Reaction.Spark;
            var delta=at-rig.Head.position;
            float range=light ? 2.1f : kind==Reaction.Pop ? 3.8f : 2.6f;
            if (delta.sqrMagnitude>range*range) return;
            if (light && spark==id)
            {
                if (reaction==Reaction.Spark && t<interestedUntil) focus=at;
                return;
            }
            if (t<nextEffect || t<interestedUntil && reaction!=Reaction.Visitor && reaction!=Reaction.Nuzzle) return;
            if (light)
            {
                if (Dozing(t) || Vector3.Dot(delta,Root.forward)<-.15f) return;
                spark=id;
            }
            Attend(kind,at,t,light ? 2.6f : 1.9f);
            nextEffect=t+(light ? 3.6f : 2.2f);
        }

        internal void Notice(Vector3 at, bool sudden = false, bool sale = false, bool snow = false, bool steam = false)
        {
            if (!ready || paused) return;
            float t = Time.time;
            if (sudden)
            {
                if (t-startledAt<1.35f) return;
                startledAt = t;
                saleAt = -10;
            }
            else if (t-startledAt<1.2f) return;
            if (sale) saleAt = t;
            var kind=steam ? Reaction.Steam : snow ? Reaction.Snow : sale || sudden ? Reaction.None : Reaction.Listen;
            if (kind==Reaction.Listen && Dozing(t))
            {
                if (t<interestedUntil) return;
                kind=Reaction.Stir;
            }
            Attend(kind,at,t,sale ? 2.1f : steam ? 1.85f : 1.54f);
        }

        bool Dozing(float t) => pose.Act==StallCatRoute.Activity.Blanket && pose.Remaining>1.98f
            && !paused && (t>=interestedUntil || reaction==Reaction.Stir) && candidate<0;

        Vector3? Attention(float t)
        {
            if (paused)
            {
                Response = new StallCatReaction(Visit,presentedAge,familiar);
                return petter ?? guest;
            }
            // Direct attention follows the chosen guest even when another player
            // wanders closer. Do not look up mid-pounce or during a cheek pass.
            if (roam.Outside && (roam.Hunting || pose.Mode==Intent.Follow || pose.Mode==Intent.Rub))
            {
                Response = reaction==Reaction.Snow && t<interestedUntil ?
                    new StallCatReaction(reaction,t-eventTime) : default;
                if (roam.Hunting) return quarry ?? (t<interestedUntil ? focus : null);
                if (pose.Mode==Intent.Rub) return null;
                return companion ?? guest;
            }
            // Let the route decide when to wake. Seeing a still observer
            // must not sit the cat up or start a greeting in its sleep.
            if (Dozing(t))
            {
                watching=false;
                Response=t<interestedUntil ? new StallCatReaction(Reaction.Stir,t-eventTime,side:reactionSide) : default;
                return null;
            }
            if (reaction==Reaction.Stir || reaction==Reaction.Nuzzle && (!guest.HasValue || nearest!=lastGuest || guestSpeed>.42f))
                interestedUntil=0;
            if (guest.HasValue)
            {
                if (!watching || nearest!=lastGuest)
                {
                    nearbySince=t;
                    greeted=false;
                    patience=Mathf.Repeat((float)(renderTime%73)*.347f+nearest*.618034f,1);
                }
                if ((!watching || nearest!=lastGuest) && t>interestedUntil && t-lastSeen>.85f)
                    Attend(Reaction.Visitor,guest.Value,t,1.85f);
                lastSeen = t;
                lastGuest = nearest;
                if (t>nextRush && approach>2.45f && closest<1.8f && t-startledAt>1.5f)
                {
                    Attend(Reaction.Rush,guest.Value,t,1.22f);
                    nextRush = t+3.2f;
                }
            }
            watching = guest.HasValue;
            bool following = reaction == Reaction.Scent || reaction == Reaction.Track || reaction == Reaction.Gift;
            if (candidate>=0 && (t>=interestedUntil || following || reaction==Reaction.Visitor))
            {
                if (t>=nextProp)
                {
                    followed = candidate;
                    Attend(propReaction,propPoint,t,1.72f);
                    nextProp = t+2.65f;
                }
                else if (following && candidate==followed) focus = propPoint;
            }
            // A single cheek offer to a visitor who stays nearby. A
            // bystander must not pull the cat away from a moving target.
            if (watching && !greeted && t>=nextNuzzle && t>=interestedUntil && t-nearbySince>1.9f+patience*1.6f &&
                closest<1.5f*1.5f && guestSpeed<.22f && pose.Rest>.7f && pose.Remaining>1.25f &&
                pose.Act==StallCatRoute.Activity.Greet && Vector3.Dot(guest.Value-Root.position,Root.forward)>0)
            {
                Attend(Reaction.Nuzzle,guest.Value,t,1.68f);
                greeted=true;
                nextNuzzle=t+10+8*patience;
            }
            bool active = t<interestedUntil;
            Response = active ? new StallCatReaction(reaction,t-eventTime,side:reactionSide) : default;
            if (active && reaction==Reaction.Nuzzle) return guest;
            if (active && reaction==Reaction.Flakes)
            {
                // Follow the rising fan, then one flake as it drifts down.
                float u=Mathf.Clamp01((t-eventTime)/1.7f);
                return focus.Value+Vector3.up*(2.1f*u-3.05f*u*u)+Root.right*(reactionSide*.17f*Mathf.Sin(u*5));
            }
            if (active && t-saleAt<1.6f && reaction==Reaction.None && focus.HasValue)
            {
                // Follow the little stars up, then down towards the counter.
                float u = Mathf.Clamp01((t-saleAt)/1.05f);
                return focus.Value+Vector3.up*(.48f*4*u*(1-u))+Root.right*(.18f-.31f*u);
            }
            if (active && reaction!=Reaction.Visitor && reaction!=Reaction.Rush) return focus;
            // Renew attention when boots approach. For a stationary guest,
            // glance back occasionally with a different hold each time.
            float age=t-nearbySince;
            float span=5.3f+3.2f*patience;
            float window=Mathf.Floor(age/span);
            float start=1.8f+(span-4)*Mathf.Repeat(window*.618034f+patience,1);
            float hold=.68f+1.53f*Mathf.Repeat(window*.414214f+.65f-patience,1);
            float since=age-window*span-start;
            bool watch = watching && (approach>.45f || age<2.2f+patience*1.8f || since>=0 && since<hold);
            return watch ? guest : null;
        }

        // The drifts are not level. Look at one of four points around the paws
        // each frame, so that he and his shadows lie along the snow.
        readonly float[] around = new float[4];
        Vector2 slope;
        Vector3 felt;
        int feel;
        void FeelSlope(Vector3 at, float top)
        {
            const float reach = .17f;
            bool fresh = (at-felt).sqrMagnitude > .3f*.3f;
            for (int i = fresh ? 0 : feel; i < (fresh ? 4 : feel+1); i++)
            {
                var side = new Vector3(i == 0 ? reach : i == 1 ? -reach : 0, 0, i == 2 ? reach : i == 3 ? -reach : 0);
                Grounds.SnowTop(at+side, out float there);
                around[i] = Mathf.Abs(there-top) < .5f*reach ? there-top : 0;
            }
            feel = (feel+1)&3;
            if (fresh || feel == 0) felt = at;
            var world = new Vector3(around[0]-around[1], 0, around[2]-around[3])/(2*reach);
            var local = Root.parent.InverseTransformDirection(world);
            slope = Vector2.ClampMagnitude(new Vector2(local.x, local.z), .22f);
        }

        static double Clock => NativeCabaretClient.Active ? NativeCabaretClient.FestiveTick / (double)NativeCabaretClient.TickHz : Time.timeAsDouble;

        internal void Receive(JObject snapshot, ulong tick)
        {
            if (ready && snapshot["house"]!=null)
                playback.Receive(snapshot,tick,NativeCabaretClient.TickHz);
        }

        double RouteTime(out double roomTime)
        {
            if (NativeCabaretClient.Festive?["cat"] is JObject snapshot)
            {
                double now=playback.Sample(snapshot,NativeCabaretClient.FestiveTick,
                    NativeProps.MotionTickNow(),NativeCabaretClient.TickHz,roam,route);
                var cat=playback.Current;
                roomTime=now/NativeCabaretClient.TickHz;
                ulong until = (ulong)cat["until"];
                house=((long?)cat["house"]??0)/(double)NativeCabaretClient.TickHz;
                actor = (int)cat["actor"];
                paused = now < until;
                canPlay = cat["playing"] != null;
                playing = paused && (bool?)cat["playing"] == true;
                feeding = paused && (bool?)cat["feeding"] == true;
                familiar = (bool?)cat["familiar"] == true;
                if (paused) actionAge = Mathf.Max(0,(playing ? StallCatReaction.Duration : 2.4f)
                    - (float)(until-now)/NativeCabaretClient.TickHz);
                if (paused) requestUntil = 0;
                cooling = paused || (until != 0 && now - until < NativeCabaretClient.TickHz);
                return (System.Math.Max(now,until) - (double)(ulong)cat["delay"]) / NativeCabaretClient.TickHz;
            }
            // Older rooms have no pet action. Keep the response local, with no unknown messages.
            playback.Reset();
            house=0;
            double clock = roomTime = Clock;
            paused = clock < localUntil;
            canPlay = true;
            playing = paused && localPlay;
            feeding = false;
            if (paused) actionAge = (playing ? StallCatReaction.Duration : 2.4f) - (float)(localUntil-clock);
            cooling = paused || (localUntil > 0 && clock - localUntil < 1);
            return System.Math.Max(clock, localUntil) - localDelay;
        }

        // Returns a single tap as the paw reaches the bell, only if the bell is still there.
        internal bool Step(float t, float dt, bool visible, bool bellHome)
        {
            if (!visible)
            {
                if (ready) Effects?.Hide();
                Cues.Hide();
                playback.Reset();
                roam.Reset();
                ready = watching = false;
                spark=null;
                nextEffect=nextNuzzle=0;
                interestedUntil = 0;
                reaction = Reaction.None;
                candidate = -1;
                Purr = 0;
                return false;
            }
            double clock = RouteTime(out double roomTime);
            // Smooth small changes in the transit estimate. Freeze the route on
            // the accepted tick while the interaction and idle animation advance.
            double error = clock-renderTime;
            if (!ready || paused || !NativeCabaretClient.Active || System.Math.Abs(error) > .1)
                renderTime = clock;
            else
            {
                double tick = 1.0/NativeCabaretClient.TickHz;
                float elapsed = Mathf.Clamp(t-lastFrame,0,dt);
                double advance = elapsed + (error-elapsed)*(1-Mathf.Exp(-11*elapsed));
                renderTime += System.Math.Max(0,System.Math.Min(advance,error+tick));
            }
            // Interpolate action age independently while travel is frozen.
            if (paused)
            {
                float step = Mathf.Clamp(t-lastFrame,0,dt);
                if (!ready || Response.Event!=Visit
                    || Mathf.Abs(presentedAge-actionAge)>.08f) presentedAge = actionAge;
                else presentedAge = Mathf.Clamp(presentedAge+step,actionAge,actionAge+1f/NativeCabaretClient.TickHz);
            }
            lastFrame = t;
            if (!RoomCat)
                pose=roam.Local(route,renderTime,dt,localGuest,guestFacing,guestPace,NativeCabaretClient.Active,paused,selected);
            else if (playback.Current?["roam"] is JObject plan)
                pose=roam.Sample(plan,renderTime,dt,pose,ready,route,house,playback.Current["stay"] as JObject);
            else
            {
                if (roam.Outside) roam.Reset(true);
                pose=playback.Current?["stay"] is JObject stay ? roam.Indoor(route.Sample(stay,renderTime),dt)
                    : roam.Indoor(route,renderTime-house,dt,house!=0);
            }
            if (RoomCat) pose.Mood=StallCatRoute.Temper.From(playback.Current?["temper"]);
            // Derive the rhythm from the beginning of this stop. It stays
            // fixed through pauses, late joins and different frame rates.
            pose.Rhythm=Mathf.Repeat((float)(System.Math.Round(renderTime-pose.Elapsed,1)%503)*.618034f,1);
            rig.LegDistance=guest.HasValue ? Vector3.ProjectOnPlane(guest.Value-Root.position,Vector3.up).magnitude : float.PositiveInfinity;
            var target = Attention(t);
            float surprise = paused ? 0 : Mathf.Clamp01(1 - (t - startledAt) / .52f);
            float hello = paused ? 0 : Mathf.Clamp01(1 - (t - saleAt) / 1.6f);
            bool stroke = paused && !playing;
            float call = Cues.Step(pose,renderTime,t,guest.HasValue && !Dozing(t),target.HasValue || playing,
                stroke,hello>0,surprise>.85f,Response);
            // Idle blinks, breathing and tail motion must stay in step on
            // machines launched at different times, including during a pet.
            float animationTime=t;
            if (RoomCat)
                animationTime=(float)(roomTime+(paused ? presentedAge-actionAge : renderTime-clock));
            // The route is measured from the shop slab. Follow the snow at
            // ground level without feeding the adjustment back into the route.
            var draw = pose;
            bool drift = false;
            if (draw.At.y < .25f)
            {
                var at = Root.parent.TransformPoint(draw.At);
                Grounds.SnowTop(at, out float top);
                // Boards inside the hut lie well above the snow outside.
                if (top > at.y-.04f && top-at.y < .25f)
                {
                    draw.At.y = Root.parent.InverseTransformPoint(new Vector3(at.x, top, at.z)).y;
                    drift = !pose.Inside && !pose.Jumping;
                    if (drift) FeelSlope(at, top);
                }
            }
            rig.Lie = Vector3.Slerp(rig.Lie, drift ? new Vector3(-slope.x,1,-slope.y).normalized : Vector3.up, ready ? 1-Mathf.Exp(-9*dt) : 1);
            rig.Animate(draw,animationTime,dt,target,stroke ? 1 : 0,surprise,bellHome,hello,call,Response);
            Effects?.Emit(rig,Cues);
            bool uneasy=Response.Event==Reaction.Rush || Response.Event==Reaction.Snow ||
                Response.Event==Reaction.Pop || Response.Event==Reaction.Steam;
            Purr = Response.Event==Reaction.Nuzzle ? .63f : !paused && pose.Mode==Intent.Rub ? .67f :
                !paused && roam.Hunting ? 0 : stroke ? (familiar ? .85f : .72f) :
                guest.HasValue && surprise==0 && !pose.Jumping && !playing && !uneasy ? .34f : 0;
            bool touch = pose.Act == StallCatRoute.Activity.Bell && pose.Elapsed >= pose.BellBeat && pose.Elapsed < pose.BellBeat+.29f;
            bool tap = ready && touch && !tapping && bellHome && !paused;
            tapping = touch;
            ready = true;
            return tap;
        }

        bool AimedAt(Transform eye, Vector3 target, float radius, Rigidbody player)
        {
            var to = target - eye.position;
            float depth = Vector3.Dot(eye.forward, to);
            if (depth < .08f || depth > 2.15f || (to - depth*eye.forward).sqrMagnitude > radius*radius) return false;
            int count = Physics.RaycastNonAlloc(eye.position, to, sight, to.magnitude - .04f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = sight[i];
                if (hit.rigidbody == player || hit.transform.IsChildOf(player.transform)) continue;
                // The invisible anti-climb volume extends above the blanket to the roof.
                if (hit.collider.name == "Grounds MarketStall crate guard collision") continue;
                return false;
            }
            return true;
        }

        internal bool Use(PlayerController pc, bool pressed, KeyCode key, out string hint, KeyCode playKey = KeyCode.None, bool playPressed = false)
        {
            hint = "";
            if (!ready || pose.Jumping || pose.Inside || !Root.gameObject.activeInHierarchy ||
                pose.Act == StallCatRoute.Activity.Hop && pose.Remaining > 0 ||
                (pc.rb.position - (rig.Ground + Vector3.up*.22f)).sqrMagnitude > 1.65f*1.65f) return false;
            if (StageRoles.Flying || NativeProps.InHand >= 0 || (PhysGrabber.instance && PhysGrabber.instance.grabbed)) return false;
            var camera = Camera.main;
            if (!camera || !(AimedAt(camera.transform, rig.Head.position, .17f, pc.rb) ||
                             AimedAt(camera.transform, rig.Ground+Vector3.up*Mathf.Lerp(.19f,.09f,rig.Tipped), .16f, pc.rb))) return false;
            bool waiting = cooling || Time.unscaledTime < requestUntil;
            bool room = roam.Outside ? roam.Playable(pose) :
                pose.Elapsed>=1 && pose.Remaining>=1 && (!pose.OnCounter || pose.AtCounterCentre);
            bool space = canPlay && playKey!=KeyCode.None && playKey!=key && room;
            bool offer = RoomCat && FestiveShop.HasTreat;
            hint = cooling ? (feeding ? L.T("Кот ест…") : playing ? L.T("Кот играет…") : L.T("Мур-р-р…")) : key + L.T("   Погладить кота")
                + (space ? "    •    " + playKey + L.T("   Клубок") : "")
                + (offer ? "    •    " + (FestiveShop.Older ? L.T("5  Угостить кота") : BagBar.DigitOf(Classic.Treat) + "  " + Goods.Name(Classic.Treat)) : "");
            if (space) Pad.OfferSecond();
            bool play = space && playPressed && !pressed;
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            bool feed = offer && FestiveShop.Older && !Karaoke.Judging && !WorldKeys.Typing && !pressed && !play && (FestiveShop.BagPress(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Keypad5)
                || keyboard != null && (keyboard.digit5Key.wasPressedThisFrame || keyboard.numpad5Key.wasPressedThisFrame));
            if ((pressed || play || feed) && !waiting)
            {
                if (NativeCabaretClient.Festive?["cat"] is JObject)
                {
                    if (feed) NativeCabaretClient.FestiveAction("festive_use", FestiveShop.CatTreat, "use");
                    else NativeCabaretClient.FestiveAction("festive_use", 0, play ? "cat_play" : "pet");
                    requestUntil = Time.unscaledTime + .45f;
                }
                else
                {
                    actor = NativeCabaretClient.Active ? CabaretNetwork.Actor : 0;
                    localPlay = play;
                    roam.Stay(renderTime,play);
                    familiar = localUntil>0 && Clock-localUntil<120;
                    double duration = play ? StallCatReaction.Duration : 2.4;
                    localUntil = Clock + duration;
                    localDelay += duration;
                }
            }
            return true;
        }
    }
}
