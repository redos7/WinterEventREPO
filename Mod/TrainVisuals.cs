using UnityEngine;

namespace StarlightCabaret
{
    internal sealed class TrainVisuals : MonoBehaviour
    {
        const float WheelRadius=.441f, CrankRadius=.201f;
        // Keep the clappers above the snow on the canopies, even where the line falls away.
        internal const float BellScale=.60f;
        // Lip of the flue relative to the engine body, including the .174 m rail offset.
        internal static readonly Vector3 Chimney=new Vector3(0,3.415f,-1.449f);
        readonly Transform[,] wheels=new Transform[2,4];
        readonly System.Collections.Generic.List<Coach> coaches=new System.Collections.Generic.List<Coach>();
        sealed class Coach
        {
            internal readonly Transform body,link;
            internal readonly Transform[] wheels=new Transform[4];
            internal Coach(Transform car)
            {
                body=car;link=car.Find("Coach coupling");
                var gear=car.Find("Running gear");
                for(int i=0;i<4;i++)wheels[i]=gear.Find("Coach wheel "+i);
            }
        }
        float coachAngle;
        readonly Transform[,] rods=new Transform[2,3];
        readonly float[] driverZ=new float[4];
        Mesh rodMesh,middleMesh;
        readonly Transform[] bells=new Transform[3];
        readonly float[] ringStart={-10,-10,-10};
        readonly bool[] approaching=new bool[3];
        internal AudioClip CrossingBell;
        readonly AudioSource[] voices=new AudioSource[3];
        ExcursionTrain train;
        Transform engine;
        ParticleSystem steam;
        Material steamMaterial;
        Texture2D steamTexture;
        float previous,angle,exhaustDistance;
        Transform Gear(Transform parent,float height)
        {
            var gear=new GameObject("Running gear").transform;
            gear.SetParent(parent,false);
            gear.localPosition=Vector3.up*height;
            return gear;
        }
        public void Bind(ExcursionTrain locomotive)
        {
            train=locomotive;
            engine=transform.Find("Noel Express rigidbody");
            // Use the shell's own paint for a faint bounce in the shaded cutting.
            // This material belongs only to the locomotive and is released with the venue.
            var paint=engine.Find("Excursion engine").GetComponent<MeshRenderer>().sharedMaterial;
            if(paint.HasProperty("_EmissionMap") && paint.HasProperty("_EmissionColor") && paint.mainTexture)
            {
                paint.SetTexture("_EmissionMap",paint.mainTexture);
                paint.SetColor("_EmissionColor",new Color(.22f,.21f,.19f));
                paint.EnableKeyword("_EMISSION");
            }
            var coach=transform.Find("Guided passenger carriage");
            foreach(var name in new[]{"Express fitted chassis","Express wreath and lamps"})
                transform.Find(name).SetParent(engine,true);
            foreach(var name in new[]{"Express coach fairy lights","Express carriage lantern"})
                {
                var fixture=transform.Find(name);fixture.SetParent(coach,false);
                fixture.localPosition=Vector3.up*(name=="Express carriage lantern"?1.98f:.171f);
            }
            var drivers=Gear(engine,.174f+WheelRadius);
            // Three pivoting links per side. The two outer links carry all four
            // pin heads. The slimmer middle link slips underneath at each joint.
            var rod=new ClockTower.Shape();
            rod.Box("Bronze",Vector3.zero,new Vector3(.065f,.08f,1));
            foreach(float end in new[]{-.5f,.5f})
                rod.Ring("Brass",new Vector3(-.042f,0,end),Vector3.right,0,.066f,.084f,12);
            rodMesh=rod.Bake("Express connecting rod",new[]{"Brass","Bronze"});
            var middle=new ClockTower.Shape();
            middle.Box("Bronze",Vector3.zero,new Vector3(.055f,.075f,1));
            middleMesh=middle.Bake("Express middle link",new[]{"Bronze"});
            for(int s=0;s<2;s++)
            {
                int side=2*s-1;
                for(int i=0;i<4;i++)
                {
                    wheels[s,i]=transform.Find("Express wheel "+side+" "+i);
                    wheels[s,i].SetParent(drivers,true);
                    driverZ[i]=wheels[s,i].localPosition.z;
                }
                var link=transform.Find("Express side rod "+side);
                link.SetParent(drivers,false);
                link.GetComponent<MeshFilter>().sharedMesh=rodMesh;
                rods[s,0]=link;
                for(int i=1;i<3;i++)rods[s,i]=Instantiate(link,drivers,false);
                rods[s,1].GetComponent<MeshFilter>().sharedMesh=middleMesh;
                rods[s,1].GetComponent<MeshRenderer>().sharedMaterials=new[]{link.GetComponent<MeshRenderer>().sharedMaterials[1]};
            }
            var axles=Gear(coach,.511f);
            for(int i=0;i<4;i++)
            {
                var wheel=transform.Find("Coach wheel "+i);
                wheel.SetParent(axles,false);
                wheel.localPosition=new Vector3(i%2==0?-.59f:.59f,0,i<2?-ScenicTrack.CoachAxle:ScenicTrack.CoachAxle);
            }
            // The canopy, lantern, boards and coupling (2.25) go on before the copies are made, so every coach has them.
            try{TrainDress.Dress(coach,transform,true);}catch(System.Exception e){Debug.LogWarning("[Starlight Cabaret] Train dress unavailable: "+e.GetType().Name+" "+e.Message);}
            // Every further carriage is a copy of this dressed one; its wheels turn with the first's.
            coaches.Add(new Coach(coach));
            foreach(var car in train.Couple())coaches.Add(new Coach(car));
            int index=0;
            foreach(int marker in new[]{239,247,256})
            {
                var bell=transform.Find("Crossing bell "+marker);
                bell.localScale=Vector3.one*BellScale;
                bells[index]=bell;
                var voice=bell.gameObject.AddComponent<AudioSource>();
                voice.playOnAwake=false;voice.spatialBlend=1;voice.minDistance=3;voice.maxDistance=25;
                voice.volume=.26f;voice.pitch=new[]{1f,1.25f,1.5f}[index];
                voices[index++]=voice;
            }
            CreateExhaust();
            previous=train.TravelDistance;
            SetGear(previous);
        }
        void CreateExhaust()
        {
            string[] shaders={"Sprites/Default","Particles/Standard Unlit","Universal Render Pipeline/Particles/Unlit"};
            Shader shader=null;
            foreach(var candidate in shaders){shader=Shader.Find(candidate);if(shader && shader.isSupported)break;}
            if(!shader || !shader.isSupported)return;
            var stack=new GameObject("Chimney exhaust");stack.transform.SetParent(engine,false);
            stack.transform.localPosition=Chimney;
            steam=stack.AddComponent<ParticleSystem>();
            steam.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=steam.main;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.startLifetime=new ParticleSystem.MinMaxCurve(2.0f,2.8f);main.maxParticles=56;main.gravityModifier=-.05f;main.startSpeed=0;
            var emission=steam.emission;emission.enabled=false;
            var shape=steam.shape;shape.enabled=false;
            var size=steam.sizeOverLifetime;size.enabled=true;
            size.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,.28f),new Keyframe(.5f,.83f),new Keyframe(1,1.42f)));
            var fade=steam.colorOverLifetime;fade.enabled=true;
            var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.53f,.11f),new GradientAlphaKey(.18f,.57f),new GradientAlphaKey(0,1)});
            fade.color=gradient;
            steamTexture=new Texture2D(48,48,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            for(int y=0;y<48;y++)for(int x=0;x<48;x++)
            {
                float u=(x-23.5f)/23f,v=(y-23.5f)/23f;
                float radius=Mathf.Sqrt(u*u+v*v);
                float alpha=Mathf.Clamp01((1-radius+(.5f-Mathf.PerlinNoise(x*.095f,y*.095f))*.28f)*2.5f);
                steamTexture.SetPixel(x,y,new Color(1,1,1,alpha*alpha));
            }
            steamTexture.Apply(false,true);
            steamMaterial=new Material(shader){mainTexture=steamTexture};
            var renderer=stack.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=steamMaterial;
            renderer.renderMode=ParticleSystemRenderMode.Billboard;
        }
        static Vector3 Wind => Grounds.Wind.World + Vector3.up * .08f;
        float simmer;int jet;
        void Beat(float size,float lift)
        {
            var p=new ParticleSystem.EmitParams{velocity=Vector3.up*lift+Wind+engine.right*(.12f*Mathf.Sin(angle)),
                startSize=size,rotation=Mathf.Repeat(angle*73,360),startColor=new Color(.75f,.81f,.89f,.52f)};
            steam.Emit(p,1);
        }
        /// The whistle's own steam: a white jet from the whistle on the cab roof for a second (2.25, the cord).
        internal void WhistleSteam()=>jet=14;
        void OnEnable()
        {
            if(steam && !steam.isPlaying)steam.Play();
        }
        static void Span(Transform link,Vector3 a,Vector3 b)
        {
            var delta=b-a;
            if(delta.sqrMagnitude<.000001f)return;
            link.SetPositionAndRotation((a+b)*.5f,Quaternion.LookRotation(delta));
            link.localScale=new Vector3(1,1,delta.magnitude);
        }
        // Sample the rails at each axle rather than extending the tangent of the
        // deck. On the inside of the tightest turn that misses by half a metre.
        void Axle(float s,float height,Transform left,Transform right,Quaternion spinLeft,Quaternion spinRight)
        {
            var yaw=transform.rotation*train.track.Frame(s);
            var centre=transform.TransformPoint(train.track.At(s)+Vector3.up*height);
            var halfGauge=yaw*Vector3.right*.59f;
            left.SetPositionAndRotation(centre-halfGauge,yaw*spinLeft);
            right.SetPositionAndRotation(centre+halfGauge,yaw*spinRight);
        }
        void SetGear(float progress)
        {
            var left=Quaternion.AngleAxis(-angle*Mathf.Rad2Deg,Vector3.right);
            var right=Quaternion.AngleAxis(-angle*Mathf.Rad2Deg-90,Vector3.right);
            float loco=train.DrawnEngine(progress);
            for(int i=0;i<4;i++)
                Axle(loco-driverZ[i],.174f+WheelRadius,wheels[0,i],wheels[1,i],left,right);
            for(int s=0;s<2;s++)
            {
                var pin=new Vector3((2*s-1)*.137f,0,CrankRadius);
                var a=wheels[s,0].TransformPoint(pin);
                for(int i=1;i<4;i++)
                {
                    var b=wheels[s,i].TransformPoint(pin);
                    // Face the brass caps outward on both sides.
                    if(s==0)Span(rods[s,i-1],b,a);
                    else Span(rods[s,i-1],a,b);
                    a=b;
                }
            }
            var turn=Quaternion.AngleAxis(coachAngle*Mathf.Rad2Deg,Vector3.right);
            var buffer=engine.TransformPoint(0,.77f,2.55f);
            for(int i=0;i<coaches.Count;i++)
            {
                var car=coaches[i];
                if(!car.body.gameObject.activeSelf)continue;
                float s=progress-ExcursionTrain.CarOffset(i);
                Axle(s+ScenicTrack.CoachAxle,.511f,car.wheels[0],car.wheels[1],turn,turn);
                Axle(s-ScenicTrack.CoachAxle,.511f,car.wheels[2],car.wheels[3],turn,turn);
                if(car.link)Span(car.link,buffer,car.body.TransformPoint(0,.77f,-2.36f));
                buffer=car.body.TransformPoint(0,.77f,2.36f);
            }
        }
        void LateUpdate()
        {
            if(train==null)return;
            float progress=train.DrawnDistance;
            float distance=train.track.Delta(previous,progress);
            previous=progress;
            coachAngle=Mathf.Repeat(coachAngle-distance/.34f,Mathf.PI*2);
            angle=Mathf.Repeat(angle+distance/WheelRadius,Mathf.PI*2);
            SetGear(progress);
            if(Mathf.Abs(distance)<1.4f)
            {
                // A beat of steam each 0.61 m of the drivers' travel; at rest the engine simmers (a slow wisp). The puffs
                // are left in the air where they came out (world space) and the night's wind takes them east and up,
                // so at a run the plume streams back over the coaches.
                exhaustDistance+=Mathf.Abs(distance);
                float dt=Mathf.Max(Time.deltaTime,.0001f),running=Mathf.Abs(distance)/dt;
                if(steam && running<.05f){simmer+=Time.deltaTime;if(simmer>.55f){simmer=0;Beat(.45f,.6f);}}
                if(steam && exhaustDistance>=.61f){exhaustDistance%=.61f;Beat(.61f+.12f*Mathf.Clamp01(running/4.6f),1.12f+.25f*Mathf.Clamp01(running/4.6f));}
            }
            if(steam&&jet>0){jet--;var w=new ParticleSystem.EmitParams{position=engine.TransformPoint(new Vector3(.18f,3.02f,.92f)),velocity=Vector3.up*2.6f+Random.insideUnitSphere*.35f+Wind,startSize=.28f,startColor=new Color(.92f,.95f,1f,.6f)};steam.Emit(w,1);}
            for(int i=0;i<bells.Length;i++)
            {
                bool near=(engine.position-bells[i].position).sqrMagnitude<75;
                if(near && !approaching[i] && distance>0 && distance<1.4f)
                {ringStart[i]=Time.time;if(CrossingBell)voices[i].PlayOneShot(CrossingBell);}
                approaching[i]=near;
                float age=Time.time-ringStart[i];
                if(age<3)bells[i].localRotation=Quaternion.Euler(0,0,19*Mathf.Sin(age*8)*Mathf.Exp(-age*2));
            }
        }
        void OnDestroy()
        {
            if(rodMesh)Destroy(rodMesh);
            if(middleMesh)Destroy(middleMesh);
            if(steamMaterial)Destroy(steamMaterial);
            if(steamTexture)Destroy(steamTexture);
        }
    }
}
