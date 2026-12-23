using Intent = StarlightCabaret.StallCatRoam.Intent;
using Reaction = StarlightCabaret.StallCatReaction.Kind;
using Pose = StarlightCabaret.StallCatRoute.Pose;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static StarlightCabaret.StallCatRoute;

namespace StarlightCabaret
{
    // Authoring/shopcat/build.py exports a translation-only rest pose in parent-first order.
    // One skin, one material. The paws are placed in the cat's frame so the body can lean over them.
    internal sealed class StallCatRig
    {
        internal readonly Transform Root, Head;
        internal Vector3 PawAt(int i) => paws[i].position;
        internal Vector3 PawForward(int i) => paws[i].forward;
        internal Vector3 YarnAt => yarn.position;
        internal float YarnSize => yarn.localScale.x;
        readonly Transform rump, loin, chest, charm, scarf, hem, fringe, jaw, mouth, tongue, yarn, biscuit;
        readonly SkinnedMeshRenderer draw;
        readonly Quaternion[] tailBind;
        readonly Vector3[] shoulder, knee, heel, foot;
        readonly float lowerSpine, upperSpine, neckLength;
        readonly StallCatEyes eyes;
        StallCatGesture gesture;
        readonly Transform[] ears, whiskers, tail, thighs, shins, hocks, paws;
        float look, lift, alert, affection, jolt, bellResponse, strokingTime, saleWave, reachBell, sitLag;
        float poise, sniffTime, scoopWeight, scoopSide=-1, scoopAt, sniffBeat=.5f, curiosity, lean, lastAge, dryTime=-1, noseTime;
        float strokeSide=1;
        float jawOpen, earFocus, lookSpeed, liftSpeed, lead, trail, pendant, pendantSpeed;
        Vector2 clothSwing, hemSwing, tipSwing;
        float whiskerSweep;
        readonly float[] tailPitch = new float[12], tailYaw = new float[12], tailRoll = new float[12];
        bool posed, petting;
        Vector3? snowball;
        bool leftSnow;
        Intent previousMode;
        float standAt, standFrom;
        float sitWeight, sniffWeight, rubWeight, huntWeight, lastYaw, yawBlend;
        float napWeight, napSpeed, stretchWeight, pivotTime, pivotDuration;
        bool houseTurn;
        struct Step
        {
            internal Vector3 Offset;
            internal float Twist, Toe;
        }
        readonly Step[] steps = new Step[4];
        float legProximity, extension, foreLoad, hindLoad, chestRise, hipRise;
        float neckRise, noseRise;
        float curlBack, shoulderLead, hipLead, sideways, backStep, tailTurn, tailWrap, wrapSpeed, foreSag, hindSag;
        internal float LegDistance = float.PositiveInfinity;
        readonly bool[] grounded = new bool[4];
        readonly Vector3[] contactPoint = new Vector3[4];
        readonly Vector3[] recovery = new Vector3[4];
        readonly float[] recoveryTime = new float[4];
        readonly float[] settled = new float[4], foldAngle = new float[4], begin = new float[4];
        readonly Step[] shown = new Step[4], leave = new Step[4];
        readonly Vector3[] print = new Vector3[4];
        float detour = float.PositiveInfinity, kneading;
        bool homing, astray;
        Quaternion headOrientation;
        Vector3 neck, neckVelocity;
        StallCatGait lastGait;
        internal const float Scale = .84f;
        const float Tau = 2 * Mathf.PI;

        internal StallCatRig(Transform parent, List<Object> owned)
        {
            var src = new StaticGltf("Grounds.StallCat.glb");
            var doc = src.Document;
            Root = new GameObject("Stall cat").transform;
            Root.SetParent(parent, false);
            Root.localScale = Vector3.one * Scale;
            var skin = (Newtonsoft.Json.Linq.JArray)doc["skins"][0]["joints"];
            var bones = new Transform[skin.Count];
            var bind = new Matrix4x4[bones.Length];
            var parents = new Transform[bones.Length];
            var names = new Dictionary<string, Transform>();
            for (int i = 0; i < bones.Length; i++)
            {
                var n = doc["nodes"][(int)skin[i]];
                var t = bones[i] = new GameObject((string)n["name"]).transform;
                names.Add(t.name, t);
                t.SetParent(parents[i] ? parents[i] : Root, false);
                var p = n["translation"];
                t.localPosition = new Vector3((float)p[0], (float)p[1], -(float)p[2]);
                bind[i] = t.worldToLocalMatrix * Root.localToWorldMatrix;
                if (n["children"] != null) foreach (int child in n["children"]) parents[child] = t;
            }
            Transform[] Group(string name, int count)
            {
                var parts = new Transform[count];
                for (int i = 0; i < count; i++) parts[i] = names[name + i];
                return parts;
            }
            rump = names["Rump"]; loin = names["Loin"]; chest = names["Chest"]; Head = names["Head"]; charm = names["Charm"];
            lowerSpine=loin.localPosition.magnitude;
            upperSpine=(chest.localPosition-loin.localPosition).magnitude;
            neckLength=Head.localPosition.magnitude;
            scarf = names["Scarf"]; hem = names["ScarfHem"]; fringe = names["Fringe"];
            jaw = names["Jaw"]; mouth = names["Mouth"]; tongue = names["Tongue"];
            yarn = names["Yarn"];
            biscuit = CatTreatArt.Model(Head,owned).transform;
            biscuit.gameObject.SetActive(false);
            ears = Group("Ear", 2); whiskers = Group("Whiskers", 2); tail = Group("Tail", 12);
            tailBind = new Quaternion[tail.Length];
            for (int i = 0; i < tail.Length; i++)
                tailBind[i] = Quaternion.FromToRotation(tail[Mathf.Min(i+1, tail.Length-1)].localPosition, Vector3.back);
            thighs = Group("Thigh", 4); shins = Group("Shin", 4); paws = Group("Paw", 4);

            hocks = new[] { names["Hock2"], names["Hock3"] };
            Vector3[] BindPoints(Transform[] chain) =>
                System.Array.ConvertAll(chain, b => Root.InverseTransformPoint(b.position));
            shoulder = BindPoints(thighs); knee = BindPoints(shins); heel = BindPoints(hocks); foot = BindPoints(paws);
            var mesh = new Mesh(); owned.Add(mesh);
            src.FillMesh(mesh, 0, false);
            mesh.bindposes = bind;
            var primitive = doc["meshes"][0]["primitives"][0];
            mesh.boneWeights = src.SkinWeights(primitive["attributes"]);
            src.AddBlink(mesh, primitive);
            var coat = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "Tabby coat", filterMode = FilterMode.Trilinear };
            owned.Add(coat);
            if (!WorkerTexture.Load(coat, src, doc["images"][0], "cat", true))
            {
                if (!HallPictures.Load(coat, src.ImageBytes(doc["images"][0]), false))
                    throw new System.IO.InvalidDataException("Invalid stall cat coat");
                coat.Compress(true); coat.Apply(true, true);
            }
            var mat = new Material(WardrobeModels.LitShader()) { name = "Winter tabby" }; owned.Add(mat);
            foreach (var key in new[] { "_MainTex", "_BaseMap", "_EmissionMap" })
                if (mat.HasProperty(key)) mat.SetTexture(key, coat);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.SetColor("_EmissionColor", new Color(1.24f, 1.04f, .90f) * NightLevels.Glow);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            foreach (var key in new[] { "_Smoothness", "_Glossiness" })
                if (mat.HasProperty(key)) mat.SetFloat(key, .19f);
            draw = Root.gameObject.AddComponent<SkinnedMeshRenderer>();
            eyes = new StallCatEyes(Group("Iris",2),Group("Eye",2),draw);
            draw.sharedMesh = mesh; draw.sharedMaterial = mat;
            draw.bones = bones; draw.rootBone = Root; draw.quality = SkinQuality.Bone4;
            draw.localBounds = new Bounds(new Vector3(0, .31f, -.10f), new Vector3(1.34f, 1.08f, 1.34f));
            draw.shadowCastingMode = ShadowCastingMode.On;
            mesh.UploadMeshData(true);
        }

        static float Accent(float at, float start, float peak, float end) =>
            Ease((at-start)/(peak-start))*Ease((end-at)/(end-peak));

        // Sample a short fixation directly from room time. A glance has
        // a quick acquisition, a still hold and a slower release. Some
        // intervals are quiet. A late join sees the same point of interest.
        static Vector2 Glance(float t)
        {
            float window=Mathf.Floor(t/3.9f);
            float direction=Mathf.Repeat(.27f+window*.618034f,1);
            float hold=Mathf.Repeat(.68f+window*.414214f,1);
            float start=.26f+1.26f*Mathf.Repeat(window*.732051f,1);
            float age=t-window*3.9f-start;
            float weight=Ease(age/.19f)*Ease((.93f+1.32f*hold-age)/.52f);
            return new Vector2(52*direction-26,9-17*hold)*weight;
        }

        static float Shake(float age) => Accent(age,0,.17f,.59f)*Mathf.Sin(age*28);

        // Let a raised paw or recoil finish settling when a stroke or a
        // change of attention interrupts it. Keep the outgoing clock for
        // the flick and shake so neither jumps to the new event's phase.
        struct ReactionMotion
        {
            internal float Age;
            float remaining;
            internal float Weight => Ease(remaining);
            internal void Step(StallCatReaction response, Reaction kind, float dt, bool reset)
            {
                if (response.Event==kind) { Age=response.Age; remaining=1; }
                else if (remaining>0)
                {
                    Age+=dt;
                    remaining=reset ? 0 : Mathf.Max(0,remaining-dt/.17f);
                }
            }
            internal float Pulse(float start,float peak,float end) =>
                remaining>0 ? Weight*Accent(Age,start,peak,end) : 0;
        }
        ReactionMotion visitor, rush, snow, cup, track;

        // A habit keeps its own clock, side and beat while it fades. The
        // next plan restarts the pose clock and may pick the other paw.
        struct Habit
        {
            internal float Weight, Time, Left, Side, Beat;
            internal void Step(bool on,Pose p,float goal,float dt,bool snap,float rate=13)
            {
                if (on && (Weight<.02f || p.Side==Side)) { Time=p.Elapsed; Left=p.Remaining; Side=p.Side; Beat=p.Beat; }
                else { Time+=dt; Left-=dt; goal=0; }
                Weight=snap ? goal : Settle(Weight,goal,rate,dt);
            }
        }
        Habit washing, loaf, limber, dig, scratch, shakeOff, flicking, swat, stalking;
        Temper mood;

        // An exponential ease never arrives. Close the last few percent at
        // a steady rate, so a pose can end without a cut-off.
        static float Settle(float value, float goal, float rate, float dt) =>
            Mathf.MoveTowards(Mathf.Lerp(value,goal,1-Mathf.Exp(-rate*dt)),goal,.25f*dt);

