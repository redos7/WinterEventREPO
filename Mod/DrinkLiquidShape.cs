using System;
using System.Collections.Generic;
using UnityEngine;
namespace StarlightCabaret
{
    // What a drinks vessel holds, as a liquid. The Tripo models are closed shells: the drink is painted on as a lid a
    // little under the brim and the garnish is grown out of that lid. Once per kind, here: the lid and the garnish are
    // cut out of the shared mesh, the inner wall the shell lacks under the lid is added (drawn from the vessel's own
    // atlas, so it costs no draw of its own), the garnish becomes floaters and the lid's paint a texture for the
    // surface. Per cup and frame (DrinkLiquid) the surface is the plane the drink's volume fills the vessel to, at the
    // slope the slosh gives it. Plain arrays and arithmetic only, so that it can be checked outside the game.
    internal sealed class LiquidShape
    {
        internal sealed class Kind
        {
            internal string Name;
            /// The vessel's axis (x in the model; z is 0); the painted drink's level (where a full cup stands, flat);
            /// where the model's own inner wall begins above it; the top of that wall (the drink rises no higher);
            /// and the height over which what is inside the vessel is garnish, not drink.
            internal float Axis,Level,Seam,Lip,Garnish;
            /// The inner wall from the bottom up to the lip as (height, radius) pairs. Under the seam the model has
            /// none: it is the outer body less the wall's thickness (both measured off the models' cross-sections).
            internal float[] Wall;
            /// A glass: its bowl (outer surface between these heights, and the inside) is clear and the drink seen through it.
            internal bool Glass;internal float ClearFrom,ClearTo;
            internal float Damping;
            internal bool LatteArt;
            /// 0 still, 1 steaming, 2 sparkling.
            internal int Air;
        }
        // In DrinkModels' order: cocoa, latte, tea, mulled wine, sparkling, cranberry.
        internal static readonly Kind[] Kinds=
        {
            new Kind{Name="Cocoa",Axis=.0024f,Level=.1340f,Seam=.1345f,Lip=.1440f,Garnish=.1370f,Damping=.16f,Air=1,
                Wall=new[]{.0160f,0f,.0160f,.0466f,.0171f,.0506f,.0200f,.0534f,.0240f,.0546f,.0300f,.0547f,.0600f,.0552f,.1000f,.0551f,.1250f,.0552f,.1345f,.0549f,.1380f,.0552f,.1420f,.0568f,.1440f,.0576f}},
            new Kind{Name="Latte",Axis=-.0210f,Level=.1445f,Seam=.1455f,Lip=.1500f,Garnish=.1470f,Damping=.22f,Air=1,LatteArt=true,
                Wall=new[]{.0095f,0f,.0095f,.0520f,.0110f,.0560f,.0140f,.0600f,.0180f,.0640f,.0220f,.0700f,.0300f,.0760f,.0400f,.0818f,.0500f,.0870f,.0600f,.0910f,.0700f,.0944f,.0800f,.0972f,.0900f,.0996f,.1000f,.1010f,.1100f,.1024f,.1200f,.1033f,.1300f,.1035f,.1350f,.1025f,.1400f,.1005f,.1455f,.0987f,.1500f,.0998f}},
            new Kind{Name="Tea",Axis=-.0177f,Level=.1200f,Seam=.1225f,Lip=.1420f,Garnish=.1220f,Damping=.09f,Air=1,
                Wall=new[]{.0200f,0f,.0200f,.0240f,.0215f,.0290f,.0250f,.0340f,.0300f,.0420f,.0320f,.0467f,.0360f,.0507f,.0420f,.0546f,.0460f,.0568f,.0520f,.0604f,.0580f,.0635f,.0640f,.0662f,.0700f,.0678f,.0760f,.0700f,.0820f,.0717f,.0880f,.0728f,.0940f,.0736f,.1000f,.0744f,.1060f,.0748f,.1120f,.0742f,.1180f,.0725f,.1225f,.0712f,.1260f,.0721f,.1300f,.0731f,.1340f,.0752f,.1380f,.0774f,.1420f,.0790f}},
            new Kind{Name="MulledWine",Axis=-.0023f,Level=.1318f,Seam=.1320f,Lip=.1400f,Garnish=.1340f,Damping=.10f,Air=1,
                Wall=new[]{.0560f,0f,.0580f,.0150f,.0600f,.0205f,.0620f,.0250f,.0660f,.0300f,.0700f,.0328f,.0740f,.0352f,.0800f,.0381f,.0840f,.0394f,.0880f,.0404f,.0920f,.0420f,.0960f,.0426f,.1000f,.0434f,.1040f,.0440f,.1080f,.0444f,.1120f,.0451f,.1160f,.0458f,.1200f,.0462f,.1250f,.0466f,.1320f,.0475f,.1340f,.0480f,.1380f,.0487f,.1400f,.0494f}},
            new Kind{Name="Sparkling",Axis=.0002f,Level=.2187f,Seam=.2192f,Lip=.2560f,Garnish=.2210f,Damping=.08f,Air=2,Glass=true,ClearFrom=.112f,ClearTo=.262f,
                Wall=new[]{.1190f,0f,.1210f,.0060f,.1240f,.0110f,.1280f,.0145f,.1320f,.0168f,.1380f,.0199f,.1440f,.0225f,.1500f,.0240f,.1560f,.0258f,.1600f,.0268f,.1640f,.0276f,.1700f,.0287f,.1760f,.0294f,.1800f,.0300f,.1860f,.0302f,.1900f,.0303f,.1980f,.0302f,.2040f,.0299f,.2100f,.0297f,.2192f,.0296f,.2300f,.0285f,.2400f,.0276f,.2560f,.0262f}},
            new Kind{Name="Berry",Axis=-.0003f,Level=.1520f,Seam=.1575f,Lip=.1660f,Garnish=.1590f,Damping=.10f,Air=0,Glass=true,ClearFrom=.100f,ClearTo=.1605f,
                Wall=new[]{.1060f,0f,.1080f,.0120f,.1100f,.0180f,.1120f,.0218f,.1140f,.0252f,.1160f,.0275f,.1200f,.0325f,.1240f,.0369f,.1280f,.0413f,.1320f,.0451f,.1360f,.0480f,.1400f,.0503f,.1440f,.0520f,.1480f,.0532f,.1520f,.0540f,.1575f,.0553f,.1620f,.0565f,.1660f,.0575f}},
        };
        /// The garnish, floating as one: its own mesh about where it sat on the painted drink (the anchor, at the garnish
        /// height), how far it reaches across and up, a few of its outermost points (kept clear of the wall), and whether
        /// it stands as the cup does (cinnamon sticks) rather than lying on the slope of the drink.
        internal sealed class Floater{internal Vector3[] Vertices,Normals,Hull;internal Vector2[] Uv;internal int[] Triangles;internal Vector2 Anchor;internal float Reach,Height;internal bool Upright;}

