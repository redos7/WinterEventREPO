using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
namespace StarlightCabaret
{
    // 2.25 «Сейф» as it is drawn (the rules are the server's, Server/src/quest_safe.rs). The safe's door stands on the
    // iron cabinet baked into the vault: five panels (wires, lamps, sign keys, levers, the wheel), each covered by a
    // blank plate when it is not in this run, each with a small lamp that turns from red to green when it is open, and
    // the serial on a brass plate. Only someone in the vault (and the staff) sees what is on it. The manual's pages on
    // the archive's walls and the gauge on the wall they share show only to the archive (and the staff); the wall
    // between them is solid as well. When every module is open the door swings back on a gold-lit inside.
    internal sealed class QuestSafe
    {
        static readonly string[] WireNames={L.T("красный"),L.T("синий"),L.T("жёлтый"),L.T("белый"),L.T("чёрный")};
        static readonly string[] WireHex={"#E0412F","#4A78E8","#F2CC3A","#F2F0EA","#3A3A3A"};
        static readonly Color[] WireColors={new Color(.78f,.12f,.08f),new Color(.12f,.28f,.8f),new Color(.9f,.72f,.1f),new Color(.9f,.9f,.86f),new Color(.06f,.06f,.06f)};
        static readonly string[] LampNames={L.T("КРАСНАЯ"),L.T("СИНЯЯ"),L.T("ЖЁЛТАЯ"),L.T("ЗЕЛЁНАЯ")};
        static readonly string[] LampHex={"#FF5040","#5A8CFF","#FFD84A","#55E070"};
        static readonly Color[] LampColors={new Color(1f,.18f,.1f),new Color(.2f,.45f,1f),new Color(1f,.8f,.15f),new Color(.2f,.95f,.3f)};
        static readonly string[] Captions={L.T("ПРОВОДА"),L.T("ЛАМПЫ"),L.T("ЗНАКИ"),L.T("РЫЧАГИ"),L.T("ДИСК")};
        static readonly string[] Kinds={"wires","lamps","symbols","levers","tumbler"};
        readonly List<UnityEngine.Object> owned;readonly Transform root,door;readonly TMP_FontAsset font;readonly Sprite[] signs;readonly Material signMaterial;
        readonly Vector3[] points;readonly Vector3 normal,across,vaultMin,vaultMax;
        readonly Material steel,brass,dark,ivory,keyDone,gold,red,green,dial,needleMat;readonly Material[] wireMat=new Material[5],lampOff=new Material[4],lampOn=new Material[4];
        readonly Transform[] wireWhole=new Transform[5];readonly GameObject[] wireStubs=new GameObject[5];readonly Renderer[] wireRenderers=new Renderer[5];
        readonly Renderer[] lamps=new Renderer[4];readonly Light flash;readonly Renderer[] pips=new Renderer[5];
        readonly Transform[] keys=new Transform[4];readonly SpriteRenderer[] keySigns=new SpriteRenderer[4];readonly Renderer[] keyFaces=new Renderer[4];
        readonly Transform[] levers=new Transform[3];readonly Transform handle;readonly Renderer leverLamp;
        readonly Transform wheel;readonly Transform[] controls=new Transform[5];readonly GameObject[] covers=new GameObject[5];readonly Renderer[] status=new Renderer[5];
        readonly TextMeshPro serial,vaultSign,archiveSign,gaugeText;readonly TextMeshPro[] pages;readonly SpriteRenderer[] grid=new SpriteRenderer[24];
        readonly Transform needle,gaugeRoot,target;readonly Renderer inside;readonly Light glow;readonly Light bangLight;
        readonly AudioSource voice,gaugeVoice;readonly AudioClip click,clunk,snip,bang,open;readonly AudioClip[] beeps=new AudioClip[4];
        string run;int lastPos=-999,lastBang=-1,lastFlash=-1,lastOpened=-1;string lastUp="",lastCut="";float openAt=-99,closeAfter=-99,bangAt=-99;bool wasOpen;
        string pageKey="";JToken lastManual;string manualText="";
        // 2.25 second pass: the door's bolts, sparks for a cut or a bang, dust in the lamp light, the vault's ticking.
        readonly Transform[] bolts=new Transform[4];readonly ParticleSystem sparks,dust;readonly AudioSource ticker;int lastPressed=-1;bool running;