        // Animate the response relative to the stroke, independent of when the guest arrived.
        // The route clock can stop in any phase of a stride.
        internal void Animate(Pose p, float t, float dt, Vector3? interest, float pet, float surprise,
                              bool bell, float hello = 0, float call = 0, StallCatReaction response = default)
        {
            // An outdoor approach can arrive at the counter from any angle.
            // Finish that pivot before taking the first step of the indoor routine.
            if (posed && previousMode!=Intent.None && p.Mode==Intent.None && p.Gait==null && !p.Jumping)
            {
                houseTurn=true;
                yawBlend=Mathf.DeltaAngle(p.Yaw,lastYaw);
                pivotTime=0;
                pivotDuration=.19f+Mathf.Abs(yawBlend)/316;
            }
            if (houseTurn)
            {
                pivotTime+=dt;
                float u=Mathf.Clamp01(pivotTime/pivotDuration);
                p.Yaw+=yawBlend*(1-Ease(u));
                p.Steps=new StallCatFootwork(Ease(u),0,-yawBlend);
                p.Turn=-Mathf.Clamp(yawBlend/100,-1,1)*Mathf.Sin(Mathf.PI*u);
                p.Rest*=Ease(u);
                if (u>=1 || p.Jumping || p.Gait!=null) houseTurn=false;
            }
            // A respawn or scene change cannot inherit a previous paw pin.
            bool moved=(p.At-Root.localPosition).sqrMagnitude>.36f;
            bool reset=lastGait!=p.Gait || moved;
            if (reset)
            {
                System.Array.Clear(grounded,0,grounded.Length);
                System.Array.Clear(recoveryTime,0,recoveryTime.Length);
                // Stepping off the apron swaps the source of the paws, not
                // the cat. Only a new place drops what the body was doing.
                if (p.Gait!=null && moved)
                {
                    sitWeight=standFrom=sitLag=0;
                    foreLoad=hindLoad=chestRise=hipRise=neckRise=noseRise=0;
                    shoulderLead=hipLead=curlBack=0;
                    tailTurn=lead=trail=0;
                }
                lastGait=p.Gait;
            }
            // A nearby visitor can interrupt a sit before the normal exit.
            // Start getting up on the plan tick, including its stationary pivot.
            if (previousMode==Intent.Rest && (p.Mode!=Intent.Rest || p.PathAge<lastAge) && p.Gait!=null)
            {
                standAt=t-p.PathAge;
                standFrom=sitWeight;
            }
            // Keep a little of the tail's world heading as the body pivots.
            float yawDelta=posed && !reset ? Mathf.DeltaAngle(lastYaw,p.Yaw) : 0;
            tailTurn=Mathf.Clamp(tailTurn-yawDelta,-52,52)*Mathf.Exp(-6*dt);
            lastYaw=p.Yaw;
            previousMode=p.Mode;
            lastAge=p.PathAge;
            Root.localPosition = p.At;
            Root.localRotation = Quaternion.Euler(p.Pitch, p.Yaw, 0);
            bool playing = response.Event == Reaction.Play;
            float age = response.Age;
            float play = playing ? Ease(age/.32f)*Ease((StallCatReaction.Duration-age)/.36f) : 0;
            Vector3 ball = Vector3.zero;
            Quaternion roll = Quaternion.identity;
            float size = 0;
            if (playing)
            {
                ball = response.Ball(out roll,out size);
            }
            else
            {
                yarn.localPosition = Vector3.zero;
                yarn.localScale = Vector3.one*.001f;
            }

            float load = playing ? Accent(age,.28f,.71f,1.02f)+Accent(age,1.39f,1.71f,1.99f)
                +Accent(age,2.24f,2.79f,3.12f) : 0;
            float pin = response.Pulse(Reaction.Play,2.79f,3.08f,3.92f);
            float wiggle = response.Pulse(Reaction.Play,2.13f,2.57f,2.93f)*Mathf.Sin(age*24);
            float sideOfBall = response.Familiar ? -1 : 1;
            float first = response.Pulse(Reaction.Play,.67f,.98f,1.37f);
            float second = response.Pulse(Reaction.Play,1.59f,1.92f,2.24f);
            float reach = first+second+pin;
            visitor.Step(response,Reaction.Visitor,dt,moved);
            rush.Step(response,Reaction.Rush,dt,moved);
            snow.Step(response,Reaction.Snow,dt,moved);
            cup.Step(response,Reaction.Scent,dt,moved);
            track.Step(response,Reaction.Track,dt,moved);
            float peer = visitor.Pulse(.1f,.46f,1.26f);
            float blinkBack = visitor.Pulse(.91f,1.23f,1.8f);
            float shy = rush.Pulse(0,.19f,1.02f);
            // A new plan can end a rest within one frame. Let a reaction
            // that builds on that rest ease out with it.
            poise = posed && !moved ? Mathf.Lerp(poise,p.Rest,1-Mathf.Exp(-14*dt)) : p.Rest;
            float scent = cup.Pulse(.13f,.57f,1.67f)*poise;
            float cold = snow.Pulse(.32f,.67f,1.32f);
            float recoil = cup.Pulse(.88f,1.09f,1.66f)*poise;
            float shakePaw = snow.Pulse(.66f,1.04f,1.51f)*poise;
            float startBack = shy*poise;
            float stalk = track.Pulse(.07f,.45f,1.46f)*poise;
            float blend = 1-Mathf.Exp(-8*dt);
            alert = Mathf.Lerp(alert, interest.HasValue || playing ? 1 : 0, blend);
            jolt = Mathf.Lerp(jolt, surprise, 1-Mathf.Exp(-19*dt));
            if (pet>0 && !petting)
            {
                // Offer the nearer cheek. Keep that choice if the visitor
                // crosses the nose while the kitten leans into their hand.
                strokingTime=0;
                strokeSide=interest.HasValue && Vector3.Dot(interest.Value-Root.position,Root.right)<0 ? -1 : 1;
            }
            petting = pet > 0;
            if (response.Event == Reaction.Stroke || response.Event == Reaction.Treat) strokingTime = age;
            else if (petting || affection>.001f) strokingTime += dt;
            affection = Mathf.Lerp(affection, pet, blend);
            // Ease out of interrupted poses independently. Keep the spine and
            // muzzle following through after the next foot has taken the load.
            float contact=p.Mode==Intent.Rub ? Ease(p.Progress/.32f)*Ease((1-p.Progress)/.43f) : 0;
            rubWeight=Mathf.Lerp(rubWeight,contact*p.Side*(1-affection),1-Mathf.Exp(-13*dt));
            // The route clock freezes under a stroke. Finish an airborne
            // spring on the stroke clock and never repeat it on release.
            // Attention has already switched to the visitor by this frame.
            bool pounce=p.Mode==Intent.Pounce;
            if (!pounce || moved) { leftSnow=false; snowball=null; }
            if (pounce && !petting) snowball=interest;
            if (pounce && petting && p.Elapsed>=.16f) leftSnow=true;
            float springTime=leftSnow ? (petting ? p.Elapsed+strokingTime : 1) : p.Elapsed;
            float springWeight=pounce ? 1-affection : 0;
            float pursuit=p.Mode==Intent.Chase ? 1 : p.Mode==Intent.Pounce ? Ease((1.12f-p.Elapsed)/.6f) : 0;
            huntWeight=Mathf.Lerp(huntWeight,pursuit*(1-affection),1-Mathf.Exp(-10*dt));
            float cheek=Mathf.Abs(rubWeight);
            float besideLeg=p.Gait!=null ? Ease((.83f-LegDistance)/.26f) : 0;
            legProximity=Mathf.Lerp(legProximity,besideLeg,1-Mathf.Exp(-12*dt));
            // Without a ball to land on, dive nose first into the snow.
            float bound=springWeight*Accent(springTime,.16f,.394f,.561f)*(p.Act==Activity.Stalk ? 1.7f : 1);
            float coil=springWeight*Accent(springTime,0,.15f,.36f);
            float impact=springWeight*Accent(springTime,.49f,.605f,.84f);
            float catchSnow=springWeight*Accent(p.Elapsed,.285f,.56f,1.22f);
            float reachSnow=0, raiseSnow=0;
            if (pounce && snowball.HasValue)
            {
                // Measure from the near surface of the grounded sphere. The
                // shoulders reach out over the haunches, leaving the rear
                // paws where the gait planted them.
                float gap=Vector3.Dot(snowball.Value-Root.position,Root.forward);
                float spring=Ease((p.Elapsed-.18f)/.32f)*Ease((1.17f-p.Elapsed)/.34f);
                float radius=Mathf.Clamp(snowball.Value.y-Root.position.y,.08f,.29f);
                // Land on the near hemisphere, a little below the equator.
                // Include the pad's forward reach and its offset from centre.
                float height=Mathf.Min(.157f,.72f*radius);
                float pad=radius+.0465f;
                float depth=Mathf.Sqrt(pad*pad-(radius-height)*(radius-height)-.033f*.033f);
                reachSnow=Mathf.Clamp(gap-depth-(.104f+.13f)*Scale,0,.108f)*spring*(1-affection);
                raiseSnow=(height-.044f*Scale)*catchSnow;
            }
            float calm = (1-alert)*(1-affection)*(1-play);
            float walk = p.Walk*(1-affection);
            // A pivot needs quick steps, but the cat does not stretch forward
            // into the ball or a visitor until it actually starts travelling.
            float run=p.Run*(1-affection);
            Vector3 motion=p.Gait!=null ? p.Gait.Travel : Vector3.forward*p.Walk;
            float travel=walk*Mathf.Clamp01(motion.magnitude/.30f);
            float backing=Ease(-motion.z/.47f)*travel;
            backStep=Mathf.Lerp(backStep,backing,1-Mathf.Exp(-13*dt));
            sideways=Mathf.Lerp(sideways,Mathf.Clamp(motion.x/.82f,-1,1)*travel,1-Mathf.Exp(-12*dt));
            // Let the shoulders carry through a stop. The forelegs absorb
            // the brake before the neck returns to its resting height.
            float drive=travel+.3f*run-.46f*backStep;
            extension=posed ? Mathf.Lerp(extension,drive,1-Mathf.Exp(-12*dt)) : drive;
            float thrust=Mathf.Clamp(2*(drive-extension),-1,1);
            float cycle = p.Stride*Tau;
            float phase = t*2.39f+.42f*Mathf.Sin(t*.73f)+.24f*Mathf.Sin(t*1.31f);
            float breath = .89f*Mathf.Sin(phase)+.11f*Mathf.Sin(2*phase-.7f);
            float turn = p.Turn*(1-affection);
            lead = Mathf.Lerp(lead, turn, 1-Mathf.Exp(-18*dt));
            trail = Mathf.Lerp(trail, lead, 1-Mathf.Exp(-7*dt));

            // Fold the haunches first, then lower the cheek onto the paws.
            // On a shortened nap the route clock skips ahead to the stretch.
            // Keep uncoiling on animation time even on that frame.
            bool snap=!posed || moved;
            mood=snap ? p.Mood : Temper.Lerp(mood,p.Mood,1-Mathf.Exp(-1.6f*dt));
            // A guest's gaze turns the head without ending what the body is
            // doing. A hand or the yarn does.
            float own=p.Rest*(1-affection)*(1-play);
            loaf.Step(p.Act==Activity.Loaf,p,own,dt,snap,5.5f);
            limber.Step(p.Act==Activity.Stretch,p,own,dt,snap);
            dig.Step(p.Act==Activity.Dig,p,own*(1-.8f*alert),dt,snap);
            scratch.Step(p.Act==Activity.Scratch,p,own,dt,snap,9);
            shakeOff.Step(p.Act==Activity.Shake,p,1-affection,dt,snap);
            flicking.Step(p.Act==Activity.Flick,p,own,dt,snap);
            swat.Step(p.Act==Activity.Swat,p,own*(1-.8f*alert),dt,snap);
            stalking.Step(p.Act==Activity.Stalk && p.Elapsed<.12f,p,Ease(p.PathAge/.4f)*(1-affection),dt,snap);
            float blanket = p.Act == Activity.Blanket ? p.Rest*calm : 0;
            float napGoal=blanket*Ease((p.Elapsed-.87f)/1.03f)*Ease((p.Remaining-2.86f)/1.14f);
            if (!posed || moved) { napWeight=napGoal; napSpeed=0; }
            else napWeight=Mathf.SmoothDamp(napWeight,napGoal,ref napSpeed,play>0?.085f:.195f,5,dt);
            float sleep=Ease(napWeight/.88f);
            float tuckHead=Ease((napWeight-.24f)/.76f);
            float yawn = StallCatCues.Yawn(p)*calm;
            // Wake with a stretch, or bow down on open ground. The far paw
            // slides out a moment after the near one.
            float bowTime=p.Act==Activity.Blanket ? 2.35f-p.Remaining : limber.Time-.22f;
            float stretchGoal=blanket*(1-sleep)*Ease((2.35f-p.Remaining)/.83f);
            stretchWeight=Settle(stretchWeight,stretchGoal,15,dt);
            float bowing=limber.Weight*Ease(bowTime/.62f)*Ease((1.86f-bowTime)/.5f);
            float stretch=Mathf.Max(stretchWeight,bowing);
            // Half the time it arches its back on the way up.
            float hunch=limber.Beat>.5f ? limber.Weight*Accent(limber.Time,1.62f,2.12f,2.7f) : 0;
            washing.Step(p.Act==Activity.Wash,p,p.Rest*Ease((p.Remaining-1.49f)/.43f)*calm,dt,snap,16);
            float wash=washing.Weight, washSide=-washing.Side;
            // A quick shake travels from the nose to the ears and then the shoulders.
            // Shake off the wash once, from the beginning even when the
            // room cuts the wash short.
            bool rinse=p.Act==Activity.Wash && p.Remaining<1.66f;
            dryTime=!rinse && (dryTime<0 || dryTime>2) ? -1 : snap ? 1.66f-p.Remaining : Mathf.Max(0,dryTime)+dt;
            float dry=dryTime;
            float shakeHead = Shake(dry)*calm, shakeEars = Shake(dry-.047f)*calm;
            float shakeChest = Shake(dry-.101f)*calm;
            float Coat(float age) => shakeOff.Weight*Ease((age-.1f)/.2f)*Ease((1.16f-age)/.42f);
            float Wring(float lag) => Coat(shakeOff.Time-lag)*Mathf.Sin((shakeOff.Time-lag)*35);
            shakeHead+=1.25f*Wring(0);
            shakeEars+=1.5f*Wring(.045f);
            shakeChest+=1.9f*Wring(.09f);
            float shakeHips=Wring(.2f), shakeTail=Wring(.29f);
            float wring=Coat(shakeOff.Time);
            if (snow.Weight>0)
            {
                shakeHead += Shake(snow.Age-.29f)*snow.Weight;
                shakeEars += Shake(snow.Age-.34f)*snow.Weight;
                shakeChest += Shake(snow.Age-.41f)*snow.Weight;
            }
            var washed=p;
            washed.Elapsed=washing.Time;
            float groom = StallCatCues.Groom(washed);
            float lick = wash*Accent(groom,.02f,.22f,.40f);
            float wipe = wash*Accent(groom,.32f,.57f,.93f);
            bool sniffing=p.Act==Activity.Sniff;
            float sniffGoal=(sniffing ? p.Rest : .96f*p.TrailSniff)*calm;
            sniffWeight=Mathf.Lerp(sniffWeight,sniffGoal,1-Mathf.Exp(-14*dt));
            // The next plan restarts Elapsed. Let the sway and a scoop it
            // interrupts run on from the old clock while their weights fade.
            sniffTime=sniffing ? p.Elapsed : sniffTime+dt;
            if (sniffing && (scoopWeight<.02f || p.Side==scoopSide))
            {
                scoopSide=p.Side;
                scoopAt=StallCatCues.Scoop(p)-.4f;
                sniffBeat=p.Beat;
            }
            scoopWeight=sniffing && !p.Inside && scoopAt<9 ? calm : Settle(scoopWeight,0,12,dt);
            float scoopTime=sniffTime-scoopAt;
            float scoop = scoopWeight*Accent(scoopTime,0,.37f,.72f);
            // After the first scoop, come up for air between short bouts.
            float air=sniffTime-1.2f*(sniffBeat-.5f);
            float pause=Accent(air,1.27f,1.83f,2.46f)+Accent(air,3.04f,3.42f,4.28f);
            float sniff=sniffWeight*(1-.72f*pause*(1-p.TrailSniff));
            sniff=Mathf.Max(sniff,.86f*dig.Weight);
            noseTime=sniff<.02f ? sniffTime : noseTime+dt;
            float nose = sniff*(.63f*Mathf.Sin(13*noseTime)+.37f*Mathf.Sin(22*noseTime));
            bool outdoorSit=p.Mode==Intent.Rest && p.Act==Activity.Greet;
            float sitGoal = p.Act == Activity.Wash || p.Act == Activity.Greet || p.Act == Activity.Scratch ? p.Rest*(1-play)*(1-.78f*affection)*(1-stalk) : 0;
            if (standFrom>0 && p.Gait!=null && !(p.Mode==Intent.Rest && sitGoal>0))
            {
                float u=Ease((t-standAt)/.22f);
                sitWeight=standFrom*(1-u);
                if (u>=1) standFrom=0;
            }
            else if (outdoorSit && sitGoal==p.Rest)
                // An outdoor sit follows its plan exactly. Ease out whatever
                // a stroke or the yarn left behind instead of dropping it.
                sitWeight=p.Rest+sitLag*Mathf.Exp(-14*dt);
            else sitWeight=Settle(sitWeight,sitGoal,14,dt);
            sitLag=outdoorSit ? sitWeight-p.Rest : sitWeight;
            float sit=sitWeight;
            float loafing=loaf.Weight, tuckLoaf=Ease(loafing/.8f);
            // Two or three bouts of scratching with a breath between them.
            float bout=scratch.Beat<.5f ? .72f : .95f;
            float itch=scratch.Weight*Ease((sit-.55f)/.4f)*Ease((scratch.Time-.42f)/.3f)*Ease((scratch.Left-.5f)/.34f);
            float rake=itch*(.25f+.75f*Ease(Mathf.Sin(Mathf.PI*(scratch.Time-.5f)/bout)*Mathf.Sign(Mathf.Sin(Mathf.PI*(scratch.Time-.5f)/bout))*1.8f))
                *Mathf.Sin(41*scratch.Time);
            float creep=stalking.Weight;
            float sway=creep*Ease((stalking.Time+1.15f)/.4f)*Mathf.Sin(23*stalking.Time)*Ease((.05f-stalking.Time)/.12f);
            float firstBat=1.02f+.45f*swat.Beat;
            float cock=swat.Weight*(Accent(swat.Time,firstBat-.36f,firstBat-.05f,firstBat+.3f)
                +(swat.Beat>.45f ? Accent(swat.Time,firstBat+.33f,firstBat+.55f,firstBat+.88f) : 0));
            float swipe=swat.Weight*(Ease((swat.Time-firstBat+.07f)/.15f)*Ease((firstBat+.34f-swat.Time)/.2f)
                +(swat.Beat>.45f ? Ease((swat.Time-firstBat-.53f)/.15f)*Ease((firstBat+.92f-swat.Time)/.2f) : 0));
            float Flick(float side)
            {
                float start=side==flicking.Side ? .3f : flicking.Beat>.42f ? .86f : 99;
                return flicking.Weight*Accent(flicking.Time,start,start+.23f,start+.62f);
            }
            float DigPhase(float side) => Mathf.Repeat(StallCatCues.Stroke(dig.Time,dig.Beat)+(side==dig.Side ? 0 : .5f),1);
            float digging=dig.Weight*Ease((dig.Time-.42f)/.2f)*Ease((dig.Left-.42f)/.25f);
            float bellTime = p.Elapsed-p.BellBeat;
            float investigate = p.Act == Activity.Bell && bell ? p.Rest*(1-affection) : 0;
            float wantTap = investigate*Ease((bellTime+.58f)/.26f)*Ease((.54f-bellTime)/.37f);
            reachBell = Mathf.Lerp(reachBell,wantTap,1-Mathf.Exp(-23*dt));
            float tap = reachBell*Ease((bellTime+.24f)/.23f)*Ease((.28f-bellTime)/.23f);
            float flick = investigate*Ease(bellTime/.2f)*Ease((1.35f-bellTime)/.71f);
            bellResponse = Mathf.Lerp(bellResponse, flick, blend);
            float shake = Mathf.Sin(21*bellTime)*bellResponse;
            float wave = Accent(1-hello,.1f,.38f,.84f)*p.Rest*(1-affection)*(1-wash)*(1-sleep);
            saleWave = Mathf.Lerp(saleWave,wave,1-Mathf.Exp(-15*dt));

            float available=poise*(1-sleep)*(1-stretch)*(1-wash)*(1-sniff)*(1-investigate)*(1-saleWave)*(1-p.Hop);
            gesture.Step(response,interest.HasValue ? Root.InverseTransformPoint(interest.Value) : Vector3.back,
                available,sleep,dt,!posed || moved);
            float knead = strokingTime*8.6f;
            float nuzzle = Accent(strokingTime,.04f,.5f,1.08f)-Accent(strokingTime,.9f,1.49f,2.24f);
            float trust = response.Familiar ? 1 : 0;
            float handSniff = affection*(1-trust)*Accent(strokingTime,0,.27f,.69f);
            float rub = strokeSide*affection*nuzzle*(1-.84f*handSniff)*(1+.29f*trust);
            float headBump = affection*trust*Accent(strokingTime,.01f,.39f,.85f);
            float arch = affection*(.63f+.37f*Mathf.Sin(knead-.72f));
            curiosity = Settle(curiosity,p.Act == Activity.Greet ? p.Rest*Accent(p.Elapsed,.62f,1.34f,2.49f)*calm : 0,16,dt);
            float curious = curiosity;

            // Drive the shoulders and pelvis from the same feet that the leg
            // solver will use, even on short steps and interrupted strides.
            for (int i=0;i<steps.Length;i++)
            {
                ref Step s=ref steps[i];
                s.Offset=p.Gait!=null ? p.Gait.Offset(i,out s.Twist,out s.Toe)
                    : p.Steps.Offset(i,foot[i],p.Yaw,out s.Twist,out s.Toe);
            }
            // A stroke stops the route mid-stride. One diagonal pair steps
            // home while the other stands, then they swap. When the route
            // resumes at full pace each paw waits on its print in the snow
            // and steps out from there, so none slides and two always stand.
            const float beat=.16f;
            bool turned=petting!=homing;
            homing=petting;
            detour=!posed || moved ? float.PositiveInfinity : turned ? 0 : detour+dt;
            // The forepaws stand until the others are home, then knead.
            kneading=Mathf.Lerp(kneading,petting && detour<2*beat ? 0 : 1,1-Mathf.Exp(-20*dt));
            Quaternion toBody=Quaternion.Inverse(Root.localRotation);
            if (turned && posed && !moved)
            {
                // A pair in the air comes home first. On the way out the
                // pair that the stride has planted goes first.
                float raised=0, gap=0;
                for (int i=0;i<4;i++)
                {
                    raised+=(i==0 || i==3 ? 1 : -1)*(petting ? shown[i] : steps[i]).Offset.y;
                    // Where the paw stood a frame ago, as the body sees it now.
                    leave[i]=shown[i];
                    leave[i].Offset=toBody*(print[i]-Root.localPosition)/Scale-foot[i];
                    gap=Mathf.Max(gap,(steps[i].Offset-leave[i].Offset).sqrMagnitude);
                }
                // A gait that kept stepping under the stroke already stands
                // at home. Only a stride that resumes elsewhere needs steps.
                astray=!petting && gap>.012f*.012f;
                for (int i=0;i<4;i++)
                {
                    if (astray) leave[i].Offset=print[i];
                    else if (!petting) leave[i].Offset-=steps[i].Offset;
                    begin[i]=!petting && !astray || (i==0 || i==3)==(raised>=0==petting) ? 0 : float.PositiveInfinity;
                }
            }
            for (int i=0;i<steps.Length;i++)
            {
                ref Step s=ref steps[i];
                if (detour<begin[i]+beat)
                {
                    Vector3 from=petting ? leave[i].Offset
                        : astray ? toBody*(leave[i].Offset-Root.localPosition)/Scale-foot[i] : s.Offset+leave[i].Offset;
                    // A paw caught in the air is set down while it waits.
                    if (petting) from.y*=1-Ease(detour/beat);
                    // The body must not outrun a waiting paw's reach.
                    if (detour>=beat || !petting && from.x*from.x+from.z*from.z>.125f*.125f)
                        begin[i]=Mathf.Min(begin[i],detour);
                    float u=Mathf.Clamp01((detour-begin[i])/beat), across=Ease(u), arc=4*u*(1-u);
                    Vector3 to=petting ? Vector3.zero : s.Offset;
                    s.Offset=Vector3.Lerp(from,to,across);
                    if (petting || astray) s.Offset.y+=Mathf.Min(.022f,.4f*(to-from).magnitude)*arc*arc;
                    s.Twist=Mathf.Lerp(leave[i].Twist,petting ? 0 : s.Twist,across);
                    s.Toe=Mathf.Lerp(leave[i].Toe,petting ? 0 : s.Toe,across);
                }
                // A late join during a stroke has no previous foothold.
                // Use the home pose directly, just as after both steps.
                else if (petting) s=default;
                shown[i]=s;
                print[i]=Root.localRotation*((foot[i]+s.Offset)*Scale)+Root.localPosition;
            }
            float weight=Mathf.Max(walk,.62f*Mathf.Abs(turn));
            float transfer=1-Mathf.Exp(-23*dt);
            void Support(int left,float height,ref float shift,ref float rise,ref float reachSide)
            {
                Vector3 a=steps[left].Offset, b=steps[left+1].Offset;
                // Lean over the supporting leg. At a walk the body passes
                // high over it. At a trot that leg compresses under load.
                float liftSide=Mathf.Clamp((a.y-b.y)/height,-1,1);
                float suspension=Mathf.Clamp01((a.y+b.y)/height)-.47f;
                shift=Mathf.Lerp(shift,liftSide*weight*(1-.45f*run),transfer);
                rise=Mathf.Lerp(rise,weight*suspension*(.0215f-.0515f*run),transfer);
                float length=Mathf.Clamp((a.z-b.z)/.19f,-1,1);
                reachSide=Mathf.Lerp(reachSide,length*travel,1-Mathf.Exp(-39*dt));
            }
            float previousRise=chestRise;
            Support(0,StallCatFootwork.SwingHeight(true,run),ref foreLoad,ref chestRise,ref shoulderLead);
            Support(2,StallCatFootwork.SwingHeight(false,run),ref hindLoad,ref hipRise,ref hipLead);
            float fore=foreLoad, hind=hindLoad;
            // Shorten and round the back as the limbs pass under the trunk.
            // Release it into the reach, with the pelvis following the chest.
            float gathered=1-Mathf.Abs(shoulderLead)-Mathf.Abs(hipLead);
            curlBack=Mathf.Lerp(curlBack,gathered*travel,transfer);
            float flex=curlBack*(.64f+.65f*run);
            float bank=sideways+.55f*lead;
            float strideRoll=.5f*(fore-hind);
            float crouch = p.Gather+p.Crouch+.53f*jolt+.68f*shy+.44f*stalk+.85f*load+.48f*pin
                +.62f*mood.Wary*(1-sleep)*(1-loafing)+1.05f*creep;
            float sink=Ease(napWeight/.70f);
            float low = .110f*sleep;
            float press = .034f*crouch;
            float bounce=.0055f*mood.Lively*walk*Mathf.Sin(2*cycle);
            float balance = washSide*wash-scoopSide*scoop+shakePaw-reachBell-saleWave-startBack+sideOfBall*(second-first)
                +flicking.Side*(Flick(-flicking.Side)-Flick(flicking.Side))-swat.Side*cock;
            var hips = new Vector3(.014f*hind-.005f*rub-.011f*trail+.008f*sideways,
                .209f+.003f*breath+hipRise-.012f*thrust-.110f*sink-.116f*sit+.019f*stretch
                -press-.017f*p.Gather+.013f*p.Push+.015f*p.Land+.01f*arch,
                -.093f+.017f*sleep-(p.OnCounter ? .004f : .022f)*p.Gather-.014f*p.Hop);
            var shoulders = new Vector3(.014f*fore+.018f*balance+.009f*rub+.017f*lead+.016f*sideways,
                .216f+.006f*breath-.01f*extension+chestRise+.013f*thrust-low-.084f*stretch
                -.059f*sniff+.013f*arch-press-.015f*p.Crouch+.03f*p.Push-.016f*p.Land-.009f*curious,
                .094f+.006f*extension-.028f*sit+.043f*stretch+.031f*tap+.01f*call+.018f*p.Hop-.014f*p.Gather+.018f*p.Crouch+.017f*sniff);
            // Shift the haunches over the hind toes before jumping away
            // from the bell. Leave the tail base clear of the samovar.
            if (p.Act==Activity.Bell)
                hips.z+=.034f*Ease((.78f-p.Remaining)/.43f)*(1-Ease(p.Flight/.24f));
            hips += new Vector3(.026f*wiggle,.012f*load-.018f*shy,-.023f*load-.034f*shy+.019f*pin);
            hips += new Vector3(.021f*sway-.012f*scratch.Side*itch+.006f*shakeHips,
                bounce-.118f*tuckLoaf+.016f*creep+.021f*hunch+.006f*itch-.012f*cock,.012f*creep-.012f*mood.Wary-.01f*loafing);
            shoulders += new Vector3(-.015f*sway-.013f*scratch.Side*itch-.005f*shakeHips,
                bounce-.108f*tuckLoaf-.027f*creep-.021f*digging+.006f*hunch-.032f*itch-.008f*mood.Weary*(1-loafing)*(1-sleep)+.017f*cock,
                -.004f*creep+.012f*digging-.022f*hunch-.024f*itch-.006f*mood.Wary);
            shoulders += new Vector3(.024f*rub-.017f*wiggle, -.033f*load-.046f*pin-.019f*stalk
                -.043f*scent+.022f*recoil-.021f*shy+.011f*peer+.013f*headBump, .028f*reach+.034f*scent-.059f*recoil-.053f*shy-.028f*jolt
                +.017f*handSniff+.021f*headBump-.014f*load);
            hips+=new Vector3(-.014f*rubWeight,.014f*cheek-.029f*coil+.023f*bound-.012f*catchSnow,
                -.018f*coil+.028f*catchSnow-.008f*thrust+.008f*impact);
            shoulders+=new Vector3(.015f*rubWeight,.009f*cheek-(.046f-.026f*creep)*coil+.035f*bound-.034f*catchSnow
                -.018f*huntWeight-.012f*impact,-.016f*catchSnow+.021f*bound-.013f*coil-.011f*thrust);
            shoulders+=gesture.Chest;
            shoulders.z+=Mathf.Min(reachSnow,.081f)/Scale;
            shoulders.y+=raiseSnow*.28f;
            // The ribs follow a sustained look after the eyes and neck.
            // Keep the pads planted and counterbalance over the opposite hip.
            float shift=poise*(1-sleep)*(1-wash)*(1-play)*(1-affection)*(1-investigate);
            lean=moved ? 0 : Mathf.Lerp(lean,shift*Mathf.Clamp(look/38,-1,1),1-Mathf.Exp(-6*dt));
            shoulders.x+=.014f*lean;
            hips.x-=.005f*lean;
            // Lower the body into the stride. The shoulder blades can slide
            // across the ribs without dragging the chest away from the hips.
            hips.y-=.014f*backStep+.004f*flex+.006f*travel+.008f*run;
            shoulders.y-=.010f*travel+.006f*backStep+.008f*run;
            shoulders.z-=.022f*backStep;
            // Sink towards paws planted far ahead or behind, so the legs
            // reach them from their own sockets.
            float Reach(int left,float height,float length,float slack)
            {
                float need=0;
                for (int i=left;i<left+2;i++)
                {
                    Vector3 o=steps[i].Offset;
                    float across=Mathf.Max(0,new Vector2(o.x,o.z).magnitude-slack);
                    float room=Mathf.Sqrt(Mathf.Max(0,length*length-across*across));
                    need=Mathf.Max(need,(height-foot[i].y-o.y-room)*(1-Ease(o.y/.03f)));
                }
                return Mathf.Clamp(need,0,.045f);
            }
            float settle=posed ? 1-Mathf.Exp(-26*dt) : 1;
            foreSag=Mathf.Lerp(foreSag,Reach(0,shoulders.y-.017f,.172f,.018f),settle);
            hindSag=Mathf.Lerp(hindSag,Reach(2,hips.y-.01f,.194f,.01f),settle);
            shoulders.y-=foreSag;
            hips.y-=hindSag;
            // At a walk the head crests after the withers, then the nose
            // tips up. Drive both delays from the supporting foreleg.
            float walking=travel*(1-run);
            // Use the interval means. Sampling only the newest endpoint
            // shortens both delays on displays with longer frames.
            float priorNeck=neckRise;
            neckRise=Mathf.Lerp(neckRise,.5f*(previousRise+chestRise),1-Mathf.Exp(-18*dt));
            noseRise=Mathf.Lerp(noseRise,.5f*(priorNeck+neckRise),1-Mathf.Exp(-20*dt));
            // The trunk travels further over the supporting foot while low.
            // Counter the forward arc of the neck as the withers rise.
            var transferOffset=walking*new Vector3(0,.39f*neckRise,-.31f*chestRise-.55f*(chestRise-neckRise));
            // Bow the back away from the hollow of the curl. Project
            // across the hip-to-chest axis to preserve both bind lengths.
            Vector3 centre=(hips+shoulders)*.5f+transferOffset;
            centre.x-=.032f*sleep;
            Vector3 axis=(shoulders-hips).normalized;
            Vector3 bow=Vector3.ProjectOnPlane(new Vector3(
                -.011f*trail-.005f*(hind+fore)-.039f*sleep,
                .007f*flex+.003f*travel+.003f*run-hipRise*.28f+.008f*sit+.019f*arch+.013f*crouch+.034f*hunch+.012f*tuckLoaf
                +.022f*cheek-.012f*p.Hop-.018f*stretch+.003f*breath,0),axis);
            bow=Vector3.ClampMagnitude(bow,.45f*Mathf.Min(lowerSpine,upperSpine));
            float back=Mathf.Sqrt(lowerSpine*lowerSpine-bow.sqrMagnitude);
            float front=Mathf.Sqrt(upperSpine*upperSpine-bow.sqrMagnitude);
            hips=centre-axis*(.5f*(back+front));
            shoulders=centre+axis*(.5f*(back+front));
            Vector3 mid=hips+axis*back+bow;
            var pelvis = Quaternion.Euler(-3*hind-3*flex+5*p.Gather-34*sit-24*tuckLoaf,5*hipLead-9*trail+11*wiggle+9*sway-28*sleep-12*scratch.Side*itch,
                6*hind-5*bank-9*sleep+13*shakeHips+15*scratch.Side*itch);
            var ribcage = Quaternion.Euler(9*stretch-9*hunch-12*sit+7*load+9*pin+5*stalk+10*sniff-7*p.Push+6*p.Land+3*p.Crouch+2*flex-4*thrust,
                5*shoulderLead+9*rub+11*rubWeight+38*sleep+12*lead-7*washSide*wash+6*shakeChest-7*sway,
                6*fore-8*sleep+4*rub-5*balance-8*bank+4*shakeChest+6*scratch.Side*itch);
            rump.localPosition = hips;
            rump.localRotation = pelvis;
            chest.localPosition = Quaternion.Inverse(pelvis)*(shoulders-hips);
            chest.localRotation = Quaternion.Inverse(pelvis)*ribcage;
            loin.localPosition = Quaternion.Inverse(pelvis)*(mid-hips);
            float slope = Mathf.Atan2(hips.y-shoulders.y,shoulders.z-hips.z)*Mathf.Rad2Deg;
            loin.localRotation = Quaternion.Inverse(pelvis)*Quaternion.Euler(.65f*slope,6*strideRoll+4*lead-5*sleep,2*hind);
            if (playing)
            {
                yarn.SetPositionAndRotation(Root.TransformPoint(ball),Root.rotation*roll);
                yarn.localScale = Vector3.one*Mathf.Max(.001f,size);
            }
            // Head leads the turn. Stabilise the horizon in flight and keep the
            // muzzle over the lifting paw during the lick and the cheek wipe.
            Vector3 gaze = interest.HasValue ? Root.InverseTransformPoint(interest.Value)-new Vector3(0,.32f,.14f) : Vector3.forward;
            // Keep looking over the same shoulder while a guest passes behind.
            float bearing = Mathf.Atan2(gaze.x,gaze.z)*Mathf.Rad2Deg;
            if (Mathf.Abs(bearing)>155 && Mathf.Abs(look)>28) bearing = Mathf.Sign(look)*155;
            float yaw = Mathf.Clamp(bearing,-56,56);
            float pitch = Mathf.Clamp(Mathf.Atan2(gaze.y,new Vector2(gaze.x,gaze.z).magnitude)*Mathf.Rad2Deg,-15,32);
            if (!interest.HasValue)
            {
                // Eyes pick up the path before the neck turns. A slow walk
                // leaves time to inspect the surroundings between turns.
                float ahead=Mathf.Clamp(.76f*p.LookAhead,-32,32);
                float free=Mathf.Max(poise,.53f*walking)*(1-sleep)*(1-wash)*(1-investigate)
                    *(1-sniff)*(1-huntWeight)*(1-cheek)*(1-affection);
                var scan=Glance(t)*(free*(1-Mathf.Abs(ahead)/32));
                yaw=ahead+scan.x;
                pitch=scan.y;
                float fall=Mathf.Clamp01(swat.Time/(firstBat+.55f));
                yaw=Mathf.Lerp(yaw,swat.Side*(26-21*fall)+7*Mathf.Sin(4.1f*swat.Time),swat.Weight);
                pitch=Mathf.Lerp(pitch,31-33*fall*fall,swat.Weight);
                float nervous=mood.Wary*free;
                yaw+=nervous*27*Mathf.Sin(1.9f*t+.8f*Mathf.Sin(.83f*t));
                pitch+=5*nervous;
            }
            float attention = (1-.83f*p.Hop)*(1-.78f*tap)*(1-.37f*affection);
            if (playing)
            {
                // When the wool is safely pinned, peek up at the player.
                // Follow the roll away, then meet their eyes again.
                float peek=Accent(age,3.09f,3.44f,3.86f);
                float glance=Mathf.Max(peek,Ease((age-3.92f)/.28f));
                float aim=Mathf.Atan2(ball.x,Mathf.Max(.12f,ball.z-.07f))*Mathf.Rad2Deg;
                yaw=Mathf.Lerp(aim,yaw,glance);
                pitch=Mathf.Lerp(Mathf.Clamp((ball.y-.274f)*142,-35,16),Mathf.Max(pitch,24*peek),glance);
            }
            float hunt=Mathf.Clamp01(play+huntWeight+catchSnow);
            if (pounce && !petting) {yaw=0; pitch=-16;}
            eyes.Focus(t,dt,yaw*attention,pitch*attention,look,lift,alert,hunt);
            look = Mathf.SmoothDamp(look,yaw*attention,ref lookSpeed,playing?.075f:.136f,playing?380:245,dt);
            lift = Mathf.SmoothDamp(lift,pitch*attention,ref liftSpeed,.148f,168,dt);
            float nod = affection*(5*Accent(strokingTime,.12f,.52f,1.14f)+6*Accent(strokingTime,1.19f,1.75f,2.31f));
            // Reach into a relaxed walk below the standing head height.
            // Let a sideways look draw the neck after the eyes, keeping
            // the gaze level as the supporting shoulder rolls through.
            float explore=walking*calm*(1-huntWeight)*(1-cheek);
            var neckOffset = new Vector3(.00046f*look*explore+.019f*rub-.023f*washSide*wash+.022f*scratch.Side*itch+.012f*sniff*Mathf.Sin(5*noseTime),
                .098f-.018f*extension-.009f*explore-.036f*wash-.03f*sniff+.008f*arch+.013f*yawn+.005f*nose-.009f*lick
                -.74f*chestRise+.004f*flex-.006f*curious-.011f*mood.Weary*(1-.7f*alert)-.017f*mood.Wary-.03f*creep-.03f*itch
                -.012f*tuckLoaf*(1-alert)-.02f*hunch,
                .021f+.023f*explore+.013f*tap+.025f*stretch+.028f*sniff+.021f*extension+.003f*flex+.013f*curious);
            neckOffset += new Vector3(.009f*rub+.013f*rubWeight, .004f*scent*Mathf.Sin(19*cup.Age)
                +.01f*cheek-.016f*huntWeight-.017f*catchSnow-.018f*pin-.014f*scent-.021f*shy+.012f*headBump-.009f*handSniff, .014f*scent+.018f*handSniff+.008f*play);
            // Filter the neck relative to the travelling body. This lets the
            // withers roll under the skull without delaying the cat's route.
            var neckBase=shoulders-transferOffset;
            var desiredNeck=neckBase+ribcage*neckOffset;
            // Aim in body space so breathing lifts the ribs without lifting the chin.
            var pillow=new Vector3(.064f,.114f,.097f);
            desiredNeck=Vector3.Lerp(desiredNeck,pillow,tuckHead);
            if (reset || !posed || p.Gait==null)
            {
                neck=desiredNeck;
                neckVelocity=Vector3.zero;
            }
            else
            {
                neck=Vector3.SmoothDamp(neck,desiredNeck,ref neckVelocity,.063f,1.4f,dt);
            }
            float nodDelay=walking*(chestRise-neckRise)*595;
            var neckAxis=Quaternion.Euler(nodDelay,0,0)*(neck-neckBase).normalized;
            Head.localPosition=Quaternion.Inverse(ribcage)*neckAxis*neckLength;
            float droop=mood.Weary*(1-.8f*alert);
            Head.localRotation = Quaternion.Euler(6*droop+8*creep+13*hunch+5*itch+7*digging+7*extension+4*explore-12*cheek+9*catchSnow+21*scent-18*recoil+13*shy+6*load+6*stalk-6*peer-8*headBump+11*handSniff+29*wash+9*lick-10*wipe+34*sniff+6*nose
                +19*tap+12*investigate+12*bellResponse-17*stretch-lift-4*affection-nod-8*jolt+10*sit
                -24*yawn-6*call+3*curious-108*chestRise-3.5f*flex+walking*(108*chestRise+1.5f*flex-500*noseRise)+3*thrust-.55f*p.Pitch,
                look+18*rubWeight+washSide*(11*wipe-12*wash)+21*shakeHead+13*scoopSide*scoop-12*scratch.Side*itch+9*lead-12*trail-7.5f*shoulderLead-15*rub+10*sniff*Mathf.Sin(5*noseTime),
                -25*rubWeight-24*rub+9*peer-9*shy+6*stalk+14*washSide*wipe-(36+1.6f*rake)*scratch.Side*itch-13*shakeHead+16*bellResponse+1.6f*breath-7*call-6*sniff-15*curious+6*bank-5.7f*fore);
            Head.localRotation*=Quaternion.Euler(gesture.Head);
            // Use room age for all three bites, including when joining mid-snack.
            float nibble = 0;
            bool eating = response.Event == Reaction.Treat && age < 1.68f;
            if (biscuit.gameObject.activeSelf != eating) biscuit.gameObject.SetActive(eating);
            if (eating)
            {
                nibble = response.Pulse(.16f,.38f,.58f) + response.Pulse(.6f,.82f,1.02f)
                    + response.Pulse(1.04f,1.26f,1.46f);
                float approach = Ease(age/.36f);
                float remaining = 1-.27f*Ease((age-.38f)/.2f)-.3f*Ease((age-.82f)/.2f)-.43f*Ease((age-1.26f)/.32f);
                Head.localRotation *= Quaternion.Euler(12*approach*Ease((1.68f-age)/.35f)+5*nibble,0,0);
                biscuit.localPosition = mouth.localPosition + new Vector3(0,-.006f-.005f*nibble,.012f+.092f*(1-approach));
                biscuit.localRotation = Quaternion.Euler(52+8*nibble,-10,8);
                biscuit.localScale = Vector3.one * (remaining * Ease(age/.15f));
            }
            if (tuckHead>0)
                Head.localRotation=Quaternion.Slerp(Head.localRotation,
                    Quaternion.Inverse(ribcage)*Quaternion.Euler(26,72+1.4f*breath,-18),tuckHead);
            // Filter in world space so chest roll and head tracking cannot
            // add up to a single-frame whip during a change of target. Only
            // shaking off snow is faster than that.
            if (posed && !reset && (p.Gait!=null || p.Act==Activity.Blanket && !p.Jumping))
                Head.rotation=Quaternion.RotateTowards(headOrientation,Head.rotation,(365+900*wring)*Mathf.Min(dt,.04f));
            headOrientation=Head.rotation;
            Face(t,Mathf.Max(call,nibble),sleep,yawn,lick,wipe,curious,shakeEars,Mathf.Max(Mathf.Max(cold,wring),Accent(dry,0,.14f,.56f)*calm),
                p,blinkBack,shy,handSniff,hunt,dt,cheek,rub,-washSide,itch,loafing);

            for (int i=0; i<4; i++)
            {
                bool rear = i>=2;
                float side = i%2==0 ? -1 : 1;
                float twist=steps[i].Twist, toe=steps[i].Toe;
                Vector3 offset=steps[i].Offset;
                // The hind toes push off last and trail behind. Forelegs fold
                // near the apex, extend for contact and take the landing first.
                float tuck = Accent(p.Flight,.14f,.48f,.85f);
                if (rear)
                {
                    float seated=Ease((sit-(i==2 ? 0 : .28f))/.72f);
                    float bed=Ease((napWeight-(i==2 ? 0 : .23f))/.24f);
                    float under=Ease((loafing-(i==2 ? .04f : .3f))/.42f);
                    float fold=Mathf.Max(seated,Mathf.Max(bed,under));
                    offset.y += .021f*4*fold*(1-fold);
                    // Finish sliding each hind foot underneath while it's
                    // lifted. The pelvis can then sink onto a stationary pad.
                    float tucked=p.Gait!=null ? .077f : .077f*sit;
                    offset.z += tucked*seated+(i==2 ? .058f : .095f)*bed+.064f*under-.076f*p.Hop+.077f*tuck+.044f*p.Land;
                    offset.x += (i==2 ? -.018f : .002f)*bed-.006f*side*under;
                    offset.y += .069f*tuck+.049f*p.Land;
                    toe += 49*p.Hop-18*tuck-13*p.Land;
                    // Tread from one hind foot to the other before the leap.
                    offset.y += .007f*Mathf.Max(0,-side*sway);
                }
                else
                {
                    float stretchPaw = stretch*Ease((bowTime+.08f-(i==1?.21f:0))/.6f);
                    // The paw inside the curl goes under the chest before
                    // the weight comes down. The other reaches across it.
                    float fold=Ease((napWeight-(i==0 ? .50f : .24f))/.29f);
                    float under=Ease((loafing-(side==loaf.Side ? .34f : .56f))/.36f);
                    offset.y+=.016f*4*under*(1-under);
                    offset.z-=.046f*under;
                    offset.x-=.02f*side*under;
                    twist-=52*side*under;
                    offset.y+=.018f*4*fold*(1-fold);
                    offset.z += .092f*stretchPaw+(i==0 ? .036f : -.064f)*fold+.036f*p.Push+.109f*p.Hop-.071f*tuck;
                    offset.y += .069f*p.Push+.061f*tuck+.016f*p.Hop+.02f*stretchPaw*(1-stretchPaw)*4;
                    toe += 28*p.Push+32*tuck-13*p.Hop;
                    offset.x += (i==0 ? .094f : -.010f)*fold;
                    twist += (i==0 ? 47 : 25)*fold;
                    var raisedPaw=i==0 ? gesture.Left : gesture.Right;
                    offset+=raisedPaw;
                    toe-=raisedPaw.y*246;
                    twist+=raisedPaw.x*236;
                    float pressPaw = Mathf.Max(0,side*Mathf.Sin(knead))*affection*kneading;
                    offset.y += .036f*pressPaw;
                    offset.z += .017f*pressPaw;
                    toe -= 12*pressPaw;
                    offset.z -= .012f*play;
                    offset.y += .018f*4*play*(1-play);
                }
                if (p.Mode==Intent.Pounce)
                {
                    // Drive off the hind toes after the wrists leave the snow.
                    // One forepaw arrives a fraction before its partner.
                    if (rear)
                    {
                        float push=springWeight*Accent(springTime,.295f,.415f,.51f);
                        offset.y+=.024f*push;
                        offset.z-=.021f*push;
                        toe+=24*push;
                    }
                    else
                    {
                        float leap=springWeight*Accent(springTime-.017f*side,.16f,.385f,.55f)*(p.Act==Activity.Stalk ? 1.42f : 1);
                        offset.z+=.13f*catchSnow+.032f*leap+reachSnow/Scale;
                        offset.y+=.104f*leap+.018f*catchSnow+raiseSnow/Scale;
                        offset.x-=side*.017f*catchSnow;
                        toe+=29*leap-7*catchSnow;
                    }
                }
                var target = foot[i]+offset;
                if (!rear && side==scoopSide && scoopWeight>0)
                {
                    // Reach forward, touch the snow, pull a little toward the chest.
                    float liftPaw = Accent(scoopTime,0,.193f,.4f);
                    float drawBack = Accent(scoopTime,.4f,.595f,.76f);
                    target.y += scoopWeight*(.055f*liftPaw+.013f*drawBack);
                    target.z += .093f*scoop;
                    target.x += .021f*side*scoop;
                    toe -= 22*liftPaw*scoopWeight;
                }
                if (!rear && digging>0)
                {
                    // Rake towards the belly, then swing the paw forward over
                    // the pile. The other paw works half a stroke behind.
                    float stroke=DigPhase(side);
                    float pull=Mathf.Clamp01(stroke/.47f), swing=Mathf.Clamp01((stroke-.47f)/.53f);
                    float arc=4*swing*(1-swing);
                    target.z += digging*(.066f-.098f*Ease(pull)+.098f*Ease(swing));
                    target.y += digging*(.0014f+.045f*arc);
                    target.x -= .012f*side*digging;
                    toe += digging*(34*arc-14*Mathf.Sin(Mathf.PI*pull));
                }
                if (!rear && side==washing.Side && wash>0)
                {
                    // Place the upper edge of the paw under the tongue, then stroke
                    // across cheek and ear. Author the arc in the skull's local frame.
                    float across = Ease((groom-.5f)/.3f)*wipe;
                    Vector3 pad = new Vector3(side*(.048f-.035f*lick+.044f*wipe+.016f*across),
                        -.071f+.034f*lick+.111f*wipe-.033f*across,
                        .122f+.013f*lick-.043f*wipe-.035f*across);
                    Vector3 atFace = Root.InverseTransformPoint(Head.TransformPoint(pad));
                    target = Vector3.Lerp(target,atFace-new Vector3(0,.03f,.008f),wash);
                    toe -= 69*wash+15*wipe;
                }
                if (!rear && flicking.Weight>0)
                {
                    float up=Flick(side), start=side==flicking.Side ? .3f : .86f;
                    float snapPaw=up*Mathf.Sin(36*(flicking.Time-start));
                    target += new Vector3(.022f*side*up,.074f*up+.013f*snapPaw,.052f*up+.019f*snapPaw);
                    toe += 31*up+27*snapPaw;
                }
                if (!rear && side==swat.Side && swat.Weight>0)
                {
                    // The paw stays up until it has swept past the flake.
                    float up=1-(1-cock)*(1-swipe);
                    target += new Vector3(side*(.038f*cock-.092f*swipe),up*(.215f-.035f*swipe),.105f*up+.02f*swipe);
                    toe -= 58*up-44*swipe;
                    twist -= 22*side*swipe;
                }
                if (rear && side==scratch.Side && itch>0)
                {
                    // Swing out past the elbow, then rake below the ear.
                    // The head comes down to meet a paw it can reach.
                    var atNeck=new Vector3(.112f*side,.222f+.014f*rake,.026f+.011f*rake);
                    target=Vector3.Lerp(target,atNeck,itch)+new Vector3(.045f*side,-.01f,.045f)*(4*itch*(1-itch));
                    toe += (-48+16*rake)*itch;
                    twist -= 38*side*itch;
                }
                if (i==1)
                {
                    // A single high reach, then rake down after a falling fleck.
                    float grab = Ease((.64f-hello)/.27f);
                    target.y += .112f*reachBell-.052f*tap+.052f*bellResponse+.017f*shake
                        + saleWave*(.182f-.103f*grab)+.07f*startBack;
                    target.z += .054f*reachBell+.143f*tap+.035f*bellResponse+(.068f+.062f*grab)*saleWave-.039f*startBack;
                    target.x -= .051f*tap + (.084f*grab-.036f)*saleWave;
                    toe -= 24*reachBell-26*tap+saleWave*(53-66*grab)-23*startBack+20*shake;
                }
                if (i==0 && shakePaw>0)
                {
                    float flickSnow = shakePaw*Mathf.Sin(32*snow.Age);
                    target += new Vector3(-.031f*shakePaw,.091f*shakePaw+.017f*flickSnow,.047f*shakePaw+.023f*flickSnow);
                    toe += 37*shakePaw+28*flickSnow;
                }
                if (playing && !rear)
                    PlayPaw(age,side,sideOfBall,ref target,ref toe,ref twist);
                Vector3 at = rear ? hips : shoulders;
                var anchor = at + (rear ? pelvis : ribcage)*(shoulder[i]-(rear ? new Vector3(0,.209f,-.093f) : new Vector3(0,.216f,.094f)));
                // The shoulder blade begins recovery before the wrist
                // passes underneath. The hind thigh follows a shorter arc.
                float slide=offset.z*(rear ? .135f : .26f)
                    +weight*(rear ? -.006f*side*hipLead : .14f*offset.y-.008f*side*shoulderLead);
                float range=rear ? .017f : .034f;
                anchor.z+=slide*range/Mathf.Sqrt(range*range+slide*slide);
                if (!rear)
                {
                    anchor.y += .008f*fore*side + .26f*offset.y*walk;
                    anchor.x += .006f*walk*side;
                }
                // Sit, spring and gait offsets are composed above. Preserve the
                // final contact through the last millimetre of a weight shift,
                // including when a player interrupts a sit halfway through.
                float rise=target.y-foot[i].y;
                bool down=p.Gait!=null && rise<=.0009f;
                Quaternion inverse=Quaternion.Inverse(Root.localRotation);
                var local=Root.localRotation*(target*Scale)+Root.localPosition;
                if (p.Gait==null) recoveryTime[i]=0;
                if (grounded[i] && p.Gait!=null)
                {
                    var error=contactPoint[i]-local;
                    error.y=0;
                    float reachSquared=(contactPoint[i]-Root.localPosition).sqrMagnitude;
                    // An extended leg can still be exactly on its mark. Step
                    // out of a pin only for a genuine path correction. Blend
                    // small residuals away during the next natural lift.
                    // At toe-off the swing has already started to separate
                    // the paws. Keep only the error from the loaded stance,
                    // measured while the pad is still at its lowest. That
                    // covers a scoop or a tuck as well as a stride.
                    if (down && rise<=settled[i])
                    {
                        settled[i]=rise;
                        recovery[i]=error;
                    }
                    if (down && (reachSquared<.27f*.27f || error.sqrMagnitude<.012f*.012f))
                    {
                        // Peel the pad off its print as it rises through
                        // the last millimetre. Holding it until the
                        // threshold released the whole swing in one frame.
                        // The lift starts out as the square of time, so its
                        // root spreads the release evenly over the frames.
                        float peel=Ease(Mathf.Sqrt(Mathf.Clamp01((rise-settled[i])/Mathf.Max(.0009f-settled[i],.00001f))));
                        target+=inverse*Vector3.Lerp(error,recovery[i],peel)/Scale;
                    }
                    else if (!down || recovery[i].sqrMagnitude>.004f*.004f)
                        recoveryTime[i]=.096f;
                }
                if (recoveryTime[i]>0)
                {
                    // The stance error fades during the swing. A fast lift
                    // crosses the peel in one frame, so it cannot end there.
                    recoveryTime[i]=Mathf.Max(0,recoveryTime[i]-dt);
                    float pinWeight=Ease(recoveryTime[i]/.096f);
                    target+=inverse*recovery[i]*(pinWeight/Scale);
                    if (recovery[i].sqrMagnitude>.004f*.004f)
                        target.y=Mathf.Max(target.y,foot[i].y+.022f*4*pinWeight*(1-pinWeight));
                    down&=recoveryTime[i]==0;
                }
                if (down && !grounded[i])
                {
                    contactPoint[i]=local;
                    recovery[i]=Vector3.zero;
                    settled[i]=rise;
                }
                grounded[i]=down;
                Leg(i,anchor,target,toe,twist,travel,rear && side==scratch.Side ? Ease(2.2f*itch) : 0,dt,reset || !posed);
            }
            Accessories(p,dt,walk,cycle,fore,breath,stretch,rub,turn,thrust,shakeChest,impact,moved);
            Tail(p,t,dt,walk,fore,Mathf.Max(sleep,tuckLoaf),sit,rub,
                Mathf.Clamp01(.51f*load+stalk+play*.85f+.82f*huntWeight+.55f*catchSnow+.5f*mood.Wary),wiggle+.6f*sway+1.5f*shakeTail);
            posed = true;
        }

