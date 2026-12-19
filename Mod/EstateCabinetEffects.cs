using System;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        static readonly Color GoldLight=new Color(1,.71f,.28f),PolarLight=new Color(.49f,.91f,1),
            BerryLight=new Color(1,.24f,.21f),JadeLight=new Color(.22f,1,.68f);

        // All poses and trails can be sampled at arbitrary clock times. The
        // stage owns the system and reuses its particles when the visitor returns.
        sealed class CabinetBatch
        {
            readonly ParticleSystem system;
            readonly ParticleSystem.Particle[] buffer;
            readonly ParticleSystemRenderer renderer;
            int count;
            internal CabinetBatch(ParticleSystem system,int capacity)
            {
                this.system=system;
                buffer=new ParticleSystem.Particle[capacity];
                renderer=system.GetComponent<ParticleSystemRenderer>();
                renderer.localBounds=new Bounds(Vector3.zero,Vector3.one*19);
            }
            internal void Put(Vector3 at,float size,Color tint,float opacity,float tilt=0)
            {
                if(size<=.001f || opacity<=.002f)return;
                tint.a=Mathf.Clamp01(opacity);
                Place(ref buffer[count],at,size,tint);
                buffer[count++].rotation=tilt;
            }
            internal void Draw()
            {
                renderer.enabled=count!=0;
                if(count!=0)system.SetParticles(buffer,count);
                count=0;
            }
        }
        readonly Material[] cabinetInks=new Material[5];
        CabinetBatch CabinetSprites(Transform stage,string name,int capacity,int style)
        {
            var ink=cabinetInks[style];
            if(!ink){
                var map=new Texture2D(64,64,TextureFormat.RGBA32,true){name=name,wrapMode=TextureWrapMode.Clamp};
                owned.Add(map);
                for(int i=0;i<64;i++)for(int j=0;j<64;j++){
                    float x=(i-31.5f)/32,y=(j-31.5f)/32;
                    float r=x*x+y*y;
                    float root=Mathf.Sqrt(r);
                    float a;
                    if(style==0){
                        float arm=Mathf.Pow(.5f+.5f*Mathf.Cos(6*Mathf.Atan2(y,x)),6);
                        a=Mathf.Clamp01((.24f-r)*12)+arm*Mathf.Clamp01(1.8f*(1-r));
                    }else if(style==1){
                        float flare=Mathf.Exp(-27*Mathf.Abs(x*y))*Mathf.Exp(-3*r);
                        a=Mathf.Exp(-24*r)+.34f*flare+.29f*Mathf.Exp(-4*r);
                    }else if(style==2){
                        a=Mathf.Exp(-3*r)*Mathf.Clamp01((1-r)*4);
                    }else if(style==3){
                        // Quaver with a tilted oval head and curved flag.
                        float h=(x+.27f)*3.1f;
                        float v=(y+.49f-x*.36f)*4.6f;
                        bool head=h*h+v*v<1;
                        bool stem=Mathf.Abs(x+.031f)<.074f && y>-.537f && y<.784f;
                        bool flag=x>0 && x<.55f && Mathf.Abs(y-.654f+x*.45f+1.61f*x*x)<.122f;
                        a=head || stem || flag?1:0;
                    }else{
                        float ray=Mathf.Pow(.5f+.5f*Mathf.Cos(4*Mathf.Atan2(y,x)),12);
                        a=Mathf.Clamp01(1.3f-r*6)+ray*Mathf.Clamp01((1-root)*2);
                    }
                    map.SetPixel(i,j,new Color(1,1,1,Mathf.Clamp01(a)));
                }
                map.Apply(true,true);
                ink=cabinetInks[style]=new Material(GlassShader()){name=name,mainTexture=map,renderQueue=3020+style};
                owned.Add(ink);
            }
            var system=MakeParticles(name,ink,capacity);
            system.transform.SetParent(stage,false);
            return new CabinetBatch(system,capacity);
        }

        static Vector3 LetterPath(float age)
        {
            float u=Mathf.Clamp01(age/5.2f);
            float f=Mathf.Sin(Mathf.PI*u);
            return V(.31f*Mathf.Sin(2*Tau*u)+f*(2.10f+.53f*Mathf.Sin(Tau*u)),
                .38f+.861f*f+.053f*Mathf.Sin(u*Tau*4),.174f+5.84f*f*f);
        }

        static Color ChimeTint(int mode,float age)
        {
            int note=mode==1?age<1.8f?2:age<3.2f?3:4:mode;
            return note==2?PolarLight:note==4?BerryLight:GoldLight;
        }

        Action<float,int> MakeResponse(Parlour p)
        {
            var stage=p.Stage;
            var spark=CabinetSprites(stage,"Gilt sparks",150,4);
            var mist=CabinetSprites(stage,"Soft light",64,2);
            var snow=p.Id==Toy.Stamp || p.Id==Toy.Organ || p.Id==Toy.Bird
                ? CabinetSprites(stage,"Falling crystals",155,0):null;
            var notes=p.Id==Toy.Drums || p.Id==Toy.Organ || p.Id==Toy.Bird
                ? CabinetSprites(stage,"Chimes",32,3):null;
            var chimney=O;
            if(p.Id==Toy.Bird){
                var bounds=rail.Engine.GetComponent<MeshFilter>().sharedMesh.bounds;
                // The engine node is turned 180 degrees. The funnel rim is
                // 0.599 m to the left of centre on its 1.72 m local X axis.
                chimney=V(bounds.center.x-bounds.size.x*.3485f,bounds.max.y,bounds.center.z);
            }
            return (age,mode)=>{
                float t=RoomSeconds;
                float pulse=Window(age,2,.13f,.74f);
                Color tint=mode==2?JadeLight:mode==1?BerryLight:GoldLight;
                p.Lamp.color=p.Id==Toy.Stars || p.Id==Toy.Organ?Glacier:Color.Lerp(Candle,tint,.39f*pulse);
                switch(p.Id){
                    case Toy.Drums:{
                        float step=mode==2?.115f:.225f;
                        float length=mode==2?2.92f:3.62f;
                        for(int side=0;side<2;side++){
                            var basePt=V(-7.04f*side,.176f,-.274f);
                            for(int i=0;i<7;i++){
                                int beat=Mathf.FloorToInt(age/step)-i;
                                float u=(age-beat*step)/.82f;
                                if(beat<0 || beat*step>length || u>=1)continue;
                                int dir=((beat+side)%2)*2-1;
                                var hit=basePt+X*dir*.105f;
                                var c=side==0?GoldLight:PolarLight;
                                mist.Put(hit,.49f*(.55f+u),c,.83f*(1-u)*(1-u));
                                notes.Put(hit+V(dir*(.079f+.51f*u),.69f*u,.247f*u),.168f*Mathf.Sin(Mathf.PI*u),c,1,-dir*23);
                                for(int j=0;j<7;j++){
                                    float a=j*2.4f+beat;
                                    var pos=hit+V(.362f*Mathf.Cos(a)*u,u*(.81f-u*.74f),.303f*Mathf.Sin(a)*u);
                                    spark.Put(pos,.079f*(1-u),j%2==0?c:SnowLight,1-u);
                                }
                            }
                        }
                        break;
                    }
                    case Toy.Parcel:{
                        for(int i=0;i<62;i++){
                            float u=(age-.008f*i)/1.39f;
                            if(u<=0 || u>=1)continue;
                            float a=i*2.39996f+u*8;
                            float r=.278f+.282f*u;
                            var b=V(Mathf.Cos(a)*r,.171f+u*.933f,-.224f+r*Mathf.Sin(a));
                            spark.Put(b,(.044f+.074f*Wave(i))*Mathf.Sin(u*Mathf.PI),i%3==0?tint:GoldLight,1-u*u,360*u);
                        }
                        for(int i=0;i<9;i++){
                            float f=Mathf.Repeat(age*.93f-i*.021f,1);
                            var pt=V(-4.1f+1.96f*f,1.508f-.184f*Mathf.Sin(f*Mathf.PI),-.957f);
                            spark.Put(pt,.154f-.013f*i,GoldLight,pulse);
                        }
                        break;
                    }
                    case Toy.Mantel:{
                        var centre=V(.61f,1.792f,-.285f);
                        var color=ChimeTint(mode,age);
                        float ring=Window(age,mode==1?5:2.4f,.15f,.68f);
                        p.Lamp.color=Color.Lerp(Candle,color,ring);
                        p.Lamp.transform.position=stage.TransformPoint(centre+Z*.56f);
                        p.Lamp.intensity=.103f+ring*(.56f+.17f*Wave(7*age));
                        for(int i=0;i<12;i++){
                            float a=(3-i)*Tau/12;
                            float j=Wave(a+age*4.98f);
                            var at=centre+.267f*Arc(a);
                            spark.Put(at,.069f+.174f*j,color,ring*j,65*age);
                            mist.Put(centre+.427f*Arc(a),.297f,color,ring*j*.36f);
                        }
                        for(int i=0;i<45;i++){
                            float u=Mathf.Repeat(.84f*age+i*.618f,1);
                            float a=i*2.4f-u*.21f;
                            var at=centre+(.433f+u*.35f)*Arc(a)+Z*u*.33f;
                            spark.Put(at,.094f*(1-u),i%3==1?GoldLight:color,ring*Mathf.Sin(Mathf.PI*u),u*90);
                        }
                        break;
                    }
                    case Toy.Mail:{
                        for(int j=0;j<62;j++){
                            float u=j/62f;
                            float when=age-u*.83f;
                            if(when<0 || when>5.2f)continue;
                            var at=LetterPath(when)+X*((j%2*2-1)*(.15f+.19f*Wave(j)))+V(.074f*Mathf.Sin(j+5*age),-u*u*.41f,.09f*Mathf.Cos(j));
                            spark.Put(at,.103f*(1-u),j%3==0?tint:GoldLight,1-u,160*u);
                        }
                        for(int j=0;j<16;j++){
                            float a=j*Tau/16+age;
                            float wave=Pulse(age-.025f*j,.81f)+Pulse(age-4.89f-.025f*j,.73f);
                            spark.Put(V(.45f*Mathf.Cos(a),1.056f+.45f*Mathf.Sin(a),.116f),.143f*wave,GoldLight,wave);
                        }
                        break;
                    }
                    case Toy.Stars:{
                        float live=Window(age,6,.61f,1.44f);
                        for(int i=0;i<3;i++)
                            for(int j=0;j<35;j++){
                                float u=j/35f;
                                float a=age*(1.12f+i*.29f)-u*.86f+i*2.1f;
                                var at=V(0,.995f,.189f)+Arc(a)*(1.066f+.137f*i)+Z*(.053f*Mathf.Sin(a));
                                var colour=i==0?PolarLight:i==1?GoldLight:JadeLight;
                                spark.Put(at,(1-u)*(j==0?.212f:.082f),colour,live*(1-u),-a*57.3f);
                            }
                        for(int j=0;j<33;j++){
                            float u=Mathf.Repeat(t*.31f+j*.29f,1);
                            var at=V(Mathf.Cos(j*2.4f)*(1+u)*1.28f,2.382f-u*.86f,3.4f+Mathf.Sin(j*2.4f)*1.91f);
                            spark.Put(at,.128f*Wave(t*3+j),PolarLight,Mathf.Sin(u*Mathf.PI)*(.48f+.5f*live));
                        }
                        break;
                    }
                    case Toy.Stamp:{
                        float wash=Mathf.SmoothStep(0,1,age/.72f);
                        for(int i=0;i<78;i++){
                            float u=Mathf.Repeat(t*(.18f+.21f*Wave(i))+i*.618f,1);
                            float x=.637f*Mathf.Sin(i*3.27f)+.039f*Mathf.Sin(5*u+i);
                            snow.Put(V(x,1.258f-.917f*u*wash,.018f),(.017f+.038f*Wave(i*1.7f))*wash,
                                SnowLight,.84f*Mathf.Sin(u*Mathf.PI),i*50+u*158);
                        }
                        for(int i=0;i<24;i++){
                            float u=(age-1.124f)/.69f;
                            if(u>0 && u<1)spark.Put(V(-.152f,-.214f,.188f)+Arc(i*2.39f)*(.32f*u),
                                .081f*(1-u),GoldLight,1-u);
                        }
                        break;
                    }
                    case Toy.Bird:{
                        for(int j=0;j<3;j++){
                            float u=(age-.709f-.85f*j)/1.32f;
                            if(u<0 || u>=1)continue;
                            for(int i=0;i<3;i++){
                                var a=V((mode==1?1:-1)*(.88f*u+.079f*i),1.53f+.355f*Mathf.Sin(u*3)+i*.109f,.612f);
                                notes.Put(a,.174f*(1-u),i==0?GoldLight:PolarLight,1-u*u,-20+16*i);
                            }
                        }
                        for(int i=0;i<96;i++){
                            float u=Mathf.Repeat(t*(.171f+Wave(i)*.17f)+i*.618f,1);
                            var at=V(3.12f+Mathf.Sin(i*7.31f)*3.36f+.139f*Mathf.Sin(5*u+i),1.74f-1.754f*u,6.721f+.33f*Mathf.Sin(i));
                            snow.Put(at,.031f+.042f*Wave(i*2.7f),SnowLight,.91f*Mathf.Sin(u*Mathf.PI),i*103+u*147);
                        }
                        float trip=rail.Age(4);
                        float power=Window(trip,5.1f,.46f,.95f)+Window(trip-7,5.1f,.46f,.95f);
                        if(power>0){
                            var at=stage.InverseTransformPoint(rail.Engine.TransformPoint(chimney));
                            for(int i=0;i<29;i++){
                                float u=Mathf.Repeat(trip*.942f+i/29f,1);
                                var q=at+V((trip<7?-1:1)*u*.961f,u*.626f,.034f*Mathf.Sin(i+6*u));
                                mist.Put(q,.092f+.30f*u,SnowLight,power*(.38f+.47f*Mathf.Sin(Mathf.PI*u))*(1-u));
                            }
                        }
                        break;
                    }
                    case Toy.Organ:{
                        for(int j=0;j<5;j++){
                            var a=j==0?V(-3.54f,.172f,2.24f):j==4?V(2,.172f,.96f):
                                hall.RailStations[j]-stage.localPosition;
                            float charge=rail.Illuminated>=j?.87f:.21f;
                            for(int i=0;i<8;i++){
                                float phase=t*.462f+i*2.39f;
                                var at=a+Orbit(phase)*.432f+Y*(.335f*Mathf.Sin(i*2.17f+1.25f*t));
                                spark.Put(at,.129f*Wave(t*2.27f+i),PolarLight,charge,phase*20);
                            }
                        }
                        // The six points follow the counter-rotating inlay.
                        float phaseAngle=-Tau/6*Mathf.SmoothStep(0,1,age/.96f);
                        float song=Pulse(age,.79f);
                        for(int i=0;i<6;i++){
                            var q=V(0,1.183f,.176f)+Arc(phaseAngle+Tau*(i/6f+.25f))*(.435f*(.98f+.067f*song));
                            spark.Put(q,.098f+.102f*song,PolarLight,.62f+.34f*song);
                        }
                        float u=age/1.59f;
                        if(u>=1)break;
                        var tone=Color.Lerp(PolarLight,JadeLight,(mode-1)*.25f);
                        float x=(mode-3)*.58f;
                        for(int i=0;i<58;i++){
                            float f=(age-.012f*i)/.89f;
                            if(f<0 || f>=1)continue;
                            float a=i*2.4f+f*8;
                            var q=V(x+(.134f+f*.21f)*Mathf.Sin(a),f*1.44f,.226f+.155f*Mathf.Cos(a));
                            snow.Put(q,.079f*(1-f),i%4==0?SnowLight:tone,1-f*f,a*57.29f);
                        }
                        for(int j=0;j<5;j++){
                            float b=Pulse(age-.094f*Mathf.Abs(mode-1-j),.85f);
                            mist.Put(V((j-2)*.58f,.037f,-.031f),.59f*b,tone,.52f*b);
                            notes.Put(V(x+.31f*Mathf.Sin(j+u*5),.216f+u*(.916f+.217f*j),.32f),.183f*b,tone,b,21*Mathf.Cos(j));
                        }
                        break;
                    }
                }
                notes?.Draw();
                snow?.Draw();
                spark.Draw();
                mist.Draw();
            };
        }
    }
}
