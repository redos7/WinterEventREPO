using System;using StarlightCabaret;using System.Collections.Generic;using System.IO;using UnityEditor;using UnityEngine;using UnityEngine.Rendering;
// The cocktails on a dark counter, drawn by Unity with the shaders of the game: stills, and the frames of a film in which a hand takes
// each glass and tilts it. COCKTAIL_OUT: where the pictures go, COCKTAIL_FILM=1: the film too.
public static class CocktailStudio
{
    static string To;
    sealed class Glass
    {
        internal string Name;internal int Kind;internal Transform Root;internal Material Drink,Mist;internal float Level,Top;internal Vector3 Home;
        // The surface: a damped spring under the glass's own swings.
        internal Vector2 Tilt,Spin;internal Vector3 Last,Pace;internal float Stir;internal bool Begun;
        internal void Surface(float dt)
        {
            if(dt>0)
            {
                var pace=Begun?(Root.position-Last)/dt:Vector3.zero;var push=Begun?(pace-Pace)/dt:Vector3.zero;Last=Root.position;Pace=Vector3.Lerp(Pace,pace,.5f);Begun=true;
                var want=Vector2.ClampMagnitude(new Vector2(push.x,push.z)/9.81f,.5f);const float w=16;
                for(int k=0;k<4;k++){Spin+=((want-Tilt)*w*w-Spin*2*.13f*w)*dt/4;Tilt+=Spin*dt/4;}
                Stir=Mathf.Lerp(Stir,Mathf.Clamp01(Spin.magnitude*.45f+push.magnitude*.03f),1-Mathf.Exp(-dt*6));
            }
            var up=Quaternion.Inverse(Root.rotation)*new Vector3(Tilt.x,1,Tilt.y).normalized;Drink.SetVector("_Plane",new Vector4(up.x,up.y,up.z,up.y*Level));
            var s=Drink.GetVector("_State");s.x=Stir;Drink.SetVector("_State",s);
        }
    }
    static Material Lit(Color c,float smooth,float metal,Texture t=null){var m=new Material(Shader.Find("Standard")){color=c,mainTexture=t};m.SetFloat("_Glossiness",smooth);m.SetFloat("_Metallic",metal);return m;}
    static Material Shine(Color c){var m=Lit(Color.black,0,0);m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",c);return m;}
    static GameObject Put(string n,Mesh mesh,Material m,Transform on,Vector3 at,Quaternion turn,float size=1){var g=new GameObject(n);g.transform.SetParent(on,false);g.transform.localPosition=at;g.transform.localRotation=turn;g.transform.localScale=Vector3.one*size;g.AddComponent<MeshFilter>().sharedMesh=mesh;g.AddComponent<MeshRenderer>().sharedMaterial=m;return g;}
    static GameObject Prim(PrimitiveType p,Transform on,Vector3 at,Quaternion turn,Vector3 size,Material m){var g=GameObject.CreatePrimitive(p);UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());g.transform.SetParent(on,false);g.transform.localPosition=at;g.transform.localRotation=turn;g.transform.localScale=size;g.GetComponent<Renderer>().sharedMaterial=m;return g;}
    // What stands in and on each, as in the game (Mod/CocktailShapes.cs has the shapes).
    static Glass Make(int kind,Vector3 at,int own=0,float stood=60)
    {
        var shape=CocktailLook.Glass(kind);var g=new Glass{Kind=kind,Name=shape.Name,Home=at,Level=shape.Level,Top=shape.Top,Root=new GameObject(shape.Name).transform};g.Root.position=at;
        var m=new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Cocktail.shader"));CocktailLook.Paint(m,kind,own,3,stood);g.Drink=m;var r=g.Root;Put("Glass",shape.Body(80,72),m,r,Vector3.zero,Quaternion.identity);
        CocktailDress.Put(kind,(name,mesh,colour,smooth,metal,glow,where,turn,size)=>{var skin=GarnishPaint.Of(name);Texture2D t=null;if(skin!=null){t=new Texture2D(GarnishPaint.Size,GarnishPaint.Size,TextureFormat.RGBA32,true){anisoLevel=4};var most=Color.white;foreach(var c in skin){most.r=Mathf.Max(most.r,c.r);most.g=Mathf.Max(most.g,c.g);most.b=Mathf.Max(most.b,c.b);}for(int i=0;i<skin.Length;i++)skin[i]=new Color(skin[i].r/most.r,skin[i].g/most.g,skin[i].b/most.b,1);t.SetPixels(skin);t.Apply();colour=new Color(colour.r*most.r,colour.g*most.g,colour.b*most.b);}var q=Lit(colour,smooth,metal,t);if(glow!=Color.black){q.EnableKeyword("_EMISSION");q.SetColor("_EmissionColor",glow);}Put(name,mesh(),q,r,where,turn,size);});
        if(kind==CocktailLook.Firebird){var s=new Material(Shader.Find("Legacy Shaders/Particles/Additive")){mainTexture=Spark()};s.SetColor("_TintColor",new Color(1,.66f,.26f,.9f));for(int k=0;k<3;k++)Prim(PrimitiveType.Quad,r,CocktailDress.Spark,Quaternion.Euler(0,k*60,k*37),Vector3.one*(.085f-.018f*k),s);}
        if(kind==CocktailLook.SnowFire)Put("Flame",shape.Flame(),Burning(),r,Vector3.zero,Quaternion.identity);
        if(kind==CocktailLook.Fog){g.Mist=new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/CocktailMist.shader"));Put("Mist",shape.Mist(72),g.Mist,r,Vector3.zero,Quaternion.identity);}
        return g;
    }
    static Material Burning(){var m=new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/CocktailFlame.shader"));m.SetVector("_Burn",new Vector4(1,0,.075f,0));return m;}
    static Texture2D Spark(){const int n=128;var t=new Texture2D(n,n,TextureFormat.RGBA32,true);var rnd=new System.Random(3);var ray=new float[90];for(int k=0;k<90;k++)ray[k]=.25f+.75f*(float)rnd.NextDouble();for(int y=0;y<n;y++)for(int x=0;x<n;x++){var d=new Vector2(x-63.5f,y-63.5f)/63.5f;float r=d.magnitude,a=Mathf.Repeat(Mathf.Atan2(d.y,d.x)/6.2832f,1)*90;int k=(int)a;float line=Mathf.Clamp01(1-Mathf.Abs(a-k-.5f)*2*(1+r*7))*(r<ray[k]?1:0)*(1-r);float v=Mathf.Clamp01(Mathf.Exp(-r*13)+line*.9f);t.SetPixel(x,y,new Color(v,v,v,v));}t.Apply();return t;}
    static Cubemap Room()
    {
        // What glass mirrors: a dark room, a row of lamps over the counter, the lit shelves, a window with the moon.
        const int n=128;var c=new Cubemap(n,TextureFormat.RGBAHalf,true);
        foreach(CubemapFace f in new[]{CubemapFace.PositiveX,CubemapFace.NegativeX,CubemapFace.PositiveY,CubemapFace.NegativeY,CubemapFace.PositiveZ,CubemapFace.NegativeZ})
        {
            var px=new Color[n*n];for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float u=(x+.5f)/n*2-1,v=1-(y+.5f)/n*2;var d=(f switch{CubemapFace.PositiveX=>new Vector3(1,v,-u),CubemapFace.NegativeX=>new Vector3(-1,v,u),CubemapFace.PositiveY=>new Vector3(u,1,-v),CubemapFace.NegativeY=>new Vector3(u,-1,v),CubemapFace.PositiveZ=>new Vector3(u,v,1),_=>new Vector3(-u,v,-1)}).normalized;
                var k=new Color(.030f,.022f,.030f)*(1+.6f*d.y);if(d.y<0)k=new Color(.020f,.013f,.010f);
                for(int l=-2;l<=2;l++){var w=new Vector3(l*.55f,1.05f,-.35f).normalized;k+=new Color(3.4f,2.3f,1.2f)*Mathf.Pow(Mathf.Max(Vector3.Dot(d,w),0),900)*1.6f+new Color(.5f,.3f,.14f)*Mathf.Pow(Mathf.Max(Vector3.Dot(d,w),0),30)*.12f;}
                if(d.z>.3f){float sx=d.x/d.z,sy=d.y/d.z;for(int s=0;s<3;s++){float b=Mathf.Exp(-Mathf.Pow((sy-.05f-s*.26f)/.030f,2))*Mathf.Clamp01((1.3f-Mathf.Abs(sx))*4);k+=new Color(1.0f,.62f,.28f)*b*.75f;}}
                if(d.x<-.4f){float wy=d.y/-d.x,wz=d.z/-d.x;if(wy>-.05f&&wy<.75f&&Mathf.Abs(wz)<.42f&&Mathf.Abs(wz)>.02f&&Mathf.Abs(wy-.34f)>.02f)k+=new Color(.20f,.34f,.62f)*.9f;}
                k.a=1;px[y*n+x]=k;
            }
            c.SetPixels(px,f);
        }
        c.Apply(true);c.SmoothEdges(2);return c;
    }
    static Texture2D Blob(){const int n=64;var t=new Texture2D(n,n,TextureFormat.RGBA32,true);for(int y=0;y<n;y++)for(int x=0;x<n;x++){float r=new Vector2(x-31.5f,y-31.5f).magnitude/31.5f;float a=Mathf.Clamp01((1-r)*7)*(.72f+.28f*Mathf.SmoothStep(.6f,.95f,r));t.SetPixel(x,y,new Color(a,a,a,a));}t.Apply();return t;}
    static Texture2D Wood()
    {
        const int w=1024,h=512;var t=new Texture2D(w,h,TextureFormat.RGB24,true){anisoLevel=8,wrapMode=TextureWrapMode.Repeat};
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){float u=x/(float)w,v=y/(float)h;float bend=Mathf.PerlinNoise(u*3,v*5)*.22f;float ring=Mathf.PerlinNoise(u*2.2f+3,(v+bend)*26);float fine=Mathf.PerlinNoise(u*30,v*420);float k=.55f+.55f*ring*ring+.22f*(fine-.5f);t.SetPixel(x,y,new Color(.150f*k,.076f*k,.040f*k));}
        t.Apply();return t;
    }
    static Transform Hand(float hold,float grip,float size)
    {
        var root=new GameObject("Hand").transform;var glove=Lit(new Color(.20f,.21f,.26f),.5f,.1f);var shirt=Lit(new Color(.90f,.88f,.84f),.12f,0);var garter=Lit(new Color(.62f,.10f,.16f),.5f,0);const float F=52;Vector3 On(float deg,float r,float y)=>new Vector3(Mathf.Cos(deg*Mathf.Deg2Rad)*r,hold+y,Mathf.Sin(deg*Mathf.Deg2Rad)*r);float ring=grip+.0085f*size;
        void Tube(Vector3[] way,Func<float,float> thick,Material m){var k=new ShapeKit();k.Tube(way,thick,18);Put("Part",k.Done("Part"),m,root,Vector3.zero,Quaternion.identity);}float End(float t,float from)=>t>from?Mathf.Sqrt(Mathf.Max(.01f,1-(t-from)*(t-from)/((1-from)*(1-from)))):1;
        Prim(PrimitiveType.Sphere,root,On(F,grip+.017f*size,0),Quaternion.Euler(0,-F,0),new Vector3(.048f,.068f,.048f)*size,glove);
        for(int k=0;k<3;k++){float y=(k-1)*.0215f*size,to=F-(k==1?152:140);var way=new Vector3[24];for(int i=0;i<24;i++){float t=i/23f;way[i]=On(Mathf.Lerp(F-8,to,t),ring+.002f*size*Mathf.Sin(t*Mathf.PI),y*(1-.18f*t));}Tube(way,t=>.0098f*size*(1-.14f*t)*End(t,.93f),glove);}
        var thumb=new Vector3[18];for(int i=0;i<18;i++){float t=i/17f;thumb[i]=On(Mathf.Lerp(F+10,F+112,t),ring+.001f*size,.016f*size+.010f*size*t);}Tube(thumb,t=>.0112f*size*(1-.12f*t)*End(t,.92f),glove);
        var start=On(F,grip+.030f*size,-.002f);var dir=new Vector3(.52f,.20f,.83f).normalized;Vector3[] Line(float a,float b,int n){var w=new Vector3[n];for(int i=0;i<n;i++)w[i]=start+dir*(Mathf.Lerp(a,b,i/(n-1f))*size);return w;}
        Tube(Line(.004f,.40f,34),t=>(.0285f+.012f*Mathf.Pow(t,.6f)+.0011f*Mathf.Sin(t*47)+.0008f*Mathf.Sin(t*83+1))*size,shirt);Tube(Line(0,.028f,8),t=>.0325f*size,shirt);Tube(Line(.118f,.132f,8),t=>.0395f*size,garter);
        Prim(PrimitiveType.Sphere,root,start+dir*(.014f*size)+new Vector3(-.026f,.004f,-.020f)*size,Quaternion.identity,Vector3.one*(.0076f*size),Lit(new Color(.86f,.64f,.26f),.85f,1));root.gameObject.SetActive(false);return root;
    }
    public static void Run(){try{Go();EditorApplication.Exit(0);}catch(Exception e){Debug.LogError("STUDIO FAILED "+e);EditorApplication.Exit(3);}}
    static void Go()
    {
        To=Environment.GetEnvironmentVariable("COCKTAIL_OUT");Directory.CreateDirectory(To);PlayerSettings.colorSpace=ColorSpace.Linear;bool film=Environment.GetEnvironmentVariable("COCKTAIL_FILM")=="1";
        bool broken=false;foreach(var p in new[]{"Assets/Cocktail.shader","Assets/CocktailMist.shader","Assets/CocktailFlame.shader"})foreach(var q in ShaderUtil.GetShaderMessages(AssetDatabase.LoadAssetAtPath<Shader>(p))){Debug.Log("STUDIO shader "+p+" "+q.severity+" line "+q.line+" "+q.message);broken|=q.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error;}
        if(broken)throw new Exception("a shader does not compile");
        var ambient=new Color(.055f,.045f,.075f);RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=ambient;RenderSettings.skybox=null;RenderSettings.defaultReflectionMode=DefaultReflectionMode.Custom;RenderSettings.customReflectionTexture=Room();
        var world=new GameObject("Bar").transform;
        // The counter: dark walnut under lacquer, a brass edge; behind it the shelves, far out of focus.
        var wood=Lit(Color.white,.80f,0,Wood());wood.mainTextureScale=new Vector2(1.6f,1);Prim(PrimitiveType.Cube,world,new Vector3(0,-.03f,.12f),Quaternion.identity,new Vector3(2.6f,.06f,.80f),wood);
        Prim(PrimitiveType.Cylinder,world,new Vector3(0,-.012f,-.285f),Quaternion.Euler(0,0,90),new Vector3(.020f,1.3f,.020f),Lit(new Color(.78f,.55f,.24f),.82f,1));
        Prim(PrimitiveType.Cube,world,new Vector3(0,.5f,2.4f),Quaternion.identity,new Vector3(6,3,.05f),Lit(new Color(.055f,.030f,.022f),.1f,0));
        var blob=Blob();var sprite=Shader.Find("Legacy Shaders/Particles/Additive")??Shader.Find("Particles/Standard Unlit");Color[] lights={new(1,.62f,.26f),new(.98f,.44f,.16f),new(.30f,.80f,.62f),new(.52f,.44f,.95f),new(.95f,.30f,.34f),new(1,.85f,.56f)};var rnd=new System.Random(7);
        for(int s=0;s<3;s++)for(int k=0;k<17;k++){var c=lights[rnd.Next(lights.Length)]*(.10f+.20f*(float)rnd.NextDouble());c.a=1;var m=new Material(sprite){mainTexture=blob};m.SetColor("_TintColor",c);float z=(float)rnd.NextDouble();Prim(PrimitiveType.Quad,world,new Vector3(-1.45f+k*.18f+z*.06f,.10f+s*.36f+z*.05f,2.1f),Quaternion.identity,Vector3.one*(.13f+.10f*z),m);}
        void Lamp(Vector3 p,Color c,float k,float range,bool shadow){var l=new GameObject("Lamp").AddComponent<Light>();l.type=LightType.Point;l.transform.position=p;l.color=c;l.intensity=k;l.range=range;l.renderMode=LightRenderMode.ForcePixel;l.shadows=shadow?LightShadows.Soft:LightShadows.None;}
        Lamp(new Vector3(-.32f,.66f,-.12f),new Color(1,.80f,.54f),1.15f,2.4f,true);Lamp(new Vector3(.38f,.62f,.42f),new Color(1,.70f,.40f),1.0f,2.2f,false);Lamp(new Vector3(-.9f,.5f,.5f),new Color(.42f,.60f,1),.55f,2.4f,false);
        var star=Make(CocktailLook.Star,new Vector3(-.165f,0,0));var north=Make(CocktailLook.Aurora,Vector3.zero);var pond=Make(CocktailLook.Fog,new Vector3(.165f,0,0));var all=new[]{star,north,pond};
        // The bartender's hands, one made for each glass: the palm behind it, fingers round the front, a white sleeve with its garter; the arm comes
        // from behind the counter.
        var hands=new Transform[3];for(int k=0;k<3;k++)hands[k]=Hand(k==0?.060f:k==1?.070f:.046f,k==0?.0060f:k==1?.0335f:.0425f,k==0?1:k==1?1.05f:1.1f);
        var cam=new GameObject("Eye").AddComponent<Camera>();cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.012f,.010f,.016f);cam.nearClipPlane=.02f;cam.farClipPlane=12;cam.allowHDR=false;cam.renderingPath=RenderingPath.DeferredShading;cam.depthTextureMode=DepthTextureMode.Depth;
        void Shot(string name,Vector3 from,Vector3 at,float fov,int w,int h,int over,int quality)
        {
            cam.transform.position=from;cam.transform.LookAt(at);cam.fieldOfView=fov;var rt=RenderTexture.GetTemporary(w*over,h*over,24,RenderTextureFormat.ARGB32);cam.targetTexture=rt;cam.Render();var small=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32);rt.filterMode=FilterMode.Bilinear;Graphics.Blit(rt,small);
            RenderTexture.active=small;var t=new Texture2D(w,h,TextureFormat.RGB24,false);t.ReadPixels(new Rect(0,0,w,h),0,0);t.Apply();File.WriteAllBytes(To+"/"+name+".jpg",t.EncodeToJPG(quality));RenderTexture.active=null;cam.targetTexture=null;RenderTexture.ReleaseTemporary(rt);RenderTexture.ReleaseTemporary(small);UnityEngine.Object.DestroyImmediate(t);
        }
        float now=6;void Clock(float t)=>Shader.SetGlobalFloat("_CocktailClock",t);
        Clock(now);foreach(var g in all)g.Surface(0);
        Shot("three",new Vector3(0,.215f,-.60f),new Vector3(0,.070f,0),33,1600,900,2,92);
        Shot("star",new Vector3(-.165f,.235f,-.235f),new Vector3(-.165f,.118f,0),29,1000,1000,2,92);Shot("star-side",new Vector3(-.185f,.150f,-.30f),new Vector3(-.165f,.100f,0),30,1000,1000,2,92);
        Shot("north",new Vector3(.02f,.150f,-.33f),new Vector3(0,.082f,0),32,1000,1000,2,92);Shot("pond",new Vector3(.175f,.185f,-.29f),new Vector3(.165f,.042f,0),34,1000,1000,2,92);Shot("pond-above",new Vector3(.165f,.30f,-.17f),new Vector3(.165f,.050f,0),30,1000,1000,2,92);
        // Tilted, the surface level.
        foreach(var g in all)g.Root.rotation=Quaternion.Euler(0,0,-20);foreach(var g in all)g.Surface(0);pond.Mist.SetFloat("_Stand",0);Shot("tilted",new Vector3(0,.215f,-.60f),new Vector3(0,.080f,0),33,1600,900,2,92);foreach(var g in all){g.Root.rotation=Quaternion.identity;g.Surface(0);}pond.Mist.SetFloat("_Stand",1);
        // All ten in two rows, and each of the seven others by itself.
        foreach(var g in all)g.Root.gameObject.SetActive(false);var ten=new List<Glass>();for(int k=0;k<10;k++)ten.Add(Make(CocktailLook.First+k,new Vector3((k%5-2)*.150f,0,k<5?.13f:-.06f),k==8?1:k*23));foreach(var g in ten)g.Surface(0);
        Shot("ten",new Vector3(0,.36f,-.86f),new Vector3(0,.085f,.03f),30,1920,1080,2,92);
        foreach(var g in ten){bool shown=Array.IndexOf(new[]{0,1,6},g.Kind-CocktailLook.First)<0;foreach(var o in ten)o.Root.gameObject.SetActive(o==g);if(!shown)continue;var home=g.Root.position;g.Root.position=Vector3.zero;float tall=CocktailLook.Glass(g.Kind).Top;Shot("one-"+g.Kind,new Vector3(.03f,tall+.075f,-.30f),new Vector3(0,tall*.60f,0),tall>.17f?42:32,900,900,2,92);g.Root.position=home;}
        foreach(var g in ten)UnityEngine.Object.DestroyImmediate(g.Root.gameObject);foreach(var g in all)g.Root.gameObject.SetActive(true);
        Debug.Log("STUDIO stills "+SystemInfo.graphicsDeviceType+" "+QualitySettings.activeColorSpace);if(!film)return;
        // The film: they stand, then the hand takes one after the other, lifts it, tilts it to both sides, sets it down.
        Directory.CreateDirectory(To+"/film");const float dt=1/30f;const int each=135;int total=60+each*3+45;float S(float x)=>Mathf.SmoothStep(0,1,Mathf.Clamp01(x));
        for(int i=0;i<total;i++)
        {
            float t=i*dt;Clock(now+t);int which=i<60?-1:(i-60)/each;float u=i<60?0:((i-60)%each)/(float)each;var look=new Vector3(0,.082f,0);var from=new Vector3(.05f*Mathf.Sin(t*.35f),.215f,-.60f);
            for(int k=0;k<3;k++)
            {
                var g=all[k];bool mine=k==which;float reach=mine?S(u/.14f):0,lift=mine?S((u-.14f)/.16f)*(1-S((u-.72f)/.16f)):0,away=mine?S((u-.88f)/.12f):0;float swing=mine?Mathf.Sin(Mathf.Clamp01((u-.28f)/.46f)*Mathf.PI*2*1.5f)*S((u-.28f)/.08f)*(1-S((u-.66f)/.08f)):0;
                var turn=Quaternion.Euler(6*lift*Mathf.Sin(u*9),0,swing*24);var pivot=new Vector3(0,k==0?.075f:.070f,0);g.Root.rotation=turn;g.Root.position=g.Home+new Vector3(0,.075f*lift,-.055f*lift)+pivot-turn*pivot;g.Surface(dt);
                if(k==2)pond.Mist.SetFloat("_Stand",1-S(lift*4));
                hands[k].gameObject.SetActive(mine);if(mine){float off=(1-reach+away)*.42f;hands[k].position=g.Root.position+new Vector3(off*.55f,off*.12f,off*.80f);hands[k].rotation=turn;}
            }
            Shot("film/"+i.ToString("0000"),from,look,33,1280,720,1,90);
        }
        Debug.Log("STUDIO film "+total);
    }
}