        internal readonly Kind K;
        // The cut vessel: the model's own vertices, the fills and the inner wall after them; opaque and clear triangles.
        internal Vector3[] Vertices,Normals;internal Vector2[] Uv;internal int[] Opaque,Clear;
        internal Floater Raft;
        /// The garnish taken apart: every marshmallow, berry and sprig by itself, whole all round.
        internal Floater[] Loose=Array.Empty<Floater>();
        /// Garnish triangles left with the vessel because they reach over its rim.
        internal int Rim;
        /// The painted drink seen from above, Paint×Paint texels over ±PaintRadius about the axis.
        internal const int Paint=128;internal Color32[] Painted;internal float PaintRadius;
        /// The drink's colour through the glass, and the colour of what is left at the bottom of an emptied cup.
        internal Color Body,Dregs;
        internal float Bottom,Full,RadiusMost;
        // The inner wall as a table over height, and the volume under each height.
        const int Steps=256;readonly float[] radius=new float[Steps+1],volume=new float[Steps+1];float step;
        internal LiquidShape(int kind){K=Kinds[kind];Table();}
        float Brim(Vector3 n,float horizontal)=>n.y*K.Lip-horizontal*R(K.Lip)-.0005f;
        /// The surface's normal in the vessel's frame, no steeper than the plane can still be cut and drawn (78 degrees).
        internal static Vector3 Drawable(Vector3 localUp)
        {
            const float Sin=.9781f,Cos=.2079f;
            if(localUp.y>=Cos)return localUp;
            var across=new Vector3(localUp.x,0,localUp.z);
            return across.sqrMagnitude<1e-10f?Vector3.up:across.normalized*Sin+Vector3.up*Cos;
        }

        // ---- the inner wall and the volume it holds
        void Table()
        {
            var w=K.Wall;Bottom=w[0];step=(K.Lip-Bottom)/Steps;
            for(int i=0;i<=Steps;i++)
            {
                float y=Bottom+i*step,r=0;
                // The wall as a function of height (a flat bottom is a step at its height: the wider radius counts).
                for(int k=0;k+3<w.Length;k+=2)
                {
                    float ya=w[k],yb=w[k+2];
                    if(y<ya-1e-6f||y>yb+1e-6f)continue;
                    r=Mathf.Max(r,yb-ya<1e-6f?Mathf.Max(w[k+1],w[k+3]):Mathf.Lerp(w[k+1],w[k+3],(y-ya)/(yb-ya)));
                }
                radius[i]=r;RadiusMost=Mathf.Max(RadiusMost,r);
                if(i>0){float a=radius[i-1],b=r;volume[i]=volume[i-1]+Mathf.PI*(a*a+a*b+b*b)/3f*step;}
            }
            Full=Below(K.Level);
        }
        /// The inner wall's radius at a height (none under the bottom, the lip's above the lip).
        internal float R(float y){float f=(y-Bottom)/step;if(f<=0)return f<-1e-3f?0:radius[0];if(f>=Steps)return radius[Steps];int i=(int)f;return radius[i]+(radius[i+1]-radius[i])*(f-i);}
        /// What the vessel holds up to a height, standing upright.
        internal float Below(float y){float f=(y-Bottom)/step;if(f<=0)return 0;if(f>=Steps)return volume[Steps];int i=(int)f;return volume[i]+(volume[i+1]-volume[i])*(f-i);}
        /// The height an upright vessel holds a volume to.
        internal float LevelOf(float v)
        {
            if(v<=0)return Bottom;int lo=0,hi=Steps;if(v>=volume[Steps])return K.Lip;
            while(hi-lo>1){int m=(lo+hi)/2;if(volume[m]<v)lo=m;else hi=m;}
            float span=volume[hi]-volume[lo];return Bottom+(lo+(span>0?(v-volume[lo])/span:0))*step;
        }
        // A slice of the vessel at some height is a disc of the wall's radius; the drink is the part of it on the low
        // side of the plane's line, c from the middle: the disc less a segment.
        static float Slice(float r,float c){if(c>=r)return Mathf.PI*r*r;if(c<=-r)return 0;return r*r*(Mathf.PI-Mathf.Acos(c/r))+c*Mathf.Sqrt(r*r-c*c);}
        /// The drink under the plane n·p = d (n in the vessel's frame, about its axis, pointing up out of the drink).
        internal float Volume(Vector3 n,float d)
        {
            float s=Mathf.Sqrt(n.x*n.x+n.z*n.z);
            if(s<1e-5f)return Below(d/n.y);
            // Under the plane's lowest point anywhere in the vessel it is all drink, over its highest none.
            float lo=Mathf.Max(Bottom,(d-s*RadiusMost)/n.y),hi=Mathf.Min(K.Lip,(d+s*RadiusMost)/n.y);
            float v=Below(lo);if(hi<=lo)return v;
            const int Slices=14;float h=(hi-lo)/Slices;
            for(int k=0;k<Slices;k++){float y=lo+(k+.5f)*h;v+=Slice(R(y),(d-n.y*y)/s)*h;}
            return v;
        }
        /// Where the plane of a given slope stands for a volume of drink: n·p = d. Brimful when the vessel tipped that way
        /// cannot keep that much below its lip (the server alone says when it runs out; here it only rides the brim).
        internal float Plane(Vector3 n,float v,float guess,out bool brimful)
        {
            float s=Mathf.Sqrt(n.x*n.x+n.z*n.z);
            float top=Brim(n,s),low=n.y*Bottom-s*RadiusMost;
            brimful=false;
            if(Volume(n,top)<=v){brimful=true;return top;}
            float d=Mathf.Clamp(guess,low,top),a=low,b=top;
            for(int i=0;i<10;i++)
            {
                float err=Volume(n,d)-v;if(Mathf.Abs(err)<=v*.002f+1e-9f)break;
                if(err<0)a=d;else b=d;
                // Newton by the surface's area (the slice at the plane's middle, leaned), held inside the bracket.
                float r=R(Mathf.Clamp(d/n.y,Bottom,K.Lip)),area=Mathf.Max(Mathf.PI*r*r/Mathf.Max(n.y,.2f),1e-6f);
                float next=d-err/area;d=next>a&&next<b?next:(a+b)*.5f;
            }
            return d;
        }

