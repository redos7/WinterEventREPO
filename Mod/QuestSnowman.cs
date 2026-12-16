using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
namespace StarlightCabaret
{
    // 2.25 «Снеговик» as it is drawn (the judging is the server's, Server/src/quest_snowman.rs). A blue rope ring on the
    // snow where the snowman goes; the blueprint on the gallery's wall (three balls to scale with their sizes, the
    // dressing it wants and what it looks toward), on hard only for whoever is on the gallery; name plates on the four
    // things it may look toward; the dressing itself (a top hat, a carrot, a scarf, coal, a broom) drawn on the room's
    // props; a gust of wind seen and heard on hard; the snowman lit up in gold when it is done.
    internal sealed class QuestSnowman
    {
        internal static readonly string[] Pieces={L.T("шляпа"),L.T("морковка"),L.T("шарф"),L.T("угольки"),L.T("метла")};
        static readonly string[] FaceNames={L.T("к окну"),L.T("к печке"),L.T("к часам"),L.T("к галерее")};
        static readonly string[] FacePlates={L.T("ОКНО"),L.T("ПЕЧКА"),L.T("ЧАСЫ"),L.T("ГАЛЕРЕЯ")};
        readonly List<UnityEngine.Object> owned;readonly Transform root;readonly TMP_FontAsset font;
        readonly Vector3 ring,boardAt,boardNormal;readonly float gallery;readonly Vector3[] faces;
        readonly TextMeshPro sheet,ringLabel;readonly LineRenderer[] balls=new LineRenderer[3];readonly LineRenderer rope,arrow;readonly Light glow;
        // 2.25 second pass: snow falling through the glass roof, the stove's glow (the fire helper's stove flame when the
        // build has it), the blueprint in white on blue.
        readonly ParticleSystem fall,embers;readonly Light stoveLight;readonly Vector3 yardMin,yardMax;readonly object stoveFire;
        static readonly Vector3[] GustDirections={Vector3.right,Vector3.forward,Vector3.left,Vector3.back};
        readonly ParticleSystem gust;readonly AudioSource voice;readonly AudioClip whoosh,cheer;int gusts=-1,nextGust;float doneAt=-99;bool wasDone;int lastWorn=-1;
        Material Line(Color c){var m=new Material(Shader.Find("Sprites/Default")){color=c};owned.Add(m);return m;}
        LineRenderer Loop(string name,Material m,float width,int n)
        {
            var l=new GameObject(name).AddComponent<LineRenderer>();l.transform.SetParent(root,false);l.useWorldSpace=true;l.loop=true;l.positionCount=n;l.startWidth=l.endWidth=width;l.sharedMaterial=m;l.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;l.receiveShadows=false;return l;
        }
        TextMeshPro Text(Vector3 at,Vector3 facing,Vector2 size,float max,Color color,string name)
        {
            var go=new GameObject(name);go.transform.SetParent(root,true);go.transform.position=at+facing*.02f;go.transform.rotation=Quaternion.LookRotation(-facing,Vector3.up);
            var t=go.AddComponent<TextMeshPro>();if(font)t.font=font;t.rectTransform.sizeDelta=size;t.alignment=TextAlignmentOptions.Center;t.enableAutoSizing=true;t.fontSizeMin=.3f;t.fontSizeMax=max;t.color=color;t.richText=true;t.textWrappingMode=TextWrappingModes.Normal;t.text="";return t;
        }
        static Vector3 V(JToken a)=>new Vector3((float)a[0],(float)a[1],(float)a[2]);
        internal QuestSnowman(Transform holder,JObject room,List<UnityEngine.Object> owned,TMP_FontAsset font)
        {
            this.owned=owned;this.font=font;var p=(JObject)room["puzzle"];
            root=new GameObject("Quest snowman").transform;root.SetParent(holder,true);
            var lo=V(p["build"]["min"]);var hi=V(p["build"]["max"]);ring=new Vector3((lo.x+hi.x)/2,lo.y+.1f,(lo.z+hi.z)/2);gallery=(float?)p["gallery"]??2.2f;
            faces=((JArray)p["faces"]).Select(V).ToArray();
            // The ring: a blue rope laid on the snow.
            rope=Loop("Snowman ring",Line(new Color(.25f,.45f,.95f,.9f)),.05f,48);for(int i=0;i<48;i++){float a=i*Mathf.PI*2/48;rope.SetPosition(i,ring+new Vector3(Mathf.Cos(a)*.9f,.02f,Mathf.Sin(a)*.9f));}
            ringLabel=Text(ring+Vector3.up*.03f,Vector3.up,new Vector2(1.6f,.3f),1.2f,new Color(.25f,.45f,.95f,.85f),"Snowman ring label");ringLabel.transform.rotation=Quaternion.Euler(90,0,0);ringLabel.transform.position=ring+new Vector3(0,.03f,-1.15f);ringLabel.text=L.T("СНЕГОВИК — ЗДЕСЬ");
            // Name plates on what it may look toward.
            for(int i=0;i<faces.Length&&i<FacePlates.Length;i++){var toward=new Vector3(ring.x-faces[i].x,0,ring.z-faces[i].z).normalized;var t=Text(faces[i]+Vector3.up*.75f,toward,new Vector2(1.2f,.3f),1.4f,new Color(.95f,.9f,.75f),"Snowman face plate");t.text=FacePlates[i];}
            // The blueprint: on the gallery's back wall, beside the notice board, facing the yard.
            var b=(JArray)room["board"];float yaw=(float)b[3]*Mathf.Deg2Rad;boardNormal=new Vector3(Mathf.Sin(yaw),0,Mathf.Cos(yaw));boardAt=new Vector3((float)b[0]-4.4f,gallery+.95f,(float)b[2]);
            sheet=Text(boardAt+Vector3.left*.0f,boardNormal,new Vector2(2.3f,1.5f),1.1f,new Color(.93f,.96f,1f),"Snowman blueprint");sheet.alignment=TextAlignmentOptions.TopLeft;
            var paper=GameObject.CreatePrimitive(PrimitiveType.Quad);UnityEngine.Object.Destroy(paper.GetComponent<Collider>());paper.name="Snowman blueprint paper";paper.transform.SetParent(root,true);paper.transform.position=boardAt+boardNormal*.01f;paper.transform.rotation=Quaternion.LookRotation(-boardNormal,Vector3.up);paper.transform.localScale=new Vector3(2.5f,1.7f,1);
            var pm=new Material(WardrobeModels.LitShader());if(pm.HasProperty("_Color"))pm.SetColor("_Color",new Color(.09f,.2f,.48f));owned.Add(pm);paper.GetComponent<Renderer>().sharedMaterial=pm;
            var ink=Line(new Color(.92f,.96f,1f,.95f));for(int i=0;i<3;i++)balls[i]=Loop("Snowman blueprint ball",ink,.02f,40);
            arrow=Loop("Snowman blueprint arrow",ink,.025f,3);arrow.loop=false;
            glow=new GameObject("Snowman glow").AddComponent<Light>();glow.transform.SetParent(root,false);glow.transform.position=ring+Vector3.up*2.2f;glow.type=LightType.Point;glow.color=new Color(1f,.82f,.4f);glow.range=5;glow.intensity=0;glow.shadows=LightShadows.None;
            // A gust: snow blown across the yard.
            gust=new GameObject("Snowman gust").AddComponent<ParticleSystem>();gust.transform.SetParent(root,false);gust.transform.position=ring+Vector3.up*1f;
            gust.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=gust.main;main.playOnAwake=false;main.loop=false;main.duration=1.2f;main.startLifetime=1.4f;main.startSpeed=6f;main.startSize=.06f;main.maxParticles=220;main.startColor=new Color(1,1,1,.8f);main.simulationSpace=ParticleSystemSimulationSpace.World;
            var em=gust.emission;em.rateOverTime=160;var sh=gust.shape;sh.shapeType=ParticleSystemShapeType.Box;sh.scale=new Vector3(8,1.6f,.2f);
            var fade=gust.colorOverLifetime;fade.enabled=true;
            var opacity=new Gradient();opacity.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.15f),new GradientAlphaKey(.8f,.7f),new GradientAlphaKey(0,1)});
            fade.color=opacity;
            var gr=gust.GetComponent<ParticleSystemRenderer>();gr.sharedMaterial=QuestKit.Particles(Color.white,owned);gr.renderMode=ParticleSystemRenderMode.Stretch;gr.velocityScale=.05f;gr.lengthScale=2f;
            voice=new GameObject("Snowman voice").AddComponent<AudioSource>();voice.transform.SetParent(root,false);voice.transform.position=ring+Vector3.up;voice.spatialBlend=1;voice.rolloffMode=AudioRolloffMode.Linear;voice.minDistance=2;voice.maxDistance=16;voice.playOnAwake=false;
            whoosh=Clip("whoosh",1.4f,t=>Mathf.Sin(Mathf.PI*t/1.4f)*(Mathf.PerlinNoise(t*800,.3f)*2-1)*.7f);
            cheer=Clip("done",1.4f,t=>Mathf.Exp(-t*2f)*.45f*(Mathf.Sin(2*Mathf.PI*659*t)+Mathf.Sin(2*Mathf.PI*784*t)*(t>.12f?1:0)+Mathf.Sin(2*Mathf.PI*988*t)*(t>.24f?1:0)));
            // Snow falling through the glass roof over the yard: slow, drifting, a few hundred flakes at most.
            yardMin=V(p["yard"]["min"]);yardMax=V(p["yard"]["max"]);
            fall=new GameObject("Snowman snowfall").AddComponent<ParticleSystem>();fall.transform.SetParent(root,false);fall.transform.position=new Vector3((yardMin.x+yardMax.x)/2,4.7f,(yardMin.z+yardMax.z)/2-.6f);
            {var m=fall.main;m.playOnAwake=false;m.loop=true;m.startLifetime=8f;m.startSpeed=new ParticleSystem.MinMaxCurve(.35f,.7f);m.startSize=new ParticleSystem.MinMaxCurve(.02f,.05f);m.maxParticles=420;m.simulationSpace=ParticleSystemSimulationSpace.World;
             m.startColor=new Color(1f,1f,1f,.85f);fall.transform.rotation=Quaternion.Euler(90,0,0);var e=fall.emission;e.rateOverTime=50;var fs=fall.shape;fs.shapeType=ParticleSystemShapeType.Box;fs.scale=new Vector3(yardMax.x-yardMin.x,yardMax.z-yardMin.z+1.2f,.1f);
             var nz=fall.noise;nz.enabled=true;nz.strength=.25f;nz.frequency=.25f;var col=fall.collision;col.enabled=false;
             // Keep nearby flakes small enough to read the chalk through snowfall.
             var r=fall.GetComponent<ParticleSystemRenderer>();r.maxParticleSize=.009f;
             r.sharedMaterial=QuestKit.Particles(new Color(1f,1f,1f,.9f),owned);fall.Stop();}
            // The stove: a flickering glow on the snow in front of it, embers out of its door; the fire helper's stove flame when present.
            var stove=faces.Length>1?faces[1]:ring;var front=new Vector3(ring.x-stove.x,0,ring.z-stove.z).normalized;
            stoveLight=new GameObject("Snowman stove glow").AddComponent<Light>();stoveLight.transform.SetParent(root,false);stoveLight.transform.position=stove+front*.55f+Vector3.down*.3f;stoveLight.type=LightType.Point;stoveLight.color=new Color(1f,.48f,.16f);stoveLight.range=3.6f;stoveLight.intensity=1.4f;stoveLight.shadows=LightShadows.None;
            embers=new GameObject("Snowman stove embers").AddComponent<ParticleSystem>();embers.transform.SetParent(root,false);embers.transform.position=stove+front*.4f+Vector3.down*.35f;embers.transform.rotation=Quaternion.LookRotation(Vector3.up+front*.3f);
            {var m=embers.main;m.playOnAwake=false;m.loop=true;m.startLifetime=new ParticleSystem.MinMaxCurve(.8f,1.6f);m.startSpeed=new ParticleSystem.MinMaxCurve(.3f,.8f);m.startSize=new ParticleSystem.MinMaxCurve(.01f,.025f);m.maxParticles=40;m.simulationSpace=ParticleSystemSimulationSpace.World;m.startColor=new Color(1f,.55f,.15f);
             var e=embers.emission;e.rateOverTime=6;var es=embers.shape;es.shapeType=ParticleSystemShapeType.Cone;es.angle=20;es.radius=.12f;var r=embers.GetComponent<ParticleSystemRenderer>();r.sharedMaterial=QuestKit.Particles(new Color(1f,.6f,.2f),owned);embers.Stop();}
            stoveFire=StoveFire(root,stove+front*.15f+Vector3.down*.42f,stoveLight);
            Idle();
        }
        /// The fire helper's flame (FireFx, branch 2.25 fire) when this build has it, found by name so this room builds without it.
        static object StoveFire(Transform parent,Vector3 foot,Light pool)
        {
            try
            {
                var fx=Type.GetType("StarlightCabaret.FireFx");var look=Type.GetType("StarlightCabaret.FireLook");if(fx==null||look==null)return null;
                var supported=fx.GetProperty("Supported",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public);if(supported==null||!(bool)supported.GetValue(null))return null;
                var create=fx.GetMethod("Create",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public);
                return create?.Invoke(null,new object[]{parent,foot,Enum.Parse(look,"Stove"),.12f,23,false,pool});
            }
            catch(Exception e){Debug.LogWarning("[Native Cabaret] Snowman stove flame: "+e.Message);return null;}
        }
        /// Snowfall and the stove's glow run while the room is played or somebody's camera is in it.
        void Weather(bool on)
        {
            on|=QuestKit.Watched(new Vector3(yardMin.x,-1,yardMin.z-2.5f),new Vector3(yardMax.x,5,yardMax.z+1f));
            if(on&&!fall.isPlaying)fall.Play();else if(!on&&fall.isPlaying)fall.Stop();
            if(stoveFire==null){if(on&&!embers.isPlaying)embers.Play();else if(!on&&embers.isPlaying)embers.Stop();
                stoveLight.intensity=on?1.2f+.35f*Mathf.PerlinNoise(Time.time*5f,.3f)+.15f*Mathf.Sin(Time.time*23f):0;}
            stoveLight.enabled=on;
        }
        AudioClip Clip(string name,float seconds,Func<float,float> wave){const int hz=22050;var d=new float[(int)(hz*seconds)];for(int i=0;i<d.Length;i++){float t=i/(float)hz;d[i]=wave(t)*Mathf.Min(1,t*200)*Mathf.Min(1,(d.Length-i)/(hz*.03f));}var c=AudioClip.Create("Quest snowman "+name,d.Length,1,hz,false);c.SetData(d,0);owned.Add(c);return c;}
        void Play(AudioClip c,float v=1f){if(!voice||!c)return;if(!voice.outputAudioMixerGroup&&PlayerAvatar.instance){var m=PlayerAvatar.instance.GetComponentInChildren<AudioSource>(true);if(m)voice.outputAudioMixerGroup=m.outputAudioMixerGroup;}voice.PlayOneShot(c,v);}
        internal void Idle(){Weather(false);sheet.text=L.T("<b>ЧЕРТЁЖ СНЕГОВИКА</b>\n<size=60%>Появится, когда команда войдёт.</size>");foreach(var l in balls)l.enabled=false;arrow.enabled=false;gusts=-1;lastWorn=-1;glow.intensity=Time.time-doneAt<4?glow.intensity:0;wasDone=false;}
        /// What the room wants and how far it is, for the board and the mission line.
        internal static string Status(JObject s,bool sees)
        {
            var sizes=((JArray)s["sizes"]).Select(x=>(float)x).ToArray();var man=((JArray)s["man"]).Select(x=>(float)x).ToArray();float tol=(float)s["tol"];
            var worn=((JArray)s["worn"]).Select(x=>(int)x).ToList();var wants=((JArray)s["wants"]).Select(x=>(int)x).ToArray();
            string Ball(int i)
            {
                string have=i<man.Length?Mathf.RoundToInt(man[i]*100)+"":"—";if(!sees)return have;
                bool ok=i<man.Length&&Mathf.Abs(man[i]-sizes[i])<=tol+.001f;return (ok?"<color=#6CF07A>":"")+have+"/"+Mathf.RoundToInt(sizes[i]*100)+(ok?"</color>":"");
            }
            string line=L.T("Шары, см: ")+string.Join(" · ",Enumerable.Range(0,sizes.Length).Select(Ball))+L.T("\nНаряд: ")+wants.Count(w=>worn.Contains(w))+L.T(" из ")+wants.Length;
            if(s["face"]!=null&&s["face"].Type==JTokenType.Integer&&sees)line+=L.T(" · смотрит ")+FaceNames[(int)s["face"]%FaceNames.Length];
            if((int?)s["held"]>0)line+=L.T("\n<color=#FFD25A>Стоит! ")+(int)s["held"]+L.T(" с</color>");
            return line;
        }
        // A tall stack in the yard is not the gallery. Its front edge is
        // just behind the yard rectangle, across the full width of the room.
        internal bool OnGallery(Vector3 body)=>body.y>gallery-.3f && body.z<yardMin.z-.18f;
        internal void Present(JObject s,bool staff,bool inside,Vector3 body)
        {
            Weather(true);
            bool onGallery=inside&&OnGallery(body);bool secret=(bool?)s["secret"]==true;bool sees=staff||!secret||onGallery;
            var sizes=((JArray)s["sizes"]).Select(x=>(float)x).ToArray();var wants=((JArray)s["wants"]).Select(x=>(int)x).ToArray();var worn=((JArray)s["worn"]).Select(x=>(int)x).ToList();
            int face=s["face"]!=null&&s["face"].Type==JTokenType.Integer?(int)s["face"]:-1;
            // The blueprint, or (hard, from the yard) a note that it is read from the gallery.
            string text=sees?L.T("<b>ЧЕРТЁЖ СНЕГОВИКА</b>  <size=60%>допуск ±")+Mathf.RoundToInt((float)s["tol"]*100)+L.T(" см</size>\n")
                +L.T("<size=80%>Низ <b>")+Mathf.RoundToInt(sizes[0]*100)+L.T("</b> · середина <b>")+Mathf.RoundToInt(sizes[1]*100)+L.T("</b> · голова <b>")+Mathf.RoundToInt(sizes[2]*100)+L.T("</b> см</size>\n")
                +L.T("<size=70%>Наряд: ")+string.Join(", ",wants.Select(w=>(worn.Contains(w)?"<color=#2E8B3A>":"")+Pieces[w%Pieces.Length]+(worn.Contains(w)?" ✓</color>":"")))+"</size>"
                +(face>=0?L.T("\n<size=70%>Смотрит ")+FaceNames[face%FaceNames.Length]+L.T(" (куда морковка)</size>"):"")
                :L.T("<b>ЧЕРТЁЖ</b>\n<size=70%>Сегодня его видно только с галереи: спросите тех, кто наверху.</size>");
            if(sheet.text!=text)sheet.text=text;
            // Three balls to scale (a metre of snow is half a metre of paper), on the right of the sheet.
            var right=Quaternion.LookRotation(-boardNormal,Vector3.up)*Vector3.right;var basePoint=boardAt+right*.75f+Vector3.down*.65f-boardNormal*.0f+boardNormal*.02f;float y=0;
            for(int i=0;i<3;i++)
            {
                balls[i].enabled=sees;if(!sees)continue;float r=sizes[i]*.5f;var c=basePoint+Vector3.up*(y+r);y+=2*r*.92f;
                for(int k=0;k<40;k++){float a=k*Mathf.PI*2/40;balls[i].SetPosition(k,c+right*Mathf.Cos(a)*r+Vector3.up*Mathf.Sin(a)*r);}
            }
            arrow.enabled=sees&&face>=0;if(arrow.enabled){var top=basePoint+Vector3.up*(y+.05f);arrow.SetPosition(0,top-right*.15f);arrow.SetPosition(1,top+right*.15f);arrow.SetPosition(2,top+right*.08f+Vector3.up*.05f);}
            // The server pushes with the previously announced direction, then randomises
            // the next one. A first or skipped snapshot cannot tell us which way it blew.
            int g=(int?)s["gusts"]??0;
            if(gusts>=0 && g==gusts+1 && inside && nextGust>=0 && nextGust<GustDirections.Length)
            {
                var dir=GustDirections[nextGust];
                gust.transform.SetPositionAndRotation(ring-dir*4f+Vector3.up,Quaternion.LookRotation(dir,Vector3.up));
                gust.Play();Play(whoosh,.9f);
            }
            gusts=g;nextGust=(int?)s["gust"]??-1;
            // Done: the snowman stands in gold light (held: the last seconds before the room counts it).
            bool done=(int?)s["held"]>0;if(done&&!wasDone){doneAt=Time.time;Play(cheer);}wasDone=done;
            glow.intensity=done?2.2f+.6f*Mathf.Sin(Time.time*7):Mathf.Max(0,glow.intensity-Time.deltaTime*2);
            if(lastWorn>=0&&worn.Count!=lastWorn)Play(cheer,.25f);lastWorn=worn.Count;
        }
        // The dressing drawn on the room's props (NativeProps): a hat with a brim, a carrot, a striped scarf, coal, a broom.
        internal static Color PropColor(string kind)=>kind=="snowman_hat"?new Color(.06f,.06f,.07f):kind=="snowman_carrot"?new Color(.95f,.45f,.08f):kind=="snowman_scarf"?new Color(.75f,.1f,.1f):kind=="snowman_coal"?new Color(.05f,.05f,.05f):kind=="snowman_broom"?new Color(.5f,.34f,.17f):new Color(.55f,.53f,.5f);
        internal static void Decorate(string kind,Transform root,Vector3 size,List<UnityEngine.Object> owned)
        {
            Material M(Color c){var m=new Material(Shader.Find("Standard")){color=c};owned.Add(m);return m;}
            GameObject Part(PrimitiveType t,Vector3 local,Vector3 scale,Material m,Quaternion? turn=null){var go=GameObject.CreatePrimitive(t);UnityEngine.Object.Destroy(go.GetComponent<Collider>());go.transform.SetParent(root,false);go.transform.localPosition=local;go.transform.localScale=scale;if(turn.HasValue)go.transform.localRotation=turn.Value;go.GetComponent<Renderer>().sharedMaterial=m;return go;}
            switch(kind)
            {
                case "snowman_hat":Part(PrimitiveType.Cylinder,new Vector3(0,-size.y/2+.01f,0),new Vector3(size.x*1.6f,.01f,size.z*1.6f),M(new Color(.05f,.05f,.06f)));Part(PrimitiveType.Cylinder,new Vector3(0,-size.y/2+.05f,0),new Vector3(size.x*1.02f,.02f,size.z*1.02f),M(new Color(.55f,.08f,.08f)));break;
                case "snowman_carrot":Part(PrimitiveType.Cylinder,new Vector3(0,size.y*.45f,0),new Vector3(size.x*.55f,size.y*.12f,size.z*.55f),M(new Color(.95f,.5f,.1f)));Part(PrimitiveType.Capsule,new Vector3(0,-size.y/2-.02f,0),new Vector3(.06f,.03f,.06f),M(new Color(.2f,.5f,.15f)));break;
                case "snowman_scarf":for(int i=-1;i<=1;i++)Part(PrimitiveType.Cube,new Vector3(i*size.x*.3f,0,0),new Vector3(.04f,size.y*1.05f,size.z*1.05f),M(new Color(.95f,.9f,.85f)));Part(PrimitiveType.Cube,new Vector3(size.x*.42f,-.12f,0),new Vector3(.12f,.22f,size.z*.9f),M(new Color(.75f,.1f,.1f)));break;
                case "snowman_coal":for(int i=0;i<3;i++)Part(PrimitiveType.Sphere,new Vector3((i-1)*.06f,.03f,(i%2)*.03f),Vector3.one*.06f,M(new Color(.04f,.04f,.04f)));break;
                case "snowman_broom":Part(PrimitiveType.Cylinder,new Vector3(size.x*.48f,0,0),new Vector3(.18f,.09f,.18f),M(new Color(.78f,.62f,.3f)),Quaternion.Euler(0,0,90));break;
            }
        }
    }
}
