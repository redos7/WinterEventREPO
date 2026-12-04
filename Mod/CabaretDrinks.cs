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
    // the vessel rides the server's prop, an emptied cup looks empty, and a drink that leaves its cup (poured
    // out, knocked over, or thrown at somebody) is seen and heard to.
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
        readonly GameObject[] vessels,empties;
        readonly int[] riding,spilt;
        readonly DrinkModels models=new DrinkModels();
        readonly List<UnityEngine.Object> owned=new List<UnityEngine.Object>();
        readonly List<Spill> spills=new List<Spill>();
        Material wet,dark;Mesh disc;AudioClip splashSound,pourSound;
        float held=-1,wetUntil;int wetKind;bool thrown;
        // The stall's stock: one cup of each kind after the tables' thirty (Server/src/drinks.rs).
        internal const int Stock=6;readonly Texture2D[] pictures=new Texture2D[Stock];int boughtKind=-1;float boughtAt=-10;
        internal CabaretDrinks(VenueModel hall)
        {
            this.hall=hall;
            places=hall.Root.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("Place ",StringComparison.Ordinal)).OrderBy(t=>t.name).ToArray();
            if(places.Length!=30)throw new InvalidOperationException("Expected thirty tabletop drinks");
            homes=places.Select(t=>t.position).ToArray();rotations=places.Select(t=>t.rotation).ToArray();vessels=new GameObject[places.Length+Stock];empties=new GameObject[places.Length+Stock];
            riding=Enumerable.Repeat(-1,places.Length+Stock).ToArray();spilt=Enumerable.Repeat(-1,places.Length+Stock).ToArray();
            for(int i=0;i<places.Length;i++) {vessels[i]=models.Create(i%6,places[i]);places[i].GetComponent<MeshFilter>().sharedMesh=null;places[i].GetComponent<Renderer>().enabled=false;}
            // The stall's cups have no place of their own here: they are shown where the server has them, and not at all without it.
            for(int k=0;k<Stock;k++){vessels[places.Length+k]=models.Create(k,hall.Root.transform);vessels[places.Length+k].SetActive(false);}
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
                bool empty=d!=null&&(int?)d["sips"]==0;
                if(empty&&!empties[i])empties[i]=Empty(i,vessel.transform);
                if(empties[i]&&empties[i].activeSelf!=empty)empties[i].SetActive(empty);
                // A drink that has left its cup since the last look.
                int count=(int?)d?["spilt"]??0;
                if(d!=null&&spilt[i]>=0&&count>spilt[i]&&d["spill"] is JArray where&&where.Count==6)
                {
                    bool flung=(bool?)d["thrown"]==true;var hit=d["hit"] as JArray;
                    Splash(i%6,new Vector3((float)where[0],(float)where[1],(float)where[2]),new Vector3((float)where[3],(float)where[4],(float)where[5]),flung);
                    if(hit!=null&&hit.Any(a=>(int)a==CabaretNetwork.Actor)){wetUntil=Time.unscaledTime+1.6f;wetKind=i%6;try{GameDirector.instance.CameraShake.Shake(2.5f,.35f);GameDirector.instance.CameraImpact.Shake(1.5f,.1f);}catch(Exception){}}
                }
                if(d!=null)spilt[i]=count;else spilt[i]=-1;
            }
            // In the face: the world goes the colour of the drink for a moment.
            if(Time.unscaledTime<wetUntil){try{var c=Liquid[wetKind];PostProcessing.Instance.VignetteOverride(new Color(c.r*.6f,c.g*.6f,c.b*.6f),.75f,.35f,3f,2f,.1f,hall.Root);}catch(Exception){}}
            for(int k=spills.Count-1;k>=0;k--)if(!spills[k].Tick()){spills[k].Dispose();spills.RemoveAt(k);}
        }
        // An emptied cup: the painted drink is covered by the dark of the vessel's inside.
        GameObject Empty(int index,Transform vessel)
        {
            if(!dark){dark=new Material(WardrobeModels.LitShader()){name="Empty cup"};owned.Add(dark);if(dark.HasProperty("_Color"))dark.SetColor("_Color",new Color(.05f,.04f,.04f));if(dark.HasProperty("_BaseColor"))dark.SetColor("_BaseColor",new Color(.05f,.04f,.04f));if(dark.HasProperty("_Glossiness"))dark.SetFloat("_Glossiness",.35f);if(dark.HasProperty("_Smoothness"))dark.SetFloat("_Smoothness",.35f);}
            var s=Surface[index%6];var go=new GameObject("Empty");go.transform.SetParent(vessel,false);go.transform.localPosition=new Vector3(s.x,s.y+.003f,0);go.transform.localScale=new Vector3(s.z,1,s.z);
            go.AddComponent<MeshFilter>().sharedMesh=Disc();var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=dark;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;return go;
        }
        Mesh Disc()
        {
            if(disc)return disc;const int N=24;var v=new Vector3[N+1];var n=new Vector3[N+1];var t=new int[N*3];
            for(int i=0;i<N;i++){float a=i*Mathf.PI*2/N;v[i+1]=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));t[i*3]=0;t[i*3+1]=1+(i+1)%N;t[i*3+2]=1+i;}
            for(int i=0;i<=N;i++)n[i]=Vector3.up;
            disc=new Mesh{name="Drink surface",vertices=v,normals=n,triangles=t};disc.RecalculateBounds();owned.Add(disc);return disc;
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
            readonly float born;readonly Color wet,stain;float settled=-1;
            internal Spill(CabaretDrinks owner,Color colour,Vector3 origin,Vector3 direction,bool flung)
            {
                born=Time.time;
                // In the air a liquid catches the light; lying, it is darker than it was in the cup.
                wet=Color.Lerp(colour,Color.white,.28f);stain=Color.Lerp(colour,Color.black,.12f);
                float pace=flung?5.4f:1.2f,spread=flung?.30f:.55f;var forward=direction.sqrMagnitude>.001f?direction.normalized:Vector3.down;
                from=new Vector3[Quads];way=new Vector3[Quads];landed=new Vector3[Quads];normal=new Vector3[Quads];at=new Vector3[Quads*4];size=new float[Quads];lands=new float[Quads];turn=new float[Quads];stays=new bool[Quads];tint=new Color32[Quads*4];
                var random=new System.Random(unchecked((int)(origin.x*977+origin.z*131+born*17)));float R(float a,float b)=>a+(float)random.NextDouble()*(b-a);
                Vector3 pool=Vector3.zero,poolUp=Vector3.up;int pooled=0;
                for(int i=0;i<Drops;i++)
                {
                    from[i]=origin+new Vector3(R(-.025f,.025f),R(-.01f,.03f),R(-.025f,.025f));
                    // Most of it goes in one body; a third breaks off round it.
                    float wide=i%3==0?spread*1.7f:spread*.6f;
                    way[i]=(forward+new Vector3(R(-wide,wide),R(-wide*.5f,wide),R(-wide,wide))).normalized*pace*R(.5f,1.15f);size[i]=flung?R(.016f,.044f):R(.012f,.03f);turn[i]=R(0,6.283f);
                    // Where it comes down: along its own arc, against whatever is there. A drop that meets
                    // something that moves (a player, a prop) is gone; on the world it stays as a spot.
                    lands[i]=Flight;landed[i]=Arc(i,Flight);normal[i]=Vector3.up;
                    const float step=.07f;var a=from[i];
                    for(float t=step;t<=Flight+.001f;t+=step)
                    {
                        var b=Arc(i,t);var d=b-a;float far=d.magnitude;
                        if(far>1e-4f&&Physics.Raycast(a,d/far,out var hit,far,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                        {
                            lands[i]=t-step+step*(hit.distance/far);landed[i]=hit.point+hit.normal*.012f;normal[i]=hit.normal;stays[i]=!hit.rigidbody;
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
                    size[i]=(flung?R(.15f,.26f):R(.11f,.18f))*(k==0?1.25f:1f);turn[i]=R(0,6.283f);lands[i]=flung?R(.3f,.55f):R(.15f,.4f);
                }
                root=new GameObject("Spilt drink");root.transform.SetParent(owner.hall.Root.transform,true);
                paint=new Material(Shader.Find("Sprites/Default")){mainTexture=owner.Drop(),renderQueue=3010};
                var uv=new Vector2[Quads*4];var tris=new int[Quads*12];
                for(int i=0;i<Quads;i++){int v=i*4,t=i*12;uv[v]=new Vector2(0,0);uv[v+1]=new Vector2(1,0);uv[v+2]=new Vector2(1,1);uv[v+3]=new Vector2(0,1);tris[t]=v;tris[t+1]=v+2;tris[t+2]=v+1;tris[t+3]=v;tris[t+4]=v+3;tris[t+5]=v+2;tris[t+6]=v;tris[t+7]=v+1;tris[t+8]=v+2;tris[t+9]=v;tris[t+10]=v+2;tris[t+11]=v+3;}
                mesh=new Mesh{name="Drink drops"};mesh.MarkDynamic();mesh.vertices=at;mesh.uv=uv;mesh.colors32=tint;mesh.triangles=tris;mesh.bounds=new Bounds(origin,Vector3.one*30);
                var drops=new GameObject("Drops");drops.transform.SetParent(root.transform,false);drops.AddComponent<MeshFilter>().sharedMesh=mesh;var dr=drops.AddComponent<MeshRenderer>();dr.sharedMaterial=paint;dr.shadowCastingMode=ShadowCastingMode.Off;dr.receiveShadows=false;
                // Named for whoever looks for it; the pool is part of the same mesh.
                new GameObject("Puddle").transform.SetParent(root.transform,false);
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
                float age=Time.time-born;if(age>Life||!root)return false;
                float dry=Mathf.Clamp01((Life-age)/9f);
                // Once everything lies, it only dries: the mesh is touched four times a second.
                if(age>Flight+.9f){if(Time.time<settled)return true;settled=Time.time+.25f;}
                var cam=Camera.main;Vector3 eye=cam?cam.transform.position:Vector3.zero;
                for(int i=0;i<Drops;i++)
                {
                    if(age>=lands[i])
                    {
                        if(!stays[i]){Gone(i);continue;}
                        // The spot spreads for a moment as the drop flattens.
                        float spread=Mathf.Clamp01((age-lands[i])/.12f);Flat(i,size[i]*(1.1f+1.5f*spread),new Color(stain.r,stain.g,stain.b,.78f*dry));continue;
                    }
                    // In the air a drop is a streak along the way it goes, facing the eye.
                    var p=Arc(i,age);var v3=way[i]+Vector3.down*(9.81f*age);float speed=v3.magnitude;var dir=speed>.01f?v3/speed:Vector3.down;
                    var side=Vector3.Cross(dir,eye-p);side=side.sqrMagnitude>1e-8f?side.normalized*size[i]:Vector3.right*size[i];var back=dir*(size[i]+speed*.022f);
                    int v=i*4;at[v]=p-side-back;at[v+1]=p+side-back;at[v+2]=p+side+dir*size[i];at[v+3]=p-side+dir*size[i];
                    Color32 c=new Color(wet.r,wet.g,wet.b,.95f);tint[v]=tint[v+1]=tint[v+2]=tint[v+3]=c;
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
        void Splash(int kind,Vector3 at,Vector3 direction,bool flung)
        {
            try
            {
                if(spills.Count>=12){spills[0].Dispose();spills.RemoveAt(0);}
                spills.Add(new Spill(this,Liquid[kind],at,direction,flung));
                if(!splashSound){splashSound=Noise("Drink splash",.55f,.55f,.004f);pourSound=Noise("Drink pour",.8f,.22f,.05f);}
                var voice=new GameObject("Drink splash").AddComponent<AudioSource>();voice.transform.SetParent(hall.Root.transform,true);voice.transform.position=at;
                voice.clip=flung?splashSound:pourSound;voice.spatialBlend=1;voice.minDistance=1.2f;voice.maxDistance=16;voice.rolloffMode=AudioRolloffMode.Linear;voice.volume=flung?.75f:.5f;voice.pitch=UnityEngine.Random.Range(.92f,1.1f);
                var like=PlayerAvatar.instance?PlayerAvatar.instance.GetComponentInChildren<AudioSource>(true):null;if(like)voice.outputAudioMixerGroup=like.outputAudioMixerGroup;
                voice.Play();UnityEngine.Object.Destroy(voice.gameObject,1.5f);
            }
            catch(Exception e){Debug.LogWarning("[Starlight Cabaret] Drink splash: "+e.GetType().Name+" "+e.Message);}
        }
        // ---- the cup in one's hand: a tap of the key is a sip; held, it gathers a throw of the cup, which splashes
        // where it comes down (PropThrow; Server/src/drinks.rs). A 2.17 server has no throw: there holding the key
        // throws the drink out of the cup.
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
            hint=key+"   Лавка: выбрать напиток   •   у вас "+MapCoins.Count(tokens);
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
        public void Dispose(){models.Dispose();foreach(var s in spills)s.Dispose();spills.Clear();foreach(var o in owned)if(o)UnityEngine.Object.Destroy(o);owned.Clear();}
    }
}