        static void PlayPaw(float age, float side, float sideOfBall, ref Vector3 target, ref float toe, ref float twist)
        {
            // Load the opposite shoulder, cock this wrist, then swipe
            // inward. The final short spring traps the wool under one paw.
            bool leadPaw = side == sideOfBall;
            float hit = leadPaw ? StallCatReaction.First : StallCatReaction.Second;
            float time = age-hit;
            float swing = Accent(time,-.28f,-.103f,.026f);
            float sweep = Ease((time+.19f)/.19f)*Ease((.32f-time)/.32f);
            float inward = Accent(time,0,.093f,.32f);
            float catchPaw = Ease((age-(leadPaw?2.77f:2.84f))/.204f)*Ease((4.02f-age)/.36f);
            target += new Vector3(side*(.042f*swing+.049f*sweep-.075f*inward),
                .089f*swing+.02f*sweep+.026f*inward, .021f*swing+.055f*sweep+.028f*inward);
            toe += -38*swing+14*inward;
            twist -= side*28*inward;
            float spring = Accent(age,2.73f,2.885f,3.037f);
            target.y += .078f*spring+.038f*Accent(age,3.65f,3.815f,4.07f);
            target.z += (leadPaw?.079f:.064f)*catchPaw;
            target.x -= side*(leadPaw?.038f:.02f)*catchPaw;
            if (leadPaw) target.y += .076f*catchPaw;
            toe += 23*spring+(leadPaw?18:3)*catchPaw;
        }

