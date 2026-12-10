using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace StarlightCabaret
{
    // The creaking floor as it is drawn (2.18.3). The server's grid (cols × rows of `tile` metres from `origin`) is laid
    // as loose floorboard panels a few centimetres proud of the floor, dark gaps between them: four planks each, worn
    // and dusty, every panel a little different. The safe path is chalked on the panels and glows faintly warm, for the
    // gallery only (and the staff): from the floor a walker sees boards like any other. A panel stepped on dips and
    // rocks and now and then creaks, puffing dust from its seams; the wrong one gives way under the walker with a crack
    // (the server has already sent them back to the start), drops and rises again.
    internal sealed class QuestFloor
    {
        sealed class Tile
        {
            internal Transform Panel;internal Renderer Board,Glow,Chalk;internal Vector3 Home;
            internal float Kick,Fall=-1;internal Vector3 Axis=Vector3.right;internal float Phase;
        }
        readonly Tile[] tiles;readonly int cols,rows;readonly float size;readonly Vector3 origin;readonly Transform root;
        readonly List<UnityEngine.Object> owned;
        readonly ParticleSystem dust;readonly AudioSource[] voices=new AudioSource[4];int voice;
        readonly AudioClip[] creaks;readonly AudioClip crack;
        // Where each player in the room last stood on the grid (tile index, or -1), and where they were.
        readonly Dictionary<int,(int tile,Vector3 at)> people=new Dictionary<int,(int,Vector3)>();
        // Falls seen so far in this run (-1 before the first word of one): the server names the panel of each wrong step.
        int falls=-1;bool rugDone;bool? marked;
        internal static int Panels(QuestFloor floor)=>floor?.tiles.Length??0;
        /// For the checks: panels chalked right now (as the local player sees them) and panels that have given way.
        internal int Chalked=>tiles.Count(t=>t.Chalk&&t.Chalk.enabled);
        internal int Fallen{get;private set;}
        internal int Creaked{get;private set;}

        internal QuestFloor(Transform holder,JObject puzzle,List<UnityEngine.Object> owned)
        {
            this.owned=owned;cols=(int)puzzle["cols"];rows=(int)puzzle["rows"];size=(float)puzzle["tile"];
            origin=new Vector3((float)puzzle["origin"][0],(float)puzzle["origin"][1],(float)puzzle["origin"][2]);
            root=new GameObject("Quest floor").transform;root.SetParent(holder,true);root.position=origin;
            var random=new System.Random(9187);
            var lit=WardrobeModels.LitShader();
            var boards=new Material(lit){name="Quest floorboards",enableInstancing=true};owned.Add(boards);
            var planks=Planks(random);boards.mainTexture=planks;if(boards.HasProperty("_BaseMap"))boards.SetTexture("_BaseMap",planks);
            // (The wing's own floors carry their lamp light baked in: lit only by the lamps and the night sky's reflection these
            // boards came out slate grey beside them. Matte, the planks glowing a little with the room's light.)
            Matte(boards,planks,Board);
            var gap=new Material(lit){name="Quest floor gaps",color=new Color(.05f,.035f,.025f)};owned.Add(gap);
            var sprites=Shader.Find("Sprites/Default");
            var glow=new Material(sprites){name="Quest floor glow",mainTexture=Radial(),color=new Color(1f,.72f,.38f,.34f)};owned.Add(glow);
            var chalk=new Material(sprites){name="Quest floor chalk",mainTexture=Chalk(random),color=new Color(1f,.95f,.86f,.82f)};owned.Add(chalk);
            var brass=new Material(lit){name="Quest floor threshold",color=new Color(.72f,.55f,.24f)};Matte(brass,null,new Color(.42f,.3f,.12f));if(brass.HasProperty("_Metallic"))brass.SetFloat("_Metallic",.7f);if(brass.HasProperty("_Glossiness"))brass.SetFloat("_Glossiness",.55f);owned.Add(brass);
            float wide=cols*size,deep=rows*size;
            // What shows in the gaps: the dark under the boards.
            Box("Quest floor under",new Vector3(wide/2,.004f,deep/2),new Vector3(wide+.03f,.008f,deep+.03f),gap,root);
            // The far end's brass threshold: past it is the drawing room, and safety.
            Box("Quest floor threshold",new Vector3(wide/2,.008f,deep+.045f),new Vector3(wide+.03f,.016f,.07f),brass,root);
            tiles=new Tile[cols*rows];var block=new MaterialPropertyBlock();
            for(int r=0;r<rows;r++)for(int c=0;c<cols;c++)
            {
                var tile=new Tile();var panel=new GameObject("Quest floor panel").transform;panel.SetParent(root,false);
                tile.Home=new Vector3((c+.5f)*size,0,(r+.5f)*size);panel.localPosition=tile.Home;panel.localRotation=Quaternion.Euler(0,random.Next(2)*180,0);tile.Panel=panel;
                // (Named as before: the checks count the room's tiles by this name.)
                tile.Board=Box("Quest tile",new Vector3(0,.014f,0),new Vector3(size-.028f,.028f,size-.028f),boards,panel);
                block.Clear();float shade=.82f+(float)random.NextDouble()*.26f;block.SetColor("_Color",new Color(shade,shade*(.97f+(float)random.NextDouble()*.05f),shade*(.92f+(float)random.NextDouble()*.08f)));
                int quarter=random.Next(4);var st=new Vector4(.5f,.5f,(quarter%2)*.5f,(quarter/2)*.5f);block.SetVector("_MainTex_ST",st);block.SetVector("_BaseMap_ST",st);
                block.SetColor("_EmissionColor",Board*shade);tile.Board.SetPropertyBlock(block);
                tile.Glow=Flat("Quest tile mark",size*1.05f,glow,panel,.0295f);tile.Chalk=Flat("Quest tile mark",size*.74f,chalk,panel,.0305f);
                tile.Chalk.transform.localRotation=Quaternion.Euler(90,random.Next(360),0);
                tile.Phase=(float)random.NextDouble()*10;tiles[r*cols+c]=tile;
            }
            dust=Dust(root);
            Motes(root,wide,deep);
            creaks=Enumerable.Range(0,4).Select(i=>Creak(i)).ToArray();crack=Crack();
            for(int i=0;i<voices.Length;i++)
            {
                var a=new GameObject("Quest floor voice").AddComponent<AudioSource>();a.transform.SetParent(root,false);a.playOnAwake=false;a.spatialBlend=1;
                a.rolloffMode=AudioRolloffMode.Linear;a.minDistance=1.5f;a.maxDistance=20;a.dopplerLevel=0;voices[i]=a;
            }
            Idle();
        }
        static readonly Color Board=new Color(.8f,.74f,.64f);
        /// No highlights or reflections (the night sky's blue at a low angle), and `glow` times `map` as emission.
        static void Matte(Material m,Texture map,Color glow)
        {
            foreach(var name in new[]{"_Glossiness","_Smoothness","_GlossMapScale"})if(m.HasProperty(name))m.SetFloat(name,0);
            if(m.HasProperty("_SpecularHighlights")){m.SetFloat("_SpecularHighlights",0);m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");}
            if(m.HasProperty("_GlossyReflections")){m.SetFloat("_GlossyReflections",0);m.EnableKeyword("_GLOSSYREFLECTIONS_OFF");}
            if(m.HasProperty("_EnvironmentReflections")){m.SetFloat("_EnvironmentReflections",0);m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");}
            if(!m.HasProperty("_EmissionColor"))return;
            m.EnableKeyword("_EMISSION");m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;m.SetColor("_EmissionColor",glow);if(map&&m.HasProperty("_EmissionMap"))m.SetTexture("_EmissionMap",map);
        }
        Renderer Box(string name,Vector3 at,Vector3 scale,Material material,Transform parent)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);UnityEngine.Object.Destroy(go.GetComponent<Collider>());go.name=name;go.transform.SetParent(parent,false);
            go.transform.localPosition=at;go.transform.localScale=scale;var r=go.GetComponent<Renderer>();r.sharedMaterial=material;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;return r;
        }
        Renderer Flat(string name,float side,Material material,Transform parent,float y)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Quad);UnityEngine.Object.Destroy(go.GetComponent<Collider>());go.name=name;go.transform.SetParent(parent,false);
            go.transform.localPosition=new Vector3(0,y,0);go.transform.localRotation=Quaternion.Euler(90,0,0);go.transform.localScale=Vector3.one*side;
            var r=go.GetComponent<Renderer>();r.sharedMaterial=material;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;r.enabled=false;return r;
        }

        // ---- presentation
        /// Nobody in the room: plain boards at rest.
        internal void Idle(){HideRug();Mark(null,false);Lamp(-1,0);people.Clear();falls=-1;Animate();}
        /// A run: the safe path for the gallery (`guide`), steps and slips of everybody on the floor.
        internal void Present(JArray safe,bool guide,JArray fell,int room,int lamp=-1,int lampRows=3)
        {
            HideRug();
            lampRow=lamp;litRows=lampRows;
            Mark(safe,guide);
            Lamp(lamp,lampRows);
            var seen=new HashSet<int>();
            var players=NativeCabaretClient.World?["players"] as JArray;int me=CabaretNetwork.Actor;
            if(players!=null)foreach(var p in players)
            {
                if(p["wing"]==null||p["wing"].Type!=JTokenType.Integer||(int)p["wing"]!=room)continue;int actor=(int)p["actor"];
                Vector3 at;if(actor==me&&PlayerController.instance&&PlayerController.instance.rb)at=PlayerController.instance.rb.position;
                else{var w=p["position"] as JArray;if(w==null||w.Count<3)continue;at=new Vector3((float)w[0],(float)w[1],(float)w[2]);}
                seen.Add(actor);int tile=TileAt(at);
                if(people.TryGetValue(actor,out var was))
                {
                    // (Put back to the start is not a step: no creak on the way.)
                    if(tile>=0&&tile!=was.tile&&(at-was.at).sqrMagnitude<1.6f*1.6f)Step(tile,actor==me);
                }
                people[actor]=(tile,at);
            }
            foreach(var gone in people.Keys.Where(a=>!seen.Contains(a)).ToList())people.Remove(gone);
            // A wrong step: the server names the panel (-1 beside the grid) and who went through it.
            int count=fell!=null&&fell.Count==3?(int)fell[1]:-1;
            if(falls>=0&&count>falls){int panel=(int)fell[0];if(panel>=0&&panel<tiles.Length)GiveWay(panel,(int)fell[2]==me);}
            falls=count;
            Animate();
        }
        int TileAt(Vector3 at)
        {
            if(at.y>origin.y+1.8f)return -1;var local=at-origin;int c=Mathf.FloorToInt(local.x/size),r=Mathf.FloorToInt(local.z/size);
            return c>=0&&c<cols&&r>=0&&r<rows?r*cols+c:-1;
        }
        void Mark(JArray safe,bool guide)
        {
            bool any=guide&&safe!=null;
            // Hard (2.25): only the rows under the gallery's lamp are chalked; it walks the rows and back (the server says where).
            for(int i=0;i<tiles.Length;i++){int row=i/cols;bool on=any&&i<safe.Count&&(int)safe[i]==1&&(lampRow<0||row>=lampRow&&row<lampRow+litRows);if(tiles[i].Chalk.enabled!=on){tiles[i].Chalk.enabled=on;tiles[i].Glow.enabled=on;}}
            if(marked!=any){marked=any;Debug.Log("[Native Cabaret] Creaking floor: "+(any?"the safe path is chalked for the gallery ("+Chalked+" panels)":"no chalk shown here"));}
        }
        int lampRow=-1,litRows=3;Light lamp;GameObject lampCone;
        /// The hard floor's lamp: one warm unshadowed spot over the lit rows, gliding from row to row.
        void Lamp(int first,int count)
        {
            if(first<0){if(lamp&&lamp.enabled){lamp.enabled=false;lampCone.SetActive(false);}return;}
            if(!lamp)
            {
                var go=new GameObject("Quest floor lamp");go.transform.SetParent(root,false);go.transform.localRotation=Quaternion.Euler(90,0,0);
                lamp=go.AddComponent<Light>();lamp.type=LightType.Spot;lamp.color=new Color(1f,.83f,.55f);lamp.intensity=5.5f;lamp.range=7f;lamp.spotAngle=46f;lamp.shadows=LightShadows.None;
                lampCone=GameObject.CreatePrimitive(PrimitiveType.Sphere);UnityEngine.Object.Destroy(lampCone.GetComponent<Collider>());lampCone.name="Quest floor lamp bulb";lampCone.transform.SetParent(go.transform,false);lampCone.transform.localScale=Vector3.one*.22f;
                var r=lampCone.GetComponent<Renderer>();r.material.color=new Color(1f,.9f,.65f);r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                lamp.transform.localPosition=new Vector3(cols*size*.5f,3.9f,(first+count*.5f)*size);
            }
            if(!lamp.enabled){lamp.enabled=true;lampCone.SetActive(true);}
            var want=new Vector3(cols*size*.5f,3.9f,(first+count*.5f)*size);
            lamp.transform.localPosition=Vector3.MoveTowards(lamp.transform.localPosition,want,Time.deltaTime*size*2.5f);
        }
        void Step(int tile,bool mine)
        {
            var t=tiles[tile];t.Kick=1;t.Axis=Quaternion.Euler(0,UnityEngine.Random.Range(0,360f),0)*Vector3.right;
            Puff(t,mine?5:4,.25f);
            // Not every board speaks; those that do, each in its own voice.
            if(UnityEngine.Random.value<.55f){Creaked++;Play(creaks[UnityEngine.Random.Range(0,creaks.Length)],t.Panel.position,.22f+UnityEngine.Random.value*.18f,.85f+UnityEngine.Random.value*.3f);}
        }
        void GiveWay(int tile,bool mine)
        {
            var t=tiles[tile];t.Fall=0;t.Kick=0;t.Axis=Quaternion.Euler(0,UnityEngine.Random.Range(0,360f),0)*Vector3.right;Fallen++;
            Puff(t,38,.9f);Play(crack,t.Panel.position,.9f,.95f+UnityEngine.Random.value*.1f);Play(creaks[0],t.Panel.position,.5f,.7f);
            Debug.Log("[Native Cabaret] Creaking floor: panel "+(tile%cols)+","+(tile/cols)+" gave way"+(mine?" under the local walker":""));
            if(mine)try{if(GameDirector.instance){GameDirector.instance.CameraShake?.Shake(2.5f,.35f);GameDirector.instance.CameraImpact?.Shake(3f,.1f);}}catch(Exception){}
        }
        void Animate()
        {
            float dt=Time.deltaTime,now=Time.time;
            foreach(var t in tiles)
            {
                if(!t.Panel)continue;
                if(t.Fall>=0)
                {
                    // Down in a fifth of a second, tipped; a beat in the hole; back up over half a second.
                    t.Fall+=dt;float down=t.Fall<.2f?Mathf.SmoothStep(0,1,t.Fall/.2f):t.Fall<1.5f?1:Mathf.SmoothStep(1,0,(t.Fall-1.5f)/.5f);
                    t.Panel.localPosition=t.Home+Vector3.down*.24f*down;t.Panel.localRotation=Quaternion.AngleAxis(17*down,t.Axis)*Quaternion.Euler(0,t.Panel.localEulerAngles.y,0);
                    if(t.Fall>=2f){t.Fall=-1;t.Panel.localPosition=t.Home;t.Panel.localRotation=Quaternion.Euler(0,Mathf.Round(t.Panel.localEulerAngles.y/180)*180,0);}
                    continue;
                }
                if(t.Kick<=0)continue;
                // A loose board rocks under the foot and settles.
                t.Kick=Mathf.Max(0,t.Kick-dt*1.8f);float rock=t.Kick*t.Kick;
                t.Panel.localPosition=t.Home+Vector3.down*.009f*rock;
                t.Panel.localRotation=Quaternion.AngleAxis(Mathf.Sin(now*31+t.Phase)*1.4f*rock,t.Axis)*Quaternion.Euler(0,Mathf.Round(t.Panel.localEulerAngles.y/180)*180,0);
                if(t.Kick<=0){t.Panel.localPosition=t.Home;t.Panel.localRotation=Quaternion.Euler(0,Mathf.Round(t.Panel.localEulerAngles.y/180)*180,0);}
            }
        }
        // The far end's rug lay over the last rows of the grown grid: the boards are the floor there now.
        void HideRug()
        {
            if(rugDone||!QuestWing.Instance||!QuestWing.Instance.Ready)return;rugDone=true;
            var area=new Rect(origin.x,origin.z,cols*size,rows*size);int hidden=0;
            foreach(var r in QuestWing.Instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(!r.name.StartsWith("persian_rug",StringComparison.Ordinal))continue;var b=r.bounds;
                if(b.size.y<.2f&&b.center.y<origin.y+.2f&&area.Overlaps(new Rect(b.min.x,b.min.z,b.size.x,b.size.z))){r.gameObject.SetActive(false);hidden++;}
            }
            Debug.Log("[Native Cabaret] Creaking floor: "+hidden+" rug(s) taken up off the grid");
        }

        // ---- dust and voices
        void Puff(Tile t,int count,float strength)
        {
            if(!dust)return;var at=t.Panel.position;var p=new ParticleSystem.EmitParams();
            for(int i=0;i<count;i++)
            {
                // Out of the seams round the panel.
                float side=UnityEngine.Random.Range(-.5f,.5f)*size;int edge=UnityEngine.Random.Range(0,4);var off=edge==0?new Vector3(side,0,size/2):edge==1?new Vector3(side,0,-size/2):edge==2?new Vector3(size/2,0,side):new Vector3(-size/2,0,side);
                p.position=at+off+Vector3.up*.03f;var outward=new Vector3(off.x,0,off.z).normalized;
                p.velocity=(outward*UnityEngine.Random.Range(.1f,.45f)+Vector3.up*UnityEngine.Random.Range(.05f,.35f))*strength*(1+strength);
                p.startSize=UnityEngine.Random.Range(.05f,.16f)*(.6f+strength);p.startLifetime=UnityEngine.Random.Range(1.1f,2.6f);
                p.startColor=new Color(.78f,.72f,.62f,UnityEngine.Random.Range(.18f,.4f));dust.Emit(p,1);
            }
        }
        ParticleSystem Dust(Transform parent)
        {
            var go=new GameObject("Quest floor dust");go.transform.SetParent(parent,false);var ps=go.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;main.playOnAwake=false;main.loop=false;main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=500;main.gravityModifier=-.004f;main.startSpeed=0;
            var emission=ps.emission;emission.enabled=false;var shape=ps.shape;shape.enabled=false;
            var drag=ps.limitVelocityOverLifetime;drag.enabled=true;drag.drag=1.6f;drag.limit=10;
            var fade=ps.colorOverLifetime;fade.enabled=true;var g=new Gradient();g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.12f),new GradientAlphaKey(0,1)});fade.color=g;
            var grow=ps.sizeOverLifetime;grow.enabled=true;grow.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.6f,1,1.8f));
            var renderer=go.GetComponent<ParticleSystemRenderer>();var mat=new Material(Shader.Find("Sprites/Default")){name="Quest floor dust",mainTexture=Radial()};owned.Add(mat);renderer.sharedMaterial=mat;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();return ps;
        }
        // Motes hanging in the lamplight over the boards.
        void Motes(Transform parent,float wide,float deep)
        {
            var go=new GameObject("Quest floor motes");go.transform.SetParent(parent,false);go.transform.localPosition=new Vector3(wide/2,1.6f,deep/2);var ps=go.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;main.loop=true;main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=140;main.startLifetime=new ParticleSystem.MinMaxCurve(7,12);main.startSpeed=new ParticleSystem.MinMaxCurve(.01f,.05f);
            main.startSize=new ParticleSystem.MinMaxCurve(.012f,.03f);main.startColor=new Color(1f,.9f,.72f,.35f);main.gravityModifier=0;
            var emission=ps.emission;emission.rateOverTime=11;var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(wide,2.8f,deep);
            var noise=ps.noise;noise.enabled=true;noise.strength=.04f;noise.frequency=.3f;
            var fade=ps.colorOverLifetime;fade.enabled=true;var g=new Gradient();g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.3f),new GradientAlphaKey(1,.7f),new GradientAlphaKey(0,1)});fade.color=g;
            var renderer=go.GetComponent<ParticleSystemRenderer>();var mat=new Material(Shader.Find("Sprites/Default")){name="Quest floor motes",mainTexture=Radial()};owned.Add(mat);renderer.sharedMaterial=mat;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
        }
        void Play(AudioClip clip,Vector3 at,float volume,float pitch)
        {
            var a=voices[voice++%voices.Length];if(!a)return;
            if(!a.outputAudioMixerGroup&&PlayerAvatar.instance){var mixed=PlayerAvatar.instance.GetComponentInChildren<AudioSource>(true);if(mixed)foreach(var v in voices)if(v)v.outputAudioMixerGroup=mixed.outputAudioMixerGroup;}
            a.transform.position=at+Vector3.up*.05f;a.clip=clip;a.volume=volume;a.pitch=pitch;a.Play();
        }
        // A board under weight: the stick and slip of wood on a nail, a rasping train of clicks that glides in pitch
        // through the board's own hollow ring.
        AudioClip Creak(int variant)
        {
            const int hz=22050;var random=new System.Random(4100+variant);float length=.35f+.12f*variant;int n=(int)(hz*length);var data=new float[n];
            float f0=70+25*variant,f1=f0*(1.6f+.25f*(variant%2)),phase=0;float y1=0,y2=0,z1=0,z2=0;
            float r1=.985f,w1=2*Mathf.PI*(380+60*variant)/hz,r2=.975f,w2=2*Mathf.PI*(920+110*variant)/hz;
            for(int i=0;i<n;i++)
            {
                float t=i/(float)n,f=Mathf.Lerp(f0,f1,Mathf.Sin(t*Mathf.PI*.9f))*(1+.08f*((float)random.NextDouble()-.5f));phase+=f/hz;float x=0;
                if(phase>=1){phase-=1;x=.6f+.4f*(float)random.NextDouble();}
                x+=((float)random.NextDouble()-.5f)*.04f;
                float a=2*r1*Mathf.Cos(w1)*y1-r1*r1*y2+x;y2=y1;y1=a;float b=2*r2*Mathf.Cos(w2)*z1-r2*r2*z2+x;z2=z1;z1=b;
                float env=Mathf.Min(1,t*14)*Mathf.Pow(1-t,1.4f);data[i]=(a*.06f+b*.035f)*env;
            }
            Normalise(data,.8f);var clip=AudioClip.Create("Quest floor creak "+variant,n,1,hz,false);clip.SetData(data,0);owned.Add(clip);return clip;
        }
        // The panel giving way: a split of wood, a hollow knock and the rattle of it settling.
        AudioClip Crack()
        {
            const int hz=22050;var random=new System.Random(77);int n=(int)(hz*.9f);var data=new float[n];float low=0,band=0;
            for(int i=0;i<n;i++)
            {
                float t=i/(float)hz,white=(float)random.NextDouble()*2-1;low+=(white-low)*.35f;band+=(low-band)*.12f;
                float split=(low-band)*Mathf.Exp(-t*38)*1.6f;
                float knock=Mathf.Sin(2*Mathf.PI*(62+40*Mathf.Exp(-t*9))*t)*Mathf.Exp(-t*7)*.9f;
                float rattle=t>.18f&&t<.6f?white*Mathf.Exp(-(t-.18f)*14)*.25f*(Mathf.Sin(t*170)>.6f?1:.15f):0;
                data[i]=split+knock+rattle;
            }
            Normalise(data,.95f);var clip=AudioClip.Create("Quest floor crack",n,1,hz,false);clip.SetData(data,0);owned.Add(clip);return clip;
        }
        static void Normalise(float[] data,float to){float peak=data.Max(Mathf.Abs);if(peak>1e-5f)for(int i=0;i<data.Length;i++)data[i]*=to/peak;}

        // ---- pictures
        // Four ways of laying four planks in a square panel, side by side in the four quarters of one picture: grain,
        // knots, the seams between the planks, a darker worn rim and two nails at each plank's ends.
        Texture2D Planks(System.Random random)
        {
            const int n=512,q=256;var pixels=new Color32[n*n];
            for(int quarter=0;quarter<4;quarter++)
            {
                int ox=(quarter%2)*q,oy=(quarter/2)*q;var tones=Enumerable.Range(0,4).Select(_=>new Color(.50f+(float)random.NextDouble()*.12f,.35f+(float)random.NextDouble()*.08f,.21f+(float)random.NextDouble()*.05f)).ToArray();
                var knots=Enumerable.Range(0,3).Select(_=>new Vector3(random.Next(q),random.Next(q),5+random.Next(7))).ToArray();float seed=(float)random.NextDouble()*100;
                for(int y=0;y<q;y++)for(int x=0;x<q;x++)
                {
                    int plank=x/(q/4);float across=(x%(q/4))/(float)(q/4);var c=tones[plank];
                    // Grain along the plank, bent round the knots.
                    float bend=0;foreach(var k in knots){float dx=x-k.x,dy=(y-k.y)*.35f;float d=Mathf.Sqrt(dx*dx+dy*dy);if(d<k.z*4)bend+=(k.z*4-d)/(k.z*4)*k.z*.8f*Mathf.Sign(dx);}
                    float grain=Mathf.Sin((x+bend+Noise(seed+plank*7.1f,y*.02f,x*.05f)*14)*.9f);float fine=Noise(seed,x*.7f,y*.04f);
                    float shade=.88f+.07f*grain+.1f*(fine-.5f)+.06f*(Noise(seed+3,x*.02f,y*.01f)-.5f);
                    foreach(var k in knots){float dx=x-k.x,dy=(y-k.y)*.7f;float d=Mathf.Sqrt(dx*dx+dy*dy);if(d<k.z)shade*=.62f+.25f*Mathf.Abs(Mathf.Sin(d*1.4f));}
                    // Seams between planks and the panel's worn rim.
                    if(across<.035f||across>.965f)shade*=.45f;
                    float rim=Mathf.Min(Mathf.Min(x,q-1-x),Mathf.Min(y,q-1-y));if(rim<3)shade*=.38f;else if(rim<12)shade*=.8f+.0167f*rim;
                    // Two nails at each end of each plank.
                    float nx=(plank+.5f)*(q/4f);foreach(float ny in new[]{9f,q-10f})foreach(float side in new[]{-.25f,.25f}){float dx=x-(nx+side*(q/4f)),dy=y-ny;if(dx*dx+dy*dy<4.5f)shade=.22f;}
                    // Dust in the corners.
                    float corner=Mathf.Clamp01(1-rim/18f);var col=Color.Lerp(c*shade,new Color(.62f,.58f,.52f),corner*.35f);
                    pixels[(oy+y)*n+ox+x]=col;
                }
            }
            var texture=new Texture2D(n,n,TextureFormat.RGB24,true){name="Quest floorboards",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,anisoLevel=4};texture.SetPixels32(pixels);texture.Apply(true,true);owned.Add(texture);return texture;
        }
        // A chalk ring drawn by hand: a little out of round, the stroke uneven and grainy, its ends overlapping.
        Texture2D Chalk(System.Random random)
        {
            const int n=128;var pixels=new Color32[n*n];float wobble=(float)random.NextDouble()*10;
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float u=(x+.5f)/n*2-1,v=(y+.5f)/n*2-1,r=Mathf.Sqrt(u*u+v*v),a=Mathf.Atan2(v,u);
                float ring=.72f+.05f*Mathf.Sin(a*2+wobble)+.025f*Mathf.Sin(a*5+wobble*2);float width=.075f+.02f*Mathf.Sin(a*3+1);
                float stroke=Mathf.Clamp01(1-Mathf.Abs(r-ring)/width);stroke=stroke*stroke*(3-2*stroke);
                // (The gap where the hand lifted, and the overlap where it began.)
                float lift=Mathf.Repeat(a+Mathf.PI*.25f,Mathf.PI*2);if(lift<.25f)stroke*=lift/.25f;
                float dot=Mathf.Clamp01(1-r/.14f);
                float grain=Hash(x*7+y*131)*.6f+.4f;float alpha=Mathf.Max(stroke,dot*.9f)*grain;
                pixels[y*n+x]=new Color(1,1,1,alpha);
            }
            var texture=new Texture2D(n,n,TextureFormat.RGBA32,true){name="Quest floor chalk",wrapMode=TextureWrapMode.Clamp};texture.SetPixels32(pixels);texture.Apply(true,true);owned.Add(texture);return texture;
        }
        Texture2D radial;
        Texture2D Radial()
        {
            if(radial)return radial;const int n=64;var pixels=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){float u=(x+.5f)/n*2-1,v=(y+.5f)/n*2-1;float a=Mathf.Clamp01(1-Mathf.Sqrt(u*u+v*v));pixels[y*n+x]=new Color(1,1,1,a*a);}
            radial=new Texture2D(n,n,TextureFormat.RGBA32,true){name="Quest soft dot",wrapMode=TextureWrapMode.Clamp};radial.SetPixels32(pixels);radial.Apply(true,true);owned.Add(radial);return radial;
        }
        static float Hash(int i){unchecked{uint h=(uint)i*2654435761u;h^=h>>15;h*=2246822519u;h^=h>>13;return (h&0xFFFF)/65535f;}}
        static float Noise(float seed,float x,float y)
        {
            int xi=Mathf.FloorToInt(x),yi=Mathf.FloorToInt(y);float fx=x-xi,fy=y-yi;fx=fx*fx*(3-2*fx);fy=fy*fy*(3-2*fy);int s=(int)(seed*977);
            float a=Hash(xi*73856093^yi*19349663^s),b=Hash((xi+1)*73856093^yi*19349663^s),c=Hash(xi*73856093^(yi+1)*19349663^s),d=Hash((xi+1)*73856093^(yi+1)*19349663^s);
            return Mathf.Lerp(Mathf.Lerp(a,b,fx),Mathf.Lerp(c,d,fx),fy);
        }
    }
}
