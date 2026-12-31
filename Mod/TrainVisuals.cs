using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class TrainVisuals : MonoBehaviour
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
        float previous,angle;
        Transform Gear(Transform parent,float height)
        {
            var gear=new GameObject("Running gear").transform;
            gear.SetParent(parent,false);
            gear.localPosition=Vector3.up*height;
            return gear;
        }
        public System.Collections.IEnumerator Bind(ExcursionTrain locomotive)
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
            yield return null;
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
                yield return null;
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
            yield return null;
            // The canopy, lantern, boards and coupling (2.25) go on before the copies are made, so every coach has them.
            try{TrainDress.Dress(coach,transform,true);}catch(System.Exception e){Debug.LogWarning("[Starlight Cabaret] Train dress unavailable: "+e.GetType().Name+" "+e.Message);}
            // Every further carriage is a copy of this dressed one; its wheels turn with the first's.
            coaches.Add(new Coach(coach));
            yield return null;
            foreach(var car in train.Couple())coaches.Add(new Coach(car));
            yield return null;
            int index=0;
            foreach(int marker in new[]{239,247,256})
            {
                var bell=transform.Find("Crossing bell "+marker);
                bell.localScale=Vector3.one*BellScale;
                bells[index]=bell;
                var voice=bell.gameObject.AddMapSound();
                voice.playOnAwake=false;voice.spatialBlend=1;voice.minDistance=3;voice.maxDistance=25;
                voice.volume=.26f;voice.pitch=new[]{1f,1.25f,1.5f}[index];
                voices[index++]=voice;
            }
            yield return null;
            FitEngine();
            yield return null;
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
            main.maxParticles=104;main.gravityModifier=-.05f;main.startSpeed=0;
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
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.renderMode=ParticleSystemRenderMode.Billboard;
            steam.Play();
        }
        static Vector3 Wind => Grounds.Wind.World + Vector3.up * .08f;
        float idleDue,ventDue,whistleTime,whistleDue,speed,braking;
        int plume;
        void Puff(Vector3 source,Vector3 velocity,float size,float life,Color tint)
        {
            // One shared world-space system for stack, whistle and cylinder cocks.
            var from=engine.TransformPoint(source);
            // Under the snow tunnel's roof it cannot rise: it rolls along the boards and hangs there a little longer.
            if(SnowTunnel.Room(from,out float room)){velocity.y=Mathf.Min(velocity.y,Mathf.Max(.08f,(room-size*.5f)/life));velocity.x*=.55f;velocity.z*=.55f;life*=1.25f;}
            var p=new ParticleSystem.EmitParams{position=from,velocity=velocity,
                startSize=size,startLifetime=life,rotation=137*(++plume%360),startColor=tint};
            steam.Emit(p,1);
        }
        internal void WhistleSteam(){whistleTime=.84f;whistleDue=0;}

        void Exhaust(float distance,float dt)
        {
            if(!steam||dt<=0)return;
            if(Mathf.Abs(distance)>=1.4f)
            {
                steam.Clear();speed=braking=idleDue=ventDue=whistleTime=0;
                return;
            }
            float before=speed;
            speed=Mathf.Lerp(speed,Mathf.Abs(distance)/dt,1-Mathf.Exp(-8*dt));
            braking=Mathf.Lerp(braking,(before-speed)/dt,1-Mathf.Exp(-5*dt));
            float throttle=Mathf.Clamp01(speed/TrainMotion.Cruise);
            var wind=Wind;var up=Vector3.up;
            var white=new Color(.94f,.97f,1f,.81f);
            var smoke=new Color(.79f,.84f,.91f,.64f);
            dt=Mathf.Min(dt,.3f);
            if(speed<.1f)
            {
                idleDue-=dt;
                if(idleDue<=0)
                {
                    idleDue+=.49f;
                    Puff(Chimney,wind+up*.57f,.5f,2.25f,smoke);
                }
            }
            // The two double-acting cylinders are quartered. Count every dead
            // centre crossed in the frame and leave each beat at its own point.
            const float quarter=Mathf.PI*.5f;
            float turn=distance/WheelRadius,sign=Mathf.Sign(turn);
            for(float back=Mathf.Repeat(angle*sign,quarter);back<Mathf.Abs(turn);back+=quarter)
            {
                int beat=Mathf.RoundToInt((angle-sign*back)/quarter);
                int side=(beat&1)==0?-1:1;
                var offset=Vector3.forward*(sign*back*WheelRadius);
                var lift=up*(1.05f+.39f*throttle);
                Puff(Chimney+offset,wind+lift,.79f+.17f*throttle,2.65f,smoke);
                Puff(Chimney+offset,wind+lift*.76f+engine.right*(.22f*side),.48f,1.46f,white);
                var valve=new Vector3(side*SlideX,SlideY+.18f,-2.12f);
                Puff(valve+offset,wind*.35f+up*.36f+engine.right*(side*.66f),.26f,.47f,white);
            }
            // Vent low across the rails under braking and on the first strokes
            // leaving the station. Pressure tails off as the train settles.
            float pressure=Mathf.Clamp01(Mathf.Max((braking-.39f)*1.1f,(-braking-.25f)*(1-throttle)));
            ventDue+=dt*pressure*16;
            while(ventDue>=1)
            {
                ventDue--;
                for(int side=-1;side<=1;side+=2)
                {
                    var drain=new Vector3(side*(SlideX+.064f),SlideY-.232f,-2.12f);
                    var jet=engine.right*(side*(.98f+.21f*Mathf.Cos(plume)))-up*.4f+wind*.32f;
                    Puff(drain,jet,.35f+.24f*pressure,.72f,white);
                }
            }
            if(whistleTime<=0)return;
            whistleDue-=Mathf.Min(dt,whistleTime);whistleTime-=dt;
            while(whistleDue<=0)
            {
                float sway=Mathf.Sin(plume*2.4f);
                Puff(WhistleTip,wind+up*(2.45f+sway*.18f)+engine.right*(sway*.19f),.4f,1.02f,white);
                whistleDue+=1f/36;
            }
        }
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
                DriveCylinder(s);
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
            Exhaust(distance,Time.deltaTime);
            if(bellTime<3)
            {
                bellTime+=Time.deltaTime;
                engineBell.localRotation=Quaternion.Euler(23*Mathf.Sin(bellTime*9)*Mathf.Clamp01(1-bellTime/3),0,0);
            }
            for(int i=0;i<bells.Length;i++)
            {
                bool near=(engine.position-bells[i].position).sqrMagnitude<75;
                if(near && !approaching[i] && distance>0 && distance<1.4f)
                {ringStart[i]=Time.time;RingEngineBell();if(CrossingBell)voices[i].PlayOneShot(CrossingBell);}
                approaching[i]=near;
                float age=Time.time-ringStart[i];
                if(age<3)bells[i].localRotation=Quaternion.Euler(0,0,19*Mathf.Sin(age*8)*Mathf.Exp(-age*2));
            }
        }
        void OnDestroy()
        {
            if(rodMesh)Destroy(rodMesh);
            if(middleMesh)Destroy(middleMesh);
            foreach(var mesh in engineMeshes)if(mesh)Destroy(mesh);
            if(polished)Destroy(polished);
            if(steamMaterial)Destroy(steamMaterial);
            if(steamTexture)Destroy(steamTexture);
        }
    }
}