        // ---- for the GPU (LiquidShaders): the inside as one closed volume, and its wall as a table the shader reads
        /// The vessel's inside from its bottom to its lip, moved out by `tuck` (into an opaque wall) or in (behind the glass):
        /// a wall of revolution and a floor, open at the top, normals outward. The liquid shader cuts it at the surface.
        internal void Volume(float tuck,out Vector3[] v,out Vector3[] nr,out int[] t)
        {
            const int S=40,H=28;v=new Vector3[S*(H+1)+1+S];nr=new Vector3[v.Length];var tri=new List<int>();
            // The cap is shaded on the far wall and floor. A coplanar ceramic floor
            // wins alternating depth tests and cuts bright wedges out of a low drink.
            float floor=R(Bottom)>.002f?Bottom+.0006f:Bottom;
            for(int j=0;j<=H;j++)
            {
                float y=floor+(K.Lip-floor)*j/H,r=Mathf.Max(R(y)+tuck,.001f);
                // The wall's slope over height turns its normal up or down (a flute narrows to its lip).
                float y0=Mathf.Max(Bottom,y-.002f),y1=Mathf.Min(K.Lip,y+.002f),dr=(R(y1)-R(y0))/Mathf.Max(y1-y0,1e-5f);
                for(int s=0;s<S;s++){float a=s*Mathf.PI*2/S,c=Mathf.Cos(a),z=Mathf.Sin(a);v[j*S+s]=new Vector3(K.Axis+c*r,y,z*r);nr[j*S+s]=new Vector3(c,-dr,z).normalized;}
            }
            for(int j=0;j<H;j++)for(int s=0;s<S;s++){int a=j*S+s,b=a+S,c=j*S+(s+1)%S,d=c+S;tri.Add(a);tri.Add(b);tri.Add(c);tri.Add(b);tri.Add(d);tri.Add(c);}
            // The floor, its own vertices (its normal is down).
            int o=S*(H+1);v[o]=new Vector3(K.Axis,floor,0);nr[o]=Vector3.down;
            for(int s=0;s<S;s++){v[o+1+s]=v[s];nr[o+1+s]=Vector3.down;}
            for(int s=0;s<S;s++){tri.Add(o);tri.Add(o+1+s);tri.Add(o+1+(s+1)%S);}
            t=tri.ToArray();
        }
        /// The inner wall's radius at 17 even heights from the bottom to the lip (the shader's table).
        internal float[] Profile(float tuck){var p=new float[17];for(int i=0;i<17;i++)p[i]=Mathf.Max(R(Bottom+(K.Lip-Bottom)*i/16f)+tuck,.001f);return p;}