        void Face(float t, float call, float sleep, float yawn, float lick, float wipe, float curious, float shake, float squeeze, Pose p,
                  float blinkBack, float shy, float handSniff, float play, float dt, float cheek, float rub,
                  float washSide, float itch, float loafing)
        {
            float reopen=Ease((strokingTime-1.93f)/.62f);
            float closed=Mathf.Max(sleep,affection*(1-.95f*handSniff)*(1-reopen));
            closed = Mathf.Max(closed,Mathf.Max(squeeze,blinkBack));
            closed = Mathf.Max(closed,Mathf.Max(Mathf.Max(yawn,wipe),.55f*lick));
            // Heavy lids when it is tired or comfortable, and a slow blink
            // now and then for somebody it likes.
            float quiet=p.Rest*(1-play)*(1-mood.Wary);
            float every=4.6f+2.2f*p.Rhythm, blinkAge=Mathf.Repeat(t,every)-1.1f;
            float slow=mood.Fond*alert*quiet*Accent(blinkAge,0,.42f,1.35f);
            closed = Mathf.Max(closed,Mathf.Max(slow,Mathf.Max(.8f*itch,quiet*(1-.75f*alert)*Mathf.Clamp01(.42f*mood.Weary+.34f*loafing))));
            eyes.Lids(t,dt,Mathf.Max(closed,gesture.Blink),play,p.Hop,rubWeight);
            earFocus=Mathf.Lerp(earFocus,Mathf.Clamp(look/46,-1,1)*(1-sleep),1-Mathf.Exp(-dt*10));
            // Protract the whiskers to investigate, fold them back for a
            // cheek rub. A head shake reaches the fine ends after the ears.
            float explore=13*play+8*handSniff+6*curious-10*cheek-7*affection-9*sleep-15*shy;
            whiskerSweep=Mathf.Lerp(whiskerSweep,explore,1-Mathf.Exp(-14*dt));
            for (int i=0; i<2; i++)
            {
                float side = i==0 ? -1 : 1;
                float interval=i==0 ? 5.63f : 7.13f;
                float window=Mathf.Floor(t/interval);
                float earTime=t-window*interval-(interval-1)*Mathf.Repeat(.31f*window+.6f*i,1);
                float twitch = Accent(earTime,.3f,.405f,.63f)-.38f*Accent(earTime,.53f,.69f,.92f);
                float flatten = (side==washSide ? wipe*20 : 0)+(i==1 ? curious*13 : 0)+shy*25
                    +19*mood.Wary*(1-sleep)+(side==scratch.Side ? 17*itch : 0);
                twitch *= (1-play)*(1-.65f*sleep);
                float listen=i==0 ? gesture.LeftEar : gesture.RightEar;
                float brushed=Mathf.Max(0,side*rub);
                flatten+=24*gesture.Pin+11*brushed;
                twitch+=listen;
                float swivel=side*25*listen+12*earFocus+side*(6*cheek+4*blinkBack-7*play);
                ears[i].localRotation = Quaternion.Euler(-10*sleep-32*jolt-29*shy-15*mood.Wary*(1-sleep)+6*mood.Lively*(1-sleep)-5*mood.Weary+10*play-twitch*18-15*p.Hop+8*p.Crouch,
                    swivel+8*lead-side*call*10+14*shake, -11*shake-side*(twitch*16+sleep*11+16*affection+jolt*26+10*yawn+flatten));
                float quiver=(1-sleep)*Mathf.Sin(4.8f*t+.4f*side)*(1+2*handSniff);
                whiskers[i].localRotation=Quaternion.Euler(0,-side*(whiskerSweep-12*brushed)-3*earFocus,
                    side*(quiver+5*call+4*yawn-5*sleep)+7*shake);
            }
            // Follow the voice with a soft jaw release. The mouth opens
            // down from the lip seam, with the tongue following the jaw.
            float request=Mathf.Max(gesture.Jaw,Mathf.Max(call,Mathf.Max(yawn,lick*.58f)));
            jawOpen=Mathf.Lerp(jawOpen,request,1-Mathf.Exp(-dt*(request>jawOpen ? 23 : 14)));
            float open=Mathf.Max(.001f,jawOpen);
            jaw.localRotation = Quaternion.Euler(15*open,0,0);
            mouth.localScale = new Vector3(Mathf.Sqrt(open),open,Mathf.Sqrt(open));
            tongue.localScale = new Vector3(Mathf.Sqrt(open),open,open+1.8f*lick);
            tongue.localRotation = Quaternion.Euler(-44*lick+7*yawn,0,0);
        }

