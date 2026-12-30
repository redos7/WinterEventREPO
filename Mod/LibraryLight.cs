using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarlightCabaret
{
    internal sealed partial class Places
    {
        LibraryLight libraryLight;

        // The furniture has baked lighting. These pools light the players and
        // carried objects. Small moving highlights share a single transparent
        // mesh, rendered only in the camera that can see through the door.
        sealed class LibraryLight
        {
            const int Halo = 0, Ray = 1, Star = 2, Steam = 3;
            static readonly Color Candle = new(1f,.62f,.25f);
            static readonly Color Ice = new(.34f,.84f,1f);
            static readonly Color Pearl = new(1f,.92f,.66f);
            static readonly Color Violet = new(.7f,.49f,1f);
            static readonly Vector3 Well = new(0,ArchiveFloor,WellZ);
            static readonly Vector3 Floor = Well - Vector3.up*AbyssDepth;
            readonly List<Vector3> points = new(1536);
            readonly List<Vector2> uv = new(1536);
            readonly List<Color32> colors = new(1536);
            readonly List<int> indices = new(2304);
            readonly Mesh mesh;
            readonly MeshRenderer draw;
            readonly Light amber, blue;
            Vector3 eye, right, up;
            float time;
            readonly Places places;

            internal LibraryLight(Places places)
            {
                this.places = places;
                var obj = new GameObject("Library lamplight");
                obj.transform.SetParent(places.doorFrame,false);
                var tex = Stamps();
                var paint = new Material(places.GlowPaint()) {name="Lamplight, star points and mist",mainTexture=tex};
                mesh = new Mesh { name = "Light in the library" };
                mesh.MarkDynamic();
                places.owned.Add(tex);
                places.owned.Add(paint);
                places.owned.Add(mesh);
                obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                draw=obj.AddComponent<MeshRenderer>();
                draw.sharedMaterial=paint;
                draw.shadowCastingMode=ShadowCastingMode.Off;
                draw.receiveShadows=false;
                draw.reflectionProbeUsage=ReflectionProbeUsage.Off;
                draw.lightProbeUsage=LightProbeUsage.Off;
                Light Fill(string name, Color tint)
                {
                    var lamp=new GameObject(name).AddComponent<Light>();
                    lamp.transform.SetParent(places.doorFrame,false);
                    lamp.type=LightType.Point;
                    lamp.shadows=LightShadows.None;
                    lamp.color=tint;
                    return lamp;
                }
                amber=Fill("Library • brass",Candle);
                blue=Fill("Library • starlight",Ice);
                Hide();
            }

            static Texture2D Stamps()
            {
                const int size=96;
                var tex=new Texture2D(4*size,size,TextureFormat.RGBA32,false) {
                    name="Library light shapes",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear };
                var pixels=new Color32[4*size*size];
                for(int y=0;y<size;y++) for(int x=0;x<size;x++)
                {
                    float u=2f*x/(size-1)-1,v=y/(float)(size-1),w=2*v-1;
                    float r=Mathf.Sqrt(u*u+w*w);
                    float edge=Mathf.Clamp01(1-r);
                    float cross=Mathf.Exp(-Mathf.Abs(u*w)*70);
                    float flank=Mathf.Max(0,1-Mathf.Abs(u));
                    float ray=flank*flank*(.81f+.19f*Mathf.Sin(38*u))*Ease(v,0,.09f)*Ease(v,1,.19f);
                    float plume=(u+.19f*Mathf.Sin(10*v))/(.14f+.73f*v);
                    int cell=y*4*size+x;
                    pixels[cell]=new Color(1,1,1,edge*edge*(.65f+.35f*edge));
                    pixels[cell+size]=new Color(1,1,1,ray);
                    pixels[cell+2*size]=new Color(1,1,1,Mathf.Clamp01(edge*cross+Mathf.Pow(edge,8)*1.8f));
                    pixels[cell+3*size]=new Color(1,1,1,Mathf.Exp(-plume*plume*5)*Ease(v,0,.27f)*Ease(v,1,.36f));
                }
                tex.SetPixels32(pixels);
                tex.Apply(false,true);
                return tex;
            }

            void Quad(int tile, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tint, float alpha)
            {
                if(alpha<.004f)return;
                int start=points.Count;
                points.Add(a);points.Add(b);points.Add(c);points.Add(d);
                tint.a=alpha;
                Color32 col=tint;
                for(int i=0;i<4;i++)colors.Add(col);
                float u=(tile+.006f)*.25f;
                uv.Add(new Vector2(u,0));uv.Add(new Vector2(u+.247f,0));
                uv.Add(new Vector2(u+.247f,1));uv.Add(new Vector2(u,1));
                indices.Add(start);indices.Add(start+2);indices.Add(start+1);
                indices.Add(start);indices.Add(start+3);indices.Add(start+2);
            }

            void Spot(Vector3 pos, float radius, Color tint, float alpha, int tile=Halo, float lift=0)
            {
                Vector3 delta=eye-pos;
                float d=delta.magnitude;
                if(d<radius*.61f || d>32)return;
                if(lift>0)pos+=delta*(lift/d);
                Vector3 x=right*radius,y=up*radius;
                Quad(tile,pos-x-y,pos+x-y,pos+x+y,pos-x+y,tint,alpha*Ease(d,radius*.61f,radius*1.44f));
            }

            /// A round glow or a star, for what else is lit down there.
            internal void Glow(Vector3 pos, float radius, Color tint, float alpha, bool star) => Spot(pos,radius,tint,alpha,star?Star:Halo);
            /// Lying on the ground (or on the ceiling: the light has no back).
            internal void Flat(Vector3 pos, float radius, Color tint, float alpha, int tile, float turn)
            {
                if((eye-pos).sqrMagnitude>32*32)return;
                float a=turn*Mathf.Deg2Rad;
                var x=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*radius;
                var y=new Vector3(-x.z,0,x.x);
                Quad(tile,pos-x-y,pos+x-y,pos+x+y,pos-x+y,tint,alpha);
                Quad(tile,pos+x-y,pos-x-y,pos-x+y,pos+x+y,tint,alpha);
            }
            /// One straight piece of light, turned to the eye. Across the glow's middle only, so that pieces join without a seam.
            internal void Ribbon(Vector3 p, Vector3 q, float width, Color tint, float alpha)
            {
                var w=Vector3.Cross(q-p,eye-p).normalized*width;
                int start=points.Count;
                Quad(Halo,p-w,p+w,q+w,q-w,tint,alpha);
                if(points.Count>start)for(int k=0;k<4;k++)uv[start+k]=new Vector2(uv[start+k].x,.5f);
            }
            /// A ribbon turned to the eye, bright in its middle, with a few beads going along it both ways.
            internal void Thread(Vector3 foot, float height, float grown, Color tint, float alpha, int seed, float t)
            {
                float far=(eye-foot).magnitude;
                if(far>40 || alpha<.004f)return;
                // As wide across the ring as from close by: it is meant to be seen from the next island and from the stairs.
                float wide=Mathf.Clamp(far/4.5f,1,3.4f);
                const int steps=16;
                Vector3 At(float h)
                {
                    float free=Mathf.Sin(h*Mathf.PI);
                    return foot+new Vector3(.13f*free*Mathf.Sin(t*.62f+h*5+seed),h*height,.13f*free*Mathf.Cos(t*.53f+h*4.3f+seed*2));
                }
                for(int half=0;half<2;half++)
                    for(int i=0;i<steps/2;i++)
                    {
                        float a=i*grown/steps,b=(i+1)*grown/steps;
                        if(half==1){a=1-a;b=1-b;}
                        Ribbon(At(a),At(b),.2f*wide,tint,alpha*.6f);
                        Ribbon(At(a),At(b),.05f*wide,Color.Lerp(tint,Color.white,.65f),Mathf.Min(1,alpha*1.5f));
                    }
                if(grown<.99f)return;
                for(int i=0;i<5;i++)
                {
                    float h=Mathf.Repeat(i*.2f+t*(i%2==0?.07f:-.055f)+seed*.13f,1);
                    Spot(At(h),.17f*Mathf.Sqrt(wide),Pearl,alpha*Mathf.Sin(h*Mathf.PI),Star);
                }
            }

            void Shaft(Vector3 from,Vector3 to,float width,Color color,float strength)
            {
                Vector3 axis=to-from;
                var side=Vector3.Cross(axis.normalized,eye-from);
                float fade=Ease(side.magnitude,.16f,width*1.6f);
                side=side.normalized*width;
                Quad(Ray,from-side*.53f,from+side*.53f,to+side,to-side,color,strength*fade);
            }

            void Motes(Vector3 centre, Vector3 span, int count, float scale)
            {
                for(int i=0;i<count;i++)
                {
                    float seed=i*2.399963f;
                    float age=Mathf.Repeat(i*.618034f+time*(.035f+.011f*Mathf.Cos(seed)),1);
                    float sparkle=Mathf.Sin(seed*6+time*1.48f);
                    float fade=Mathf.Sin(age*Mathf.PI)*(.64f+.32f*sparkle);
                    var pos=centre+new Vector3(span.x*Mathf.Sin(seed+time*.082f)*(.55f+.41f*Mathf.Cos(seed*2)),
                        span.y*(2*age-1),span.z*Mathf.Cos(seed*1.31f+time*.067f));
                    float size=scale*(.009f+.007f*(.5f+.5f*Mathf.Sin(seed*5)));
                    Spot(pos,size,i%3==0?Ice:Pearl,fade);
                    if(i%5==0)Spot(pos,size*4,Pearl,fade*fade*.7f,Star);
                }
            }

            void Study(Places room)
            {
                float phase=room.reveal;
                float flicker=.85f+.095f*Mathf.Sin(7.3f*time)+.054f*Mathf.Sin(11.7f*time);
                for(int k=-1;k<=1;k+=2)
                {
                    // The beam direction matches the panes in the lightmap.
                    for(int j=-1;j<=1;j++)
                    {
                        Vector3 pane=new(k*3.55f,2.42f+.31f*j,3.95f+.48f*j);
                        Shaft(pane,pane+new Vector3(-k,-.81f,-.64f)*2.81f,j==0?.61f:.31f,Ice,j==0?.111f:.078f);
                    }
                    for(int i=0;i<3;i++)
                    {
                        float wick=.578f+(i==0?.216f:i==1?.371f:.278f);
                        var flame=new Vector3(k*(2.39f+.182f*i),wick,.118f);
                        Spot(flame,.27f,Candle,.54f*flicker,Halo,.054f);
                        Spot(flame,.082f,Pearl,.67f*flicker,Star,.044f);
                        var ceiling=new Vector3(k*2.95f,3.112f,1.96f+i*1.99f);
                        Spot(ceiling,.76f,Candle,.47f*(1-Ease(phase,0,.16f)),Halo,.225f);
                    }
                    var curtain=new Vector3(k*1.06f,3.24f,7.7f);
                    Shaft(curtain,curtain+new Vector3(-k*.59f,-2.56f,-2.35f),.68f,Ice,.097f);
                }
                var sun=room.redPlanet.localPosition;
                Spot(sun,.27f,Candle,.67f,Halo,.063f);
                Spot(sun,.103f,Pearl,.71f,Star,.075f);
                Spot(new Vector3(.786f,1.317f,7.254f),.48f,Candle,.38f,Halo,.084f);
                Spot(new Vector3(3.135f,1.692f,4.77f),.83f,Candle,.39f,Halo,.301f);
                Spot(new Vector3(-2.573f,2.224f,6.716f),.59f,Candle,.39f,Halo,.142f);
                Spot(new Vector3(2.74f,1.89f,7.076f),.71f,Candle,.21f,Halo,.09f);
                Spot(room.pendulum.localPosition+room.pendulum.localRotation*new Vector3(0,-.753f,-.074f),
                    .138f,Pearl,.57f,Star);
                var moon=room.luna.localPosition;
                Spot(moon+room.luna.localRotation*new Vector3(-.59f,-.32f,0),1.43f,Candle,.22f,Halo,.109f);
                Spot(moon+room.luna.localRotation*new Vector3(.466f,.049f,0),.62f,Ice,.47f,Star,.092f);
                // Lift the eye from the six glass beads in the stair rail to the opening vault.
                float ageOfVault=time-room.revealStarted;
                if(room.revealStarted>=0 && ageOfVault<2)
                    for(int i=0;i<6;i++)
                    {
                        float a=(2+4*i)*Mathf.PI/16;
                        var bead=new Vector3(-1.51f*Mathf.Cos(a),.816f,CompassZ+1.51f*Mathf.Sin(a));
                        for(int j=0;j<5;j++)
                        {
                            float t=(ageOfVault-i*.075f-j*.04f)/1.4f;
                            if(t<0 || t>1)continue;
                            var at=Vector3.Lerp(bead,moon,t*t)+Vector3.up*(1.2f*t*(1-t));
                            Spot(at,j==0?.17f:.069f,Ice,(1-j*.18f)*Ease(t,0,.06f)*Ease(t,1,.62f),j==0?Star:Halo);
                        }
                    }
                // Drifting curls, emitted from inside the cocoa cup.
                var cup=new Vector3(2.5464f,.807f,3.201f);
                for(int i=0;i<3;i++)
                {
                    float age=Mathf.Repeat(time*.395f+i/3f,1);
                    Vector3 p=cup+Vector3.up*(age*.141f);
                    var tip=p+Vector3.up*(.169f+.046f*age)+right*(.041f*Mathf.Sin(age*4+i));
                    Vector3 spread=right*(.051f+.04f*age);
                    Quad(Steam,p-spread,p+spread,tip+spread,tip-spread,Pearl,.24f*Mathf.Sin(age*Mathf.PI));
                }
                Motes(new Vector3(0,1.91f,4.04f),new Vector3(3.49f,1.61f,3.4f),94,1);
            }

            void Spiral(Vector3 lip,float scale)
            {
                // A ripple follows the three inlaid arrows at each stairhead, on both floors.
                for(int i=0;i<3;i++)
                {
                    float pulse=Mathf.Repeat(time*.36f-i*.083f,1);
                    var arrow=lip+scale*new Vector3(-1.03f,.043f,-1.94f+i*.174f);
                    Flat(arrow,.19f*scale,Ice,.45f*Ease(pulse,0,.07f)*Ease(pulse,.32f,.07f),Halo,0);
                }
                for(int j=1;j<24;j+=4)
                {
                    float a=Mathf.PI*j/12;
                    var p=lip+scale*new Vector3(-1.44f*Mathf.Cos(a),j%8==1?-.638f:-1.741f,1.44f*Mathf.Sin(a));
                    Spot(p,.43f*scale,Candle,.42f,Halo,.115f*scale);
                }
                for(int i=0;i<30;i++)
                {
                    float a=i*1.43f+time*.38f;
                    var p=lip+scale*new Vector3(.389f*Mathf.Sin(a),-.1f-.21f*i,.389f*Mathf.Cos(a));
                    Spot(p,.038f,Ice,.56f+.35f*Mathf.Sin(time+i),Star);
                }
            }

            void Archive()
            {
                Vector3 centre=new(0,ArchiveFloor,CompassZ);
                for(int i=0;i<4;i++)
                {
                    var turn=Quaternion.Euler(0,-90*i,0);
                    float bay=i==0?2.308f:1.983f;
                    for(int k=-1;k<=1;k+=2)
                        Spot(centre+turn*new Vector3(k*bay,1.428f,3.527f),.58f,Candle,.51f,Halo,.133f);
                    var pane=centre+turn*new Vector3(.084f,2.625f,5.901f);
                    Shaft(pane,pane+turn*new Vector3(-.696f,-2.53f,-3.08f),.96f,Ice,.107f);
                    Shaft(pane+turn*new Vector3(.687f,.133f,0),pane+turn*new Vector3(.217f,-2.54f,-3.17f),.38f,Ice,.09f);
                }
                Motes(centre+Vector3.up*1.86f,new Vector3(5.6f,1.77f,5.5f),103,1.3f);
            }

            void Abyss()
            {
                for(int i=0;i<14;i++)
                {
                    float x=i%4<=1?-5.58f:5.58f,z=i%4==0||i%4==3?5.58f:-5.58f;
                    var post=Well+new Vector3(x,-4.49f-i*3,z);
                    Spot(post,.81f,Candle,.55f,Halo,.205f);
                    Spot(post+Vector3.up*.41f,.258f,Ice,.82f,Star,.076f);
                }
                // Follow the books in the updraft. Each fleck has a short,
                // curved tail that fades before the next orbit.
                for(int j=0;j<54;j++)
                {
                    float t=Mathf.Repeat(time*.021f+j*.618034f,1);
                    float y=-44+37*t;
                    if(Mathf.Abs(eye.y-Well.y-y)>12)continue;
                    float r=2.45f+.67f*Mathf.Sin(5.3f*j),a=t*11.72f+j*2.41f;
                    float glow=Ease(t,0,.11f)*Ease(t,1,.9f);
                    Color tint=j%3==0?Pearl:Ice;
                    for(int i=0;i<6;i++)
                    {
                        var p=Well+new Vector3(r*Mathf.Sin(a-i*.016f),y-i*.064f,r*Mathf.Cos(a-i*.016f));
                        Spot(p,i==0?.121f:.043f,tint,glow*(1-i/6f),i==0?Star:Halo);
                    }
                }
                // In the sideways study the windows cast light along X.
                // The transform follows moon_paradox.sideways.
                var study=Well+new Vector3(14.4f,-10.32f,-5.38f);
                if((eye-study).sqrMagnitude<13*13)
                {
                    for(int i=-1;i<=1;i++)
                    {
                        var pane=study+new Vector3(2.72f,i*2.32f,0);
                        Shaft(pane,pane+new Vector3(-3.72f,.59f,-2.24f),1.12f,Ice,.155f);
                    }
                    Spot(study+new Vector3(2.204f,.786f,-2.543f),.74f,Candle,.61f,Halo,.16f);
                    Spot(study+new Vector3(-.28f,3.135f,-2.168f),1.05f,Candle,.58f,Halo,.25f);
                    Motes(study,new Vector3(2.5f,3.32f,3.37f),72,1.64f);
                }
                // The centre and all twelve jewels rise with the dial above the passage.
                var clock=places.windRose.localPosition+Vector3.back*.47f;
                Spot(clock,1.34f,Ice,.41f);
                if((eye-clock).sqrMagnitude<16*16)
                    for(int i=0;i<12;i++)
                    {
                        float a=i*Mathf.PI/6;
                        float pulse=Mathf.Pow(.5f+.5f*Mathf.Cos(time*.73304f-a),12);
                        var gem=clock+new Vector3(2.561f*Mathf.Sin(a),2.561f*Mathf.Cos(a),.41f);
                        Spot(gem,.6f,Candle,.27f+.36f*pulse);
                        Spot(gem,.36f,Pearl,pulse,Star);
                    }
                if(places.orrery!=null && places.orrery.Reveal>.005f)places.orrery.Guests.Glow(this,places.orrery.Reveal);
                places.threads?.Shine(this,eye,time);
                places.tunnel?.Shine(this,eye);
                places.hourBells?.Shine(this);
                places.workshop?.Shine(this,eye-Well,time);
                if(eye.y>Floor.y+10)return;
                var gate=Floor+new Vector3(0,3.331f,14.953f);
                Spot(gate,2.24f,Candle,.39f);
                Spot(gate,1.15f,Pearl,.71f,Star);
                Spot(Floor+new Vector3(11.3f,4.866f,0),1.3f,Pearl,.52f,Star,.187f);
                Motes(Floor+Vector3.up*2.9f,new Vector3(16,3.2f,15),152,2.53f);
            }

            internal void Show(Places room, Camera cam, Vector3 localEye, int layer)
            {
                eye=localEye;
                time=Time.time;
                points.Clear();uv.Clear();colors.Clear();indices.Clear();
                right=room.doorFrame.InverseTransformDirection(cam.transform.right);
                up=room.doorFrame.InverseTransformDirection(cam.transform.up);
                if(eye.y>-2 && eye.sqrMagnitude<18*18)Study(room);
                if(eye.y>-8 && eye.y<4)Spiral(new Vector3(0,0,CompassZ),1);
                if(eye.y<-1 && eye.y>-9)Archive();
                if(eye.y<-2 && eye.y>-14)Spiral(Well,6/-ArchiveFloor);
                if(eye.y<-4)Abyss();
                if(points.Count>0)
                {
                    mesh.Clear();
                    mesh.SetVertices(points);
                    mesh.SetColors(colors);
                    mesh.SetUVs(0,uv);
                    mesh.SetTriangles(indices,0);
                    draw.gameObject.layer=layer;
                    draw.forceRenderingOff=false;
                }
                // Through the door only the guests in there are lit by these: the lens draws nothing but their layer.
                int lit = layer==0 ? ~0 : 1<<layer;
                float low=Ease(eye.y,-1,-4);
                var core=new Vector3(0,ArchiveFloor*low,CompassZ);
                var shaft=new Vector3(0,Mathf.Max(Floor.y,eye.y-1.5f),WellZ);
                core=Vector3.Lerp(core,shaft,Ease(eye.y,ArchiveFloor+1,ArchiveFloor-2));
                // Keep the lights anchored over each stairwell. Carry the
                // pool of light along the bridges as the camera leaves it.
                var offsetXZ=new Vector3(eye.x-core.x,0,eye.z-core.z);
                core+=offsetXZ-Vector3.ClampMagnitude(offsetXZ,1.65f);
                // Small unshadowed fills for moving actors. Static geometry
                // already contains its own seven-sample occlusion and shadows.
                void Place(Light light,Vector3 offset,float energy)
                {
                    light.transform.localPosition=core+offset;
                    light.range=5.38f+low*2.45f;
                    light.intensity=energy;
                    light.cullingMask=lit;
                    light.enabled=true;
                    light.gameObject.SetActive(true);
                }
                Place(amber,new Vector3(1.95f,2.4f,.53f),.92f+.033f*Mathf.Sin(time*4));
                Place(blue,new Vector3(-2.36f,2.62f,-.44f),.76f);
            }

            internal void Hide()
            {
                if(draw){draw.forceRenderingOff=true;draw.gameObject.layer=0;}
                // SetVisible enables every light on an active object in the
                // venue when it opens. Keep these camera-only fills out of it.
                if(amber){amber.enabled=false;amber.gameObject.SetActive(false);}
                if(blue){blue.enabled=false;blue.gameObject.SetActive(false);}
            }
        }
    }
}
