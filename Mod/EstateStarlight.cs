using System.Collections.Generic;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class EstateLife
    {
        // The plate and its projection share the polylines from Constellation.
        readonly List<float[]>[] skyTraces={new List<float[]>(),new List<float[]>(),new List<float[]>()};
        static readonly Vector3[] domeCorners={
            V(-4,0,-1.37f),V(-2.45f,0,-3.25f),V(1.76f,0,-3.25f),V(4,0,-1.65f),
            V(4,0,1.63f),V(2.32f,0,3.25f),V(-2.37f,0,3.25f),V(-4,0,1.37f)
        };

        void StarLight(Reflections r,Parlour p,float age,int mode)
        {
            var centre=V(17,.043f,-10.75f);
            float t=RoomPhase(.43),live=Window(age,6,.61f,1.44f);
            float orbit=RoomPhase(.102)+Tau*Mathf.SmoothStep(0,1,age/1.29f);
            // The chart's top points east on the floor. Use the same projected
            // directions for the shafts and the stars they illuminate.
            var saturn=Orbit(orbit+.78f-Mathf.PI*.5f);
            var moon=Orbit(orbit+3.91f+.42f*Mathf.Sin(orbit*3)-Mathf.PI*.5f);
            for(int i=0;i<16;i++){
                float a=i*Tau/16;
                var radial=Orbit(a);
                var star=centre+radial*2.27f;
                float gold=Mathf.Pow(Mathf.Clamp01(Vector3.Dot(radial,saturn)),19);
                float ice=Mathf.Pow(Mathf.Clamp01(Vector3.Dot(radial,moon)),19);
                float hit=Mathf.Max(gold,ice);
                var colour=Color.Lerp(i%2==0?GoldLight:PolarLight,gold>ice?GoldLight:PolarLight,hit);
                r.Flare(star,i%2==0?.61f:.39f,colour,.062f+.37f*hit);
                r.Pool(star-radial*.32f,radial*1.04f,Vector3.Cross(Y,radial)*.37f,colour,.17f*hit);
            }

            // Draw from the entrance edge of the brass rings up to the tripod.
            // Connect the points in the same order as the engraving when wound.
            var origin=centre-X*1.09f;
            r.Pool(origin,X*1.64f,Z*1.73f,BlueRay,.049f+.075f*live);
            int step=0;
            foreach(var path in skyTraces[mode==0?2:mode-1]){
                var prev=origin;
                for(int j=0;j<path.Length;j+=2){
                    var point=origin+X*(.88f*path[j+1])-Z*(1.03f*path[j]);
                    float ink=(age-.14f-.044f*step)/.17f;
                    float reveal=Mathf.SmoothStep(0,1,ink);
                    float flash=Pulse(ink*.17f,.54f);
                    if(j>0){
                        var end=Vector3.Lerp(prev,point,reveal);
                        var width=Vector3.Cross(Y,point-prev).normalized;
                        float gain=(.225f+.09f*live+.21f*flash)*reveal;
                        r.Beam(prev,end,width*.027f,width*.027f,PolarLight,gain,gain);
                        r.Beam(prev,end,width*.116f,width*.116f,BlueRay,gain*.32f,gain*.32f);
                    }
                    bool major=j%6==0;
                    float spark=Mathf.Pow(Wave(t*4+step*2.4f),6);
                    r.Flare(point,(major?.15f:.085f)+.09f*flash,major?GoldLight:PolarLight,
                        (.16f+.12f*spark+.26f*flash)*reveal);
                    prev=point;
                    step++;
                }
            }
            Project(r,V(17,4.62f,-10.75f),centre,PolarLight,4.4f+3.3f*live,72,orbit*Mathf.Rad2Deg);
            // The brass ring and a notch in the crown admit two narrow
            // shafts which travel with the two planets across the floor.
            for(int i=0;i<2;i++){
                var radial=i==0?saturn:moon;
                var ink=i==0?GoldLight:PolarLight;
                var top=centre+Y*4.19f+radial*3.05f;
                var land=centre+radial*2.27f;
                Shaft(r,top,land,.401f,.99f,ink,.126f+.102f*live,i);
                r.Flare(land,.467f,ink,.28f+.31f*live);
            }
            DomeLight(r,t,live);
        }

        static void DomeLight(Reflections r,float t,float live)
        {
            var hub=V(17,0,-10.75f);
            for(int i=0;i<8;i++){
                var left=domeCorners[i];
                var span=domeCorners[(i+1)%8]-left;
                // The seven tiny jewels are mounted inside the lower brass band.
                for(int j=0;j<7;j++){
                    // (their places are Authoring/estate/interiors.py's)
                    float rise=.24f+.10f*Mathf.Sin(i*3+j*5);
                    var pin=hub+(left+span*((j+.5f)/7))*(.955f*Mathf.Cos(rise))+Y*(3.25f+2.32f*.958f*Mathf.Sin(rise));
                    float glint=Mathf.Pow(Wave(t*3-i*Tau/8-j*.27f),9);
                    r.Pool(pin,span*.099f,Y*.21f,j==3?GoldLight:PolarLight,.075f+.36f*glint);
                }
                // Trace the panes over the frieze, fading by the crown.
                for(int band=0;band<3;band++){
                    float phase=t+i*2.39f+band*.62f;
                    float u=.232f+.25f*band+.118f*Mathf.Sin(phase);
                    var dir=left+span*u;
                    var half=span*(band==1?.186f:.063f);
                    var prev=hub;var width=O;
                    float gain=0;
                    for(int j=2;j<=8;j++){
                        float a=j*Mathf.PI/18;
                        float scale=.985f*Mathf.Cos(a);
                        var point=hub+dir*scale+Y*(3.24f+2.32f*Mathf.Sin(a));
                        var next=half*scale;
                        float k=j==2 || j==8?0:(.029f+.121f*live+.087f*Wave(phase))*
                            (.27f+.73f*Wave(2*phase-j*1.35f));
                        if(j>2)r.Beam(prev,point,width,next,band==1?BlueRay:PolarLight,gain,k);
                        prev=point;width=next;gain=k;
                    }
                }
            }
        }

        void KeeperLight(Reflections r,Parlour p,float age,int mode)
        {
            // The fairground and the train have independent clocks. Keep the
            // reflected spokes on the plum backboard, just behind each gondola.
            float turns=(mode==2?2:mode==3?-1:1)*Mathf.SmoothStep(0,1,age/9);
            var hub=p.Stage.localPosition+V(.184f,.74f,0);
            float live=Window(age,9,.54f,1.87f);
            for(int i=0;i<8;i++){
                float a=(turns+i/8f)*Tau;
                var radial=Z*Mathf.Cos(a)+Y*Mathf.Sin(a);
                var width=Vector3.Cross(X,radial);
                var pin=hub+radial*.812f;
                var colour=i%2==0?GoldLight:PolarLight;
                r.Pool(pin,width*.39f,radial*.305f,colour,.15f+.153f*live);
                r.Beam(hub+radial*.13f,pin,width*.037f,width*.13f,colour,.012f,.061f+.09f*live);
            }

            var floor=V(0,.063f,-38.99f);
            float winding=Mathf.Min(12,rail.Age(6));
            float snow=Window(winding,12,.46f,1.65f);
            float train=(-7+720*Mathf.SmoothStep(0,1,winding/12))*Mathf.Deg2Rad;
            float phase=RoomPhase(.81);
            Project(r,floor+Y*1.31f,floor,SnowLight,5.38f+3.4f*snow,124,RoomDegrees(2.25)+train*Mathf.Rad2Deg/12);
            // Catch the two brass lanterns on the spherical glass. The
            // normal halfway between light and eye gives a moving highlight.
            var centre=V(0,GlobeGlass.Centre,-38.99f);
            var view=(r.eye-centre).normalized;
            for(int s=-1;s<=1;s+=2){
                var pole=V(s*2.85f,1.81f,-40.94f);
                var from=(pole-centre).normalized;
                var n=(view+from).normalized;
                // Two corrections for the close camera and the finite
                // distance to the pillar, especially near the silhouette.
                for(int i=0;i<2;i++){
                    var surface=centre+n*GlobeGlass.Radius;
                    n=((r.eye-surface).normalized+(pole-surface).normalized).normalized;
                }
                var side=Vector3.Cross(n,Y).normalized;
                var glass=centre+n*(GlobeGlass.Radius+.009f);
                float gloss=Mathf.SmoothStep(0,1,Vector3.Dot((r.eye-glass).normalized,n)*3.6f)*Mathf.SmoothStep(0,1,(glass.y-1.21f)*9);
                float flame=.38f+.09f*Wave(phase*3+s);
                r.Pool(pole+Z*.095f,X*.769f,Y*.913f,GoldLight,flame);
                Shaft(r,pole,pole+V(-s*.32f,-1.81f,.843f),.26f,1.14f,GoldLight,flame*.38f,s);
                GiltGlint(r,glass,side*.188f,Vector3.Cross(side,n)*.37f,GoldLight,gloss*(flame+.22f*snow));
                for(int i=0;i<7;i++){
                    var rim=Orbit(i*Tau/14+s*Tau*.25f+phase);
                    float strength=.174f+.22f*snow;
                    var at=V(0,1.146f,-38.99f)+rim*1.072f;
                    r.Pool(at,Vector3.Cross(Y,rim)*.37f,Y*.072f,SnowLight,strength);
                }
            }
            // Broken crescents of concentrated light under the bowl. The focus
            // travels outwards from the key when the flurry starts.
            for(int i=0;i<16;i++){
                float a=i*Tau/16;
                var radial=Orbit(a);
                var tangent=Vector3.Cross(Y,radial);
                float ripple=Wave(phase*2+i*2.4f);
                float wave=Pulse(winding-.49f*(1-radial.z),1.72f);
                float gain=.108f+.097f*ripple+.196f*wave+.077f*snow;
                float focus=1.32f+.084f*ripple+.248f*wave;
                var at=floor+radial*focus;
                r.Pool(at,radial*.69f,tangent*.228f,BlueRay,gain);
                for(int side=-1;side<=1;side+=2){
                    var end=at+tangent*(side*.23f)+radial*(.114f+.136f*ripple);
                    r.Beam(at,end,radial*.047f,radial*.124f,PolarLight,gain*1.58f,0);
                }
                r.Flare(at,.23f,PolarLight,gain*(wave+.57f*ripple));
            }
            // Cast the headlamp forward and split the coaches' amber light
            // into narrow panes. The train parks seven degrees off centre.
            for(int i=0;i<3;i++){
                float a=train-i*17.4f*Mathf.Deg2Rad;
                var radial=Z*Mathf.Cos(a)+X*Mathf.Sin(a);
                var tangent=Vector3.Cross(Y,radial);
                if(i==0){
                    var lamp=floor+radial*1.09f+tangent*.184f;
                    var tip=lamp+tangent*1.27f+radial*.354f;
                    r.Beam(lamp,tip,radial*.125f,radial*.424f,GoldLight,.094f+.292f*snow,0);
                    r.Pool(lamp,radial*.253f,tangent*.49f,GoldLight,.114f+.18f*snow);
                }else{
                    for(int j=-1;j<=1;j++){
                        var dir=radial+tangent*(j*.072f);
                        r.Pool(floor+dir*1.42f,tangent*.096f,dir*.654f,GoldLight,.185f+.14f*snow);
                    }
                }
            }
        }
    }
}