        // ---- the surface for a plane: a fan from a middle point out to the wall in Sectors directions, Rings rings
        internal const int Sectors=32,Rings=3,Bands=5;
        internal static readonly float[] RingAt={.4f,.75f,1f};
        internal const int SurfaceVertices=1+Sectors*Rings,BandVertices=Sectors*(Bands+1);
        bool Inside(Vector3 n,float d,float x,float z)
        {
            float y=(d-n.x*x-n.z*z)/n.y;if(y<Bottom)return false;
            float r=R(Mathf.Min(y,K.Lip));return x*x+z*z<=r*r;
        }
        /// Fills the surface's vertices and texture coordinates (in the vessel's own frame) and, for a glass, the drink's
        /// side seen through it. The boundary is moved out by `tuck` (into an opaque wall) or in (behind the glass).
        /// Returns false when there is no drink to draw.
        // The middle of the surface: on the axis when the plane crosses it inside the vessel, otherwise toward the deep side.
        bool Middle(Vector3 n,float d,out float cx,out float cz)
        {
            cx=cz=0;if(Inside(n,d,0,0))return true;
            float s=Mathf.Sqrt(n.x*n.x+n.z*n.z);if(s<1e-5f)return false;
            float ux=-n.x/s,uz=-n.z/s,first=-1,last=-1;
            for(int k=1;k<=24;k++){float t=RadiusMost*k/24f;if(Inside(n,d,ux*t,uz*t)){if(first<0)first=t;last=t;}}
            if(first<0)return false;
            cx=ux*(first+last)*.5f;cz=uz*(first+last)*.5f;return true;
        }
        /// `reach` (kept by the caller, ReachLength long) is where the edge was last time in each sector, and the middle it was
        /// measured from.
        internal bool Surface(Vector3 n,float d,float tuck,Vector3[] v,Vector2[] uv,Vector3[] side,Vector3[] sideNormals,float[] reach=null)
        {
            if(!Middle(n,d,out float cx,out float cz))return false;
            if(reach!=null&&(cx!=reach[Sectors]||cz!=reach[Sectors+1])){Array.Clear(reach,0,Sectors);reach[Sectors]=cx;reach[Sectors+1]=cz;}
            float level=Mathf.Clamp(d/n.y,Bottom,K.Lip),rUv=Mathf.Max(R(level),.004f),far=Mathf.Sqrt(cx*cx+cz*cz)+RadiusMost*1.05f;
            v[0]=Point(n,d,cx,cz);uv[0]=new Vector2(.5f+.5f*cx/rUv,.5f+.5f*cz/rUv);
            for(int j=0;j<Sectors;j++)
            {
                float dx=sectorX[j],dz=sectorZ[j],lo=0,hi=far,last=reach!=null?reach[j]:0;
                // A drink moving in its vessel mostly keeps its edge on the same bit of wall: if it is still within a sixth
                // of a millimetre of where it was, it stays there (two looks at the wall where a search takes thirteen).
                if(last>.001f&&Inside(n,d,cx+dx*(last-.00016f),cz+dz*(last-.00016f))&&!Inside(n,d,cx+dx*(last+.00016f),cz+dz*(last+.00016f)))lo=last;
                else{for(int it=0;it<13;it++){float m=(lo+hi)*.5f;if(Inside(n,d,cx+dx*m,cz+dz*m))lo=m;else hi=m;}if(reach!=null)reach[j]=lo;}
                for(int k=0;k<Rings;k++)
                {
                    float x=cx+dx*lo*RingAt[k],z=cz+dz*lo*RingAt[k];
                    var p=Point(n,d,x,z);
                    if(k==Rings-1)
                    {
                        float r=Mathf.Sqrt(x*x+z*z);
                        if(r>1e-5f){float f=Mathf.Max(0,r+tuck)/r;p.x=x*f+K.Axis;p.z=z*f;}
                        if(side!=null)Column(j,p,tuck,side,sideNormals);
                    }
                    v[1+k*Sectors+j]=p;uv[1+k*Sectors+j]=new Vector2(.5f+.5f*x/rUv,.5f+.5f*z/rUv);
                }
            }
            return true;
        }
        internal const int ReachLength=Sectors+2;
        // How far down from the edge to the bottom each band of a glass's drink side is (a little closer together at the top).
        static readonly float[] bandAt=new float[Bands+1];
        static readonly float[] sectorX=new float[Sectors],sectorZ=new float[Sectors];
        static LiquidShape()
        {
            for(int j=0;j<Sectors;j++){float a=j*(Mathf.PI*2/Sectors);sectorX[j]=Mathf.Cos(a);sectorZ[j]=Mathf.Sin(a);}
            for(int b=0;b<=Bands;b++){float t=(float)b/Bands;bandAt[b]=t*t*(3-2*t)*.15f+t*.85f;}
        }
        Vector3 Point(Vector3 n,float d,float x,float z)=>new Vector3(x+K.Axis,Mathf.Clamp((d-n.x*x-n.z*z)/n.y,Bottom,K.Lip),z);
        // A ripple can lower the garnish this far after fitting (DrinkLiquid).
        internal const float GarnishDip=.00035f;
        // Test the actual tilted garnish against the bowl at each point's own height.
        // Leave a millimetre for the facets between samples and the cup's uneven walls.
        bool Fits(ReadOnlySpan<Vector3> hull,Vector3 at)
        {
            foreach(var q in hull)
            {
                var p=at+q;
                if(p.y<Bottom+.001f)return false;
                float room=R(p.y-GarnishDip)-.001f;
                if(room<0||p.x*p.x+p.z*p.z>room*room)return false;
            }
            return true;
        }
        // Move from a known fit as far toward the preferred pose as the walls allow.
        Vector3 Slide(ReadOnlySpan<Vector3> hull,Vector3 from,Vector3 to)
        {
            if(Fits(hull,to))return to;
            for(int i=0;i<8;i++)
            {
                var mid=(from+to)*.5f;
                if(Fits(hull,mid))from=mid;else to=mid;
            }
            return from;
        }
        /// Float at the original painted position when possible. In shallow liquid, slide toward
        /// the deep side or rest against the bowl instead of shrinking as the last sip drains.
        internal Vector3 RaftAt(Vector3 n,float d,bool any,Quaternion rotation,out float scale)=>FloatAt(Raft,Raft.Anchor*(R(Mathf.Max(Bottom,(any?d/n.y:Bottom)-.0005f))/R(K.Level)),n,d,any,rotation,out scale);
        /// The same for any one thing in the drink, wanted at a place across the surface (about the axis).
        internal Vector3 FloatAt(Floater f,Vector2 at,Vector3 n,float d,bool any,Quaternion rotation,out float scale)
        {
            scale=1;
            if(!any){n=Vector3.up;d=Bottom;}
            Span<Vector3> hull=stackalloc Vector3[f.Hull.Length];
            for(int i=0;i<hull.Length;i++)hull[i]=rotation*f.Hull[i];
            float level=d/n.y-.0005f;
            var target=new Vector3(at.x,level-(n.x*at.x+n.z*at.y)/n.y,at.y);
            var axis=new Vector3(K.Axis,0,0);
            if(any&&Fits(hull,target))return axis+target;

            // Centre the rotated footprint, which can be quite asymmetric (the cranberry sticks).
            var min=hull[0];var max=min;
            foreach(var q in hull){min=Vector3.Min(min,q);max=Vector3.Max(max,q);}
            var centre=-(min+max)*.5f;
            float surface=level-(n.x*centre.x+n.z*centre.z)/n.y;
            centre.y=surface;
            const float cushion=.003f;
            if(!Fits(hull,centre-Vector3.up*cushion))
            {
                // Find where the whole garnish would come to rest. Scale only if the rotated
                // piece is wider than the bowl even at the full mark.
                float lo=Mathf.Max(Bottom,surface-cushion),hi=Mathf.Max(surface,K.Level);
                centre.y=hi;
                while(!Fits(hull,centre)&&scale>.3f)
                {
                    scale*=.95f;centre.x*=.95f;centre.z*=.95f;
                    for(int i=0;i<hull.Length;i++)hull[i]*=.95f;
                }
                for(int i=0;i<11;i++)
                {
                    centre.y=(lo+hi)*.5f;
                    if(Fits(hull,centre))hi=centre.y;else lo=centre.y;
                }
                centre.y=hi;
                if(!any)return axis+centre;

                // A little clearance here lets the garnish slide continuously when one corner
                // touches down. Move sideways to meet the surface, easing back as it drains.
                var across=new Vector3(n.x,0,n.z);
                float slope=across.sqrMagnitude,depth=Mathf.Max(0,surface-Bottom);
                centre.y=Mathf.Max(surface,hi+cushion*Mathf.Clamp01(Mathf.Min(depth/.01f,slope/.1f)));
                float travel=(centre.y-surface)*n.y/Mathf.Max(slope,.01f);
                centre=Slide(hull,centre,centre-across*Mathf.Min(travel,depth*2));
            }
            return axis+Slide(hull,centre,target);
        }
        // The drink's side against the glass under one boundary point, down to the bottom.
        void Column(int j,Vector3 top,float tuck,Vector3[] side,Vector3[] normals)
        {
            float x=top.x-K.Axis,z=top.z,r=Mathf.Sqrt(x*x+z*z),dx=r>1e-5f?x/r:1,dz=r>1e-5f?z/r:0;
            for(int b=0;b<=Bands;b++)
            {
                float y=top.y+(Bottom-top.y)*bandAt[b],w=Mathf.Max(0,R(y)+tuck);
                // At the top the side is where the surface met the wall (exactly, so the two close).
                if(b==0){side[j*(Bands+1)]=top;normals[j*(Bands+1)]=new Vector3(dx,0,dz);continue;}
                side[j*(Bands+1)+b]=new Vector3(dx*w+K.Axis,y,dz*w);normals[j*(Bands+1)+b]=new Vector3(dx,0,dz);
            }
        }
        /// The surface's triangles (front side up): the fan, then the rings.
        internal static int[] SurfaceTriangles()
        {
            var t=new List<int>();
            for(int j=0;j<Sectors;j++){int a=1+j,b=1+(j+1)%Sectors;t.Add(0);t.Add(b);t.Add(a);}
            for(int k=0;k+1<Rings;k++)for(int j=0;j<Sectors;j++)
            {
                int a=1+k*Sectors+j,b=1+k*Sectors+(j+1)%Sectors,c=a+Sectors,e=b+Sectors;
                t.Add(a);t.Add(b);t.Add(e);t.Add(a);t.Add(e);t.Add(c);
            }
            return t.ToArray();
        }
        /// The drink's side under the glass (front side out), indices after the surface's vertices.
        internal static int[] BandTriangles(int first)
        {
            var t=new List<int>();
            for(int j=0;j<Sectors;j++)for(int b=0;b<Bands;b++)
            {
                int a=first+j*(Bands+1)+b,c=first+((j+1)%Sectors)*(Bands+1)+b;
                t.Add(a);t.Add(c);t.Add(a+1);t.Add(c);t.Add(c+1);t.Add(a+1);
            }
            return t.ToArray();
        }

