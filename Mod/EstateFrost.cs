using UnityEngine;
using Shape = StarlightCabaret.ClockTower.Shape;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        readonly Transform[] crystals=new Transform[7], swirl=new Transform[11], mobile=new Transform[7];
        readonly Transform[] orbits=new Transform[2];
        Light iceLight, foyerLight;
        readonly MeshRenderer[] geodes=new MeshRenderer[7];
        MaterialPropertyBlock resonance;
        static readonly int EmissionTint=Shader.PropertyToID("_EmissionColor");
        static readonly Color Cornflower=new Color(.33f,.6f,1);
        static Light PoolOfLight(Transform parent,Color tint,float range)
        {
            var light=Child(parent,"Reflected light",O).gameObject.AddComponent<Light>();
            light.type=LightType.Point;
            light.range=range;
            light.color=tint;
            light.intensity=0;
            light.shadows=LightShadows.None;
            return light;
        }

        // A broken crown and a diagonal reflection on each prism face keep the
        // silhouette and refraction bands distinct even without a scene grab.
        static void Spire(Shape s,Vector3 root,Vector3 tip,float w,float phase)
        {
            Vector3 Edge(int i,float t,float width) =>
                Vector3.Lerp(root,tip,t)+Orbit(i*Tau/6+phase)*(w*width);
            for(int i=0;i<6;i++)
            {
                var a=Edge(i,0,.91f); var b=Edge(i+1,0,.91f);
                var c=Edge(i,.73f+.08f*Mathf.Cos(i*Tau/6+phase),1);
                var d=Edge(i+1,.73f+.08f*Mathf.Cos((i+1)*Tau/6+phase),1);
                var f=Vector3.Lerp(a,c,.26f+.16f*Mathf.Sin(phase+i*Tau/6));
                var g=Vector3.Lerp(b,d,.26f+.16f*Mathf.Sin(phase+(i+1)*Tau/6));
                string face=i%3==0?GlacierShade:GlacierFace;
                s.Tri(GlacierShade,a,f,b); s.Tri(GlacierFace,f,g,b);
                s.Tri(face,f,c,g); s.Tri(i%2==0?GlacierEdge:GlacierFace,c,d,g);
                s.Tri(i%2==0?GlacierFace:GlacierEdge,c,tip,d);
                if(i%2==1) {
                    Rod(s,GlacierEdge,f,c,w*.028f,w*.043f,4);
                    Rod(s,Blue,c,tip,w*.037f,0,4);
                }
            }
        }

        static Shape SnowJewel(bool gold)
        {
            var s=new Shape();
            string frame=gold ? Gold : Blue;
            for(int i=0;i<6;i++)
            {
                float a=i*Tau/6;
                var arm=Arc(a);
                var normal=Arc(a+Mathf.PI*.5f);
                Sweep(s,frame,O,O,arm*.34f,normal,.018f,.021f,.84f,.12f,5,5);
                for(int side=-1;side<=1;side+=2)
                {
                    var mid=arm*.147f+side*normal*.053f;
                    Rod(s,frame,arm*.075f,mid,.008f,.006f,5);
                    Rod(s,frame,mid,arm*.202f,.006f,.009f,5);
                    var ray=Arc(a+side*.87f);
                    Sweep(s,Blue,arm*.192f,O,arm*.192f+ray*.12f,normal,.011f,.012f,.9f,0,5,5);
                    Rod(s,frame,arm*.249f,arm*.249f+ray*.064f,.008f,0,5);
                    if(gold) {
                        var point=Arc(a+side*Tau/12)*.188f;
                        Rod(s,Gold,mid,point,.005f,.005f,5);
                        if(side==1)Gem(s,Lit,point,.012f);
                    }
                }
                Gem(s,Mint,arm*.143f,.026f,.026f,.032f);
                Gem(s,frame,arm*.33f,.014f);
            }
            s.Ring(frame,-Z*.012f,Z,.062f,.078f,.024f,12);
            Gem(s,Moonstone,O,.061f,.061f,.055f,10);
            return s;
        }

        void MakeIce()
        {
            var s=new Shape();
            Spire(s,-Y*.075f,Y,.187f,.15f);
            for(int j=0;j<9;j++)
            {
                var side=Orbit(j*2.4f);
                float size=.23f+.36f*Wave(j*5);
                Spire(s,side*.092f-Y*.059f,side*(.232f+.215f*size)+Y*size,.059f+.076f*size,j*.9f);
            }
            crystals[0]=Carve(organ,"Singing geode",O,s,0,.92f);
            for(int k=1;k<crystals.Length;k++)crystals[k]=Instantiate(crystals[0],organ,false);
            resonance=new MaterialPropertyBlock();
            for(int k=0;k<crystals.Length;k++)geodes[k]=crystals[k].GetComponent<MeshRenderer>();
            swirl[0]=Carve(twister,"Dendrite",O,SnowJewel(false),-.36f,.32f);
            for(int k=1;k<swirl.Length;k++)swirl[k]=Instantiate(swirl[0],twister,false);
            iceLight=PoolOfLight(organ,Glacier,4.3f);
        }

        // The strikes in winter_cues.py are the leading edge of each pulse.
        static float Resonance(float t)=>t<0 ? 0 : Mathf.Min(1,t*28)*Mathf.Exp(-3.6f*t);
        void SingingIce(WinterNight e)
        {
            float t=e.Age;
            float fade=Window(t,13,.86f,2.5f);
            var sum=O;
            float power=0;
            for(int i=0;i<7;i++)
            {
                int k=e.Sample(1)<.5f ? i : 6-i;
                float age=t-.46f*i;
                float rise=Window(age,12.7f-.34f*i,.73f,2.2f);
                var pipe=crystals[k];
                Show(pipe,rise>0);
                if(rise<=0)continue;
                float hit=Resonance(age-.32f)+Resonance(t-4.02f-.34f*(6-i))
                    +Resonance(t-6.84f-.55f*Mathf.Abs(i-3))+Resonance(t-9.12f-.103f*i);
                resonance.SetColor(EmissionTint,new Color(.83f+.66f*hit,.86f+1.41f*hit,1+1.64f*hit));
                geodes[k].SetPropertyBlock(resonance);
                float h=(2.69f-Mathf.Abs(k-3)*.45f+.21f*Mathf.Sin(k*4))*(rise+.047f*hit);
                pipe.localPosition=V((k-3)*.559f,0,.073f*(k-3)*(k-3)-.38f);
                pipe.localRotation=Quaternion.Euler(Mathf.Sin(k*5)*7,k*47,(3-k)*4);
                pipe.localScale=V(rise,h,rise);
                var top=pipe.localPosition+pipe.localRotation*Y*h;
                var tip=Grotto+top;
                sum+=(top*.47f+pipe.localPosition*.53f)*hit;
                power+=hit;
                var tint=Color.Lerp(Cornflower,Glacier,.5f+.5f*Mathf.Sin(k*1.2f+t*.92f));
                Puff(tip,1.16f+hit,tint,fade*(.16f+.54f*hit));
                Puff(Grotto+pipe.localPosition+Y*.12f,1.82f,tint,rise*(.42f+.38f*hit));
                Glint(tip,.38f+hit*.65f,SnowLight,rise*(.49f+.68f*hit));
                for(int j=0;j<24;j++)
                {
                    float f=Mathf.Repeat(age*(.31f+.07f*(j%5))+e.Sample((uint)(j+31*i)),1);
                    var radial=Orbit(1.7f*f+j*2.4f);
                    var p=Vector3.Lerp(Grotto+pipe.localPosition,tip+Y*.72f,f);
                    p+=radial*(.24f+.17f*Mathf.Cos(f*7+j)+.13f*hit);
                    Glint(p,.071f+.12f*Wave(4*j),tint,rise*Pulse(f,1)*(.55f+.45f*Wave(t*6+j)));
                }
            }
            // The resolving chord sends a pulse across the snow.
            float ring=Mathf.Clamp01((t-9.12f)/2.14f);
            if(ring>0 && ring<1)for(int i=0;i<=64;i++)
            {
                float f=i/64f;
                var ray=Orbit(Tau*f);
                Ribbon(Grotto+Y*.064f+ray*(2.7f*ring),ray*(.047f+.31f*ring),
                    Glacier,.76f*Pulse(ring,1),f);
            }
            // Hanging ripples of northern lights unfurl above the chord.
            float open=Window(t-2.3f,9.2f,2.1f,2);
            if(open>0)for(int i=0;i<5;i++)
            for(int j=0;j<=52;j++)
            {
                float f=j/52f, a=(f-.5f)*3.85f;
                float wave=Mathf.Cos(9*f-2*t+i*.44f);
                var p=Grotto+V(2.58f*Mathf.Sin(a),1.62f+1.13f*Mathf.Cos(a)+i*.14f+.26f*wave,-.7f*Mathf.Cos(a)-.51f+.18f*wave);
                Ribbon(p,Y*(.48f+.31f*wave)+X*.11f,Color.Lerp(Glacier,Cornflower,.25f*i),.47f*open*Pulse(f,1),f);
            }
            iceLight.transform.localPosition=(sum+Y*.64f)/(power+.7f)+Z*.69f;
            iceLight.intensity=fade*(.85f+1.32f*power);
        }

        void SnowDevil(WinterNight e)
        {
            float t=e.Age, fade=Window(t,12.8f,1.8f,2.9f), spin=e.Sample(1)<.5f ? -1 : 1;
            var baseAt=Snowfield+V(.52f*(t-6),0,1.1f*Mathf.Sin(t*.52f));
            twister.localPosition=baseAt;
            if(fade<=0)return;
            float lift=Window(t-.7f,11,2.5f,2.95f);
            float scatter=Mathf.SmoothStep(0,1,(t-8.65f)/3.2f);
            float gust=.74f+.19f*Mathf.Sin(t*2.53f)+.07f*Mathf.Sin(6.4f*t);
            Vector3 Funnel(float f,float angle,float radius)
            {
                float r=(.3f+f*f*(1.18f+.27f*gust)+.65f*Mathf.Exp(-f*11))*radius;
                var bend=V(.93f*f+.31f*Mathf.Sin(6*f+t),0,.34f*Mathf.Sin(5*f-1.74f*t))*f;
                return Orbit(spin*angle)*r+bend+Y*(.094f+(3.66f+.42f*gust)*f*lift);
            }
            // Short overlapping bands wrap the moving column. Let air show
            // through the leeward side, with a separate low skirt on the crust.
            for(int i=0;i<14;i++)
            for(int j=0;j<=42;j++)
            {
                float u=j/42f, f=i<3 ? .016f+.056f*u : (.049f+.063f*(i-3)+.28f*u);
                float a=t*(2.5f+.18f*(i%3))+i*2.4f+u*4.6f;
                var point=Funnel(f,a,1+.18f*Mathf.Sin(i*8+t));
                var width=Y*(i<3?.165f:.28f+.14f*gust)+Orbit(spin*a)*.145f;
                Ribbon(baseAt+point,width,Color.Lerp(SnowLight,Glacier,.35f*f),
                    fade*(i<3?.51f:.41f*lift)*Pulse(u,1),u);
            }
            // A final gust breaks the funnel at the base. The snow crest
            // broadens as it rolls out, then settles back into the field.
            float burst=Mathf.Clamp01((t-8.67f)/2.45f);
            if(burst>0 && burst<1)for(int i=0;i<52;i++)
            {
                float n=e.Sample((uint)(930+i)), arch=Pulse(burst,1);
                var p=Orbit(i*2.4f)*(burst*(1.38f+1.18f*n));
                p+=V(burst*.61f,.125f+arch*(.14f+.43f*n),0);
                Puff(baseAt+p,.64f+.79f*burst,SnowLight,.44f*arch);
            }
            for(int i=0;i<398;i++)
            {
                float seed=e.Sample((uint)(i+2)), n=e.Sample((uint)(i+501));
                float f=Mathf.Repeat(t*(.19f+.134f*n)+seed,1);
                float a=t*(2.46f+.38f*n)+f*5+i*2.4f;
                var p=Funnel(f,a,.62f+.85f*n);
                p+=Orbit(spin*a)*(scatter*f*1.55f)+X*(scatter*f*2);
                float opacity=fade*Pulse(f,1);
                if(i<84)Puff(baseAt+p,.83f+1.1f*n,SnowLight,opacity*(.11f+.18f*gust));
                else Puff(baseAt+p,.045f+.172f*n,SnowLight,opacity);
                if(i%5==0)Glint(baseAt+p,.095f+.17f*n,SnowLight,opacity*Wave(t*6+i));
                if(i>=swirl.Length)continue;
                var flake=swirl[i];
                flake.localPosition=p;
                flake.localRotation=Quaternion.Euler(25*Mathf.Sin(a),i*60+spin*t*(80+30*n),t*53);
                flake.localScale=Vector3.one*(opacity*lift*(.33f+.43f*n));
            }
        }

        void MakeMobile()
        {
            mobile[0]=Carve(canopy,"Frost rose",O,SnowJewel(true),-.38f,.33f);
            for(int i=1;i<mobile.Length;i++)mobile[i]=Instantiate(swirl[0],canopy,false);
            for(int i=0;i<2;i++)
            {
                var s=new Shape();
                float r=.64f+.122f*i;
                Hoop(s,Gold,O,X*r,Y*r,.017f,64);
                Hoop(s,Gold,O,X*(r+.041f),Y*(r+.041f),.008f,64);
                for(int j=0;j<24;j++)
                {
                    var arm=Arc(Tau*j/24);
                    Rod(s,Gold,arm*(r-.01f),arm*(r+.047f),.008f,-1,5);
                    if(j%2==0)Gem(s,j%4==0 ? Lit : Mint,arm*(r+.022f),.036f);
                }
                orbits[i]=Carve(canopy,"Gilt armillary",O,s,-.92f,.74f);
            }
            foyerLight=PoolOfLight(canopy,Candle,3.56f);
            foyerLight.transform.localPosition=-Y*.53f;
        }

        void FoyerFrost(WinterNight e)
        {
            float t=e.Age, fade=Window(t,12.6f,1.52f,2.05f);
            Show(canopy,fade>0);
            if(fade<=0){StopCue(musicBox,ref playingBox);return;}
            Cue(musicBox,ref playingBox,e,"winter-foyer",FoyerCentre,9);
            float open=Window(t-1.1f,10.6f,2.35f,2.3f);
            float chime=0;
            for(int i=0;i<6;i++)
            {
                float hit=Resonance(t-1.35f-i*.43f)+Resonance(t-4.79f-(5-i)*.43f)+Resonance(t-8.23f-i*.215f);
                chime+=hit;
                var flake=mobile[i+1];
                float a=i*Tau/6+t*.68f+.17f*Mathf.Sin(t*1.45f);
                var pos=Orbit(a)*(1.44f*open)+Y*open*(.29f*Mathf.Sin(2*a+t)-.13f+.15f*hit);
                flake.localPosition=pos;
                flake.localScale=Vector3.one*(open*(.73f+.31f*hit));
                flake.localRotation=Quaternion.Euler(15*Mathf.Sin(a),-a*Mathf.Rad2Deg+90,42*t+i*37);
                Puff(FoyerCentre+pos,1.23f,Glacier,open*(.17f+.29f*hit));
                for(int j=0;j<16;j++)
                {
                    float f=Mathf.Repeat(.5f*t+e.Sample((uint)(j+i*16)),1);
                    var p=pos*(1-f)+Y*(Pulse(f,1)*(.48f+.16f*Mathf.Sin(j)))+Orbit(a+1.57f)*(.26f*Mathf.Sin(f*6));
                    Glint(FoyerCentre+p,.12f+.08f*hit,j%3==0?SnowLight:Candle,open*Pulse(f,1));
                }
            }
            for(int i=0;i<2;i++)
            {
                orbits[i].localScale=Vector3.one*fade;
                orbits[i].localRotation=Quaternion.Euler(28*Mathf.Sin(1.6f*t+i*2),t*(i==0?62:-47),i*34+t*17);
            }
            var centre=mobile[0];
            centre.localScale=Vector3.one*(fade*(1.65f+.085f*chime));
            centre.localRotation=Quaternion.Euler(9*Mathf.Sin(t*.9f),15*Mathf.Sin(t),t*36+19*Mathf.Sin(.91f*t));
            float end=Pulse(t-9.52f,2.52f);
            for(int i=0;i<48;i++)
            {
                float f=Mathf.Clamp01((t-9.52f)/2.52f);
                var p=Orbit(i*2.4f)*(f*(1.4f+e.Sample((uint)i)))+Y*(.65f*end-1.5f*f*f);
                Glint(FoyerCentre+p,.16f+.17f*Wave(i*6),Candle,end);
            }
            Puff(FoyerCentre,2.4f,Glacier,fade*(.25f+.2f*chime));
            Glint(FoyerCentre+centre.localRotation*Z*.12f,.43f,Candle,fade);
            Glint(FoyerCentre-centre.localRotation*Z*.12f,.43f,Candle,fade);
            foyerLight.intensity=fade*(.53f+chime*.59f+end);
        }
    }
}
