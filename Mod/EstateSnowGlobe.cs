using System;
using UnityEngine;
using UnityEngine.Rendering;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    // Transparent glass in the built-in pipeline. The original room has no
    // reflection probes. Project its windows and lamps onto the curved surface
    // using the actual reflected ray, including for the spectator camera.
    internal sealed class GlobeGlass : MonoBehaviour
    {
        internal const float Radius=1.11f, Centre=1.65f;
        const int Around=128, Rows=49;
        readonly Vector3[] normals=new Vector3[Around*Rows];
        readonly Color32[] colours=new Color32[Around*Rows];
        Vector3 previous=Vector3.positiveInfinity;
        Mesh shell;
        internal Mesh Build(Material glass)
        {
            shell=new Mesh{name="Hand blown glass"};
            shell.MarkDynamic();
            var points=new Vector3[normals.Length];
            var triangles=new int[((Rows-1)*2-1)*Around*3];
            float start=Mathf.Asin((1.204f-Centre)/Radius);
            for(int i=0,k=0;i<Rows;i++){
                float a=Mathf.Lerp(start,Mathf.PI*.5f,i/(Rows-1f));
                for(int j=0;j<Around;j++){
                    float b=j*2*Mathf.PI/Around;
                    int n=i*Around+j,m=i*Around+(j+1)%Around;
                    normals[n]=new Vector3(Mathf.Cos(b)*Mathf.Cos(a),Mathf.Sin(a),Mathf.Sin(b)*Mathf.Cos(a));
                    points[n]=normals[n]*Radius;
                    if(i==0)continue;
                    triangles[k++]=n-Around;triangles[k++]=n;triangles[k++]=m-Around;
                    if(i<Rows-1){triangles[k++]=m-Around;triangles[k++]=n;triangles[k++]=m;}
                }
            }
            shell.vertices=points;shell.normals=normals;shell.triangles=triangles;
            gameObject.AddComponent<MeshFilter>().sharedMesh=shell;
            var renderer=gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=glass;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            return shell;
        }
        void OnWillRenderObject()
        {
            var cam=Camera.current;
            if(!cam || !shell)return;
            var eye=transform.InverseTransformPoint(cam.transform.position);
            if((previous-eye).sqrMagnitude<.000004f)return;
            previous=eye;
            for(int i=0;i<normals.Length;i++){
                var n=normals[i];var v=(eye-n*Radius).normalized;
                float facing=Vector3.Dot(n,v);
                if(facing<-.045f){colours[i]=default;continue;}
                var r=n*(2*facing)-v;
                float f=1-Mathf.Clamp01(facing),edge=f*f*f*f*f;
                float sky=Mathf.Clamp01(n.y);
                float pane=0,shine=0;
                // A row of mullioned windows, with the lower part in shade.
                if(r.y>0 && r.y<.82f){
                    float dx=Mathf.Abs(Mathf.Abs(r.x)-.90f);
                    float dy=Mathf.Abs(r.y-.41f);
                    float bar=Mathf.Abs(Mathf.Abs(r.z)-.27f);
                    pane=Mathf.Clamp01((.19f-dx)*14)*Mathf.Clamp01((.34f-dy)*14)*
                        Mathf.Clamp01((.235f-bar)*14)*Mathf.Clamp01(dy*14);
                    shine=Mathf.Clamp01(1-42*((r.y-.63f)*(r.y-.63f)+r.z*r.z));
                }
                float gleam=Mathf.Clamp01(1-Mathf.Abs(facing-.18f)*14);
                // Cool glass with a narrow second rim and the brass collar
                // reflected at grazing angles along the lower hemisphere.
                float band=Mathf.Clamp01(1-Mathf.Abs(facing-.315f)*19);
                float bounce=Mathf.Clamp01(1-Mathf.Abs(n.y+.334f)*19);
                float alpha=.036f+sky*sky*.16f+.77f*edge+.29f*pane+.59f*shine+.24f*gleam
                    +.14f*band+.17f*bounce;
                alpha*=Mathf.Clamp01((facing+.045f)*24);
                float white=Mathf.Clamp01(edge+pane+.5f*gleam+shine);
                colours[i]=new Color(Mathf.Lerp(.26f+.73f*white,1,bounce),
                    .69f+.29f*white,1-.47f*bounce,Mathf.Clamp01(alpha));
            }
            shell.colors32=colours;
        }
    }

    internal sealed partial class EstateLife
    {
        // One shared enamel ramp and six meshes for the whole miniature. The
        // original village transform still owns the railway's synchronized turn.
        Action<float,float,float> Miniature(Transform root,Transform village,Transform express)
        {
            var gltf=new StaticGltf("TreeDecor.KeepersStation.glb");
            var doc=gltf.Document;
            var colours=new Texture2D(2,2,TextureFormat.RGBA32,false){
                name="Porcelain and tin",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp
            };
            owned.Add(colours);
            if(!ImageConversion.LoadImage(colours,gltf.ImageBytes(doc["images"][0]),true))
                throw new System.IO.InvalidDataException("Keeper's station palette");
            var paint=PrintFinish("Station enamel",colours,.3f,0xb6b3b9);
            var emission=new Texture2D(2,2,TextureFormat.RGBA32,false){
                name="Candlelight",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp
            };
            owned.Add(emission);
            if(!ImageConversion.LoadImage(emission,gltf.ImageBytes(doc["images"][1]),true))
                throw new System.IO.InvalidDataException("Keeper's station illumination");
            if(paint.HasProperty("_EmissionMap")){
                paint.SetTexture("_EmissionMap",emission);
                paint.SetColor("_EmissionColor",Color.white*1.32f);
            }
            if(paint.HasProperty("_Glossiness"))paint.SetFloat("_Glossiness",.24f);
            var meshes=new System.Collections.Generic.Dictionary<string,Mesh>();
            var groups=doc["meshes"];
            for(int i=0;i<((Newtonsoft.Json.Linq.JArray)groups).Count;i++){
                var mesh=new Mesh();
                gltf.FillMesh(mesh,i,false);
                mesh.UploadMeshData(true);
                owned.Add(mesh);
                meshes.Add(mesh.name,mesh);
            }
            void Fit(Transform part,string name)
            {
                var filter=part.GetComponent<MeshFilter>();
                if(!filter)filter=part.gameObject.AddComponent<MeshFilter>();
                filter.sharedMesh=meshes[name];
                var r=part.GetComponent<MeshRenderer>();
                if(!r)r=part.gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterials=new[]{paint};
                r.receiveShadows=false;r.shadowCastingMode=ShadowCastingMode.Off;
                r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            }
            Transform Piece(Transform parent,string name,Vector3 pos)
            {
                var part=Child(parent,name,pos);
                Fit(part,name);
                return part;
            }
            Fit(village,"Village");
            Piece(root,"Rails",Y*1.20f);
            var hands=new Transform[8];
            for(int face=0;face<4;face++){
                var rot=Quaternion.Euler(0,face*90,0);
                var center=V(.164f,.873f,-.012f)+rot*Z*(face%2==0?.174f:.165f);
                var clock=Child(village,"Station clock",center);
                clock.localRotation=rot;
                hands[2*face]=Piece(clock,"Hand",O);
                hands[2*face+1]=Piece(clock,"Hand",Z*.008f);
                hands[2*face+1].localScale=V(1.4f,.69f,1);
            }
            const float platformAngle=-7, coachAngle=17.4f;
            var wheels=new Transform[6];
            for(int i=0;i<3;i++){
                var turn=Quaternion.Euler(0,-i*coachAngle,0);
                var carriage=Piece(express,i==0?"Engine":"Coach",turn*Z*.852f);
                carriage.localRotation=turn;
                for(int j=0;j<2;j++)
                    wheels[2*i+j]=Piece(carriage,"Wheelset",V(j==0?-.074f:.074f,.031f,0));
            }

            // Small haloes at the authored lanterns, tree, windows and headlamp.
            var bulbs=(Newtonsoft.Json.Linq.JArray)groups[0]["extras"]["glows"];
            var points=new Vector4[bulbs.Count];
            for(int i=0;i<points.Length;i++){
                var p=bulbs[i];
                points[i]=new Vector4((float)p[0],(float)p[1],(float)p[2],(float)p[3]);
            }
            var glows=new ParticleSystem.Particle[points.Length+1];
            var glints=GlobeParticles(root,"Festival bulbs",glows.Length,1,3048);
            var smoke=new ParticleSystem.Particle[28];
            var plumes=GlobeParticles(root,"Frosted steam",smoke.Length,2,3030);
            var lamp=PoolOfLight(express,Candle,.56f);
            lamp.transform.localPosition=V(.155f,.11f,.852f);
            // Overlapping soft spots stay on the snow and move with the
            // carriages. Rails and wheels are above this plane.
            var contact=GlobeParticles(express,"Train shadows",15,2,3015);
            var ground=contact.GetComponent<ParticleSystemRenderer>();
            ground.renderMode=ParticleSystemRenderMode.HorizontalBillboard;
            ground.localBounds=new Bounds(O,Vector3.one*2);
            var shade=new ParticleSystem.Particle[15];
            for(int i=0;i<shade.Length;i++){
                var pos=Quaternion.Euler(0,(2-i)*coachAngle/5,0)*Z*.852f;
                Place(ref shade[i],pos-Y*.008f,.173f,new Color(.08f,.09f,.18f,.48f));
            }
            return (age,surge,phase)=>{
                if(contact.particleCount==0)contact.SetParticles(shade,shade.Length);
                bool running=age<12;
                float t=Mathf.Clamp01(age/12);
                float turn=Mathf.SmoothStep(0,1,t);
                express.localRotation=Quaternion.Euler(0,platformAngle+720*turn,0);
                float steam=Window(age,12,.46f,1.65f);
                lamp.enabled=hall.Visible && running;
                lamp.intensity=.17f*steam;
                // Two trips at 852 mm radius on 31 mm wheels, rounded
                // to a whole number of revolutions to park at the same angle.
                var rotation=Quaternion.Euler(0,0,-360*55*turn);
                foreach(var axle in wheels)axle.localRotation=rotation;
                for(int i=0;i<4;i++){
                    hands[2*i].localRotation=Quaternion.Euler(0,0,-54-4320*turn);
                    hands[2*i+1].localRotation=Quaternion.Euler(0,0,61-360*turn);
                }
                for(int i=0;i<points.Length;i++){
                    var p=points[i];
                    float brightness=Wave(i*1.73f+phase*10);
                    var pos=village.localRotation*V(p.x,p.y,p.z)+Y*1.2f;
                    float size=p.w*(.96f+.13f*brightness+.62f*surge);
                    Place(ref glows[i],pos,size,new Color(1,.68f,.19f,.57f+.22f*brightness));
                }
                Place(ref glows[points.Length],express.localRotation*V(.143f,.109f,.852f)+Y*1.342f,
                      .177f+.084f*steam,new Color(1,.81f,.42f,.93f));
                glints.SetParticles(glows,glows.Length);
                float stack=CabaretNetwork.Online?RoomPhase(2*Math.PI*1.63)/Tau:Time.time*1.63f;
                float chimney=CabaretNetwork.Online?RoomPhase(2*Math.PI*.47)/Tau:Time.time*.47f;
                for(int i=0;i<smoke.Length;i++){
                    bool engine=i<18;
                    float f=Mathf.Repeat((engine?stack:chimney)+i*(engine?1/18f:1/10f),1);
                    float drift=f*Mathf.Sin(i*2.4f+phase*9);
                    Vector3 p;
                    if(engine){
                        // Keep exhaust where the stack was at the time of emission.
                        float past=Mathf.SmoothStep(0,1,(age-.61f*f)/12);
                        var at=Quaternion.Euler(0,platformAngle+720*past,0);
                        p=at*V(.067f-.036f*f,.20f+f*.275f,.852f+.024f*drift)+Y*1.342f;
                    }else{
                        p=village.localRotation*V(-.259f-.09f*f+.032f*drift,.924f+.35f*f,-.076f+.045f*f)+Y*1.20f;
                    }
                    float fade=Mathf.Sin(f*Mathf.PI)*(engine?steam:.58f);
                    var mist=Color.Lerp(new Color(.59f,.72f,.87f),Color.white,f*1.9f);
                    mist.a=.82f*fade;
                    Place(ref smoke[i],p,.051f+.128f*f,mist);
                }
                plumes.SetParticles(smoke,smoke.Length);
            };
        }

        static void Place(ref ParticleSystem.Particle item,Vector3 p,float size,Color colour)
        {
            item.position=p;
            item.startSize=size;
            item.startColor=colour;
            item.startLifetime=item.remainingLifetime=1;
        }

        ParticleSystem GlobeParticles(Transform root,string name,int count,int style,int queue)
        {
            const int size=64;
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,true){name=name,wrapMode=TextureWrapMode.Clamp};
            owned.Add(tex);
            for(int i=0;i<size;i++)for(int j=0;j<size;j++){
                float a=(i-31.5f)/32,b=(j-31.5f)/32;
                float r=a*a+b*b;
                float alpha;
                if(style==1){
                    float cross=Mathf.Exp(-Mathf.Min(Mathf.Abs(a),Mathf.Abs(b))*39);
                    alpha=Mathf.Exp(-21*r)+.31f*Mathf.Exp(-4*r)+.34f*cross*Mathf.Clamp01(1-r);
                }else if(style==2){
                    alpha=Mathf.Exp(-4*r)*Mathf.Clamp01((1-r)*3);
                }else{
                    float arm=.5f+.5f*Mathf.Cos(6*Mathf.Atan2(a,b));
                    alpha=Mathf.Clamp01((.19f-r)*9)+Mathf.Pow(arm,6)*Mathf.Clamp01((1-r)*1.42f)+.19f*Mathf.Exp(-3*r);
                }
                tex.SetPixel(i,j,new Color(1,1,1,Mathf.Clamp01(alpha)));
            }
            tex.Apply(true,true);
            var finish=new Material(GlassShader()){name=name,mainTexture=tex,renderQueue=queue};
            owned.Add(finish);
            var system=MakeParticles(name,finish,count);
            system.transform.SetParent(root,false);
            var renderer=system.GetComponent<ParticleSystemRenderer>();
            renderer.localBounds=new Bounds(Y*1.8f,Vector3.one*2.6f);
            return system;
        }

        static Shader GlassShader()
        {
            var shader=Shader.Find("Sprites/Default");
            return shader && shader.isSupported?shader:Shader.Find("Particles/Standard Unlit");
        }

        Action<float> SnowGlobe(Transform root,Transform village)
        {
            var express=Child(root,"Last train",Y*1.342f);
            var animate=Miniature(root,village,express);
            var trim=new Shape();
            trim.Ring(Gold,Y*1.17f,Y,.932f,1.084f,.052f,80);
            trim.Ring(Pine,Y*1.092f,Y,1.022f,1.065f,.081f,80);
            Hoop(trim,Gold,Y*1.224f,X*1.03f,Z*1.03f,.024f,72);
            Hoop(trim,Gold,Y*1.093f,X*1.062f,Z*1.062f,.016f,72);
            for(int i=0;i<48;i++){
                var a=Orbit(Tau*i/48);
                Gem(trim,i%4==0?Lit:Gold,a*1.065f+Y*1.138f,.016f,i%4==0?.033f:.017f);
            }
            Mount(root,"Gilt collar",O,trim);
            var material=new Material(GlassShader()){name="Winter glass",renderQueue=3060};
            owned.Add(material);
            var glass=Child(root,"Crystal",Y*GlobeGlass.Centre).gameObject.AddComponent<GlobeGlass>();
            owned.Add(glass.Build(material));
            const int count=640;
            var particles=new ParticleSystem.Particle[count];
            var seeds=new Vector4[count];
            var rng=new System.Random(2512);
            float R()=>(float)rng.NextDouble();
            for(int i=0;i<count;i++)
                seeds[i]=new Vector4(R()*Tau,Mathf.Sqrt(R()),R(),R());
            var snow=GlobeParticles(root,"Inside the globe",count,0,3040);
            var renderer=snow.GetComponent<ParticleSystemRenderer>();
            var sparklePoints=new ParticleSystem.Particle[38];
            var glimmer=GlobeParticles(root,"Reflected starlight",sparklePoints.Length,1,3062);
            var light=PoolOfLight(root,SnowLight,2.04f);
            light.enabled=false;
            light.transform.localPosition=V(0,2.22f,.42f);
            var sound=WinterSource("Snow globe",root.localPosition+Y*1.54f,.42f);
            var chime=WinterSource("Snow globe tap",root.localPosition+Y*1.54f,.42f*.63f);
            sound.maxDistance=chime.maxDistance=8;
            int heard=0,heardTap=0;
            return age=>{
                int tap=rail.TapStamp;
                float since=rail.TapAge;
                int winding=rail.Read(6);
                bool playing=age<12 && winding!=0;
                float surge=playing?Window(since,1.7f,.27f,1.43f):0;
                // All three periodic effects are harmonics of 0.3 radians/sec.
                // Avoid a phase reset when winding, joining or re-entering.
                float phase=CabaretNetwork.Online?RoomPhase(.3):Time.time*.3f;
                animate(age,surge,phase);
                // Small caustic glints follow the tilt of the bowl. The wave
                // of light runs from the winding key to the crown on each tap.
                float beat=playing?Mathf.Min(age,since):12;
                for(int i=0;i<sparklePoints.Length;i++){
                    var p=seeds[i];
                    float a=-.31f+1.71f*p.z;
                    float intensity=Wave(phase*6+i*2.39f);
                    intensity*=intensity;
                    intensity*=intensity;
                    intensity*=intensity;
                    float wave=Mathf.Clamp01(1-5*Mathf.Abs(p.z-beat*.9f));
                    var pos=Y*GlobeGlass.Centre+1.105f*(Orbit(p.x)*Mathf.Cos(a)+Y*Mathf.Sin(a));
                    float size=(.034f+.062f*p.w)*intensity+.113f*wave;
                    Place(ref sparklePoints[i],pos,size,new Color(.88f,.97f,1,.73f*intensity+.66f*wave));
                }
                glimmer.SetParticles(sparklePoints,sparklePoints.Length);
                light.enabled=hall.Visible && playing;
                renderer.enabled=hall.Visible && playing;
                if(!playing)return;
                var foley=CabaretPlugin.Active?.Foley;
                if(heard!=winding && foley!=null){
                    heard=winding;
                    var clip=foley.WinterCue("winter-globe");
                    if(clip && age<clip.length){
                        if(AudioManager.instance)sound.outputAudioMixerGroup=AudioManager.instance.SoundMasterGroup;
                        sound.clip=clip;sound.time=age;sound.Play();
                    }
                }
                if(tap!=0 && tap!=heardTap && foley!=null){
                    heardTap=tap;
                    var ring=foley.WinterCue("winter-room-pipe4");
                    if(ring && since<ring.length && since<1.7f){
                        if(AudioManager.instance)chime.outputAudioMixerGroup=AudioManager.instance.SoundMasterGroup;
                        chime.clip=ring;chime.time=since;chime.Play();
                    }
                }
                light.intensity=.18f*Window(age,12,1.3f,3)+.26f*surge;
                // The first plume climbs at the outer wall and drifts inwards
                // as it falls. A tap catches the low flakes in a second eddy.
                for(int i=0;i<count;i++){
                    var p=seeds[i];
                    float delay=.055f+p.w*(i%4==0?2.85f:.9f);
                    float u=Mathf.Clamp01((age-delay)/(.73f+1.68f*p.z));
                    float rise=1-(1-u)*(1-u);
                    float fall=Mathf.Clamp01((age-delay-1.32f-p.z*1.18f)/(4.3f+3.18f*p.w));
                    float height=rise*(1-fall*fall);
                    float wake=surge*(i%3==0?1:i%3==1?.34f:.08f);
                    float loft=height+(1-height)*wake;
                    float spin=p.x+age*2.73f+p.y;
                    float y=1.356f+loft*(.17f+1.05f*p.z+.086f*Mathf.Sin(spin));
                    float h=y-GlobeGlass.Centre;
                    // Keep even a rotated corner of the largest crystal inside the glass.
                    const float limit=GlobeGlass.Radius-.056f;
                    float width=Mathf.Sqrt(Mathf.Max(0,limit*limit-h*h));
                    float radius=.78f+.21f*rise-.145f*fall+.046f*Mathf.Sin(spin*1.53f);
                    float r=Mathf.Min(width,radius)*(.34f+.66f*p.y);
                    float theta=p.x+(i%5==0?-.73f:1)*(1.36f+p.w)*(age-.041f*age*age)
                        +.19f*Mathf.Sin(p.x+age*2)+wake*(1.31f+p.z);
                    float sparkle=Wave(age*(5+7*p.y)+i);
                    bool crystal=i%7==0;
                    float size=(crystal?.042f+.031f*sparkle:.009f+.029f*p.w)*Mathf.Clamp01(loft*10);
                    float alpha=(.59f+.38f*sparkle)*Mathf.Clamp01(loft*14);
                    var colour=i%13==0?new Color(1,.83f,.38f,alpha):new Color(.85f,.95f,1,alpha);
                    Place(ref particles[i],Orbit(theta)*r+Y*y,size,colour);
                    particles[i].rotation=p.x*57.3f+age*(32+94*p.w);
                }
                snow.SetParticles(particles,count);
            };
        }
    }
}