        // ---- once per kind: cut the painted drink and its garnish out of the model
        static long Key(Vector3 p)=>((long)Mathf.RoundToInt(p.x*20000)+400000)*1000000000000L+((long)Mathf.RoundToInt(p.y*20000)+400000)*1000000L+(Mathf.RoundToInt(p.z*20000)+400000);
        /// The model's mesh (StaticGltf's order: unindexed corners, Unity winding) and a way to read its atlas.
        internal void Cut(Vector3[] vertices,Vector3[] normals,Vector2[] uv,int[] triangles,Func<Vector2,Color> atlas)
        {
            int count=triangles.Length/3;var weld=new int[vertices.Length];var ids=new Dictionary<long,int>();
            for(int i=0;i<vertices.Length;i++){long key=Key(vertices[i]);if(!ids.TryGetValue(key,out int id)){id=ids.Count;ids[key]=id;}weld[i]=id;}
            // 0 kept, 1 drink (the painted lid), 2 garnish, 3 the model's own wall above the drink (kept)
            var role=new byte[count];
            for(int t=0;t<count;t++)
            {
                Vector3 a=vertices[triangles[t*3]],b=vertices[triangles[t*3+1]],c=vertices[triangles[t*3+2]];
                var m=(a+b+c)/3f;float x=m.x-K.Axis,z=m.z,r=Mathf.Sqrt(x*x+z*z);
                var nn=(normals[triangles[t*3]]+normals[triangles[t*3+1]]+normals[triangles[t*3+2]]).normalized;
                float wall=R(Mathf.Min(m.y,K.Lip)),outward=r>1e-5f?(nn.x*x+nn.z*z)/r:0;
                if(wall<=0||m.y<Bottom){role[t]=0;continue;}
                // The wall the model has between the drink and the lip stays; so does the lip's top.
                if(m.y>=K.Seam-.0005f&&outward<-.4f&&Mathf.Abs(nn.y)<.7f&&Mathf.Abs(r-wall)<.0025f){role[t]=3;continue;}
                // Under the lip what is inside the wall is the drink; on the lip only what is well in from its edge (the lip
                // stays); over it, whatever is over the opening (it stays too if it reaches over the rim, below).
                float inside=m.y<K.Lip-.0005f?wall-.0008f:m.y<K.Lip+.004f?wall-.0025f:wall;
                // The painted drink's edge, where it climbs the wall: lid too (left, it shows as specks of paint on the wall).
                if(nn.y>.6f&&m.y<K.Seam+.002f&&r<wall+.0015f)inside=wall+.0015f;
                role[t]=r<inside?(m.y>K.Garnish?(byte)2:(byte)1):(byte)0;
            }
            // Garnish grown out of the lid falls apart into pieces once the lid is gone. A piece that reaches over the lip
            // (an orange slice on the rim) stays with the vessel.
            var parent=new int[ids.Count];for(int i=0;i<parent.Length;i++)parent[i]=i;
            int Find(int i){while(parent[i]!=i){parent[i]=parent[parent[i]];i=parent[i];}return i;}
            for(int t=0;t<count;t++)if(role[t]==2){int a=Find(weld[triangles[t*3]]);parent[Find(weld[triangles[t*3+1]])]=a;parent[Find(weld[triangles[t*3+2]])]=a;}
            var pieces=new Dictionary<int,List<int>>();
            for(int t=0;t<count;t++)if(role[t]==2){int p=Find(weld[triangles[t*3]]);if(!pieces.TryGetValue(p,out var list))pieces[p]=list=new List<int>();list.Add(t);}
            // What floats, floats together: one raft (so pieces that touched stay touching). A piece leant on the lip
            // (cinnamon sticks against the rim) stays with the vessel.
            var leant=new HashSet<int>();
            for(int t=0;t<count;t++)if(role[t]==0&&Centre(vertices,triangles,t).y>K.Garnish)for(int k=0;k<3;k++)leant.Add(weld[triangles[t*3+k]]);
            var raft=new List<int>();float top=0;
            foreach(var piece in pieces.Values)
            {
                bool over=false;float high=0;
                foreach(int t in piece)for(int k=0;k<3;k++){var p=vertices[triangles[t*3+k]];float x=p.x-K.Axis;if(Mathf.Sqrt(x*x+p.z*p.z)>R(Mathf.Min(p.y,K.Lip))+.0015f||leant.Contains(weld[triangles[t*3+k]]))over=true;high=Mathf.Max(high,p.y);}
                if(over){foreach(int t in piece)role[t]=0;Rim+=piece.Count;continue;}
                // Tiny islands of lid (notably beside the lemon) must drain with the tea.
                if(piece.Count<8){foreach(int t in piece)role[t]=1;continue;}
                raft.AddRange(piece);top=Mathf.Max(top,high);
            }
            if(raft.Count>0){Raft=Float(raft,vertices,normals,uv,triangles,top);Loose=TakeApart(raft,vertices,normals,uv,triangles,weld,atlas);}
            PaintLid(vertices,normals,uv,triangles,role,atlas);
            // The kept shell, its small holes closed (where garnish was cut from it), the inner wall, and for a glass the clear part apart.
            var outV=new List<Vector3>(vertices);var outN=new List<Vector3>(normals);var outUv=new List<Vector2>(uv);var opaque=new List<int>();var clear=new List<int>();
            Vector2 innerUv=InnerTexel(vertices,uv,triangles,role,atlas);
            for(int t=0;t<count;t++)
            {
                if(role[t]==1||role[t]==2)continue;
                // Slivers of the painted drink left on the wall up to the lip would show as specks once the drink is
                // lower: painted over in the colour of the inside.
                // So would the drink's edge painted on the foot of the wall above it.
                if(!K.Glass)
                {
                    var m=Centre(vertices,triangles,t);float x=m.x-K.Axis,r=Mathf.Sqrt(x*x+m.z*m.z);
                    var nn=normals[triangles[t*3]]+normals[triangles[t*3+1]]+normals[triangles[t*3+2]];
                    bool sliver=role[t]==0&&nn.y>.5f*nn.magnitude&&m.y>K.Level-.003f&&m.y<K.Lip-.001f,foot=role[t]==3&&m.y<K.Seam+.0025f;
                    if((sliver||foot)&&r<R(Mathf.Min(m.y,K.Lip))+.0015f)for(int k=0;k<3;k++)outUv[triangles[t*3+k]]=innerUv;
                }
                (Clearly(vertices,normals,triangles,t,role[t])?clear:opaque).AddRange(new[]{triangles[t*3],triangles[t*3+1],triangles[t*3+2]});
            }
            Close(vertices,triangles,role,weld,outV,outN,outUv,opaque,clear);
            InnerWall(outV,outN,outUv,K.Glass?clear:opaque,innerUv);
            Vertices=outV.ToArray();Normals=outN.ToArray();Uv=outUv.ToArray();Opaque=opaque.ToArray();Clear=clear.ToArray();
            if(K.Glass)Body=Average(vertices,uv,triangles,atlas,t=>{var m=Centre(vertices,triangles,t);float x=m.x-K.Axis;return m.y>K.ClearFrom+.01f&&m.y<K.Level-.004f&&Mathf.Sqrt(x*x+m.z*m.z)>R(m.y)+.0005f;});
        }
        static Vector3 Centre(Vector3[] v,int[] tri,int t)=>(v[tri[t*3]]+v[tri[t*3+1]]+v[tri[t*3+2]])/3f;
        // The bowl of a glass, outside and in, below its frosted or gilt rim (garnish left standing in it stays as it is).
        bool Clearly(Vector3[] v,Vector3[] n,int[] tri,int t,byte role)
        {
            if(!K.Glass)return false;var m=Centre(v,tri,t);float x=m.x-K.Axis,r=Mathf.Sqrt(x*x+m.z*m.z);
            if(m.y<K.ClearFrom||m.y>K.Lip+.002f)return false;
            if(role==3)return true;
            var nn=n[tri[t*3]]+n[tri[t*3+1]]+n[tri[t*3+2]];
            if(r>1e-5f&&(nn.x*x+nn.z*m.z)/r>.3f*nn.magnitude)return m.y<=K.ClearTo;
            return r<R(Mathf.Min(m.y,K.Lip))+.0015f&&m.y<K.Garnish&&m.y<K.Lip-.0005f;
        }
        Floater Float(List<int> piece,Vector3[] vertices,Vector3[] normals,Vector2[] uv,int[] triangles,float top)
        {
            Vector2 centre=Vector2.zero;int n=0;
            foreach(int t in piece)for(int k=0;k<3;k++){var p=vertices[triangles[t*3+k]];centre+=new Vector2(p.x-K.Axis,p.z);n++;}
            centre/=n;var f=new Floater{Anchor=centre,Vertices=new Vector3[piece.Count*3],Normals=new Vector3[piece.Count*3],Uv=new Vector2[piece.Count*3],Triangles=new int[piece.Count*3]};
            for(int i=0;i<piece.Count;i++)for(int k=0;k<3;k++)
            {
                int src=triangles[piece[i]*3+k],dst=i*3+k;var p=vertices[src];
                f.Vertices[dst]=new Vector3(p.x-K.Axis-centre.x,p.y-K.Garnish,p.z-centre.y);f.Normals[dst]=normals[src];f.Uv[dst]=uv[src];f.Triangles[dst]=dst;
                f.Reach=Mathf.Max(f.Reach,new Vector2(f.Vertices[dst].x,f.Vertices[dst].z).magnitude);
            }
            f.Height=top-K.Garnish;f.Upright=f.Height>.03f&&f.Height>f.Reach;
            f.Hull=Outermost(f);
            return f;
        }
        // The models' garnish is one skin over everything that floats. It is told apart by its paint (the rosemary is green) and by
        // place (so many heaps as one counts by eye), each piece then closed where it hung on its neighbour or on the drink.
        Floater[] TakeApart(List<int> raft,Vector3[] v,Vector3[] n,Vector2[] uv,int[] tri,int[] weld,Func<Vector2,Color> atlas)
        {
            int count=raft.Count;var label=new int[count];var mid=new Vector3[count];int heaps=K.Name=="Cocoa"?3:K.Name=="Berry"?2:1,first=0;
            var rest=new List<int>();
            for(int i=0;i<count;i++)
            {
                int t=raft[i];mid[i]=Centre(v,tri,t);
                if(K.Name=="Berry"){var c=atlas((uv[tri[t*3]]+uv[tri[t*3+1]]+uv[tri[t*3+2]])/3f);if(c.g>c.r*.95f){first=1;continue;}}
                rest.Add(i);
            }
            if(heaps+first<2||rest.Count<heaps*8)return new[]{Closed(raft,v,n,uv,tri,weld)};
            // The heaps' middles: begun far from one another, then each moved to the middle of what is nearest to it.
            var at=new Vector3[heaps];at[0]=mid[rest[0]];
            for(int h=1;h<heaps;h++){float far=-1;foreach(int i in rest){float d=float.MaxValue;for(int g=0;g<h;g++)d=Mathf.Min(d,(mid[i]-at[g]).sqrMagnitude);if(d>far){far=d;at[h]=mid[i];}}}
            for(int pass=0;pass<40;pass++)
            {
                var sum=new Vector3[heaps];var many=new int[heaps];
                foreach(int i in rest){int best=0;for(int h=1;h<heaps;h++)if((mid[i]-at[h]).sqrMagnitude<(mid[i]-at[best]).sqrMagnitude)best=h;label[i]=best+first;sum[best]+=mid[i];many[best]++;}
                for(int h=0;h<heaps;h++)if(many[h]>0)at[h]=sum[h]/many[h];
            }
            // A ragged edge between two of them is smoothed: a triangle goes with most of its neighbours.
            var on=new Dictionary<int,List<int>>();for(int i=0;i<count;i++)for(int k=0;k<3;k++){int w=weld[tri[raft[i]*3+k]];if(!on.TryGetValue(w,out var l))on[w]=l=new List<int>();l.Add(i);}
            for(int pass=0;pass<3;pass++)
            {
                var next=(int[])label.Clone();var votes=new int[heaps+first];
                for(int i=0;i<count;i++){Array.Clear(votes,0,votes.Length);for(int k=0;k<3;k++)foreach(int j in on[weld[tri[raft[i]*3+k]]])votes[label[j]]++;int best=label[i];for(int h=0;h<votes.Length;h++)if(votes[h]>votes[best])best=h;next[i]=best;}
                label=next;
            }
            var made=new List<Floater>();
            for(int h=0;h<heaps+first;h++){var own=new List<int>();for(int i=0;i<count;i++)if(label[i]==h)own.Add(raft[i]);if(own.Count>=8)made.Add(Closed(own,v,n,uv,tri,weld));}
            return made.ToArray();
        }
        // One piece with its holes closed by a shallow bulge (its underside, and where it touched another).
        Floater Closed(List<int> piece,Vector3[] v,Vector3[] n,Vector2[] uv,int[] tri,int[] weld)
        {
            float top=0;foreach(int t in piece)for(int k=0;k<3;k++)top=Mathf.Max(top,v[tri[t*3+k]].y);
            var f=Float(piece,v,n,uv,tri,top);
            var once=new Dictionary<(int,int),(int a,int b)>();
            for(int i=0;i<piece.Count;i++)for(int k=0;k<3;k++)
            {
                int a=weld[tri[piece[i]*3+k]],b=weld[tri[piece[i]*3+(k+1)%3]];
                if(!once.Remove((b,a)))once[(a,b)]=(i*3+k,i*3+(k+1)%3);
            }
            var next=new Dictionary<int,(int to,int a,int b)>();foreach(var e in once)next[e.Key.Item1]=(e.Key.Item2,e.Value.a,e.Value.b);
            var vs=new List<Vector3>(f.Vertices);var ns=new List<Vector3>(f.Normals);var us=new List<Vector2>(f.Uv);var ts=new List<int>(f.Triangles);var body=Vector3.zero;foreach(var p in f.Vertices)body+=p;body/=f.Vertices.Length;
            while(next.Count>0)
            {
                int start=-1;foreach(int k in next.Keys){start=k;break;}
                var loop=new List<(int a,int b)>();int at=start;while(next.TryGetValue(at,out var s)){next.Remove(at);loop.Add((s.a,s.b));at=s.to;if(at==start)break;}
                if(loop.Count<2)continue;
                var middle=Vector3.zero;foreach(var e in loop)middle+=f.Vertices[e.a];middle/=loop.Count;float wide=0;foreach(var e in loop)wide+=(f.Vertices[e.a]-middle).magnitude;wide/=loop.Count;
                var away=middle-body;away=away.sqrMagnitude>1e-10f?away.normalized:Vector3.down;var tip=middle+away*wide*.45f;int c=vs.Count;vs.Add(tip);ns.Add(away);us.Add(f.Uv[loop[0].a]);
                foreach(var e in loop)
                {
                    int i=vs.Count;vs.Add(f.Vertices[e.b]);vs.Add(f.Vertices[e.a]);
                    ns.Add((f.Normals[e.b]+away).normalized);ns.Add((f.Normals[e.a]+away).normalized);us.Add(f.Uv[e.b]);us.Add(f.Uv[e.a]);ts.Add(i);ts.Add(i+1);ts.Add(c);
                }
            }
            f.Vertices=vs.ToArray();f.Normals=ns.ToArray();f.Uv=us.ToArray();f.Triangles=ts.ToArray();f.Hull=Outermost(f);return f;
        }
        static Vector3[] Outermost(Floater f)
        {
            // Sample the outermost points from around the sides and diagonally underneath.
            // The low corners can hit the curved foot long before the widest points touch a wall.
            var hull=new List<Vector3>();
            var lowest=f.Vertices[0];
            foreach(var q in f.Vertices)if(q.y<lowest.y)lowest=q;
            hull.Add(lowest);
            foreach(float slope in new[]{-4f,-1f,0f,1f})for(int d=0;d<16;d++)
            {
                float a=d*Mathf.PI/8;
                var way=new Vector3(Mathf.Cos(a),slope,Mathf.Sin(a));
                float best=float.MinValue;Vector3 pick=Vector3.zero;
                foreach(var q in f.Vertices){float s=Vector3.Dot(q,way);if(s>best){best=s;pick=q;}}
                if(!hull.Contains(pick))hull.Add(pick);
            }
            return hull.ToArray();
        }
        // Rasterise the lid's paint from above, leaving the garnish on its own moving mesh.
        void PaintLid(Vector3[] vertices,Vector3[] normals,Vector2[] uv,int[] triangles,byte[] role,Func<Vector2,Color> atlas)
        {
            PaintRadius=R(K.Level)*1.02f;var colour=new Color[Paint*Paint];var height=new float[Paint*Paint];var got=new bool[Paint*Paint];
            float scale=Paint/(2*PaintRadius);
            for(int t=0;t<role.Length;t++)
            {
                if(role[t]!=1)continue;
                var nn=(normals[triangles[t*3]]+normals[triangles[t*3+1]]+normals[triangles[t*3+2]]).normalized;if(nn.y<.3f)continue;
                var p=new Vector2[3];var q=new Vector2[3];var h=new float[3];
                for(int k=0;k<3;k++){var v=vertices[triangles[t*3+k]];p[k]=new Vector2((v.x-K.Axis+PaintRadius)*scale,(v.z+PaintRadius)*scale);q[k]=uv[triangles[t*3+k]];h[k]=v.y;}
                float area=(p[1].x-p[0].x)*(p[2].y-p[0].y)-(p[2].x-p[0].x)*(p[1].y-p[0].y);if(Mathf.Abs(area)<1e-9f)continue;
                int x0=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(p[0].x,Mathf.Min(p[1].x,p[2].x)))),x1=Mathf.Min(Paint-1,Mathf.CeilToInt(Mathf.Max(p[0].x,Mathf.Max(p[1].x,p[2].x))));
                int y0=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(p[0].y,Mathf.Min(p[1].y,p[2].y)))),y1=Mathf.Min(Paint-1,Mathf.CeilToInt(Mathf.Max(p[0].y,Mathf.Max(p[1].y,p[2].y))));
                for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++)
                {
                    var s=new Vector2(x+.5f,y+.5f);
                    float w0=((p[1].x-s.x)*(p[2].y-s.y)-(p[2].x-s.x)*(p[1].y-s.y))/area,w1=((p[2].x-s.x)*(p[0].y-s.y)-(p[0].x-s.x)*(p[2].y-s.y))/area,w2=1-w0-w1;
                    if(w0<-1e-4f||w1<-1e-4f||w2<-1e-4f)continue;
                    float hy=w0*h[0]+w1*h[1]+w2*h[2];int i=y*Paint+x;if(got[i]&&height[i]>=hy)continue;
                    got[i]=true;height[i]=hy;colour[i]=atlas(q[0]*w0+q[1]*w1+q[2]*w2);
                }
            }
            // Sample the liquid itself, excluding the painted rim. A median ignores the
            // stray lemon, orange and marshmallow colours left around the cut-outs.
            var red=new List<float>();var green=new List<float>();var blue=new List<float>();
            for(int y=2;y<Paint;y+=4)for(int x=2;x<Paint;x+=4)
            {
                int i=y*Paint+x;float dx=x-Paint*.5f,dy=y-Paint*.5f;
                if(!got[i]||dx*dx+dy*dy>Paint*Paint*.16f)continue;
                var c=colour[i];red.Add(c.r);green.Add(c.g);blue.Add(c.b);
            }
            var baseColour=red.Count>0?new Color(Median(red),Median(green),Median(blue)):colour[colour.Length/2+Paint/2];
            // Under tilt UVs extend past the painted disk. Blend to a clean edge
            // before texture clamping can stretch a rim texel into a long stripe.
            Painted=new Color32[Paint*Paint];Color total=Color.clear;
            for(int y=0;y<Paint;y++)for(int x=0;x<Paint;x++)
            {
                int i=y*Paint+x;float dx=(2*x+1f)/Paint-1,dy=(2*y+1f)/Paint-1;
                float edge=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.65f,.92f,dx*dx+dy*dy));
                var c=got[i]?colour[i]:baseColour;
                if(!K.LatteArt)
                {
                    var delta=c-baseColour;
                    float difference=delta.r*delta.r+delta.g*delta.g+delta.b*delta.b;
                    c=Color.Lerp(c,baseColour,Mathf.InverseLerp(.012f,.065f,difference));
                }
                c=Color.Lerp(c,baseColour,edge);Painted[i]=c;total+=c;
            }
            total/=Painted.Length;Dregs=new Color(total.r*.55f,total.g*.5f,total.b*.5f,1);
        }
        // Where in the atlas the vessel's inside is painted: a texel of the model's own wall above the drink, of its
        // most common colour (the inner wall drawn under it is that colour throughout).
        Vector2 InnerTexel(Vector3[] v,Vector2[] uv,int[] tri,byte[] role,Func<Vector2,Color> atlas)
        {
            var cands=new List<int>();for(int t=0;t<role.Length;t++)if(role[t]==3)cands.Add(t);
            if(cands.Count==0)for(int t=0;t<role.Length;t++)if(role[t]==0){var m=Centre(v,tri,t);float x=m.x-K.Axis;if(m.y>K.Level-.01f&&Mathf.Sqrt(x*x+m.z*m.z)<R(Mathf.Min(m.y,K.Lip))+.004f)cands.Add(t);}
            if(cands.Count==0)return uv[tri[0]];
            var cols=new List<(Color c,Vector2 uv)>();
            foreach(int t in cands){var u=(uv[tri[t*3]]+uv[tri[t*3+1]]+uv[tri[t*3+2]])/3f;cols.Add((atlas(u),u));}
            float mr=Median(cols.ConvertAll(c=>c.c.r)),mg=Median(cols.ConvertAll(c=>c.c.g)),mb=Median(cols.ConvertAll(c=>c.c.b));
            Vector2 best=cols[0].uv;float far=float.MaxValue;
            foreach(var c in cols){float e=(c.c.r-mr)*(c.c.r-mr)+(c.c.g-mg)*(c.c.g-mg)+(c.c.b-mb)*(c.c.b-mb);if(e<far){far=e;best=c.uv;}}
            return best;
        }
        static float Median(List<float> l){l.Sort();return l[l.Count/2];}
        Color Average(Vector3[] v,Vector2[] uv,int[] tri,Func<Vector2,Color> atlas,Func<int,bool> take)
        {
            Color sum=Color.clear;int n=0;
            for(int t=0;t<tri.Length/3;t++)if(take(t)){sum+=atlas((uv[tri[t*3]]+uv[tri[t*3+1]]+uv[tri[t*3+2]])/3f);n++;}
            return n>0?sum/n:new Color(.5f,.2f,.2f);
        }
        // Holes the cut left in the kept shell, except the drink's own opening: closed with a fan each, in the colour of one
        // of their corners (a garnish piece left on the rim shows its cut face, a wall it touched is whole again).
        void Close(Vector3[] vertices,int[] triangles,byte[] role,int[] weld,List<Vector3> outV,List<Vector3> outN,List<Vector2> outUv,List<int> opaque,List<int> clear)
        {
            var edges=new Dictionary<long,int>();
            void Count(int a,int b){long k=a<b?(long)a*4000000+b:(long)b*4000000+a;edges[k]=edges.TryGetValue(k,out int c)?c+1:1;}
            int count=triangles.Length/3;
            for(int t=0;t<count;t++)if(role[t]==0||role[t]==3){int a=weld[triangles[t*3]],b=weld[triangles[t*3+1]],c=weld[triangles[t*3+2]];Count(a,b);Count(b,c);Count(c,a);}
            // Boundary edges, as the kept triangle runs them (a to b), with a corner of each end.
            var next=new Dictionary<int,List<(int to,int corner)>>();
            for(int t=0;t<count;t++)
            {
                if(role[t]!=0&&role[t]!=3)continue;
                for(int k=0;k<3;k++)
                {
                    int ca=triangles[t*3+k],cb=triangles[t*3+(k+1)%3],a=weld[ca],b=weld[cb];long key=a<b?(long)a*4000000+b:(long)b*4000000+a;
                    if(edges[key]!=1)continue;
                    if(!next.TryGetValue(a,out var list))next[a]=list=new List<(int,int)>();list.Add((b,ca));
                }
            }
            var position=new Dictionary<int,Vector3>();for(int i=0;i<vertices.Length;i++)position[weld[i]]=vertices[i];
            var used=new HashSet<(int,int)>();
            foreach(var start in new List<int>(next.Keys))foreach(var first in next[start])
            {
                if(used.Contains((start,first.to)))continue;
                var loop=new List<(int at,int corner)>();int at=start;var step=first;
                while(loop.Count<4000)
                {
                    used.Add((at,step.to));loop.Add((at,step.corner));at=step.to;if(at==start)break;
                    if(!next.TryGetValue(at,out var outs))break;
                    int pick=-1;for(int i=0;i<outs.Count;i++)if(!used.Contains((at,outs[i].to))){pick=i;break;}
                    if(pick<0)break;step=outs[pick];
                }
                if(at!=start||loop.Count<3)continue;
                Vector3 centre=Vector3.zero;foreach(var l in loop)centre+=position[l.at];centre/=loop.Count;
                float span=0;foreach(var l in loop)span=Mathf.Max(span,(position[l.at]-centre).magnitude);
                // The drink's opening is the big loop round the seam; leave it open.
                if(span>.025f)continue;
                var normal=Vector3.zero;
                for(int i=0;i<loop.Count;i++){var a=position[loop[i].at]-centre;var b=position[loop[(i+1)%loop.Count].at]-centre;normal+=Vector3.Cross(b,a);}
                normal=normal.sqrMagnitude>1e-14f?normal.normalized:Vector3.up;
                var colour=outUv[loop[0].corner];int baseIndex=outV.Count;bool see=K.Glass&&SeenThrough(centre);
                outV.Add(centre);outN.Add(normal);outUv.Add(colour);
                foreach(var l in loop){outV.Add(position[l.at]);outN.Add(normal);outUv.Add(colour);}
                var list=see?clear:opaque;
                for(int i=0;i<loop.Count;i++){int a=baseIndex+1+i,b=baseIndex+1+(i+1)%loop.Count;list.Add(b);list.Add(a);list.Add(baseIndex);}
            }
        }
        bool SeenThrough(Vector3 p){float x=p.x-K.Axis;return p.y>=K.ClearFrom&&p.y<=K.ClearTo&&Mathf.Sqrt(x*x+p.z*p.z)<R(Mathf.Min(p.y,K.Lip))+.003f;}
        // The wall the model lacks: rings from the bottom up past the seam, tucked behind the model's own wall there, and
        // a flat bottom where there is one. Front side toward the axis.
        void InnerWall(List<Vector3> v,List<Vector3> n,List<Vector2> uv,List<int> into,Vector2 texel)
        {
            const int Around=48;var heights=new List<float>();var w=K.Wall;
            for(int k=0;k<w.Length;k+=2)if(w[k]<=K.Seam+.0015f&&(heights.Count==0||w[k]>heights[heights.Count-1]+1e-5f))heights.Add(w[k]);
            if(heights[heights.Count-1]<K.Seam+.0015f)heights.Add(K.Seam+.0015f);
            // More rings where the wall turns (the foot of a cup, the bowl of a glass) than where it runs straight.
            for(int i=heights.Count-2;i>=0;i--){float a=heights[i],b=heights[i+1];int split=Mathf.Clamp(Mathf.CeilToInt((b-a)/.012f),1,6);for(int s=split-1;s>=1;s--)heights.Insert(i+1,a+(b-a)*s/split);}
            int first=v.Count;
            for(int i=0;i<heights.Count;i++)
            {
                float y=heights[i],r=R(y)+.0003f,slope=i+1<heights.Count?(R(heights[i+1])-R(y))/(heights[i+1]-y):i>0?(R(y)-R(heights[i-1]))/(y-heights[i-1]):0;
                for(int j=0;j<Around;j++)
                {
                    float a=j*(Mathf.PI*2/Around),cx=Mathf.Cos(a),cz=Mathf.Sin(a);
                    v.Add(new Vector3(cx*r+K.Axis,y,cz*r));n.Add(new Vector3(-cx,slope,-cz).normalized);uv.Add(texel);
                }
            }
            for(int i=0;i+1<heights.Count;i++)for(int j=0;j<Around;j++)
            {
                int a=first+i*Around+j,b=first+i*Around+(j+1)%Around,c=a+Around,e=b+Around;
                into.Add(a);into.Add(e);into.Add(c);into.Add(a);into.Add(b);into.Add(e);
            }
            float floor=R(Bottom);
            if(floor>.002f)
            {
                int centre=v.Count;v.Add(new Vector3(K.Axis,Bottom,0));n.Add(Vector3.up);uv.Add(texel);
                for(int j=0;j<Around;j++){float a=j*(Mathf.PI*2/Around);v.Add(new Vector3(Mathf.Cos(a)*(floor+.0003f)+K.Axis,Bottom,Mathf.Sin(a)*(floor+.0003f)));n.Add(Vector3.up);uv.Add(texel);}
                for(int j=0;j<Around;j++){into.Add(centre);into.Add(centre+1+(j+1)%Around);into.Add(centre+1+j);}
            }
        }
    }
}
