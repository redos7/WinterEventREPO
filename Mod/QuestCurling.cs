using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
namespace StarlightCabaret
{
    // 2.25 «Кёрлинг» as it is drawn (the play is the server's, Server/src/quest_curling.rs): the sheet's lines and the house
    // painted on the ice, a ring under the stone whose turn it is, the score big over the house, the brushing heard while a
    // stone is swept, the end's count shown over the house, and gold light over it when the match is won.
    internal sealed class QuestCurling
    {
        static readonly Color Red=new Color(.85f,.15f,.12f),Blue=new Color(.2f,.4f,.95f);
        readonly List<UnityEngine.Object> owned;readonly Transform root;readonly TMP_FontAsset font;
        readonly float x,floor,tee;readonly int[] props;readonly LineRenderer upRing;readonly TextMeshPro score,shout,lobby;readonly Light glow;
        readonly AudioSource voice,brush;readonly AudioClip knock,fanfare,miss;
        int ends=-1,stonesOut=-1,next=-1;float shoutUntil;bool wasOver;
        // 2.25 second pass: the scoreboard's flip cards, the ice's marks (a frosty line where a stone ran, a brighter
        // scrubbed band where it was swept), a stone's rumble while it runs, a clack and spray when one hits another.
        sealed class Card{internal Transform Pivot;internal TextMeshPro Text;internal string Shown="";internal string Want="";internal float Since=-9;}
        readonly Card[] cards=new Card[4];readonly TextMeshPro[] heads=new TextMeshPro[2];readonly TextMeshPro endLine;
        readonly LineRenderer[] trails;readonly List<Vector3>[] paths;readonly LineRenderer sweep;readonly List<Vector3> swept=new List<Vector3>();
        readonly Vector3[] last;readonly float[] speed;readonly AudioSource rumble,clackVoice;readonly AudioClip clack,flap;readonly ParticleSystem spray;
        readonly Vector3 sheetMin,sheetMax;float clearAt;
        Material Flat(Color c){var m=new Material(Shader.Find("Sprites/Default")){color=c};owned.Add(m);return m;}
        GameObject Disc(float radius,Color c,float lift,string name)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cylinder);UnityEngine.Object.Destroy(go.GetComponent<Collider>());go.name=name;go.transform.SetParent(root,false);
            go.transform.position=new Vector3(x,floor+lift,tee);go.transform.localScale=new Vector3(radius*2,.001f,radius*2);var r=go.GetComponent<Renderer>();r.sharedMaterial=Flat(c);r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;return go;
        }
        void Stripe(float z,float width,Color c,string name)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Quad);UnityEngine.Object.Destroy(go.GetComponent<Collider>());go.name=name;go.transform.SetParent(root,false);
            go.transform.position=new Vector3(x,floor+.006f,z);go.transform.rotation=Quaternion.Euler(90,0,0);go.transform.localScale=new Vector3(width-.46f,.06f,1);var r=go.GetComponent<Renderer>();r.sharedMaterial=Flat(c);r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        TextMeshPro Text(Vector3 at,Vector3 facing,Vector2 size,float max,Color color,string name)
        {
            var go=new GameObject(name);go.transform.SetParent(root,true);go.transform.position=at+facing*.02f;go.transform.rotation=Quaternion.LookRotation(-facing,Vector3.up);
            var t=go.AddComponent<TextMeshPro>();if(font)t.font=font;t.rectTransform.sizeDelta=size;t.alignment=TextAlignmentOptions.Center;t.enableAutoSizing=true;t.fontSizeMin=.3f;t.fontSizeMax=max;t.color=color;t.richText=true;t.textWrappingMode=TextWrappingModes.Normal;t.text="";return t;
        }
        AudioClip Clip(string name,float seconds,Func<float,float> wave){const int hz=22050;var d=new float[(int)(hz*seconds)];for(int i=0;i<d.Length;i++){float t=i/(float)hz;d[i]=wave(t)*Mathf.Min(1,t*300)*Mathf.Min(1,(d.Length-i)/(hz*.03f));}var c=AudioClip.Create("Quest curling "+name,d.Length,1,hz,false);c.SetData(d,0);owned.Add(c);return c;}
        AudioSource Voice(Vector3 at,float range,bool loop=false){var a=new GameObject("Curling voice").AddComponent<AudioSource>();a.transform.SetParent(root,false);a.transform.position=at;a.spatialBlend=1;a.rolloffMode=AudioRolloffMode.Linear;a.minDistance=2;a.maxDistance=range;a.playOnAwake=false;a.loop=loop;return a;}
        void Play(AudioSource a,AudioClip c,float v=1f){if(!a||!c)return;if(!a.outputAudioMixerGroup&&PlayerAvatar.instance){var m=PlayerAvatar.instance.GetComponentInChildren<AudioSource>(true);if(m)a.outputAudioMixerGroup=m.outputAudioMixerGroup;}a.PlayOneShot(c,v);}
        internal QuestCurling(Transform holder,JObject room,List<UnityEngine.Object> owned,TMP_FontAsset font)
        {
            this.owned=owned;this.font=font;var p=(JObject)room["puzzle"];x=(float)p["x"];floor=(float?)p["floor"]??0f;tee=(float)p["tee"];props=((JArray)room["props"]).Select(v=>(int)v).ToArray();
            root=new GameObject("Quest curling").transform;root.SetParent(holder,true);
            // The house: blue, white, red rings and the button; the lines across the sheet.
            var rings=((JArray)p["rings"]).Select(r=>(float)r).ToArray();
            Disc(rings[rings.Length-1],new Color(.2f,.4f,.9f,.85f),.002f,"House outer");if(rings.Length>1)Disc(rings[rings.Length-2],new Color(.95f,.95f,.97f,.9f),.003f,"House middle");
            Disc(rings[0],new Color(.85f,.15f,.12f,.85f),.004f,"House inner");Disc(.15f,new Color(.95f,.95f,.97f,.95f),.005f,"House button");
            float w=((float)p["sheet"]["max"][0]-(float)p["sheet"]["min"][0]);
            Stripe((float)p["hog_near"],w,new Color(.85f,.12f,.1f,.9f),"Near hog line");Stripe((float)p["hog_far"],w,new Color(.85f,.12f,.1f,.9f),"Far hog line");
            Stripe(tee,w,new Color(.1f,.1f,.15f,.8f),"Tee line");Stripe((float)p["back"],w,new Color(.1f,.1f,.15f,.8f),"Back line");
            var centre=GameObject.CreatePrimitive(PrimitiveType.Quad);UnityEngine.Object.Destroy(centre.GetComponent<Collider>());centre.transform.SetParent(root,false);centre.transform.position=new Vector3(x,floor+.007f,((float)p["hog_near"]+(float)p["back"])/2);centre.transform.rotation=Quaternion.Euler(90,0,0);
            centre.transform.localScale=new Vector3(.03f,(float)p["back"]-(float)p["hog_near"],1);centre.GetComponent<Renderer>().sharedMaterial=Flat(new Color(.1f,.1f,.15f,.5f));
            var near=Text(new Vector3(x-w*.25f,floor+.02f,(float)p["hog_near"]-.35f),Vector3.up,new Vector2(1.6f,.3f),1.2f,new Color(.85f,.12f,.1f,.9f),"Near hog label");near.transform.rotation=Quaternion.Euler(90,0,0);near.text=L.T("ОТПУСТИТЬ ДО ЛИНИИ");
            // The score, big over the house on the end wall; a shout over the house for what just happened.
            var b=(JArray)room["board"];var boardAt=new Vector3((float)b[0],(float)b[1],(float)b[2]);float yaw=(float)b[3]*Mathf.Deg2Rad;var n=new Vector3(Mathf.Sin(yaw),0,Mathf.Cos(yaw));
            score=Text(boardAt+Vector3.down*1.25f,n,new Vector2(5f,.8f),3f,Color.white,"Curling score");
            shout=Text(new Vector3(x,floor+1.9f,tee),n,new Vector2(5f,.8f),3f,new Color(1f,.85f,.35f),"Curling shout");
            lobby=Text(boardAt+Vector3.down*2.1f,n,new Vector2(5f,.5f),1.2f,new Color(.95f,.9f,.75f),"Curling lobby");
            upRing=new GameObject("Curling up ring").AddComponent<LineRenderer>();upRing.transform.SetParent(root,false);upRing.useWorldSpace=true;upRing.loop=true;upRing.positionCount=32;upRing.startWidth=upRing.endWidth=.04f;upRing.sharedMaterial=Flat(new Color(1f,.85f,.3f,.9f));upRing.enabled=false;
            glow=new GameObject("Curling glow").AddComponent<Light>();glow.transform.SetParent(root,false);glow.transform.position=new Vector3(x,floor+2.5f,tee);glow.type=LightType.Point;glow.color=new Color(1f,.82f,.4f);glow.range=6;glow.intensity=0;glow.shadows=LightShadows.None;
            voice=Voice(new Vector3(x,floor+1,tee),30);brush=Voice(new Vector3(x,floor+.3f,tee),12,true);
            brush.clip=Clip("brush",1f,t=>(Mathf.PerlinNoise(t*3000,.1f)*2-1)*(.5f+.5f*Mathf.Abs(Mathf.Sin(t*Mathf.PI*4)))*.6f);owned.Add(brush.clip);
            knock=Clip("knock",.25f,t=>Mathf.Exp(-t*25)*(Mathf.Sin(2*Mathf.PI*180*t)+.5f*(Mathf.PerlinNoise(t*4000,.5f)*2-1)));
            fanfare=Clip("win",1.6f,t=>Mathf.Exp(-t*1.6f)*.4f*(Mathf.Sin(2*Mathf.PI*523*t)+Mathf.Sin(2*Mathf.PI*659*t)*(t>.15f?1:0)+Mathf.Sin(2*Mathf.PI*784*t)*(t>.3f?1:0)+Mathf.Sin(2*Mathf.PI*1046*t)*(t>.45f?1:0)));
            miss=Clip("miss",.7f,t=>Mathf.Exp(-t*4)*Mathf.Sin(2*Mathf.PI*(330-200*t)*t)*.6f);
            sheetMin=V(p["sheet"]["min"]);sheetMax=V(p["sheet"]["max"]);
            // The scoreboard on the west wall by the house (its frame is in the wing's model): red and blue, two cards each.
            float wallX=sheetMin.x+.115f,sz=tee-3f,sy=2.55f;
            for(int side=0;side<2;side++)
            {
                float zz=sz+(side==0?-.54f:.54f);
                heads[side]=Text(new Vector3(wallX-.02f,sy+.5f,zz),Vector3.right,new Vector2(.95f,.24f),.9f,Color.white,"Curling scoreboard head");
                for(int d=0;d<2;d++)
                {
                    var c=new Card();var pivot=new GameObject("Curling score card").transform;pivot.SetParent(root,false);pivot.position=new Vector3(wallX+.03f,sy+.19f,zz+(d==0?-.2f:.2f));pivot.rotation=Quaternion.LookRotation(Vector3.left,Vector3.up);
                    var face=GameObject.CreatePrimitive(PrimitiveType.Quad);UnityEngine.Object.Destroy(face.GetComponent<Collider>());face.name="Curling card face";face.transform.SetParent(pivot,false);face.transform.localPosition=new Vector3(0,-.3f,0);face.transform.localScale=new Vector3(.33f,.58f,1);
                    var fm=new Material(WardrobeModels.LitShader());if(fm.HasProperty("_Color"))fm.SetColor("_Color",new Color(.93f,.91f,.86f));owned.Add(fm);face.GetComponent<Renderer>().sharedMaterial=fm;
                    var go=new GameObject("Curling card number");go.transform.SetParent(pivot,false);go.transform.localPosition=new Vector3(0,-.3f,-.005f);
                    var t=go.AddComponent<TextMeshPro>();if(font)t.font=font;t.rectTransform.sizeDelta=new Vector2(.32f,.56f);t.alignment=TextAlignmentOptions.Center;t.fontSize=4.2f;t.color=new Color(.08f,.07f,.06f);t.text="";
                    c.Pivot=pivot;c.Text=t;cards[side*2+d]=c;
                }
            }
            endLine=Text(new Vector3(wallX-.0f,sy-.58f,sz),Vector3.right,new Vector2(1.5f,.14f),.6f,new Color(1f,.85f,.4f),"Curling scoreboard end");
            flap=Clip("flap",.12f,t=>Mathf.Exp(-t*50)*(Mathf.PerlinNoise(t*2500,.4f)*2-1)*.8f+Mathf.Exp(-t*80)*Mathf.Sin(2*Mathf.PI*300*t)*.4f);
            clack=Clip("clack",.3f,t=>Mathf.Exp(-t*38)*(Mathf.Sin(2*Mathf.PI*1350*t)*.6f+Mathf.Sin(2*Mathf.PI*2210*t)*.3f)+Mathf.Exp(-t*90)*(Mathf.PerlinNoise(t*7000,.2f)*2-1)*.6f);
            // The ice's marks: one frosty line per stone, one scrubbed band for the sweeping.
            var frost=QuestKit.Particles(new Color(.92f,.96f,1f,.22f),owned);trails=new LineRenderer[props.Length];paths=new List<Vector3>[props.Length];last=new Vector3[props.Length];speed=new float[props.Length];
            for(int i=0;i<props.Length;i++){var l=new GameObject("Curling stone path").AddComponent<LineRenderer>();l.transform.SetParent(root,false);l.useWorldSpace=true;l.positionCount=0;l.startWidth=l.endWidth=.26f;l.sharedMaterial=frost;l.alignment=LineAlignment.TransformZ;l.transform.rotation=Quaternion.Euler(90,0,0);l.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;l.receiveShadows=false;trails[i]=l;paths[i]=new List<Vector3>();last[i]=new Vector3(float.NaN,0,0);}
            sweep=new GameObject("Curling sweep marks").AddComponent<LineRenderer>();sweep.transform.SetParent(root,false);sweep.useWorldSpace=true;sweep.positionCount=0;sweep.startWidth=sweep.endWidth=.5f;sweep.sharedMaterial=QuestKit.Particles(new Color(1f,1f,1f,.3f),owned);sweep.alignment=LineAlignment.TransformZ;sweep.transform.rotation=Quaternion.Euler(90,0,0);sweep.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            rumble=Voice(new Vector3(x,floor+.2f,tee),14,true);rumble.clip=Clip("rumble",2f,t=>(Mathf.PerlinNoise(t*180,.2f)*2-1)*.7f+(Mathf.PerlinNoise(t*1100,.8f)*2-1)*.25f);owned.Add(rumble.clip);
            clackVoice=Voice(new Vector3(x,floor+.2f,tee),20);
            spray=new GameObject("Curling ice spray").AddComponent<ParticleSystem>();spray.transform.SetParent(root,false);
            {var m=spray.main;m.playOnAwake=false;m.loop=false;m.startLifetime=new ParticleSystem.MinMaxCurve(.3f,.7f);m.startSpeed=new ParticleSystem.MinMaxCurve(.6f,1.8f);m.startSize=new ParticleSystem.MinMaxCurve(.015f,.04f);m.maxParticles=60;m.gravityModifier=.9f;m.simulationSpace=ParticleSystemSimulationSpace.World;m.startColor=new Color(.95f,.98f,1f,.8f);
             var e=spray.emission;e.rateOverTime=0;var sh=spray.shape;sh.shapeType=ParticleSystemShapeType.Hemisphere;sh.radius=.1f;spray.transform.rotation=Quaternion.Euler(-90,0,0);spray.GetComponent<ParticleSystemRenderer>().sharedMaterial=QuestKit.Particles(Color.white,owned);spray.Stop();}
        }
        void Flip(int i,string want)
        {
            var c=cards[i];if(c.Want!=want){c.Want=want;c.Since=Time.time;}
            float t=(Time.time-c.Since)/.32f;
            if(c.Shown!=c.Want&&t>=.5f){c.Shown=c.Want;c.Text.text=c.Shown;Play(voice,flap,.5f);}
            float a=c.Shown==c.Want&&t>=1f?0:t<.5f?Mathf.Lerp(0,88,t*2):Mathf.Lerp(-88,0,(t-.5f)*2);
            c.Pivot.localRotation=Quaternion.LookRotation(Vector3.left,Vector3.up)*Quaternion.Euler(a,0,0);
        }
        void Board(int red,int blue,bool match,int end,int endsTotal,int target)
        {
            heads[0].text=match?L.T("КРАСНЫЕ"):L.T("ОЧКИ");heads[1].text=match?L.T("СИНИЕ"):L.T("ЦЕЛЬ");
            int b=match?blue:target;
            Flip(0,(red/10)>0?(red/10).ToString():"");Flip(1,(red%10).ToString());Flip(2,(b/10)>0?(b/10).ToString():"");Flip(3,(b%10).ToString());
            endLine.text=end<0?"":L.T("ЭНД ")+Mathf.Min(end+1,endsTotal)+" / "+endsTotal;
        }
        void ClearMarks(){for(int i=0;i<trails.Length;i++){paths[i].Clear();trails[i].positionCount=0;last[i]=new Vector3(float.NaN,0,0);speed[i]=0;}swept.Clear();sweep.positionCount=0;}
        /// Marks, rumble and clacks from where the stones are drawn.
        void Ice(int up,bool sweeping,bool hear)
        {
            float fastest=0;Vector3 loud=default;
            for(int i=0;i<props.Length;i++)
            {
                if(!NativeProps.Where(props[i],out var at)){continue;}
                bool fresh=float.IsNaN(last[i].x);float v=fresh?0:Vector3.Distance(at,last[i])/Mathf.Max(Time.deltaTime,1e-3f);
                bool onIce=at.y<floor+.35f&&at.z>sheetMin.z&&at.z<sheetMax.z&&at.x>sheetMin.x&&at.x<sheetMax.x;
                // A stone at rest set going by another: the clack of granite and a puff of ice.
                if(!fresh&&onIce&&speed[i]<.08f&&v>.5f&&i!=up&&hear){clackVoice.transform.position=at;Play(clackVoice,clack,Mathf.Clamp01(v/2.5f)+.2f);spray.transform.position=at+Vector3.up*.05f;spray.Emit(18);}
                speed[i]=Mathf.Lerp(speed[i],v,.5f);last[i]=at;
                if(onIce&&v>.15f){var ground=new Vector3(at.x,floor+.006f,at.z);var pth=paths[i];if(pth.Count==0||Vector3.Distance(pth[pth.Count-1],ground)>.18f){pth.Add(ground);if(pth.Count>160)pth.RemoveAt(0);trails[i].positionCount=pth.Count;trails[i].SetPositions(pth.ToArray());}}
                if(onIce&&v>fastest){fastest=v;loud=at;}
                if(i==up&&sweeping&&onIce&&v>.2f){var ahead=new Vector3(at.x,floor+.008f,at.z+.55f);if(swept.Count==0||Vector3.Distance(swept[swept.Count-1],ahead)>.2f){swept.Add(ahead);if(swept.Count>120)swept.RemoveAt(0);sweep.positionCount=swept.Count;sweep.SetPositions(swept.ToArray());}}
            }
            if(fastest>.15f&&hear){rumble.transform.position=loud;rumble.volume=Mathf.Clamp01(fastest/3f)*.7f;rumble.pitch=.7f+Mathf.Clamp01(fastest/3f)*.6f;if(!rumble.isPlaying){if(!rumble.outputAudioMixerGroup&&PlayerAvatar.instance){var m=PlayerAvatar.instance.GetComponentInChildren<AudioSource>(true);if(m)rumble.outputAudioMixerGroup=m.outputAudioMixerGroup;}rumble.Play();}}
            else if(rumble.isPlaying)rumble.Stop();
        }
        static Vector3 V(JToken a)=>new Vector3((float)a[0],(float)a[1],(float)a[2]);
        internal void Idle(JObject quest)
        {
            if(score.text!="")score.text="";if(lobby.text!="")lobby.text="";upRing.enabled=false;if(brush.isPlaying)brush.Stop();
            if(ends>=0)ClearMarks();if(rumble.isPlaying)rumble.Stop();Board(0,0,false,-1,1,0);
            if(Time.time>shoutUntil&&shout.text!="")shout.text="";glow.intensity=Time.time<shoutUntil?glow.intensity:0;ends=stonesOut=next=-1;wasOver=false;
        }
        static string Side(int s)=>s==0?L.T("<color=#FF5A48>красные</color>"):L.T("<color=#6A90FF>синие</color>");
        internal static string Status(JObject s)
        {
            var sc=(JArray)s["score"];int rival=(int?)s["rival"]??0,end=(int?)s["end"]??0,endsTotal=(int?)s["ends"]??1;
            var order=(JArray)s["order"];int next=(int?)s["next"]??0;
            string turn=s["up_side"]!=null&&s["up_side"].Type==JTokenType.Integer?L.T("\nХод: ")+Side((int)s["up_side"])+L.T(" · камень ")+Mathf.Min(next+1,order.Count)+L.T(" из ")+order.Count:"";
            if(rival!=0)return L.T("<color=#FF5A48>Красные ")+(int)sc[0]+"</color> : <color=#6A90FF>"+(int)sc[1]+L.T(" Синие</color> · энд ")+Mathf.Min(end+1,endsTotal)+"/"+endsTotal+turn;
            return L.T("Очки ")+(int)sc[0]+L.T(" из ")+(int)s["target"]+((bool?)s["tight"]==true?L.T(" · только центр и середина"):"")+L.T(" · энд ")+Mathf.Min(end+1,endsTotal)+"/"+endsTotal+turn;
        }
        internal void Present(JObject run,JObject quest,bool staff,bool inside,Vector3 body)
        {
            var s=(JObject)run["state"];var sc=(JArray)s["score"];int rival=(int?)s["rival"]??0;
            score.text=rival!=0?L.T("<color=#FF5A48>КРАСНЫЕ ")+(int)sc[0]+"</color>  —  <color=#6A90FF>"+(int)sc[1]+L.T(" СИНИЕ</color>"):L.T("ОЧКИ ")+(int)sc[0]+" / "+(int)s["target"];
            // While nobody has thrown, a second team may still be started in by the host.
            bool open=rival==0&&((int?)s["delivered"]??0)==0&&run["finale"]?.Type!=JTokenType.Object
                && NativeCabaretClient.FestiveTick<((ulong?)s["lobby"]??ulong.MaxValue);lobby.text=open?L.T("Можно сыграть матч: ведущий запускает сюда вторую команду"):"";
            // The stone whose turn it is wears a gold ring.
            int up=s["up"]!=null&&s["up"].Type==JTokenType.Integer?(int)s["up"]:-1;
            upRing.enabled=false;
            if(up>=0&&up<props.Length&&NativeProps.Where(props[up],out var at))
            {
                upRing.enabled=true;float r=.32f+.03f*Mathf.Sin(Time.time*6);
                for(int k=0;k<32;k++){float a=k*Mathf.PI*2/32;upRing.SetPosition(k,at+new Vector3(Mathf.Cos(a)*r,-.05f,Mathf.Sin(a)*r));}
                if(next!=(int?)s["next"]){next=(int?)s["next"]??0;}
            }
            // Sweeping is heard.
            bool swept=(bool?)s["swept"]==true;if(swept&&!brush.isPlaying&&inside){if(!brush.outputAudioMixerGroup&&PlayerAvatar.instance){var m=PlayerAvatar.instance.GetComponentInChildren<AudioSource>(true);if(m)brush.outputAudioMixerGroup=m.outputAudioMixerGroup;}brush.Play();}else if(!swept&&brush.isPlaying)brush.Stop();
            if(swept&&up>=0&&up<props.Length&&NativeProps.Where(props[up],out var sweptAt))brush.transform.position=sweptAt;
            // A stone out (missed, past the back line, burned): a falling whistle and a word over the house.
            var stones=(JArray)s["stones"];int outNow=stones.Count(v=>(int)v==3);
            if(stonesOut>=0&&outNow>stonesOut&&inside){Play(voice,miss);Say(L.T("МИМО!"),new Color(1f,.5f,.35f),1.6f);}
            stonesOut=outNow;
            // An end counted.
            var counted=(JArray)s["ends_scored"];
            if(ends>=0&&counted.Count>ends){var e=counted[counted.Count-1];int r0=(int)e[0],r1=(int)e[1];Play(voice,knock,.8f);
                Say(rival!=0?(r0>r1?L.T("Энд: красные +")+r0:r1>r0?L.T("Энд: синие +")+r1:L.T("Энд: никому")):L.T("Энд: +")+r0+L.T(" очк."),Color.white,3.5f);}
            if(ends>=0&&counted.Count>ends)clearAt=Time.time+5f;if(clearAt>0&&Time.time>clearAt){ClearMarks();clearAt=0;}
            ends=counted.Count;
            Board((int)sc[0],(int)sc[1],rival!=0,(int?)s["end"]??0,(int?)s["ends"]??1,(int?)s["target"]??0);
            Ice(up,swept,inside||staff);
            bool over=(bool?)s["over"]==true;if(over&&!wasOver){Play(voice,fanfare);Say(rival!=0?((int)sc[0]>(int)sc[1]?L.T("ПОБЕДА КРАСНЫХ"):(int)sc[1]>(int)sc[0]?L.T("ПОБЕДА СИНИХ"):L.T("НИЧЬЯ")):((int)sc[0]>=(int)s["target"]?L.T("ЕСТЬ!"):L.T("НЕ ХВАТИЛО")),new Color(1f,.85f,.35f),4.5f);}
            wasOver=over;glow.intensity=Time.time<shoutUntil&&over?2.4f+.5f*Mathf.Sin(Time.time*7):Mathf.Max(0,glow.intensity-Time.deltaTime*2);
            if(Time.time>shoutUntil&&shout.text!="")shout.text="";
        }
        void Say(string text,Color c,float seconds){shout.text=text;shout.color=c;shoutUntil=Time.time+seconds;}
        internal static Color PropColor(string kind)=>kind=="curling_guard"?new Color(.22f,.22f,.24f):new Color(.46f,.46f,.48f);
        /// The generated stone keeps its own proportions: as wide as the collision disc, standing on its underside, the handle
        /// above it (the plain parts of Decorate go).
        internal static void FitStone(GameObject fit,Vector3 size,Transform root)
        {
            var model=fit.transform.childCount>0?fit.transform.GetChild(0):null;var mf=model?model.GetComponent<MeshFilter>():null;if(!mf||!mf.sharedMesh)return;
            var e=model.localRotation*mf.sharedMesh.bounds.size;e=new Vector3(Mathf.Abs(e.x),Mathf.Abs(e.y),Mathf.Abs(e.z));if(e.x<1e-4f||e.z<1e-4f)return;
            float k=size.x/Mathf.Max(e.x,e.z);fit.transform.localScale=Vector3.one*k;fit.transform.localPosition=new Vector3(0,-size.y*.5f+e.y*k*.5f,0);
            foreach(Transform c in root)if(c.name=="Curling deco")c.gameObject.SetActive(false);
        }
        internal static void Decorate(string kind,Transform root,Vector3 size,List<UnityEngine.Object> owned)
        {
            Material M(Color c){var m=new Material(Shader.Find("Standard")){color=c};if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",.6f);owned.Add(m);return m;}
            var handle=kind=="curling_red"?Red:kind=="curling_blue"?Blue:new Color(.08f,.08f,.08f);
            GameObject Part(PrimitiveType t,Vector3 local,Vector3 scale,Material m){var go=GameObject.CreatePrimitive(t);go.name="Curling deco";UnityEngine.Object.Destroy(go.GetComponent<Collider>());go.transform.SetParent(root,false);go.transform.localPosition=local;go.transform.localScale=scale;go.GetComponent<Renderer>().sharedMaterial=m;return go;}
            float top=size.y*.5f;
            Part(PrimitiveType.Cylinder,new Vector3(0,top+.005f,0),new Vector3(size.x*.55f,.01f,size.z*.55f),M(handle));
            Part(PrimitiveType.Cube,new Vector3(0,top+.045f,.02f),new Vector3(.05f,.05f,.2f),M(handle));
            Part(PrimitiveType.Cylinder,new Vector3(0,0,0),new Vector3(size.x*1.02f,size.y*.18f,size.z*1.02f),M(new Color(.3f,.3f,.32f)));
        }
    }
}
