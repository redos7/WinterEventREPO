using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
namespace StarlightCabaret
{
    [DefaultExecutionOrder(15600)]
    internal sealed class DrinkPresentation : MonoBehaviour { internal CabaretDrinks Drinks;void LateUpdate(){Drinks?.Frame();} }
    // The drinks on the tables. On the Event Server each is a thing of the world (Server/src/drinks.rs): taken
    // with the game's own grab, carried, set down, knocked over, thrown. This only shows what the server says:
    // the vessel rides the server's prop, what is in it goes down sip by sip (a liquid: DrinkLiquid), and a drink
    // that leaves its cup (poured out, knocked over, or thrown at somebody) is seen and heard to.
    internal sealed class CabaretDrinks : IDisposable
    {
        internal static readonly string[] Names={"Cocoa with marshmallows","Heart latte","Lemon tea","Mulled wine","Sparkling wine","Cranberry cocktail"};
        internal static readonly string[] Russian={"Какао с маршмеллоу","Латте","Чай с лимоном","Глинтвейн","Игристое","Клюквенный коктейль"};
        // What is in each: its colour, how high it stands in the vessel and how wide (metres, the model's own), and where the vessel's axis is.
        static readonly Color[] Liquid={new Color(.33f,.20f,.13f),new Color(.70f,.53f,.37f),new Color(.74f,.47f,.12f),new Color(.42f,.05f,.10f),new Color(.93f,.84f,.52f),new Color(.72f,.09f,.24f)};
        static readonly Vector3[] Surface={new Vector3(.002f,.136f,.055f),new Vector3(-.021f,.147f,.105f),new Vector3(-.017f,.123f,.080f),new Vector3(-.001f,.134f,.047f),new Vector3(-.001f,.222f,.029f),new Vector3(0,.158f,.054f)};
        readonly VenueModel hall;
        readonly Transform[] places;
        readonly Vector3[] homes;
        readonly Quaternion[] rotations;
        readonly GameObject[] vessels;readonly DrinkLiquid[] liquids;
        readonly int[] riding,spilt;
        readonly DrinkModels models=new DrinkModels();
        readonly List<UnityEngine.Object> owned=new List<UnityEngine.Object>();
        readonly List<Spill> spills=new List<Spill>();
        AudioClip splashSound,pourSound;
        float held=-1,wetUntil;int wetKind;bool thrown;
        // The holder's own spill, shown the moment the cup in hand tips past the server's limit (Server/src/drinks.rs:
        // CUP_SPILL_UP); the server's word that follows is not shown a second time.
        const float CupSpillUp=.4f;readonly float[] predictedAt;readonly int[] tipped;
        // The stall's stock: one cup of each kind after the tables' thirty (Server/src/drinks.rs).
        internal const int Stock=6;readonly Texture2D[] pictures=new Texture2D[Stock];int boughtKind=-1;float boughtAt=-10;
        // The host's gift cups follow the stall's: two of each kind (Server/src/festive_gifts.rs), shown only while out.
        internal const int GiftCups=12;static CabaretDrinks live;
        internal static Texture2D DrinkPicture(int kind)=>live!=null&&kind>=0&&kind<Stock?live.Picture(kind):null;
        internal CabaretDrinks(VenueModel hall)
        {
            this.hall=hall;
            places=hall.Root.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("Place ",StringComparison.Ordinal)).OrderBy(t=>t.name).ToArray();
            if(places.Length!=30)throw new InvalidOperationException("Expected thirty tabletop drinks");
            homes=places.Select(t=>t.position).ToArray();rotations=places.Select(t=>t.rotation).ToArray();vessels=new GameObject[places.Length+Stock+GiftCups];
            riding=Enumerable.Repeat(-1,vessels.Length).ToArray();spilt=Enumerable.Repeat(-1,vessels.Length).ToArray();live=this;
            for(int i=0;i<places.Length;i++) {vessels[i]=models.Create(i%6,places[i]);places[i].GetComponent<MeshFilter>().sharedMesh=null;places[i].GetComponent<Renderer>().enabled=false;}
            // The stall's cups have no place of their own here: they are shown where the server has them, and not at all without it.
            for(int k=0;k<Stock+GiftCups;k++){vessels[places.Length+k]=models.Create(k%6,hall.Root.transform);vessels[places.Length+k].SetActive(false);}
            liquids=vessels.Select(v=>v.GetComponent<DrinkLiquid>()).ToArray();predictedAt=Enumerable.Repeat(-10f,vessels.Length).ToArray();tipped=new int[vessels.Length];
        }
        // ---- what the server says, shown
        internal void Frame()
        {
            var state=NativeCabaretClient.Drinks;bool live=state!=null&&state.Count>=places.Length&&state[0] is JObject first&&first["prop"]!=null;
            for(int i=0;i<vessels.Length;i++)
            {
                var vessel=vessels[i];if(!vessel)continue;
                var d=live&&i<state.Count?state[i]:null;int prop=(int?)d?["prop"]??-1;
                float height=0;var root=prop>=0?NativeProps.Claim(prop,out height):null;
                if(root)
                {
                    // The vessel stands in the server's cylinder: its foot on the cylinder's foot, its axis on the cylinder's.
                    if(riding[i]!=prop||vessel.transform.parent!=root)
                    {
                        riding[i]=prop;float foot=vessel.GetComponent<MeshFilter>().sharedMesh.bounds.min.y;var s=Surface[i%6];
                        vessel.transform.SetParent(root,false);vessel.transform.localPosition=new Vector3(-s.x,-height/2-foot,0);vessel.transform.localRotation=Quaternion.identity;
                    }
                    vessel.SetActive(root.gameObject.activeInHierarchy);
                }
                else if(i>=places.Length){if(vessel.activeSelf)vessel.SetActive(false);riding[i]=-1;}
                else if(vessel.transform.parent!=places[i])
                {
                    // No server (a visit hosted by a player) or the props are not there yet: the cup stands at its place.
                    riding[i]=-1;float foot=vessel.GetComponent<MeshFilter>().sharedMesh.bounds.min.y;
                    vessel.transform.SetParent(places[i],false);vessel.transform.localPosition=Vector3.up*(-.01f-foot);vessel.transform.localRotation=Quaternion.identity;vessel.SetActive(true);
                }
                int count=(int?)d?["spilt"]??0;
                bool newSpill=d!=null&&spilt[i]>=0&&count>spilt[i];
                int sips=(int?)d?["sips"]??3;
                // Older worlds have the event counter but no cause for an already-empty cup.
                bool emptyBySpill=(bool?)d?["spilled_empty"]??(sips==0&&(newSpill||liquids[i].SpilledEmpty));
                liquids[i].SetContents(sips,emptyBySpill,d!=null&&spilt[i]<0);
                bool inHand=root&&prop>=0&&prop==NativeProps.InHand;liquids[i].Held=inHand;
                if(inHand&&sips>0&&!liquids[i].SpilledEmpty&&!liquids[i].Predicted&&Time.unscaledTime-predictedAt[i]>2f)
                {
                    // Only a tip is foreseen (the hand's pose is this client's own, so its tilt is what the server will
                    // have, a little past the line for safety); a swing too fast is left to the server, whose cup's
                    // speed is not the eased one seen here.
                    var v=liquids[i].Velocity;tipped[i]=vessel.transform.up.y<CupSpillUp-.04f?tipped[i]+1:0;
                    if(tipped[i]>=2)
                    {
                        var mouth=liquids[i].Mouth(out var pour);predictedAt[i]=Time.unscaledTime;liquids[i].PredictSpill();
                        Splash(i%6,mouth,v+pour*.7f,false);
                    }
                }
                if(newSpill&&d["spill"] is JArray where&&where.Count==6)
                {
                    bool flung=(bool?)d["thrown"]==true;var hit=d["hit"] as JArray;
                    var at=new Vector3((float)where[0],(float)where[1],(float)where[2]);var way=new Vector3((float)where[3],(float)where[4],(float)where[5]);
                    // A world of 2.25 sends the drink's own velocity as it leaves (its cup's, and the pour's); an older one a direction.
                    var velocity=way.magnitude>1.05f?way:way.normalized*(flung?5.4f:1.2f);
                    // The drink flies on with its cup: by the time the word comes, the cup is further along. It leaves from
                    // where the cup is now, at the cup's pace if that is the faster.
                    if(vessel&&vessel.activeInHierarchy&&velocity.sqrMagnitude>4f){var cupPace=liquids[i].Velocity;if(cupPace.sqrMagnitude>velocity.sqrMagnitude*.25f){at=liquids[i].Mouth(out _);velocity=cupPace;}}
                    if(Time.unscaledTime-predictedAt[i]>2f)Splash(i%6,at,velocity,flung);
                    if(hit!=null&&hit.Any(a=>(int)a==CabaretNetwork.Actor)){wetUntil=Time.unscaledTime+1.6f;wetKind=i%6;try{GameDirector.instance.CameraShake.Shake(2.5f,.35f);GameDirector.instance.CameraImpact.Shake(1.5f,.1f);}catch(Exception){}}
                }
                if(d!=null)spilt[i]=count;else spilt[i]=-1;
            }
            // In the face: the world goes the colour of the drink for a moment.
            if(Time.unscaledTime<wetUntil){try{var c=Liquid[wetKind];PostProcessing.Instance.VignetteOverride(new Color(c.r*.6f,c.g*.6f,c.b*.6f),.75f,.35f,3f,2f,.1f,hall.Root);}catch(Exception){}}
            for(int k=spills.Count-1;k>=0;k--)if(!spills[k].Tick()){spills[k].Dispose();spills.RemoveAt(k);}
            models.Frame();
        }
        // ---- a drink out of its cup: drops in the air, a splash to hear, a puddle that dries
        // A drink leaving its cup: drops that fly as streaks, come down where the world is (floor, table, wall,
        // snow), stay there as spatter round a pool, and dry. One mesh; it moves for a second and a half and
        // then only fades.
        sealed class Spill
        {
            const int Drops=96,Pools=7,Quads=Drops+Pools;const float Life=26f,Flight=1.7f;
            readonly GameObject root;readonly Mesh mesh;readonly Material paint;
            readonly Vector3[] from,way,landed,normal,at;readonly float[] size,lands,turn;readonly bool[] stays;readonly Color32[] tint;
            readonly float born;readonly Color wet;Color stain;float settled=-1,life=Life;
            readonly float[] delay;
            internal Spill(CabaretDrinks owner,Color colour,Vector3 origin,Vector3 velocity,bool flung)
            {
                born=Time.time;
                // In the air a liquid catches the light; lying, it is darker than it was in the cup.
                // (Drawn unlit: as dark as the lit room makes a drink of that colour, not as bright as its paint.)
                wet=Color.Lerp(colour,Color.white,.06f)*.8f;wet.a=1;stain=colour*.46f;stain.a=1;
                float pace=velocity.magnitude,spread=flung?.16f:.3f;var forward=pace>.03f?velocity/pace:Vector3.down;
                from=new Vector3[Quads];way=new Vector3[Quads];landed=new Vector3[Quads];normal=new Vector3[Quads];at=new Vector3[Quads*4];size=new float[Quads];lands=new float[Quads];turn=new float[Quads];stays=new bool[Quads];tint=new Color32[Quads*4];delay=new float[Quads];
                var random=new System.Random(unchecked((int)(origin.x*977+origin.z*131+born*17)));float R(float a,float b)=>a+(float)random.NextDouble()*(b-a);
                Vector3 pool=Vector3.zero,poolUp=Vector3.up;int pooled=0;bool snow=false;
                for(int i=0;i<Drops;i++)
                {
                    // Poured, it leaves the lip as a stream over half a second; flung, all at once as a sheet that breaks up.
                    delay[i]=flung?R(0,.06f):(float)i/Drops*.55f;
                    from[i]=origin+(flung?new Vector3(R(-.03f,.03f),R(-.015f,.03f),R(-.03f,.03f)):new Vector3(R(-.006f,.006f),R(-.004f,.004f),R(-.006f,.006f)));
                    // It goes on with the velocity it left with (the cup's): most of it in one body, a third breaking off round it.
                    float wide=(i%3==0?spread*1.7f:spread*.6f)*Mathf.Max(pace,.8f);
                    way[i]=velocity*R(.82f,1.06f)+new Vector3(R(-wide,wide),R(-wide*.5f,wide*.7f),R(-wide,wide));size[i]=flung?R(.010f,.03f):R(.005f,.012f);turn[i]=R(0,6.283f);
                    // Where it comes down: along its own arc, against whatever is there. A drop that meets
                    // something that moves (a player, a prop) is gone; on the world it stays as a spot.
                    lands[i]=delay[i]+Flight;landed[i]=Arc(i,Flight);normal[i]=Vector3.up;
                    const float step=.07f;var a=from[i];
                    for(float t=step;t<=Flight+.001f;t+=step)
                    {
                        var b=Arc(i,t);var d=b-a;float far=d.magnitude;
                        // (Leaving with its cup, it does not land on the cup it left: a thing that moves is no obstacle at first.)
                        if(far>1e-4f&&Physics.Raycast(a,d/far,out var hit,far,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&!(hit.rigidbody&&t<.25f))
                        {
                            lands[i]=delay[i]+t-step+step*(hit.distance/far);landed[i]=hit.point+hit.normal*.012f;normal[i]=hit.normal;stays[i]=!hit.rigidbody;
                            if(stays[i]&&!snow&&hit.collider.GetComponent<CabaretGround>() is CabaretGround g&&g.At(hit.point)==Materials.Type.Snow)snow=true;
                            if(stays[i]&&hit.normal.y>.6f){pool+=hit.point;pooled++;}
                            break;
                        }
                        a=b;
                    }
                }
                // The pool lies where most of it came down, a few blots that run into one another.
                if(pooled>0)pool/=pooled;else{pool=origin+forward*.4f;if(Physics.Raycast(pool+Vector3.up*.3f,Vector3.down,out var under,6f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))pool=under.point;else pooled=-1;}
                var along=new Vector3(forward.x,0,forward.z);along=along.sqrMagnitude>.001f?along.normalized:Vector3.forward;var across=Vector3.Cross(Vector3.up,along);
                for(int i=Drops;i<Quads;i++)
                {
                    int k=i-Drops;float reach=flung?.42f:.16f;
                    var spot=pool+along*R(-reach,reach)+across*R(-reach*.45f,reach*.45f);
                    if(pooled>=0&&Physics.Raycast(spot+Vector3.up*.25f,Vector3.down,out var ground,.6f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&!ground.rigidbody&&ground.normal.y>.6f){stays[i]=true;landed[i]=ground.point+ground.normal*(.010f+k*.0006f);normal[i]=ground.normal;}
                    size[i]=(flung?R(.13f,.24f):R(.10f,.17f))*(k==0?1.35f:1f);turn[i]=R(0,6.283f);lands[i]=flung?R(.3f,.55f):R(.15f,.4f);
                }
                // On snow a drink does not lie as a pool: it soaks in and melts a tinted mark, darker and duller, that
                // lasts longer than a pool on a floor takes to dry.
                if(snow){stain=Color.Lerp(colour,new Color(.42f,.46f,.56f),.3f);stain.a=1;life=Life*1.8f;}
                root=new GameObject("Spilt drink");root.transform.SetParent(owner.hall.Root.transform,true);
                paint=new Material(Shader.Find("Sprites/Default")){mainTexture=owner.Drop(),renderQueue=3010};
                var uv=new Vector2[Quads*4];var tris=new int[Quads*12];
                for(int i=0;i<Quads;i++){int v=i*4,t=i*12;uv[v]=new Vector2(0,0);uv[v+1]=new Vector2(1,0);uv[v+2]=new Vector2(1,1);uv[v+3]=new Vector2(0,1);tris[t]=v;tris[t+1]=v+2;tris[t+2]=v+1;tris[t+3]=v;tris[t+4]=v+3;tris[t+5]=v+2;tris[t+6]=v;tris[t+7]=v+1;tris[t+8]=v+2;tris[t+9]=v;tris[t+10]=v+2;tris[t+11]=v+3;}
                mesh=new Mesh{name="Drink drops"};mesh.MarkDynamic();mesh.vertices=at;mesh.uv=uv;mesh.colors32=tint;mesh.triangles=tris;mesh.bounds=new Bounds(origin,Vector3.one*30);
                var drops=new GameObject("Drops");drops.transform.SetParent(root.transform,false);drops.AddComponent<MeshFilter>().sharedMesh=mesh;var dr=drops.AddComponent<MeshRenderer>();dr.sharedMaterial=paint;dr.shadowCastingMode=ShadowCastingMode.Off;dr.receiveShadows=false;
                // Named for whoever looks for it (where the pool lies); the pool is part of the same mesh.
                var named=new GameObject("Puddle").transform;named.SetParent(root.transform,false);named.position=pooled>0?pool:origin;
                Landed=pooled>0?pool:(Vector3?)null;Count=pooled;
            }
            /// Where the pool lies, if any of it reached the ground, and how many drops did.
            internal readonly Vector3? Landed;internal readonly int Count;
            Vector3 Arc(int i,float t)=>from[i]+way[i]*t+Vector3.down*(.5f*9.81f*t*t);
            void Flat(int i,float half,Color c)
            {
                // A spot lying on what it hit, turned its own way.
                var n=normal[i];var x=Vector3.Cross(n,Mathf.Abs(n.y)<.9f?Vector3.up:Vector3.right).normalized;var y=Vector3.Cross(n,x);
                float cs=Mathf.Cos(turn[i]),sn=Mathf.Sin(turn[i]);var u=(x*cs+y*sn)*half;var w=(y*cs-x*sn)*half;int v=i*4;var p=landed[i];
                at[v]=p-u-w;at[v+1]=p+u-w;at[v+2]=p+u+w;at[v+3]=p-u+w;Color32 c32=c;tint[v]=tint[v+1]=tint[v+2]=tint[v+3]=c32;
            }
            void Gone(int i){int v=i*4;at[v]=at[v+1]=at[v+2]=at[v+3]=Vector3.zero;}
            internal bool Tick()
            {
                float age=Time.time-born;if(age>life||!root)return false;
                float dry=Mathf.Clamp01((life-age)/9f);
                // Once everything lies, it only dries: the mesh is touched four times a second.
                if(age>Flight+.9f){if(Time.time<settled)return true;settled=Time.time+.25f;}
                var cam=Camera.main;Vector3 eye=cam?cam.transform.position:Vector3.zero;
                for(int i=0;i<Drops;i++)
                {
                    if(age<delay[i]){Gone(i);continue;}
                    if(age>=lands[i])
                    {
                        if(!stays[i]){Gone(i);continue;}
                        // The spot spreads for a moment as the drop flattens.
                        float spread=Mathf.Clamp01((age-lands[i])/.12f);Flat(i,size[i]*(1f+1.2f*spread),new Color(stain.r,stain.g,stain.b,.5f*dry));continue;
                    }
                    // In the air a drop is a streak along the way it goes, facing the eye.
                    float a2=age-delay[i];var p=Arc(i,a2);var v3=way[i]+Vector3.down*(9.81f*a2);float speed=v3.magnitude;var dir=speed>.01f?v3/speed:Vector3.down;
                    var side=Vector3.Cross(dir,eye-p);side=side.sqrMagnitude>1e-8f?side.normalized*size[i]:Vector3.right*size[i];var back=dir*(size[i]+speed*.022f);
                    int v=i*4;at[v]=p-side-back;at[v+1]=p+side-back;at[v+2]=p+side+dir*size[i];at[v+3]=p-side+dir*size[i];
                    Color32 c=new Color(wet.r,wet.g,wet.b,.8f);tint[v]=tint[v+1]=tint[v+2]=tint[v+3]=c;
                }
                for(int i=Drops;i<Quads;i++)
                {
                    if(!stays[i]||age<lands[i]){Gone(i);continue;}
                    float grown=Mathf.Clamp01((age-lands[i])/.7f);grown=1-(1-grown)*(1-grown);
                    Flat(i,size[i]*grown,new Color(stain.r,stain.g,stain.b,.72f*dry));
                }
                mesh.vertices=at;mesh.colors32=tint;
                return true;
            }
            internal void Dispose(){if(root)UnityEngine.Object.Destroy(root);if(mesh)UnityEngine.Object.Destroy(mesh);if(paint)UnityEngine.Object.Destroy(paint);}
        }
        Texture2D drop;
        Texture2D Drop()
        {
            if(drop)return drop;drop=new Texture2D(32,32,TextureFormat.RGBA32,true){name="Drink drop",wrapMode=TextureWrapMode.Clamp};owned.Add(drop);var px=new Color32[32*32];
            for(int y=0;y<32;y++)for(int x=0;x<32;x++){float d=Mathf.Sqrt((x-15.5f)*(x-15.5f)+(y-15.5f)*(y-15.5f))/15.5f;px[y*32+x]=new Color(1,1,1,Mathf.Clamp01((1-d)*3f));}
            drop.SetPixels32(px);drop.Apply(true,true);return drop;
        }
        // A splash and a pour, made here: a burst of noise through a closing filter, and a thinner trickle.
        AudioClip Noise(string name,float seconds,float bright,float attack)
        {
            int rate=44100,n=(int)(rate*seconds);var data=new float[n];var random=new System.Random(name.GetHashCode());float low=0,band=0;
            for(int i=0;i<n;i++)
            {
                float t=i/(float)rate,white=(float)random.NextDouble()*2-1;
                float cutoff=Mathf.Lerp(bright,.03f,Mathf.Clamp01(t/seconds*1.4f));low+=(white-low)*cutoff;band+=(low-band)*.5f;
                float envelope=Mathf.Clamp01(t/attack)*Mathf.Exp(-t*(4.2f/seconds));
                data[i]=Mathf.Clamp((low-band*.35f)*envelope*2.6f,-1,1);
            }
            var clip=AudioClip.Create(name,n,1,rate,false);clip.SetData(data,0);owned.Add(clip);return clip;
        }
        void Splash(int kind,Vector3 at,Vector3 velocity,bool flung)
        {
            try
            {
                if(spills.Count>=12){spills[0].Dispose();spills.RemoveAt(0);}
                var spill=new Spill(this,Liquid[kind],at,velocity,flung);spills.Add(spill);
                Debug.Log("[Starlight Cabaret] Drink spilt at "+at.ToString("F2")+" going "+velocity.ToString("F1")+(flung?", flung":"")+": "+spill.Count+" drops on the ground"+(spill.Landed.HasValue?", pool "+Vector3.Distance(at,spill.Landed.Value).ToString("F2")+" m off":""));
                if(!splashSound){splashSound=Noise("Drink splash",.55f,.55f,.004f);pourSound=Noise("Drink pour",.8f,.22f,.05f);}
                var voice=new GameObject("Drink splash").AddComponent<AudioSource>();voice.transform.SetParent(hall.Root.transform,true);voice.transform.position=at;
                voice.clip=flung?splashSound:pourSound;voice.spatialBlend=1;voice.minDistance=1.2f;voice.maxDistance=16;voice.rolloffMode=AudioRolloffMode.Linear;voice.volume=flung?.75f:.5f;voice.pitch=UnityEngine.Random.Range(.92f,1.1f);
                var like=PlayerAvatar.instance?PlayerAvatar.instance.GetComponentInChildren<AudioSource>(true):null;if(like)voice.outputAudioMixerGroup=like.outputAudioMixerGroup;
                voice.Play();UnityEngine.Object.Destroy(voice.gameObject,1.5f);
            }
            catch(Exception e){Debug.LogWarning("[Starlight Cabaret] Drink splash: "+e.GetType().Name+" "+e.Message);}
        }
        // A tap takes a sip. Holding the key throws the cup, whose tilt and speed can spill it.
        // On 2.17 worlds the same hold throws the contents directly.
        const float SipWindow=.45f;
        internal bool Use(PlayerController pc,bool input,bool pressed,KeyCode key,out string hint)
        {
            hint="";var state=NativeCabaretClient.Drinks;
            if(state==null||state.Count<places.Length||!input)return false;
            int hand=NativeProps.InHand,mine=-1;
            if(hand>=0)for(int i=0;i<state.Count&&i<vessels.Length;i++)if((int?)state[i]["prop"]==hand){mine=i;break;}
            if(mine<0){held=-1;return false;}
            int sips=(int?)state[mine]["sips"]??0;
            if(PropThrow.Available)
            {
                var gesture=PropThrow.Hand(input,key,sips>0?SipWindow:0);
                if(gesture==PropThrow.Gesture.Tap&&sips>0)NativeCabaretClient.Drink("drink_sip",mine);
                hint=Russian[mine%6]+(gesture==PropThrow.Gesture.Gathering?"  •  "+PropThrow.Gathering(key):sips>0?"  •  "+key+": глоток (осталось "+sips+")  •  держать "+key+": бросить":"  •  пусто  •  держать "+key+": бросить");
                return true;
            }
            hint=Russian[mine%6]+(sips>0?"  •  "+key+": глоток (осталось "+sips+")  •  держать "+key+": выплеснуть":"  •  пусто — на столе наполнится снова");
            if(sips<=0){held=-1;return true;}
            if(Input.GetKeyDown(key)){held=Time.unscaledTime;thrown=false;}
            if(held>=0&&!thrown&&Input.GetKey(key)&&Time.unscaledTime-held>.45f){thrown=true;NativeCabaretClient.Drink("drink_splash",mine);}
            if(held>=0&&Input.GetKeyUp(key)){if(!thrown)NativeCabaretClient.Drink("drink_sip",mine);held=-1;}
            return true;
        }
        // ---- the market stall: a token for a cup of one's choice, set on the counter
        internal bool StallCupInHand(int kind){var state=NativeCabaretClient.Drinks;int i=places.Length+kind;return state!=null&&i<state.Count&&((int?)state[i]["owner"]??0)!=0;}
        internal void Bought(int kind){boughtKind=kind;boughtAt=Time.unscaledTime;}
        internal bool Stall(PlayerController pc,bool pressed,KeyCode key,out string hint)
        {
            hint="";var state=NativeCabaretClient.Drinks;
            if(!hall.Stall.HasValue||state==null||state.Count<places.Length+Stock||!Camera.main||!NativeCabaretClient.Implements("stall"))return false;
            var counter=hall.Root.transform.TransformPoint(hall.Stall.Value);var hut=hall.Root.transform.TransformPoint(hall.StallHut);
            var to=counter-pc.rb.position;to.y=0;if(to.magnitude>2.3f)return false;
            // Facing the stall, not walking past with one's back to it.
            var eye=Camera.main.transform;var toward=hut-eye.position;toward.y=0;var looking=eye.forward;looking.y=0;
            if(Vector3.Dot(looking.normalized,toward.normalized)<.45f)return false;
            if(Time.unscaledTime-boughtAt<6f&&boughtKind>=0){hint=Russian[boughtKind]+" — на прилавке, берите";return true;}
            int tokens=NativeCabaretClient.Tokens;
            hint=key+"   Лавка: напитки и праздник   •   у вас "+MapCoins.Count(tokens);
            if(pressed&&!CabaretStallMenu.Shown)CabaretStallMenu.Open(this);
            return true;
        }
        // A picture of a vessel for the stall's bill of fare, taken once from the model itself.
        internal Texture2D Picture(int kind)
        {
            if(pictures[kind])return pictures[kind];
            GameObject stage=null;RenderTexture target=null;var before=RenderTexture.active;
            try
            {
                stage=new GameObject("Stall picture stage");stage.transform.position=hall.Root.transform.position+Vector3.down*300f;
                var vessel=models.Create(kind,stage.transform);var bounds=vessel.GetComponent<MeshFilter>().sharedMesh.bounds;var centre=vessel.transform.TransformPoint(bounds.center);
                var lamp=new GameObject("Lamp").AddComponent<Light>();lamp.transform.SetParent(stage.transform,false);lamp.type=LightType.Directional;lamp.intensity=1.5f;lamp.color=new Color(1f,.93f,.82f);lamp.shadows=LightShadows.None;lamp.transform.rotation=Quaternion.Euler(38,-32,0);
                var cam=new GameObject("Camera").AddComponent<Camera>();cam.transform.SetParent(stage.transform,false);cam.enabled=false;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(0,0,0,0);
                cam.orthographic=true;cam.orthographicSize=Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z)*.62f;cam.nearClipPlane=.02f;cam.farClipPlane=4;cam.allowHDR=false;cam.allowMSAA=false;
                cam.transform.position=centre+new Vector3(.38f,.34f,-.86f).normalized*1.5f;cam.transform.LookAt(centre);
                target=RenderTexture.GetTemporary(192,192,24,RenderTextureFormat.ARGB32);cam.targetTexture=target;cam.Render();
                RenderTexture.active=target;var picture=new Texture2D(192,192,TextureFormat.RGBA32,false){name="Stall picture "+kind,wrapMode=TextureWrapMode.Clamp};
                picture.ReadPixels(new Rect(0,0,192,192),0,0);picture.Apply();cam.targetTexture=null;owned.Add(picture);pictures[kind]=picture;
            }
            catch(Exception e){Debug.LogWarning("[Starlight Cabaret] Stall picture "+kind+": "+e.GetType().Name+" "+e.Message);}
            finally{RenderTexture.active=before;if(target)RenderTexture.ReleaseTemporary(target);if(stage)UnityEngine.Object.DestroyImmediate(stage);}
            return pictures[kind];
        }
        public void Dispose(){if(live==this)live=null;models.Dispose();foreach(var s in spills)s.Dispose();spills.Clear();foreach(var o in owned)if(o)UnityEngine.Object.Destroy(o);owned.Clear();}
    }
}