        // The fold runs diagonally across the right shoulder. Swing about
        // its seam to lift away from the coat, and about its normal to sway.
        static readonly Vector3 Seam = new Vector3(.85f,0,-.53f).normalized;
        static readonly Vector3 Outward = Vector3.Cross(Seam,Vector3.up);
        static Quaternion Drape(Vector2 angles) =>
            Quaternion.AngleAxis(-angles.x,Seam)*Quaternion.AngleAxis(angles.y,Outward);

        void Accessories(Pose p, float dt, float walk, float cycle, float sway, float breath,
                         float stretch, float rub, float turn, float thrust, float shake, float impact, bool moved)
        {
            float recoil = 21*p.Push-19*p.Land+16*p.Crouch;
            float swing = 15*Mathf.Sin(cycle-.5f)*walk-17*stretch+recoil;
            pendant = Mathf.SmoothDamp(pendant,swing,ref pendantSpeed,.072f,520,dt);
            charm.localRotation = Quaternion.Euler(pendant,0,12*sway+4*breath+17*(turn-trail));

            // Gravity in the ribcage frame, with a little lift as the
            // right foreleg comes forward. Never fold back through the bib.
            Vector3 down=chest.InverseTransformDirection(Vector3.down);
            Vector3 elbow=chest.InverseTransformPoint(shins[1].position)-scarf.localPosition;
            float clearance=Ease((Vector3.Dot(elbow,Outward)+.055f)/.065f);
            // Sweep the tassels over the outside of the wrist as the cat
            // tucks its paws underneath or raises one to bat at a toy.
            Vector3 wrist=chest.InverseTransformPoint(paws[1].position)-scarf.localPosition;
            float fold=Mathf.Max(Ease((napWeight-.09f)/.42f),Ease((wrist.y+.17f)/.058f));
            float lift=34*Vector3.Dot(down,Outward)+12*clearance+3.5f*breath
                +walk*(11+21*Mathf.Sin(cycle-.65f))-13*thrust+19*p.Hop+23*p.Land+16*impact+9*shake;
            float side=39*Vector3.Dot(down,Seam)-13*sway+8*rub+.48f*tailTurn+16*shake;
            var target=new Vector2(Mathf.Clamp(lift+25*fold,-6,48),Mathf.Clamp(side+38*fold,-27,53));
            if (!posed || moved || dt>.2f) clothSwing=hemSwing=tipSwing=target;
            // Cascade absolute angles, then subtract the parent. In a
            // steady pose the fringe hangs straight rather than curling up.
            Vector2 prev=clothSwing, lastHem=hemSwing;
            clothSwing=Vector2.Lerp(prev,target,1-Mathf.Exp(-23*dt));
            hemSwing=Vector2.Lerp(lastHem,(prev+clothSwing)*.5f,1-Mathf.Exp(-16*dt));
            tipSwing=Vector2.Lerp(tipSwing,(lastHem+hemSwing)*.5f,1-Mathf.Exp(-12*dt));
            scarf.localRotation=Drape(clothSwing);
            hem.localRotation=Drape(hemSwing-clothSwing);
            fringe.localRotation=Drape(tipSwing-hemSwing+new Vector2(-8+2*breath,3*rub));
        }