        Material Mat(Color color,float metal,float gloss,Color glow=default)
        {
            var m=new Material(WardrobeModels.LitShader());owned.Add(m);if(m.HasProperty("_Color"))m.SetColor("_Color",color);if(m.HasProperty("_Metallic"))m.SetFloat("_Metallic",metal);if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",gloss);
            if(glow.maxColorComponent>0&&m.HasProperty("_EmissionColor")){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",glow);}return m;
        }
        GameObject Part(PrimitiveType type,Transform parent,Vector3 local,Vector3 scale,Material material,string name)
        {
            var go=GameObject.CreatePrimitive(type);UnityEngine.Object.Destroy(go.GetComponent<Collider>());go.name=name;go.transform.SetParent(parent,false);go.transform.localPosition=local;go.transform.localScale=scale;
            var r=go.GetComponent<Renderer>();r.sharedMaterial=material;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;return go;
        }
        TextMeshPro Text(Transform parent,Vector3 world,Vector3 facing,Vector2 size,float max,Color color,string name)
        {
            var go=new GameObject(name);go.transform.SetParent(parent,true);go.transform.position=world+facing*.02f;go.transform.rotation=Quaternion.LookRotation(-facing,Vector3.up);
            var t=go.AddComponent<TextMeshPro>();if(font)t.font=font;t.rectTransform.sizeDelta=size;t.alignment=TextAlignmentOptions.Center;t.enableAutoSizing=true;t.fontSizeMin=.3f;t.fontSizeMax=max;t.color=color;t.richText=true;
            t.textWrappingMode=TextWrappingModes.Normal;t.overflowMode=TextOverflowModes.Truncate;t.text="";return t;
        }
        // A point on the door, in its own frame: `dz` across (toward +z of the map), `y` up, `out` toward the vault.
        Vector3 Door(Vector3 world)=>door.InverseTransformPoint(world);
        static float[] Tone(int hz,float seconds,Func<float,float> wave)
        {
            var data=new float[(int)(hz*seconds)];for(int i=0;i<data.Length;i++){float t=i/(float)hz;data[i]=wave(t)*Mathf.Min(1,t*300)*Mathf.Min(1,(data.Length-i)/(hz*.02f));}return data;
        }
        AudioClip Clip(string name,float seconds,Func<float,float> wave){const int hz=22050;var data=Tone(hz,seconds,wave);var c=AudioClip.Create("Quest safe "+name,data.Length,1,hz,false);c.SetData(data,0);owned.Add(c);return c;}
        AudioSource Voice(Vector3 at,float range)
        {
            var a=new GameObject("Quest safe voice").AddComponent<AudioSource>();a.transform.SetParent(root,true);a.transform.position=at;a.playOnAwake=false;a.spatialBlend=1;a.rolloffMode=AudioRolloffMode.Linear;a.minDistance=1.2f;a.maxDistance=range;a.dopplerLevel=0;return a;
        }

        internal QuestSafe(Transform holder,JObject puzzle,List<UnityEngine.Object> owned,TMP_FontAsset font,Sprite[] signs,Material signMaterial)
        {
            this.owned=owned;this.font=font;this.signs=signs;this.signMaterial=signMaterial;
            points=puzzle["buttons"].Select(V).ToArray();var vault=puzzle["vault"];vaultMin=V(vault["min"]);vaultMax=V(vault["max"]);
            var centre=(vaultMin+vaultMax)/2;normal=new Vector3(Mathf.Sign(centre.x-points[0].x),0,0);across=Vector3.Cross(Vector3.up,normal);
            root=new GameObject("Quest safe").transform;root.SetParent(holder,true);
            float faceX=points[0].x,midZ=(points[0].z+points[4].z)/2;midZ=points.Average(p=>p.z);
            // The door: hinged on its left edge as one faces it, 2.3 m wide, 1.85 m tall, a few centimetres proud of the cabinet.
            var hinge=new Vector3(faceX,0,midZ)-across*1.15f;
            door=new GameObject("Quest safe door").transform;door.SetParent(root,false);door.position=hinge;door.rotation=Quaternion.LookRotation(normal,Vector3.up);
            steel=Mat(new Color(.2f,.22f,.24f),.75f,.45f);brass=Mat(new Color(.78f,.58f,.24f),1f,.6f);dark=Mat(new Color(.05f,.05f,.06f),.4f,.3f);ivory=Mat(new Color(.9f,.86f,.74f),0,.35f);
            keyDone=Mat(new Color(.5f,.9f,.55f),0,.35f,new Color(.05f,.3f,.08f));gold=Mat(new Color(1f,.8f,.35f),1f,.7f,new Color(1.2f,.8f,.25f));red=Mat(new Color(.6f,.05f,.04f),0,.6f,new Color(.9f,.08f,.04f));green=Mat(new Color(.1f,.6f,.15f),0,.6f,new Color(.1f,1.2f,.25f));
            dial=Mat(new Color(.92f,.9f,.84f),0,.3f);needleMat=Mat(new Color(.8f,.08f,.05f),0,.4f,new Color(.4f,.02f,.01f));
            for(int i=0;i<5;i++)wireMat[i]=Mat(WireColors[i],.1f,.5f);
            for(int i=0;i<4;i++){lampOff[i]=Mat(LampColors[i]*.35f,0,.8f);lampOn[i]=Mat(LampColors[i],0,.8f,LampColors[i]*2.4f);}
            // The door plate and its brass frame.
            Part(PrimitiveType.Cube,door,new Vector3(1.15f,.95f,-.02f),new Vector3(2.3f,1.8f,.12f),steel,"Safe door");
            {
                // Rivets round the door's edge and between its panels; heavy hinge barrels; bolts on the free edge
                // that run back before the door swings.
                var riv=new QuestKit();
                for(float x=.08f;x<2.25f;x+=.115f){riv.Box(new Vector3(x,.07f,.045f),new Vector3(.028f,.028f,.014f));riv.Box(new Vector3(x,1.83f,.045f),new Vector3(.028f,.028f,.014f));}
                for(float y=.18f;y<1.75f;y+=.115f){riv.Box(new Vector3(.07f,y,.045f),new Vector3(.028f,.028f,.014f));riv.Box(new Vector3(2.23f,y,.045f),new Vector3(.028f,.028f,.014f));}
                for(float x=.12f;x<2.2f;x+=.16f){riv.Box(new Vector3(x,1.215f,.045f),new Vector3(.022f,.022f,.012f));riv.Box(new Vector3(x,.735f,.045f),new Vector3(.022f,.022f,.012f));}
                riv.Make(door,brass,"Safe door rivets",owned);
                var iron=new QuestKit();
                foreach(var y in new[]{.3f,.95f,1.6f}){iron.Cylinder(new Vector3(-.05f,y,-.02f),Quaternion.Euler(90,0,0),.06f,.36f,14);iron.Box(new Vector3(.12f,y,.05f),new Vector3(.3f,.12f,.02f));}
                iron.Make(door,dark,"Safe door hinges",owned);
                for(int k=0;k<4;k++)
                {
                    var bolt=new GameObject("Safe door bolt").transform;bolt.SetParent(door,false);bolt.localPosition=new Vector3(2.3f,.3f+k*.43f,-.02f);bolts[k]=bolt;
                    var b=new QuestKit();b.Cylinder(new Vector3(.02f,0,0),Quaternion.Euler(0,90,0),.045f,.3f,12);b.Make(bolt,brass,"Bolt",owned);
                }
            }
            foreach(var (x,y,w,h) in new[]{(1.15f,1.86f,2.34f,.04f),(1.15f,.04f,2.34f,.04f),(0f,.95f,.04f,1.86f),(2.3f,.95f,.04f,1.86f)})Part(PrimitiveType.Cube,door,new Vector3(x,y,.045f),new Vector3(w,h,.03f),brass,"Safe door frame");
            for(int k=0;k<3;k++)Part(PrimitiveType.Cylinder,door,new Vector3(-.03f,.35f+k*.6f,.03f),new Vector3(.07f,.12f,.07f),brass,"Safe hinge");
            // Panels: wires and lamps on top, keys and levers in the middle, the wheel below.
            var panel=new[]{(Ave(0,5),1.5f,1.0f,.5f),(Ave(5,9),1.5f,1.0f,.5f),(Ave(9,13),.98f,1.1f,.46f),(Ave(13,17),.98f,1.0f,.46f),(Ave(17,20),.5f,1.0f,.42f)};
            for(int m=0;m<5;m++)
            {
                var (pz,py,w,h)=panel[m];var at=Door(new Vector3(faceX,py,pz));
                Part(PrimitiveType.Cube,door,new Vector3(at.x,at.y,.045f),new Vector3(w,h,.01f),dark,"Safe panel");
                var cap=Text(door,door.TransformPoint(new Vector3(at.x-w/2+(m==3?.38f:.2f),at.y+h/2-.027f,.06f)),normal,new Vector2(.31f,.054f),.41f,new Color(.95f,.85f,.6f),"Safe caption");cap.text=Captions[m];
                status[m]=Part(PrimitiveType.Sphere,door,new Vector3(at.x+w/2-.05f,at.y+h/2-.05f,.06f),Vector3.one*.035f,red,"Safe module lamp").GetComponent<Renderer>();
                // Each module swaps as a unit with its cover, including lights, handles and moving parts.
                controls[m]=new GameObject("Safe "+Kinds[m]).transform;controls[m].SetParent(door,false);
                controls[m].gameObject.SetActive(false);
                covers[m]=new GameObject("Safe blank plate");covers[m].transform.SetParent(door,false);
                Part(PrimitiveType.Cube,covers[m].transform,new Vector3(at.x,at.y-.02f,.085f),new Vector3(w-.04f,h-.1f,.02f),steel,"Safe blank plate");
                for(int k=0;k<4;k++)Part(PrimitiveType.Cylinder,covers[m].transform,new Vector3(at.x+(k%2==0?-1:1)*(w/2-.06f),at.y-.02f+(k<2?-1:1)*(h/2-.1f),.1f),new Vector3(.03f,.005f,.03f),brass,"Safe rivet").transform.localRotation=Quaternion.Euler(90,0,0);
            }
            // Wires: strung top to bottom between brass posts.
            for(int i=0;i<5;i++)
            {
                var at=Door(points[i]);
                Part(PrimitiveType.Cylinder,controls[0],new Vector3(at.x,at.y+.17f,.07f),new Vector3(.04f,.02f,.04f),brass,"Wire post").transform.localRotation=Quaternion.Euler(90,0,0);
                Part(PrimitiveType.Cylinder,controls[0],new Vector3(at.x,at.y-.17f,.07f),new Vector3(.04f,.02f,.04f),brass,"Wire post").transform.localRotation=Quaternion.Euler(90,0,0);
                // A wire hangs in a loose loop between its posts, bowed out of the panel; cut, its two ends droop.
                var top=new Vector3(at.x,at.y+.17f,.075f);var bottom=new Vector3(at.x,at.y-.17f,.075f);float lean=(i%2==0?1:-1)*.025f;
                var wk=new QuestKit();wk.Tube(QuestKit.Sag(top,bottom,0,new Vector3(lean,0,.07f),12),.011f,6);
                var whole=wk.Make(controls[0],wireMat[0],"Wire",owned);wireWhole[i]=whole.transform;wireRenderers[i]=whole.GetComponent<Renderer>();
                var stubs=new GameObject("Wire cut");stubs.transform.SetParent(controls[0],false);
                var up=new QuestKit();up.Tube(new[]{top,top+new Vector3(lean*.5f,-.04f,.04f),top+new Vector3(lean,-.1f,.06f),top+new Vector3(lean*1.6f,-.13f,.05f)},.011f,6);up.Make(stubs.transform,wireMat[0],"Wire end",owned);
                var low=new QuestKit();low.Tube(new[]{bottom,bottom+new Vector3(-lean*.5f,.03f,.04f),bottom+new Vector3(-lean,.05f,.08f),bottom+new Vector3(-lean*1.4f,.02f,.11f)},.011f,6);low.Make(stubs.transform,wireMat[0],"Wire end",owned);
                wireStubs[i]=stubs;stubs.SetActive(false);
            }
            for(int i=0;i<4;i++)
            {
                var at=Door(points[5+i]);
                Part(PrimitiveType.Cylinder,controls[1],new Vector3(at.x,at.y,.06f),new Vector3(.17f,.02f,.17f),brass,"Lamp ring").transform.localRotation=Quaternion.Euler(90,0,0);
                lamps[i]=Part(PrimitiveType.Sphere,controls[1],new Vector3(at.x,at.y,.075f),new Vector3(.13f,.13f,.08f),lampOff[i],"Lamp").GetComponent<Renderer>();
                var bez=new QuestKit();bez.Ring(new Vector3(at.x,at.y,.09f),Quaternion.identity,.075f,.016f,20,6);for(int k=0;k<4;k++){float a=k*Mathf.PI/2+.6f;bez.Box(new Vector3(at.x+Mathf.Cos(a)*.1f,at.y+Mathf.Sin(a)*.1f,.07f),new Vector3(.02f,.02f,.01f));}bez.Make(controls[1],brass,"Lamp bezel",owned);
            }
            for(int i=0;i<5;i++)pips[i]=Part(PrimitiveType.Sphere,controls[1],Door(new Vector3(faceX,1.33f,Ave(5,9)-.24f+.12f*i))+new Vector3(0,0,.06f),Vector3.one*.03f,dark,"Lamp pip").GetComponent<Renderer>();
            flash=new GameObject("Safe lamp light").AddComponent<Light>();flash.transform.SetParent(controls[1],false);flash.transform.localPosition=Door(new Vector3(faceX,1.5f,Ave(5,9)))+new Vector3(0,0,.35f);flash.type=LightType.Point;flash.range=2.2f;flash.intensity=0;flash.shadows=LightShadows.None;
            for(int i=0;i<4;i++)
            {
                var at=Door(points[9+i]);var key=Part(PrimitiveType.Cube,controls[2],new Vector3(at.x,at.y,.08f),new Vector3(.2f,.2f,.05f),ivory,"Sign key");keys[i]=key.transform;keyFaces[i]=key.GetComponent<Renderer>();
                var s=new GameObject("Sign key sign").AddComponent<SpriteRenderer>();s.transform.SetParent(controls[2],false);s.transform.localPosition=new Vector3(at.x,at.y,.108f);s.transform.localRotation=Quaternion.LookRotation(Vector3.back,Vector3.up);s.transform.localScale=Vector3.one*.15f;
                s.sharedMaterial=signMaterial;s.color=new Color(.08f,.07f,.06f);s.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;keySigns[i]=s;
            }
            for(int i=0;i<3;i++)
            {
                var at=Door(points[13+i]);Part(PrimitiveType.Cube,controls[3],new Vector3(at.x,at.y,.06f),new Vector3(.08f,.3f,.02f),brass,"Lever slot");
                var pivot=new GameObject("Lever").transform;pivot.SetParent(controls[3],false);pivot.localPosition=new Vector3(at.x,at.y,.07f);levers[i]=pivot;
                Part(PrimitiveType.Cylinder,pivot,new Vector3(0,0,.1f),new Vector3(.03f,.1f,.03f),steel,"Lever rod").transform.localRotation=Quaternion.Euler(90,0,0);
                Part(PrimitiveType.Sphere,pivot,new Vector3(0,0,.21f),Vector3.one*.065f,dark,"Lever knob");
            }
            {
                var at=Door(points[16]);var pivot=new GameObject("Lever handle").transform;pivot.SetParent(controls[3],false);pivot.localPosition=new Vector3(at.x,at.y-.1f,.07f);handle=pivot;
                Part(PrimitiveType.Cylinder,pivot,new Vector3(0,.12f,.04f),new Vector3(.045f,.13f,.045f),brass,"Handle rod");Part(PrimitiveType.Sphere,pivot,new Vector3(0,.26f,.04f),Vector3.one*.09f,red,"Handle knob");
                leverLamp=Part(PrimitiveType.Sphere,controls[3],Door(new Vector3(faceX,1.17f,Ave(13,16)))+new Vector3(0,0,.095f),Vector3.one*.09f,lampOff[0],"Lever lamp").GetComponent<Renderer>();
            }
            {
                var at=Door(points[19]);wheel=new GameObject("Wheel").transform;wheel.SetParent(controls[4],false);wheel.localPosition=new Vector3(at.x,at.y,.09f);
                // A spoked brass handwheel with knobs on its rim; twenty marks round it on the door.
                var hw=new QuestKit();hw.Ring(new Vector3(0,0,.03f),Quaternion.identity,.17f,.022f,28,8);hw.Cylinder(new Vector3(0,0,.02f),Quaternion.identity,.05f,.07f,14);
                for(int k=0;k<6;k++){float a=k*Mathf.PI/3;hw.Tube(new[]{new Vector3(Mathf.Cos(a)*.04f,Mathf.Sin(a)*.04f,.03f),new Vector3(Mathf.Cos(a)*.17f,Mathf.Sin(a)*.17f,.03f)},.012f,6);
                    hw.Cylinder(new Vector3(Mathf.Cos(a)*.19f,Mathf.Sin(a)*.19f,.05f),Quaternion.identity,.016f,.06f,8);}
                hw.Make(wheel,brass,"Wheel",owned);
                var marks=new QuestKit();for(int k=0;k<20;k++){float a=k*Mathf.PI*2/20;marks.Box(new Vector3(at.x+Mathf.Sin(a)*.245f,at.y+Mathf.Cos(a)*.245f,.065f),new Vector3(.012f,k%5==0?.045f:.025f,.006f),Quaternion.Euler(0,0,-k*18));}
                marks.Make(controls[4],ivory,"Wheel marks",owned);
                foreach(var side in new[]{17,18}){var p=Door(points[side]);Part(PrimitiveType.Cube,controls[4],new Vector3(p.x,p.y,.07f),new Vector3(.1f,.16f,.03f),dark,"Wheel grip");}
            }
            serial=Text(door,door.TransformPoint(new Vector3(1.15f,1.776f,.07f)),normal,new Vector2(.52f,.09f),.78f,new Color(.12f,.09f,.04f),"Safe serial");
            Part(PrimitiveType.Cube,door,new Vector3(1.15f,1.776f,.055f),new Vector3(.54f,.10f,.01f),brass,"Serial plate");
            inside=Part(PrimitiveType.Cube,root,Vector3.zero,new Vector3(.01f,1.7f,2.2f),gold,"Safe inside").GetComponent<Renderer>();inside.transform.position=new Vector3(faceX+normal.x*.012f,.95f+points[19].y-.5f,midZ);inside.enabled=false;
            glow=new GameObject("Safe gold light").AddComponent<Light>();glow.transform.SetParent(root,false);glow.transform.position=new Vector3(faceX+normal.x*.8f,1.3f+points[19].y-.5f,midZ);glow.type=LightType.Point;glow.color=new Color(1f,.78f,.35f);glow.range=6;glow.intensity=0;glow.shadows=LightShadows.None;
            bangLight=new GameObject("Safe bang").AddComponent<Light>();bangLight.transform.SetParent(root,false);bangLight.transform.position=points[2]+normal*.4f;bangLight.type=LightType.Point;bangLight.color=new Color(1f,.55f,.2f);bangLight.range=5;bangLight.intensity=0;bangLight.shadows=LightShadows.None;
            // Signs that say what this side is for, readable from where one arrives.
            var floorY=points[19].y-.5f;
            vaultSign=Text(root,new Vector3(faceX,floorY+2.64f,midZ)+normal*.09f,normal,new Vector2(2.6f,.6f),2.2f,new Color(.95f,.88f,.66f),"Safe vault sign");
            vaultSign.text=L.T("<b>СЕЙФ</b>\n<size=55%>Правил здесь нет — они в архиве за стеной.\nОписывайте вслух всё, что видите.</size>");
            var gauge=(JArray)puzzle["gauge"];var gaugeAt=new Vector3((float)gauge[0],(float)gauge[1],(float)gauge[2]);float gy=(float)gauge[3]*Mathf.Deg2Rad;var gaugeNormal=new Vector3(Mathf.Sin(gy),0,Mathf.Cos(gy));
            archiveSign=Text(root,gaugeAt+Vector3.up*.95f,gaugeNormal,new Vector2(2.8f,.55f),2f,new Color(.95f,.88f,.66f),"Safe archive sign");
            archiveSign.text=L.T("<b>ЗА ЭТОЙ СТЕНОЙ — СЕЙФ</b>\n<size=55%>Слушайте, что там видят. Правила — на стенах. Манометр показывает диск.</size>");
            // The gauge: a dial of twenty marks over the painted one, and its needle; easy marks the number to stop at.
            gaugeRoot=new GameObject("Safe gauge").transform;gaugeRoot.SetParent(root,false);gaugeRoot.position=gaugeAt+gaugeNormal*.08f;gaugeRoot.rotation=Quaternion.LookRotation(gaugeNormal,Vector3.up);
            Part(PrimitiveType.Cylinder,gaugeRoot,Vector3.zero,new Vector3(.62f,.01f,.62f),dial,"Gauge dial").transform.localRotation=Quaternion.Euler(90,0,0);
            {var gb=new QuestKit();gb.Ring(new Vector3(0,0,.02f),Quaternion.identity,.32f,.03f,32,8);for(int k=0;k<8;k++){float a=k*Mathf.PI/4;gb.Cylinder(new Vector3(Mathf.Cos(a)*.32f,Mathf.Sin(a)*.32f,.05f),Quaternion.identity,.012f,.02f,6);}gb.Make(gaugeRoot,brass,"Gauge bezel",owned);}
            for(int k=0;k<20;k++)
            {
                float a=Angle(k)*Mathf.Deg2Rad;var mark=Text(gaugeRoot,gaugeRoot.TransformPoint(new Vector3(Mathf.Sin(a)*.24f,Mathf.Cos(a)*.24f,.02f)),gaugeNormal,new Vector2(.08f,.05f),.35f,new Color(.1f,.08f,.06f),"Gauge mark");mark.text=k.ToString();
            }
            needle=new GameObject("Gauge needle").transform;needle.SetParent(gaugeRoot,false);needle.localPosition=new Vector3(0,0,.03f);
            Part(PrimitiveType.Cube,needle,new Vector3(0,.1f,0),new Vector3(.018f,.2f,.008f),needleMat,"Needle");Part(PrimitiveType.Cylinder,gaugeRoot,new Vector3(0,0,.035f),new Vector3(.04f,.01f,.04f),brass,"Needle cap").transform.localRotation=Quaternion.Euler(90,0,0);
            target=Part(PrimitiveType.Cube,gaugeRoot,new Vector3(0,0,.022f),new Vector3(.03f,.07f,.006f),red,"Gauge target").transform;target.gameObject.SetActive(false);
            gaugeText=Text(root,gaugeAt-Vector3.up*.45f,gaugeNormal,new Vector2(.9f,.14f),.9f,new Color(.95f,.88f,.66f),"Gauge reading");
            // The manual's pages.
            var pageAt=(JArray)puzzle["pages"];pages=new TextMeshPro[pageAt.Count];
            for(int i=0;i<pageAt.Count;i++)
            {
                float y=(float)pageAt[i][3]*Mathf.Deg2Rad;var n=new Vector3(Mathf.Sin(y),0,Mathf.Cos(y));
                // A cream sheet pinned over the board: dark ink on the dark board could not be read.
                var paper=GameObject.CreatePrimitive(PrimitiveType.Quad);UnityEngine.Object.Destroy(paper.GetComponent<Collider>());paper.name="Safe manual paper";paper.transform.SetParent(root,true);
                var board=V(pageAt[i]);
                // The east board spans a projecting upright. Pack it out to the upright's face.
                if(n.x<-.9f){
                    board+=n*.076f;
                    Part(PrimitiveType.Cube,root,root.InverseTransformPoint(board-n*.03f),new Vector3(.08f,1.42f,1.75f),dark,"Manual backing");
                }
                paper.transform.position=board+n*.012f;paper.transform.rotation=Quaternion.LookRotation(-n,Vector3.up);paper.transform.localScale=new Vector3(1.7f,1.38f,1);
                paper.GetComponent<Renderer>().sharedMaterial=Mat(new Color(.93f,.89f,.78f),0,.1f);
                pages[i]=Text(root,board,n,new Vector2(1.6f,1.3f),1.1f,new Color(.12f,.1f,.08f),"Safe manual page");pages[i].alignment=TextAlignmentOptions.TopLeft;pages[i].margin=new Vector4(.03f,.03f,.03f,.03f);
            }
            for(int i=0;i<grid.Length;i++){var s=new GameObject("Safe manual sign").AddComponent<SpriteRenderer>();s.transform.SetParent(root,false);s.sharedMaterial=signMaterial;s.color=new Color(.12f,.1f,.08f);s.enabled=false;s.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;grid[i]=s;}
            // Sounds: generated, small; heard at the safe, and the wheel's clicks faintly through the wall too.
            voice=Voice(new Vector3(faceX,1.0f,midZ)+normal*.3f,9);gaugeVoice=Voice(gaugeAt,7);
            click=Clip("click",.05f,t=>Mathf.Exp(-t*160)*(Mathf.PerlinNoise(t*3000,.3f)*2-1)*.9f);
            clunk=Clip("clunk",.18f,t=>Mathf.Exp(-t*30)*Mathf.Sin(2*Mathf.PI*95*t)*.9f+Mathf.Exp(-t*90)*(Mathf.PerlinNoise(t*2000,.7f)*2-1)*.5f);
            snip=Clip("snip",.12f,t=>Mathf.Exp(-t*60)*(Mathf.PerlinNoise(t*6000,.1f)*2-1)*.8f+Mathf.Exp(-t*120)*Mathf.Sin(2*Mathf.PI*2400*t)*.3f);
            bang=Clip("bang",.9f,t=>Mathf.Exp(-t*5)*(Mathf.PerlinNoise(t*900,.5f)*2-1)+Mathf.Exp(-t*9)*Mathf.Sin(2*Mathf.PI*55*t)*.8f);
            open=Clip("open",1.6f,t=>Mathf.Exp(-t*2.5f)*.5f*(Mathf.Sin(2*Mathf.PI*523*t)+Mathf.Sin(2*Mathf.PI*659*t)*(t>.15f?1:0)+Mathf.Sin(2*Mathf.PI*784*t)*(t>.3f?1:0))+Mathf.Exp(-t*14)*(Mathf.PerlinNoise(t*1200,.2f)*2-1)*.4f);
            float[] hz={523f,659f,784f,1046f};for(int i=0;i<4;i++){float f=hz[i];beeps[i]=Clip("beep "+i,.35f,t=>Mathf.Exp(-t*7)*Mathf.Sin(2*Mathf.PI*f*t)*.6f);}
            // Sparks for a cut wire or a wrong one going off; dust drifting in the lamp light of the vault.
            sparks=new GameObject("Safe sparks").AddComponent<ParticleSystem>();sparks.transform.SetParent(root,false);
            {var m=sparks.main;m.playOnAwake=false;m.loop=false;m.startLifetime=new ParticleSystem.MinMaxCurve(.25f,.6f);m.startSpeed=new ParticleSystem.MinMaxCurve(1.2f,3.2f);m.startSize=new ParticleSystem.MinMaxCurve(.012f,.03f);
             m.maxParticles=80;m.gravityModifier=1.2f;m.simulationSpace=ParticleSystemSimulationSpace.World;m.startColor=new Color(1f,.75f,.3f);var e=sparks.emission;e.rateOverTime=0;
             var sh=sparks.shape;sh.shapeType=ParticleSystemShapeType.Sphere;sh.radius=.03f;var r=sparks.GetComponent<ParticleSystemRenderer>();r.sharedMaterial=QuestKit.Particles(new Color(1f,.8f,.4f),owned);r.renderMode=ParticleSystemRenderMode.Stretch;r.velocityScale=.04f;sparks.Stop();}
            dust=new GameObject("Safe dust").AddComponent<ParticleSystem>();dust.transform.SetParent(root,false);dust.transform.position=(vaultMin+vaultMax)/2+Vector3.up*.2f;
            {var m=dust.main;m.playOnAwake=false;m.loop=true;m.startLifetime=9f;m.startSpeed=.02f;m.startSize=new ParticleSystem.MinMaxCurve(.008f,.02f);m.maxParticles=90;m.simulationSpace=ParticleSystemSimulationSpace.World;
             m.startColor=new Color(1f,.92f,.75f,.35f);var e=dust.emission;e.rateOverTime=9;var sh=dust.shape;sh.shapeType=ParticleSystemShapeType.Box;sh.scale=new Vector3(vaultMax.x-vaultMin.x,2.4f,vaultMax.z-vaultMin.z);
             var nz=dust.noise;nz.enabled=true;nz.strength=.05f;nz.frequency=.3f;var r=dust.GetComponent<ParticleSystemRenderer>();r.sharedMaterial=QuestKit.Particles(new Color(1f,.9f,.75f,.5f),owned);dust.Stop();}
            // The vault's clockwork: a dry tick-tock while a run is on (the room's pulse), quiet enough to talk over.
            ticker=Voice(new Vector3(faceX,1.2f,midZ)+normal*.2f,7);ticker.loop=true;ticker.volume=.22f;
            ticker.clip=Clip("tick",1f,t=>{float a=t<.5f?t:t-.5f;return Mathf.Exp(-a*260)*(Mathf.PerlinNoise(t*5200,.2f)*2-1)*(t<.5f?.9f:.6f)+Mathf.Exp(-a*120)*Mathf.Sin(2*Mathf.PI*(t<.5f?1800:1500)*a)*.25f;});
            Idle();
        }
        void Spark(Vector3 at,int count){sparks.transform.position=at;sparks.Emit(count);}
        void Ticking(bool on)
        {
            if(on&&!ticker.isPlaying){if(!ticker.outputAudioMixerGroup&&PlayerAvatar.instance){var m=PlayerAvatar.instance.GetComponentInChildren<AudioSource>(true);if(m)ticker.outputAudioMixerGroup=m.outputAudioMixerGroup;}ticker.Play();}
            else if(!on&&ticker.isPlaying)ticker.Stop();
        }
        float Ave(int from,int to){float s=0;for(int i=from;i<to;i++)s+=points[i].z;return s/(to-from);}
        static Vector3 V(JToken a)=>new Vector3((float)a[0],(float)a[1],(float)a[2]);
        static float Angle(int notch)=>-150f+notch*300f/19f;
        internal bool InVault(Vector3 p)=>p.x>=vaultMin.x&&p.x<=vaultMax.x&&p.z>=vaultMin.z&&p.z<=vaultMax.z&&p.y>=vaultMin.y-1f&&p.y<=vaultMax.y+1f;
        void Play(AudioSource a,AudioClip c,float volume=1f){if(!a||!c)return;if(!a.outputAudioMixerGroup&&PlayerAvatar.instance){var mixed=PlayerAvatar.instance.GetComponentInChildren<AudioSource>(true);if(mixed)a.outputAudioMixerGroup=mixed.outputAudioMixerGroup;}a.PlayOneShot(c,volume);}
        internal void Idle()
        {
            // The door closes again a few seconds after the last one was opened (the team has been taken out by then).
            bool celebrating=Time.time<closeAfter;
            for(int m=0;m<5;m++){if(!celebrating&&covers[m]&&!covers[m].activeSelf){covers[m].SetActive(true);controls[m].gameObject.SetActive(false);}}
            foreach(var p in pages)if(p&&p.text!=""){p.text="";}foreach(var s in grid)if(s.enabled)s.enabled=false;
            if(gaugeRoot.gameObject.activeSelf)gaugeRoot.gameObject.SetActive(false);if(gaugeText.text!="")gaugeText.text="";
            if(serial.text!="№ —")serial.text="№ —";foreach(var s in keySigns)if(s.enabled)s.enabled=false;
            flash.intensity=0;run=null;pageKey="";lastPos=-999;lastPressed=-1;running=false;Ticking(false);
            bool seen=QuestKit.Watched(vaultMin,vaultMax);if(seen&&!dust.isPlaying)dust.Play();else if(!seen&&dust.isPlaying)dust.Stop();
            Swing(celebrating);
        }
        void Swing(bool openNow)
        {
            if(openNow&&!wasOpen){openAt=Time.time;Play(voice,open);}
            wasOpen=openNow;
            // The bolts run back first (0.45 s, the handwheel spinning them), then the door swings.
            float drawn=openNow?Mathf.Clamp01((Time.time-openAt)/.45f):0;for(int k=0;k<4;k++)if(bolts[k])bolts[k].localPosition=new Vector3(2.3f-.2f*drawn,bolts[k].localPosition.y,-.02f);
            if(openNow&&Time.time-openAt<.5f)wheel.localRotation*=Quaternion.Euler(0,0,-720f*Time.deltaTime);
            float t=openNow?Mathf.Clamp01((Time.time-openAt-.45f)/1.4f):0;float ease=1-(1-t)*(1-t)*(1-t);
            door.rotation=Quaternion.LookRotation(normal,Vector3.up);door.Rotate(Vector3.up,-105f*ease,Space.World);
            if(inside.enabled!=openNow)inside.enabled=openNow;glow.intensity=openNow?2.6f*ease+.4f*Mathf.Sin(Time.time*6):0;
            bangLight.intensity=Mathf.Max(0,4f*(1-(Time.time-bangAt)/.35f));
        }
        /// What pressing a part of the safe is called in the prompt.
        internal string What(int b)=>b<5?L.T("Перерезать провод ")+(b+1):b<9?L.T("Нажать лампу"):b<13?L.T("Нажать клавишу"):b<16?L.T("Перекинуть рычаг ")+(b-12):b==16?L.T("Потянуть ручку"):b==17?L.T("Повернуть диск вправо"):b==18?L.T("Повернуть диск влево"):L.T("Задвинуть засов");
        internal void Present(JObject state,bool staff,bool inRoom,Vector3 body,bool[] off)
        {
            // A new run: a new manual object (a snapshot that changed nothing of it keeps its own, so compare by text only then).
            var manualRef=state["manual"];if(!ReferenceEquals(manualRef,lastManual)){lastManual=manualRef;manualText=manualRef?.ToString(Newtonsoft.Json.Formatting.None)??"";}
            string id=(string)state["serial"]+manualText.GetHashCode();
            bool fresh=run!=id;if(fresh){run=id;lastPos=-999;lastBang=(int?)state["bang"]??0;lastUp="";lastCut="";lastFlash=-1;lastOpened=-1;}
            bool atSafe=inRoom&&InVault(body),archive=staff||(inRoom&&!atSafe),seeSafe=staff||atSafe;
            running=true;Ticking(inRoom&&atSafe||staff);if(!dust.isPlaying)dust.Play();
            var modules=(JArray)state["modules"];int opened=(int?)state["opened"]??0,total=(int?)state["total"]??modules.Count;
            bool allOpen=total>0&&opened>=total;if(allOpen)closeAfter=Time.time+4.5f;
            if(lastOpened>=0&&opened>lastOpened)Play(voice,clunk,.7f);lastOpened=opened;
            serial.text=seeSafe?"№ "+L.Letters((string)state["serial"]):"";
            for(int i=0;i<off.Length;i++)off[i]=true;
            for(int m=0;m<5;m++)
            {
                var mod=modules.FirstOrDefault(x=>(string)x["kind"]==Kinds[m]) as JObject;bool on=mod!=null;
                if(covers[m].activeSelf==on){covers[m].SetActive(!on);controls[m].gameObject.SetActive(on);}
                bool done=on&&(bool)mod["done"];status[m].sharedMaterial=!on?dark:done?green:red;
                if(on&&!done&&atSafe)for(int b=First(m);b<First(m+1);b++)off[b]=false;
                if(!on)continue;
                switch(m)
                {
                    case 0:
                    {
                        var colors=(JArray)mod["colors"];var cut=(JArray)mod["cut"];string key=string.Join("",cut);
                        for(int i=0;i<5;i++)
                        {
                            bool present=i<colors.Count;bool isCut=present&&(int)cut[i]==1;
                            if(present){var mat=wireMat[(int)colors[i]%5];wireRenderers[i].sharedMaterial=mat;foreach(var r in wireStubs[i].GetComponentsInChildren<Renderer>(true))r.sharedMaterial=mat;}
                            if(wireWhole[i].gameObject.activeSelf!=(present&&!isCut))wireWhole[i].gameObject.SetActive(present&&!isCut);
                            if(wireStubs[i].activeSelf!=isCut)wireStubs[i].SetActive(isCut);
                            if(!present||isCut)off[i]=true;
                        }
                        if(lastCut!=""&&key!=lastCut){Play(voice,snip);for(int i=0;i<5&&i<key.Length&&i<lastCut.Length;i++)if(key[i]!=lastCut[i])Spark(door.TransformPoint(Door(points[i])+new Vector3(0,0,.12f)),18);}lastCut=key;
                        break;
                    }
                    case 1:
                    {
                        var colors=(JArray)mod["lamps"];var seq=(JArray)mod["seq"];int entered=(int)mod["entered"];
                        // The sequence flashes over and over: each flash 0.55 s in a 0.85 s beat, then a 1.6 s pause.
                        float cycle=seq.Count*.85f+1.6f,t=Time.time%cycle;int beat=(int)(t/.85f);bool lit=!done&&beat<seq.Count&&t-beat*.85f<.55f;int showing=lit?(int)seq[beat]:-1;
                        for(int i=0;i<4;i++){int c=(int)colors[i]%4;lamps[i].sharedMaterial=c==showing||done?lampOn[c]:lampOff[c];}
                        flash.color=showing>=0?LampColors[showing]:Color.white;flash.intensity=showing>=0&&seeSafe?1.6f:0;
                        int flashKey=lit?beat:-1;if(flashKey!=lastFlash&&lit&&seeSafe)Play(voice,beeps[showing],.5f);lastFlash=flashKey;
                        for(int i=0;i<pips.Length;i++){bool shown=i<seq.Count;if(pips[i].gameObject.activeSelf!=shown)pips[i].gameObject.SetActive(shown);pips[i].sharedMaterial=i<entered||done?green:dark;}
                        break;
                    }
                    case 2:
                    {
                        var keySet=(JArray)mod["keys"];var pressed=((JArray)mod["pressed"]).Select(p=>(int)p).ToList();
                        if(lastPressed>=0&&pressed.Count!=lastPressed)Play(voice,pressed.Count>lastPressed?click:clunk,.9f);lastPressed=pressed.Count;
                        for(int i=0;i<4;i++)
                        {
                            bool down=done||pressed.Contains(i);keys[i].localPosition=new Vector3(keys[i].localPosition.x,keys[i].localPosition.y,down?.065f:.08f);keyFaces[i].sharedMaterial=down?keyDone:ivory;
                            var sign=signs[(int)keySet[i]%signs.Length];if(keySigns[i].sprite!=sign)keySigns[i].sprite=sign;keySigns[i].enabled=seeSafe;
                            keySigns[i].transform.localPosition=new Vector3(keys[i].localPosition.x,keys[i].localPosition.y,keys[i].localPosition.z+.028f);
                            if(down)off[9+i]=true;
                        }
                        break;
                    }
                    case 3:
                    {
                        var up=(JArray)mod["up"];string key=string.Join("",up);
                        for(int i=0;i<3;i++)levers[i].localRotation=Quaternion.Slerp(levers[i].localRotation,Quaternion.Euler((int)up[i]==1?-38:38,0,0),Time.deltaTime*12);
                        handle.localRotation=Quaternion.Slerp(handle.localRotation,Quaternion.Euler(0,0,done?-70:0),Time.deltaTime*8);
                        leverLamp.sharedMaterial=lampOn[(int)mod["lamp"]%4];
                        if(lastUp!=""&&key!=lastUp)Play(voice,clunk,.8f);lastUp=key;
                        break;
                    }
                    case 4:
                    {
                        int pos=(int)mod["pos"];
                        wheel.localRotation=Quaternion.Slerp(wheel.localRotation,Quaternion.Euler(0,0,-pos*18f),Time.deltaTime*14);
                        needle.localRotation=Quaternion.Slerp(needle.localRotation,Quaternion.Euler(0,0,-Angle(pos)),Time.deltaTime*10);
                        if(lastPos!=-999&&pos!=lastPos){Play(voice,click);if(archive)Play(gaugeVoice,click,.6f);}lastPos=pos;
                        gaugeText.text=archive?(done?L.T("<color=#55E070>ДИСК ЗАКРЫТ</color>"):L.T("ДИСК: <b>")+pos+"</b>"):"";
                        var mark=state["manual"]?["tumbler"]?["marked"];bool marked=mark!=null&&mark.Type==JTokenType.Integer;
                        if(target.gameObject.activeSelf!=marked)target.gameObject.SetActive(marked);
                        if(marked){float a=Angle((int)mark)*Mathf.Deg2Rad;target.localPosition=new Vector3(Mathf.Sin(a)*.17f,Mathf.Cos(a)*.17f,.022f);target.localRotation=Quaternion.Euler(0,0,-Angle((int)mark));}
                        break;
                    }
                }
            }
            if(!modules.Any(x=>(string)x["kind"]=="tumbler")&&gaugeText.text!="")gaugeText.text="";
            bool gaugeOn=archive&&modules.Any(x=>(string)x["kind"]=="tumbler");if(gaugeRoot.gameObject.activeSelf!=gaugeOn)gaugeRoot.gameObject.SetActive(gaugeOn);
            int bangTick=(int?)state["bang"]??0;if(bangTick!=lastBang){lastBang=bangTick;bangAt=Time.time;Play(voice,bang,1f);Spark(points[2]+normal*.15f,60);}
            Pages(state,archive);
            // The safe's face only for the vault and the staff (the wall hides it anyway); the door itself always.
            for(int i=0;i<keySigns.Length;i++)if(!seeSafe)keySigns[i].enabled=false;
            Swing(allOpen);
        }
        static int First(int m)=>m==0?0:m==1?5:m==2?9:m==3?13:m==4?17:20;
        void Pages(JObject state,bool archive)
        {
            var manual=(JObject)state["manual"];string key=(archive?"a":"x")+manualText;
            if(key==pageKey)return;pageKey=key;
            foreach(var s in grid)s.enabled=false;
            var kinds=(JArray)manual["pages"];
            for(int i=0;i<pages.Length;i++)
            {
                if(!archive){pages[i].text="";continue;}
                string kind=i<kinds.Count&&kinds[i].Type==JTokenType.String?(string)kinds[i]:null;
                pages[i].text=L.T("<size=60%>Инструкция к сейфу · лист ")+(i+1)+"</size>\n"+(kind==null?L.T("\n<i>лист пуст</i>"):Page(kind,manual,i));
            }
        }
        string Page(string kind,JObject manual,int page)
        {
            switch(kind)
            {
                case "wires":
                {
                    var rules=(JArray)manual["wires"]["rules"];var lines=new List<string>{L.T("<b>ПРОВОДА</b>"),L.T("<size=70%>Провода считают слева направо. Читайте правила по порядку — первое подходящее, и режьте один провод.</size>")};
                    int n=1;foreach(var r in rules){int when=(int)r[0],c=(int)r[1],cut=(int)r[2];lines.Add(n+++". "+Condition(when,c)+L.T(" — режьте ")+Cut(cut,c)+".");}
                    lines.Add(L.T("Иначе режьте ")+((int)manual["wires"]["else"]+1)+L.T("-й."));
                    return string.Join("\n",lines);
                }
                case "lamps":
                {
                    var rows=(JArray)manual["lamps"];var lines=new List<string>{L.T("<b>ЛАМПЫ</b>"),L.T("<size=70%>Лампы мигают по очереди. На каждую вспышку нажимайте лампу по таблице, по порядку вспышек.</size>")};
                    if(rows.Count>1)lines.Add(L.T("<size=70%>Если в номере есть гласная (А или Е) — правый столбец.</size>"));
                    for(int c=0;c<4;c++)lines.Add("<color="+LampHex[c]+">"+LampNames[c]+"</color> → "+string.Join("   |   ",rows.Select(r=>"<color="+LampHex[(int)r[c]]+">"+LampNames[(int)r[c]]+"</color>")));
                    return string.Join("\n",lines);
                }
                case "symbols":
                {
                    var cols=(JArray)manual["symbols"];
                    // The columns are drawn as signs on the lower part of the page.
                    var p=pages[page];var tr=p.transform;float w=1.5f,top=.1f;int nc=cols.Count;
                    for(int c=0;c<nc;c++)for(int r=0;r<6;r++)
                    {
                        int k=c*6+r;if(k>=grid.Length)break;var s=grid[k];s.sprite=signs[(int)cols[c][r]%signs.Length];
                        s.transform.position=tr.TransformPoint(new Vector3((c-(nc-1)/2f)*w/Mathf.Max(nc,3),top-r*.13f,0))-tr.forward*.01f;s.transform.rotation=tr.rotation;s.transform.localScale=Vector3.one*.1f;s.enabled=true;
                    }
                    return L.T("<b>ЗНАКИ</b>\n<size=70%>Все четыре знака сейфа есть только в одном столбце. Нажимайте их в порядке этого столбца, сверху вниз.</size>");
                }
                case "levers":
                {
                    var rows=(JArray)manual["levers"]["rows"];var lines=new List<string>{L.T("<b>РЫЧАГИ</b>"),L.T("<size=70%>Посмотрите, какого цвета лампа над рычагами. Поставьте рычаги слева направо, потом потяните ручку.</size>")};
                    for(int c=0;c<rows.Count&&c<4;c++)lines.Add("<color="+LampHex[c]+">"+LampNames[c]+"</color>: "+string.Join(" · ",rows[c].Select(u=>(int)u==1?L.T("вверх"):L.T("вниз"))));
                    if((bool?)manual["levers"]["flip"]==true)lines.Add(L.T("<size=70%>Если последняя цифра номера чётная — всё наоборот.</size>"));
                    return string.Join("\n",lines);
                }
                default:
                {
                    var rows=(JArray)manual["tumbler"]["rows"];var mark=manual["tumbler"]["marked"];
                    var lines=new List<string>{L.T("<b>ДИСК</b>"),L.T("<size=70%>Диск у сейфа крутят на ощупь, а где он — видно на манометре здесь, на стене. Скажите, куда и сколько крутить; на нужном числе — засов.</size>")};
                    if(mark!=null&&mark.Type==JTokenType.Integer)lines.Add(L.T("Остановите стрелку на <color=#FF5040>красной метке</color>."));
                    else{lines.Add(L.T("<size=70%>Число — по первой букве номера сейфа:</size>"));lines.Add(string.Join("   ",rows.Select(r=>L.Letters((string)r[0])+" — <b>"+(int)r[1]+"</b>")));}
                    return string.Join("\n",lines);
                }
            }
        }
        static string Wire(int c)=>"<color="+WireHex[c%5]+">"+WireNames[c%5]+"</color>";
        static string Plural(int c)=>new[]{L.T("красных"),L.T("синих"),L.T("жёлтых"),L.T("белых"),L.T("чёрных")}[c%5];
        static string Condition(int when,int c)=>when==0?L.T("Если нет ни одного ")+Wire(c).Replace(WireNames[c%5],new[]{L.T("красного"),L.T("синего"),L.T("жёлтого"),L.T("белого"),L.T("чёрного")}[c%5]):when==1?L.T("Если последний провод ")+Wire(c):when==2?L.T("Если <color=")+WireHex[c%5]+">"+Plural(c)+L.T("</color> больше одного"):when==3?L.T("Если ")+Wire(c)+L.T(" ровно один"):L.T("Если последняя цифра номера нечётная");
        static string Cut(int cut,int c)=>cut==10?L.T("последний"):cut==11?L.T("последний ")+Wire(c):cut==12?L.T("этот ")+Wire(c):L.Ru?(cut+1)+"-й":"wire "+(cut+1); // loc:keep (Russian ordinal)
    }
}
