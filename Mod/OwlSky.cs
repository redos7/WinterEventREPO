using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        // The same curved silhouette as the postbox and the engraved atlas.
        // Pins are the eight corners, small beads along the edges are not targets.
        static readonly Vector2[] Pins={
            new(0,-.48f), new(-1.11f,.507f), new(-.336f,.081f), new(-.29f,.429f),
            new(0,.278f), new(.29f,.429f), new(.336f,.081f), new(1.11f,.507f)
        };
        static readonly Vector2[][] Edges={
            new Vector2[]{Pins[0],new(-.271f,-.244f),new(-.505f,-.128f),new(-.764f,.052f),Pins[1]},
            new Vector2[]{Pins[1],new(-.685f,.369f),Pins[2]},
            new Vector2[]{Pins[2],Pins[3]}, new Vector2[]{Pins[3],Pins[4]},
            new Vector2[]{Pins[4],Pins[5]}, new Vector2[]{Pins[5],Pins[6]},
            new Vector2[]{Pins[6],new(.685f,.369f),Pins[7]},
            new Vector2[]{Pins[7],new(.764f,.052f),new(.505f,-.128f),new(.271f,-.244f),Pins[0]}
        };
        const float PlateScale=3.85f, SkyDistance=24;
        const float OwlAltitude=42, OwlOffset=21;
        Quaternion OwlBearing => Quaternion.Euler(-OwlAltitude,scope.North+OwlOffset,0);

        // Ease back from the last pin to show the completed owl even at full zoom.
        void FrameOwl()
        {
            float u=Mathf.SmoothStep(0,1,(Time.unscaledTime-work.Joined)/.76f);
            scope.Bearing=Mathf.LerpAngle(scope.LastView.x,scope.North+OwlOffset,u);
            scope.Elevation=Mathf.Lerp(scope.LastView.y,OwlAltitude,u);
            scope.Fov=Mathf.Lerp(scope.LastView.z,29,u);
            if (u>=1) scope.Framing=false;
        }

        Vector3 PinDirection(int i)
        {
            Vector2 p=Pins[i];
            return OwlBearing*new Vector3(p.x*PlateScale,p.y*PlateScale,SkyDistance).normalized;
        }

        int PointedStar(Vector3 forward)
        {
            float best=Mathf.Cos(Mathf.Clamp(scope.Fov*.043f,.52f,1.23f)*Mathf.Deg2Rad);
            int pin=-1;
            for (int i=0;i<Pins.Length;i++)
            {
                float dot=Vector3.Dot(forward,PinDirection(i));
                if (dot>best) { best=dot; pin=i; }
            }
            return pin;
        }

        static string StarName(int star) => star switch
        {
            1=>L.T("Левое крыло"), 2=>L.T("Левое плечо"), 3=>L.T("Левое ушко"),
            4=>L.T("Макушка"), 5=>L.T("Правое ушко"), 6=>L.T("Правое плечо"),
            7=>L.T("Правое крыло"), _=>L.T("Золотой хвост")
        };

        bool ReadStars(bool pressed)
        {
            if (OwlReply==0) return false;
            int count=OwlTrace;
            float now=Time.unscaledTime;
            Vector3 view=Quaternion.Euler(-scope.Elevation,scope.Bearing,0)*Vector3.forward;
            bool near=Vector3.Dot(view,OwlBearing*Vector3.forward)>.945f;
            if (count==TailClosed)
            {
                if (scope.Status) scope.Status.text=L.T("Сова зажглась! Заведите ключ у трубы");
                if (scope.Help) scope.Help.text=scope.ExitHelp;
                return false;
            }
            if (!near)
            {
                if (scope.Status) scope.Status.text=L.T("Варя   •   От планет выше и правее");
                if (scope.Help) scope.Help.text=scope.ExitHelp;
                return false;
            }
            int pick=PointedStar(view);
            int next=count%8;
            if (pressed)
            {
                if (pick==next) WriteMail(TraceKey,count,count+1,pick+1);
                else
                {
                    work.Missed=now;
                    PostSound(work.Click,"wood-06",.31f,.78f);
                }
            }
            if (scope.Status)
            {
                string guide=now-work.Missed<.77f ? L.T("Попробуйте снова") :
                    count==8 ? L.T("Замкните контур") : StarName(next);
                scope.Status.text=guide+"   ·   "+count+"/9";
            }
            if (scope.Help)
                scope.Help.text=(pick>=0 ? scope.TraceHelp : L.T("Наведите перекрестие на звезду"))+
                    (Pad.On ? "     "+ScopeExit(KeyCode.Escape) : L.T("     Esc — отойти"));
            return true;
        }

        void UpdateTrace()
        {
            int count=OwlTrace;
            if (work.LastPin==count) return;
            if (work.LastPin>=0 && count>work.LastPin && work.Click)
            {
                work.Joined=Time.unscaledTime;
                work.Missed=-20;
                PostSound(work.Click,"places-pin",.48f,Mathf.Pow(2,(count-4)/9f));
                if (count==TailClosed)
                {
                    PostSound(work.Tune,"places-stars",.46f);
                    if (scope!=null && scope.Open && !scope.Owl && !scope.Console && !scope.Follow &&
                        Vector3.Angle(Quaternion.Euler(-scope.Elevation,scope.Bearing,0)*Vector3.forward,PinDirection(0))<3)
                    {
                        scope.Framing=true;
                        scope.LastView=new Vector3(scope.Bearing,scope.Elevation,scope.Fov);
                    }
                }
            }
            work.LastPin=count;
        }

        // Build two batched meshes. The bright drawing and its soft halo are only
        // enabled for the telescope render, never on the estate or the reference dial.
        OwlDrawing ink;
        void RenderOwlChart(Vector3 start)
        {
            if (Vector3.Dot(scope.Camera.transform.forward,OwlBearing*Vector3.forward)<.78f) return;
            if (ink==null) ink=new OwlDrawing(this);
            ink.Root.SetPositionAndRotation(start+OwlBearing*Vector3.forward*SkyDistance,OwlBearing);
            ink.Root.localScale=Vector3.one*PlateScale;
            var forward=scope.Camera.transform.forward;
            ink.Draw(OwlTrace,PointedStar(forward),Time.unscaledTime-work.Joined,
                Time.unscaledTime-work.Missed,Time.unscaledTime);
            ink.Root.gameObject.SetActive(true);
        }

        sealed class OwlDrawing
        {
            internal readonly Transform Root;
            readonly Batch lines, haze;
            static readonly Color Amber=new(1,.71f,.24f), Ice=new(.47f,.89f,1), Pearl=new(1,.97f,.83f);
            sealed class Batch
            {
                readonly List<Vector3> vertices=new(1536);
                readonly List<Vector2> uv=new(1536);
                readonly List<Color32> colors=new(1536);
                readonly List<int> indices=new(2304);
                readonly Mesh sheet;
                internal Batch(Places owner,Transform root,string name,Material material)
                {
                    var obj=new GameObject(name);
                    obj.transform.SetParent(root,false);
                    var r=obj.AddComponent<MeshRenderer>();
                    r.sharedMaterial=material;
                    r.shadowCastingMode=ShadowCastingMode.Off;
                    r.receiveShadows=false;
                    sheet=new Mesh {name=name};
                    sheet.MarkDynamic();
                    owner.owned.Add(sheet);
                    obj.AddComponent<MeshFilter>().sharedMesh=sheet;
                }
                internal void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color color)
                {
                    int i=vertices.Count;
                    vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
                    for (int k=0;k<4;k++) colors.Add(color);
                    if (i<uv.Count) return;
                    uv.Add(Vector2.zero);uv.Add(Vector2.up);uv.Add(Vector2.one);uv.Add(Vector2.right);
                    indices.Add(i);indices.Add(i+1);indices.Add(i+2);
                    indices.Add(i);indices.Add(i+2);indices.Add(i+3);
                }
                internal void Flush()
                {
                    sheet.Clear();
                    sheet.SetVertices(vertices);
                    sheet.SetColors(colors);
                    sheet.SetUVs(0,uv,0,vertices.Count);
                    sheet.SetTriangles(indices,0,vertices.Count/4*6,0);
                    vertices.Clear();
                    colors.Clear();
                }
            }

            internal OwlDrawing(Places owner)
            {
                Root=new GameObject("Varya's constellation").transform;
                Root.SetParent(owner.transform,false);
                Root.gameObject.SetActive(false);
                var paint=new Material(Shader.Find("Sprites/Default")) {name="Gilt starlight",renderQueue=3101};
                owner.owned.Add(paint);
                lines=new Batch(owner,Root,"Threads",paint);
                haze=new Batch(owner,Root,"Light",owner.GlowPaint());
            }

            static Vector2 Ray(float t) => new(Mathf.Cos(t),Mathf.Sin(t));
            void Beam(Vector2 p,Vector2 q,float radius,Color color)
            {
                var offset=Vector2.Perpendicular(q-p).normalized*radius;
                lines.Quad(p-offset,p+offset,q+offset,q-offset,color);
            }
            void Ring(Vector2 p,float r,float width,Color color,int n=20)
            {
                var prev=p+Vector2.right*r;
                for(int i=1;i<=n;i++)
                {
                    var v=p+Ray(i*(2*Mathf.PI/n))*r;
                    Beam(prev,v,width,color);
                    prev=v;
                }
            }
            void Spark(Vector2 p,float r,Color c)
            {
                var x=Vector2.right*(r*2.8f);
                var y=Vector2.up*(r*2.8f);
                haze.Quad(p-x-y,p-x+y,p+x+y,p+x-y,c);
                x*=.34f;y*=.45f;
                lines.Quad(p-x,p+y*.2f,p+x,p-y*.2f,c);
                lines.Quad(p-x*.22f,p+y,p+x*.22f,p-y,c);
                lines.Quad(p-x*.31f,p+y*.27f,p+x*.31f,p-y*.27f,Pearl);
            }

            internal void Draw(int count,int pick,float age,float missed,float time)
            {
                bool done=count==TailClosed;
                float pulse=.5f+.5f*Mathf.Sin(4.4f*time);
                for (int i=0;i<count-1;i++)
                {
                    var path=Edges[i];
                    float u=i==count-2 ? Mathf.Clamp01(age/.32f) : 1;
                    for(int j=1;j<path.Length;j++)
                    {
                        float part=Mathf.Clamp01(u*(path.Length-1)-(j-1));
                        if (part<=0) break;
                        Vector2 end=Vector2.Lerp(path[j-1],path[j],part);
                        Beam(path[j-1],end,.0047f,i%2==0 ? Ice : Amber);
                        if (j<path.Length-1) Spark(end,.016f,Ice);
                    }
                }
                for (int i=0;i<8;i++)
                {
                    var p=Pins[i];
                    bool next=!done && i==count%8;
                    Color hue=i==0 ? Amber : i<count ? new Color(.39f,1,.81f) : Ice;
                    float r=i==0 ? .056f : .036f;
                    Spark(p,r*(next ? 1.14f+.29f*pulse : 1),hue);
                    if (next || i<count) Ring(p,r*1.15f,.0028f,next ? Amber : hue);
                    if (i==pick && !done) Ring(p,.095f,.004f,missed<.48f ? new Color(1,.35f,.27f) : Pearl);
                    if (age<.62f && i==(count-1)%8)
                    {
                        var wave=Amber;
                        wave.a=1-age/.62f;
                        Ring(p,.06f+.28f*age,.005f,wave);
                    }
                }
                if (done) Illuminate(age,time);
                lines.Flush();
                haze.Flush();
            }

            void Illuminate(float age,float time)
            {
                float bloom=Mathf.SmoothStep(0,1,(age-.24f)/.72f);
                if (bloom<=0) return;
                Ring(Vector2.zero,.633f*bloom,.0027f,Amber,76);
                for (int j=0;j<24;j++)
                    Spark(Ray(j*Mathf.PI/12)*(.633f*bloom),.012f+.005f*Mathf.Sin(time*4+j),Pearl);
                for (int k=-1;k<=1;k+=2)
                {
                    Vector2 eye=new(.137f*k,.088f);
                    Ring(eye,.108f*bloom,.009f,Amber,28);
                    Spark(eye,.047f*bloom,Amber);
                    Beam(new(.061f*k,-.017f),new(0,-.116f),.006f,Amber);
                    for(int i=0;i<3;i++)
                    {
                        Vector2 a=Edges[0][i+2]; a.x*=-k;
                        Beam(a,Vector2.Lerp(a,new(.318f*k,-.192f+i*.104f),bloom),.0035f,Amber);
                    }
                    for(int j=0;j<18;j++)
                    {
                        float d=Mathf.Repeat(.38f*time+j*.618f,1);
                        Vector2 p=new Vector2(k*(.39f+.95f*d),.38f*Mathf.Sin(j*11.4f)+.41f*d);
                        Spark(p,.019f*bloom*Mathf.Sin(Mathf.PI*d),j%2==0 ? Ice : Amber);
                    }
                }
            }
        }
    }
}