        void Leg(int i, Vector3 anchor, Vector3 target, float toe, float twist, float travel, float splay, float dt, bool snap)
        {
            void Place(Transform part, Vector3 point, Quaternion rotation) =>
                part.SetPositionAndRotation(Root.TransformPoint(point),Root.rotation*rotation);
            bool rear = i>=2;
            // Use the lengths of the skinned limbs, including the short
            // metatarsal between the hind paw and hock.
            float upper=(knee[i]-shoulder[i]).magnitude;
            float lower=((rear ? heel[i-2] : foot[i])-knee[i]).magnitude;
            float reach=upper+lower;
            var end = target;
            if (rear)
            {
                // Digitigrade hind leg. The ankle rocks back and descends as
                // the thigh folds under the abdomen, then rolls up on push-off.
                float compression = Ease((.18f-(anchor.y-target.y))/.094f);
                float trailing = Mathf.Clamp((anchor.z-target.z)/.105f,-1,1);
                float angle = Mathf.Clamp(23+40*compression-25*trailing-.54f*toe, -12,77);
                float ankle=(foot[i]-heel[i-2]).magnitude;
                var desired=Quaternion.Euler(-angle,0,0)*Vector3.up;
                // As the planted paw trails the pelvis, let the ankle extend
                // in line with the leg instead of pulling the hip backwards.
                var toHip=anchor-target;
                float d=toHip.magnitude;
                float open=Mathf.Max(splay,Ease((d-.144f)/.068f));
                // During a stride the hock rolls with the passing paw.
                // Using extension alone can flip it forward and back as a
                // fast leg shortens under the body.
                float roll=Mathf.Atan2(toHip.z,.175f)*Mathf.Rad2Deg
                    -21*(1-Ease((toHip.z+.012f)/.19f))-.18f*toe
                    -11*compression*(1-Ease((toHip.z-.07f)/.12f));
                var folded=Vector3.Slerp(desired,toHip.normalized,open);
                end+=Vector3.Slerp(folded,Quaternion.Euler(roll,0,0)*Vector3.up,travel)*ankle;
            }
            var line = end-anchor;
            float length = line.magnitude;
            var axis=length>.0001f ? line/length : Vector3.down;
            // Ease into full reach to prevent the elbow snapping straight.
            // The shoulder blade slides over the chest for a little more.
            // Past that the paw gives, since a limb cannot leave its socket.
            float soft=.12f*reach;
            if (length>reach-soft)
                length=reach-soft*Mathf.Exp((reach-soft-length)/soft);
            length=Mathf.Max(Mathf.Abs(upper-lower)+.002f,length);
            float pull=line.magnitude-length, play=rear ? .016f : .024f;
            if (pull>.5f*play) pull=play-.5f*play*Mathf.Exp(1-2*pull/play);
            anchor+=axis*pull;
            var give=anchor+axis*length-end;
            end+=give;
            target+=give;
            // The stifle points forward and the elbow back. Project the
            // bend perpendicular to the leg before solving the triangle.
            // A leg raised to scratch swings its knee out clear of the ribs.
            var pole=rear ? new Vector3((.019f+.2f*splay)*(i==2?-1:1),Mathf.Lerp(line.z,.06f,splay),Mathf.Max(.025f,-line.y))
                : new Vector3(0,-line.z,Mathf.Min(-.018f,line.y));
            float along=.5f*(length+(upper*upper-lower*lower)/length);
            float bend=Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
            Vector3 joint=anchor+axis*along+Vector3.ProjectOnPlane(pole,axis).normalized*bend;
            // When the cat curls up, fold the elbow along the blanket.
            // Move the shoulder with it so neither segment changes length.
            float floor=rear ? .066f : .05f;
            float natural=Mathf.Asin(Mathf.Clamp((joint.y-end.y)/lower,-1,1));
            float resting=Mathf.Asin(Mathf.Clamp((floor-end.y)/lower,-1,1));
            float wanted=Mathf.Max(0,resting-natural);
            // A paw lifting straight over a resting elbow frees it within
            // a few milliseconds, and the shoulder darted after it. Raise
            // the elbow at once, but let it settle back over a few frames.
            foldAngle[i]=snap || wanted>=foldAngle[i] ? wanted
                : Mathf.Min(Settle(foldAngle[i],wanted,22,dt),.5f*Mathf.PI-natural);
            if (foldAngle[i]>0)
            {
                float angle=natural+foldAngle[i];
                var flat=Vector3.ProjectOnPlane(joint-end,Vector3.up).normalized;
                var bent=end+lower*(Mathf.Sin(angle)*Vector3.up+Mathf.Cos(angle)*flat);
                anchor+=bent-joint;
                joint=bent;
            }
            // A raised leg points nearly opposite to its bind pose, where the
            // shortest turn can go either way round and wring the skin. Bend
            // each bone on from the one above it instead.
            var above=Quaternion.FromToRotation(knee[i]-shoulder[i],joint-anchor);
            Quaternion Bend(Vector3 bind,Vector3 now)
            {
                var alone=Quaternion.FromToRotation(bind,now);
                if (splay<=0) return alone;
                above=Quaternion.FromToRotation(above*bind,now)*above;
                return Quaternion.Slerp(alone,above,splay);
            }
            Place(thighs[i],anchor,above);
            Place(shins[i],joint,Bend((rear?heel[i-2]:foot[i])-knee[i],end-joint));
            if (rear) Place(hocks[i-2],end,Bend(foot[i]-heel[i-2],target-end));
            Place(paws[i],target,Quaternion.Euler(toe,twist,0));
        }

        void Tail(Pose p, float t, float dt, float walk, float sway, float sleep, float sit, float rub, float hunt, float wiggle)
        {
            // The hips can spring up in a fifth of a second. The tail is
            // long and unrolls behind them at its own pace.
            float wrapGoal=p.OnCounter ? 0 : Mathf.Max(sleep,sit)*(1-.7f*affection)*(1-legProximity);
            tailWrap=posed ? Mathf.SmoothDamp(tailWrap,wrapGoal,ref wrapSpeed,wrapGoal>tailWrap ? .19f : .26f,9,dt) : wrapGoal;
            float curl=Mathf.Clamp01(tailWrap);
            float tight = p.OnBlanket || p.OnCounter ? 1 : 0;
            if (p.Jumping)
            {
                tight = p.Height < 0 ? 1-Ease(p.Flight*2) : Ease(p.Flight*2-1);
                if (p.Act == Activity.Bell) tight += Ease(p.Flight*2-1);
            }
            float high = Mathf.Clamp01(.57f+.25f*legProximity+.32f*walk+.42f*affection+.22f*alert-.49f*p.Hop
                +mood.Fond*(.12f+.25f*alert)+.12f*mood.Lively-.3f*mood.Weary-.6f*mood.Wary);
            float free=(1-tight)*(1-legProximity)*(1-curl);
            float relaxed=free*walk*(1-hunt)*(1-p.Run);
            float bed=p.OnBlanket ? p.Rest*(1-affection)*(1-hunt) : 0;
            float busy=1+.7f*mood.Lively-.35f*mood.Weary;
            // Long periods of stillness between small sweeps and tip flicks.
            float sweep=.56f+.34f*Mathf.Sin(t*.91f)+.1f*Mathf.Sin(t*1.71f);
            float beat=2.17f*t+.66f*Mathf.Sin(1.35f*t);
            // Slope down from wherever the rump has put the base, so that
            // the rest of a curled tail lies along the ground.
            float drop=Mathf.Clamp((Root.InverseTransformPoint(tail[0].position).y-.048f)*546,-6,55);
            float seat=Mathf.Max(sit,sleep)*(1-curl);
            float tilt = 0;
            for (int i=0; i<tail.Length; i++)
            {
                float k = i/(float)(tail.Length-1);
                float wave = sweep*Mathf.Sin(beat-i*.31f);
                float age=t-.036f*i;
                float window=Mathf.Floor(age/4.7f);
                age-=window*4.7f+3.2f*Mathf.Repeat(.19f+window*.618034f,1);
                float tip=busy*(Accent(age,0,.19f,.73f)-.31f*Accent(age,.5f,.8f,1.21f));
                float raised = i==0 ? 28+26*high : i<7 ? 4+4*high : -13+wave*3;
                tilt += Mathf.Lerp(raised,i==0 ? 79 : i<6 ? 5 : -8+wave*3,tight);
                float down = i<3 ? -drop : i<6 ? -.4f*drop : i<9 ? -2 : 1+wave*4;
                float around = i<6 ? -47-19*i : -161-6*(i-6)+wave*6;
                // Descend outside the haunch, then follow the front of
                // the curled body. Only the very tip stirs in a deep nap.
                down=Mathf.Lerp(down,i<9 ? down : 1,sleep);
                around=Mathf.Lerp(around,i<5 ? -67-15*i : -147-7*(i-5)+4*tip,sleep);
                float yaw = ((19-8*p.Run)*wave+9*sway+11*rub+(15+19*k)*trail+29*k*k*tip)*(1-.82f*tight);
                yaw+=rubWeight*(16+44*k*k);
                tilt+=3.1f*Mathf.Abs(rubWeight)*(i<5?1:-1);
                float lag = posed ? 1-Mathf.Exp(-dt/(.038f+.109f*k)) : 1;
                yaw += ((32-23*p.Run)*Mathf.Sin(14*t-i*.42f)*k*k*hunt+11*wiggle)*(1-tight);
                float pitch = tilt-(69*hunt+36*p.Run*(1-hunt))*(1-tight)+(18*tip+10*jolt)*k*k-19*p.Hop-15*p.Gather+11*p.Crouch;
                // An upright tail still leaves along the spine and curves up.
                // A lowered rump points the base down, so it has further to turn.
                float standing=tight*(i==0 ? 34 : i==1 ? 16 : i==2 ? 5 : 0);
                float seated=i==0 ? 36+27*tight : i==1 ? 24+14*tight : i==2 ? 12+4*tight : i==3 ? 5 : 0;
                pitch-=Mathf.Lerp(standing,seated,seat);
                // Tuck the tail forward clear of the samovar on the last take-off.
                if (p.Act == Activity.Bell) pitch += (20+31*k)*Mathf.Min(1,.3f+.35f*i)*Ease((1.23f-p.Remaining)/.6f)*tight;
                // A walking tail sweeps back from the hips, then hooks up
                // at the tip. A chase stretches the length out for balance.
                float hook=Ease((k-.18f)/.69f);
                pitch+=relaxed*(-35+32*hook+15*wave);
                // Let the base lower as the nose drops, with a loose tip.
                pitch-=free*sniffWeight*p.TrailSniff*(28-19*hook);
                // On the narrow blanket keep the base close and let the
                // tip drape to one side through the yawn and stretch.
                pitch-=bed*(18+37*hook-9*wave);
                yaw-=bed*(28+36*k+13*wave);
                pitch-=free*p.Run*(13-7*wave);
                // Raise the tail into a soft hook on open ground. Keep the
                // existing clearance near boots, the counter and the blanket.
                pitch=Mathf.Lerp(pitch,49+44*Ease(2*k)+(61+8*wave)*Ease((k-.59f)/.41f),affection*free);
                yaw+=free*(.24f+.73f*k)*tailTurn;
                float roll=free*(1-hunt)*(11*wave+15*k*tip-12*sway+14*trail);
                tailPitch[i] = Mathf.Lerp(tailPitch[i],Mathf.Lerp(pitch,down,curl),lag);
                tailYaw[i] = Mathf.Lerp(tailYaw[i],Mathf.Lerp(yaw,around,curl)+gesture.Tail*k*k,lag);
                tailRoll[i] = Mathf.Lerp(tailRoll[i],roll,lag);
                tail[i].rotation = Root.rotation*Quaternion.AngleAxis(tailRoll[i],Vector3.forward)
                    *Quaternion.Euler(tailPitch[i],tailYaw[i],0)*tailBind[i];
            }
        }
    }
}
