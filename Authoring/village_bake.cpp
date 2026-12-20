// Offline light and colour bake for the miniature world. Geometry comes from the
// same source as the playable colliders. No dependency on an editor or a GPU.
#include <algorithm>
#include <array>
#include <atomic>
#include <cmath>
#include <cstdio>
#include <cstdint>
#include <iostream>
#include <thread>
#include <vector>
using namespace std;

struct V {
    float x=0,y=0,z=0;
    float operator[](int i) const { return i==0?x:i==1?y:z; }
    V operator+(V b) const {return {x+b.x,y+b.y,z+b.z};}
    V operator-(V b) const {return {x-b.x,y-b.y,z-b.z};}
    V operator*(float a) const {return {x*a,y*a,z*a};}
    V operator*(V b) const {return {x*b.x,y*b.y,z*b.z};}
};
static float dot(V a,V b) {return a.x*b.x+a.y*b.y+a.z*b.z;}
static V cross(V a,V b) {return {a.y*b.z-b.y*a.z,a.z*b.x-a.x*b.z,a.x*b.y-b.x*a.y};}
static float len(V a){return sqrtf(dot(a,a));}
static V unit(V a){return a*(1/max(1e-10f,len(a)));}
static float sat(float a){return clamp(a,0.f,1.f);}
static float sq(float x){return x*x;}
static V mix(V a,V b,float s){return a*(1-s)+b*s;}
static V rgb(int c){return V{float(c>>16),float(c>>8&255),float(c&255)}*(1.f/255);}
static V lo(V a,V b){return {min(a.x,b.x),min(a.y,b.y),min(a.z,b.z)};}
static V hi(V a,V b){return {max(a.x,b.x),max(a.y,b.y),max(a.z,b.z)};}
static float fract(float x){return x-floorf(x);}
static float hash2(int x,int y){
    uint32_t h=uint32_t(x)*0x9E3779B9u+uint32_t(y)*0x85EBCA77u;
    h^=h>>16;h*=0x7feb352du;h^=h>>15;h*=0x846ca68bu;h^=h>>16;
    return float(h&65535)/65535.f;
}
static float noise(float x,float y){
    int a=floorf(x),b=floorf(y);float u=x-a,v=y-b;
    u=u*u*(3-2*u);v=v*v*(3-2*v);
    return (1-u)*((1-v)*hash2(a,b)+v*hash2(a,b+1))+u*((1-v)*hash2(a+1,b)+v*hash2(a+1,b+1));
}
enum Finish {Paint, Wood, Brass, Bulb, Pane, Snow, Frost, Velvet, Enamel, Alloy, Roof, Sky, Lake, Stone, Fur, Siding, Bread, Masonry, Bark, Tile, Starfield, Planet, Opaline, Moonstone, Carpet, Dial, Atlas, Rail, Lapis};
struct Material {int color,finish;float density;};
struct Vertex {V p,n;};
struct Triangle {Vertex v[3]; int piece,material;};
struct Plane {
    V a,e1,e2,center,mn,mx;
    Plane(const Triangle& t){
        a=t.v[0].p;V b=t.v[1].p,c=t.v[2].p;e1=b-a;e2=c-a;
        center=(a+b+c)*(1.f/3);mn=lo(a,lo(b,c));mx=hi(a,hi(b,c));
    }
};
struct Node {V mn,mx;int first,last,left=0,right=0;};
struct Scene {
    vector<Plane> planes;
    vector<Node> nodes;
    int build(int first,int last){
        Node n{planes[first].mn,planes[first].mx,first,last};
        for(int j=first+1;j<last;++j){
            n.mn=lo(n.mn,planes[j].mn);n.mx=hi(n.mx,planes[j].mx);
        }
        int id=nodes.size();nodes.push_back(n);
        if(last-first>6){
            V size=n.mx-n.mn;int axis=size.x>size.y?0:1;if(size.z>size[axis])axis=2;
            int mid=(first+last)/2;
            nth_element(planes.begin()+first,planes.begin()+mid,planes.begin()+last,
                [axis](const Plane&a,const Plane&b){return a.center[axis]<b.center[axis];});
            int left=build(first,mid),right=build(mid,last);
            nodes[id].left=left;nodes[id].right=right;
        }
        return id;
    }
    float hit(V p,V dir,float limit) const {
        V inv={1/(dir.x+1e-16f),1/(dir.y+1e-16f),1/(dir.z+1e-16f)};
        int ids[96],top=1;ids[0]=0;
        while(top){
            auto& n=nodes[ids[--top]];
            V a=(n.mn-p)*inv,b=(n.mx-p)*inv,l=lo(a,b),h=hi(a,b);
            if(max(max(l.x,l.y),max(0.f,l.z))>min(min(h.x,h.y),min(limit,h.z)))continue;
            if(n.left){ids[top++]=n.right;ids[top++]=n.left;continue;}
            for(int j=n.first;j<n.last;++j){
                auto& t=planes[j];V h1=cross(dir,t.e2),s=p-t.a;
                float det=dot(t.e1,h1);
                if(abs(det)<1e-10f)continue;
                float u=dot(s,h1)/det;if(u<0||u>1)continue;
                V q=cross(s,t.e1);float v=dot(dir,q)/det;if(v<0||u+v>1)continue;
                float d=dot(t.e2,q)/det;if(d>.00055f && d<limit)limit=d;
            }
        }
        return limit;
    }
};
struct Lamp {V p,col;float power,reach;};
struct Face {
    int a,b;float w,h,ux[6],uy[6],density;int x,y,nx,ny;
    void init(const vector<Triangle>& tris) {
        const Vertex* v=tris[a].v;
        V p=v[0].p,e=v[1].p-p,d=v[2].p-p;
        V u=unit(e),n=unit(cross(e,d));
        if(b<0){
            if(len(d)>len(e))u=unit(d);
            if(len(d-e)>max(len(e),len(d)))u=unit(d-e);
        }
        V r=unit(cross(n,u));float l=0,m=0;
        w=h=0;
        for(int k=0;k<(b<0?3:6);k++){
            V off=tris[k<3?a:b].v[k%3].p-p;
            ux[k]=dot(off,u);uy[k]=dot(off,r);
            l=min(l,ux[k]);m=min(m,uy[k]);w=max(w,ux[k]);h=max(h,uy[k]);
        }
        w=max(w-l,.0001f);h=max(h-m,.0001f);
        for(int k=0;k<(b<0?3:6);k++){ux[k]=(ux[k]-l)/w;uy[k]=(uy[k]-m)/h;}
    }
    Vertex sample(const vector<Triangle>& tris,float s,float t) const {
        float closest=1e30f;Vertex best{};
        for(int k=0;k<(b<0?3:6);k+=3){
            const auto& q=tris[k==0?a:b].v;
            float x=s-ux[k],y=t-uy[k],u=ux[k+1]-ux[k],v=uy[k+1]-uy[k],r=ux[k+2]-ux[k],f=uy[k+2]-uy[k];
            float det=u*f-r*v;
            if(abs(det)<1.e-10f)continue;
            float g=(x*f-r*y)/det,h1=(u*y-x*v)/det;
            if(g>=-.0001f && h1>=-.0001f && g+h1<=1.0001f){
                float z=1-g-h1;
                return {q[0].p*z+q[1].p*g+q[2].p*h1,unit(q[0].n*z+q[1].n*g+q[2].n*h1)};
            }
            for(int j=0;j<3;j++){
                int i=(j+1)%3;float ax=(s-ux[k+j])*w,ay=(t-uy[k+j])*h;
                float bx=(ux[k+i]-ux[k+j])*w,by=(uy[k+i]-uy[k+j])*h;
                float l=sat((ax*bx+ay*by)/max(.000000001f,bx*bx+by*by));
                float dist=sq(ax-l*bx)+sq(ay-l*by);
                if(dist<closest){closest=dist;best={mix(q[j].p,q[i].p,l),unit(mix(q[j].n,q[i].n,l))};}
            }
        }
        return best;
    }
};
constexpr int pad=2;
static bool pack(vector<Face>& faces,int size,float density){
    vector<int> order;
    for(auto& f:faces){
        f.nx=max(2,int(ceilf(density*f.w*f.density)));f.ny=max(2,int(ceilf(density*f.h*f.density)));
        order.push_back(&f-faces.data());
    }
    sort(order.begin(),order.end(),[&](int a,int b){return faces[a].ny!=faces[b].ny?faces[a].ny>faces[b].ny:a<b;});
    int x=0,y=0,h=0;
    for(int i:order){
        auto& f=faces[i];
        int a=f.nx+2*pad,b=f.ny+2*pad;
        if(a>size)return false;
        if(x+a>size){x=0;y+=h;h=0;}
        if(y+b>size)return false;
        f.x=x+pad;f.y=y+pad;x+=a;h=max(b,h);
    }
    return true;
}
// Integrate a disk around the source, giving thin balusters and the feet
// of furniture a tight contact shadow which softens across the floor.
static float visibility(const Scene& scene,V p,V axis,float distance,float radius){
    V u=unit(cross(axis,abs(axis.y)<.88f?V{0,1,0}:V{1,0,0}));
    V v=cross(axis,u);
    float lit=0;
    for(int i=0;i<7;i++){
        float a=i*2.39996323f;
        V l=unit(axis+(u*cosf(a)+v*sinf(a))*(radius*sqrtf(i/6.f)/distance));
        if(scene.hit(p,l,distance)>=distance)lit+=1;
    }
    return lit/7;
}
#include "library_finishes.hpp"
static V light(const Scene& scene,const vector<Lamp>& lamps,Vertex v,int mode,int samples){
    auto p=v.p,n=v.n;
    bool interior=mode>=8 && mode<=10;
    V origin=p+n*.0031f;
    V T=unit(cross(n,abs(n.y)<.7?V{0,1,0}:V{1,0,0})),B=cross(n,T);
    float occ=0;
    for(int i=0;i<samples;i++){
        float a=2.39996323f*i,z=(i+.5f)/samples;
        V ray=(T*cosf(a)+B*sinf(a))*sqrtf(z)+n*sqrtf(1-z);
        float d=scene.hit(origin,ray,interior?1.52f:.85f);
        if(interior)occ+=.52f*expf(-d*7.8f)+.48f*expf(-d*1.94f);
        else occ+=.6f*expf(-d*9.f)+.4f*expf(-d*2.7f);
    }
    float ao=sat(1-1.02f*occ/samples);
    float upwards=sat(n.y*.5f+.5f);
    V energy=mix({.26,.192,.21},{.51,.622,.85},upwards);
    if(mode==1)energy=mix({.46,.313,.292},{.68,.696,.741},upwards);
    if(mode==4)energy=mix({.51,.387,.362},{.739,.771,.862},upwards);
    if(mode==5)energy=mix({.59,.51,.47},{.95,.97,1.},upwards);
    // The enclosed study gets its warm light from lamps, with only a
    // quiet indigo bounce from the snowy exterior between them.
    if(mode==6)energy=mix({.175,.109,.161},{.354,.389,.585},upwards);
    if(interior)energy=mix({.139,.094,.148},{.216,.239,.381},upwards);
    if(mode==8)energy=energy+library::windowLight(scene,p,n);
    energy=energy*(.36f+.64f*ao);
    V key=unit({-.41,.74,.54});
    float direct=sat(dot(n,key));
    if(direct>0){
        float shade=interior ? .08f+.92f*visibility(scene,origin,key,3.5f,.31f)
                            : (scene.hit(origin,key,2.5f)<2.5f ? .09f : 1);
        energy=energy+((mode==1||mode==4||mode==5)?V{.43,.334,.22}:V{.176,.201,.293})*(direct*shade);
    }
    for(const Lamp& lamp:lamps){
        V to=lamp.p-p;
        float d2=dot(to,to),limit=lamp.reach*lamp.reach;
        if(d2>=limit)continue;
        float d=sqrtf(d2);
        V l=to*(1/max(d,.001f));
        float back=dot(n,l);
        if(back<-.26f)continue;
        float strength=lamp.power*(.19f+.81f*sat(back))*sq(1-d2/limit)/((interior?.73f:.57f)+d2);
        if(strength<.008f)continue;
        if(interior && d>.25f && strength>.045f)
            strength*=.074f+.926f*visibility(scene,origin,l,d-.113f,min(.204f,.125f*d));
        else if(d>.22f && scene.hit(origin,l,d-.112f)<d-.113f)strength*=.16f;
        energy=energy+lamp.col*strength;
    }
    return energy*(interior?.26f+.74f*ao:.34f+.66f*ao);
}
// Surface finishes live in object coordinates so that a groove continues across
// adjacent triangles. The palette and light intensities are in game gamma space.
static V paint(Material m,Vertex v,V energy,int mode){
    V p=v.p,n=v.n,a=rgb(m.color);
    float u=abs(n.x)>abs(n.z)?p.z:p.x,t=p.y;
    if(abs(n.y)>.65f){u=p.x;t=p.z;}
    float g=hash2(int(u*479),int(t*479))-.5f;
    float b=noise(u*2.6,t*3.1),fine=noise(u*37,t*41);
    float k=.968f+.051f*b+.04f*fine+.034f*g;
    V rim={0,0,0};
    if(mode==11 && m.finish==Sky){
        // The inside of the well has its own horizon. Carry the curtains
        // across every seam, including the inverted sky under the bridges.
        V d=unit(p-V{0,-38,0});
        float x=7*d.x+2*d.z, y=6*d.z-3*d.x, h=d.y;
        float cloud=.55f*noise(x,y)+.31f*noise(x*3,y*3)+.14f*noise(x*13,y*13);
        float fold=h+.124f*sinf(x*2)+.24f*cosf(y)+.31f*(cloud-.5f);
        float veil=.46f+.4f*noise(x*5,y*5)+.24f*noise(x*16,y*16);
        float ribbon=veil*expf(-abs(fold)*(fold<0?19.f:4.f));
        float glow=expf(-abs(h+.29f)*6.6f);
        float stars=sat((noise(p.x*3+p.y,p.z*3-p.y)-.885f)*9.5f);
        return rgb(0x070c2a)+V{.094,.097,.33}*cloud+V{.57,.157,.19}*glow
            +mix(V{.035,.788,.527},V{.448,.13,.837},sat(.5f+.63f*d.z))*ribbon
            +V{.821,.9,1}*stars+V{.06,.33,.5}*expf(-abs(h+1)*9);
    }
    if(mode==7 && m.finish==Sky){
        // The long arc of the Milky Way runs continuously from one side of
        // the rotunda to the other, through the heart of the eclipse.
        V d=unit(p-V{0,1.5f,0});
        float x=9*d.x+4*d.y,y=8*d.z-5*d.y;
        float clouds=.55f*noise(x,y)+.28f*noise(3*x,3*y)+.17f*noise(9*x,9*y);
        float arm=d.x+.36f*d.z-.14f*sinf(y*.76f)+.23f*(clouds-.5f);
        float band=expf(-abs(arm)*3.7f)*(.15f+1.6f*clouds);
        float halo=expf(-abs(d.y-.99f)*21.f);
        float dust=noise(x*27,y*27);
        return rgb(0x080c28)+V{.096,.105,.278}*(.24f+clouds)
              +mix(rgb(0x803890),rgb(0x067988),sat(.46f+1.72f*arm+.37f*d.z))*band
              +V{.94,.331,.066}*halo+V{.86,.97,1}*sat((dust-.894f)*10.5f);
    }
    if((mode==6 || mode==8 || mode==10) && m.finish==Sky){
        // Northern lights in the arched glass. Sample the wall plane, not
        // each pane's UV, to carry the curtains across the whole window.
        float h=t+.16f*sinf(u*2.15f)+.09f*noise(u*1.74f,t*.76f);
        float curtain=2.18f+.54f*sinf(u*1.34f+2.53f)+.18f*cosf(3.33f*u);
        float y=h-curtain;
        float rays=.27f+.46f*noise(u*8.f,t*.25f)+.34f*noise(u*33.f,t*.59f);
        float ribbon=expf(-abs(y)*(y<0?10.5f:1.97f))*rays;
        float violet=expf(-abs(h-3.1f+.58f*sinf(1.84f*u))*3.1f);
        V sky=mix(rgb(0x0a102f),rgb(0x314b9b),sat((3.2f-t)*.5f));
        return sky+V{.04,.79,.581}*ribbon+V{.34,.08,.391}*(rays*violet)
             +V{.82,.95,1}*sat((fine-.90f)*11)+V{.061,.025,.102}*b;
    }
    if(m.finish==Moonstone)return library::moonstone(p);
    if(m.finish==Rail)return library::rail(n,energy);
    if(m.finish==Lapis)return library::lapis(p,a,energy,fine);
    if(m.finish==Atlas)return library::atlas(p,mode==10);
    if(m.finish==Opaline)return library::opal(p,n,a,b);
    if(m.finish==Dial && mode==10){
        // Undo the study's quarter turn for the chapter ring and engraving.
        // Its desk lamp and the jetty lights overlap at this dial.
        V ivory=library::dial({p.y+10.32f,p.z+9.24f,p.x-9.35f},{n.y,n.z,n.x},a);
        return ivory*(V{.29f,.274f,.24f}+lo(energy,{1.3f,1.3f,1.3f})*.346f);
    }
    if(m.finish==Dial)a=library::dial(p,n,a);
    if(m.finish==Carpet)a=library::carpet(p,fine);
    if(m.finish==Wood||m.finish==Siding){
        bool boards=mode==8 && p.y<.132f && n.y>.93f && m.finish==Wood;
        if(boards)swap(u,t);
        if(mode==5 && p.z < -1.22f && abs(n.z)>.6f)swap(u,t);
        float q=t+noise(u*1.68,t*9)*.024f+.019f*sinf(u*3.4f+t*6);
        float rings=noise(u*4,q*79);
        float grain=noise(u*12,q*167);
        k=.703f+.24f*rings+.158f*grain+.148f*noise(u*1.26f,q*18)+.061f*g;
        if(boards){
            float gap=library::line((u+.74f*floorf(t/.3125f))/2.31f);
            k*=1.f-.45f*expf(-gap*248.f)+.13f*expf(-abs(gap-.008f)*190.f);
            k*=.86f+.2f*noise(u*.68f,q*26.f)+.16f*noise(u*1.34f,q*42.f);
        }
        if(m.finish==Siding){
            float z=fract((t+3.65f)*5.7f);
            k*=.94f+.08f*hash2(int(floorf(t*5.7)),3)+.14f*expf(-z*12)-.315f*expf((z-1)*23);
        }
    } else if(m.finish==Brass || m.finish==Alloy){
        float an=dot(n,unit({-.55,.71,.41}));
        float shine=powf(sat(an*.52f+.48f),12.f)+.52f*powf(sat(.97f-abs(an-.17f)),18.f);
        float bands=.5f+.5f*sinf(7*n.y+2.2*n.x-1.82*n.z+.48*t+.36*b);
        k=.53f+.54f*bands+.21f*shine+.062f*g;
        V tint=m.finish==Brass?V{1,.81,.45}:V{.71,.86,1};
        rim=tint*(.074f+.488f*shine+.19f*powf(bands,7.f));
        if(mode>=8&&mode<=10){
            float seam=abs(dot(n,unit({.21,.74,-.65}))-.26f+.056f*sinf(t*3.8f));
            float polish=expf(-seam*29.f);
            float brushed=noise(u*3,t*132);
            k*=.864f+.128f*brushed+.139f*b;
            rim=rim*.84f+tint*(.27f*polish)+V{.049,.080,.171}*sq(sat(-an));
        }
    } else if(m.finish==Snow || m.finish==Frost){
        float drift=.59f*noise(u*.891,t*1.03)+.24f*b+.17f*fine;
        k=.82f+.267f*drift+.031f*g;
        if(m.finish==Snow){
            a=mix(a,rgb(0x819bd9),.45f*sat(1.f-n.y));
            rim=V{.042f,.077f,.16f}*(.411f+.59f*drift);
            if(fine>.73f && g>.421f)rim=rim+V{.23,.27,.3};
        }else rim=a*(.118f+.136f*b);
    }else if(m.finish==Bulb){
        return mix(a,rgb(0xfff9d9),.33f+.617f*sat(.41f+.39f*n.y+.2f*n.z));
    }else if(m.finish==Pane){
        float h=p.y>4?sat((p.y-5.89f)*.95f):sat((p.y+3.134f)*1.02f);
        float v1=sat(1-fabsf(h-.52f)*1.49f);
        float bands=.5f+.5f*cosf(u*15.4);
        return mix(rgb(0xd85323),rgb(0xffec9f),sat(.16f+v1*.58f+.168f*bands+.138f*b+.021f*g));
    }else if(m.finish==Velvet || m.finish==Fur || m.finish==Carpet){
        k=.905f+.115f*fine+.127f*g;
        rim=a*(.108f*powf(1-abs(n.z),3.f));
        if(mode==8 && m.finish==Velvet){
            float silk=.5f+.5f*sinf((u+t)*166)*sinf((u-t)*159);
            k*=.907f+.104f*silk+.077f*noise(u*12,t*21);
            if(m.color==0x107383||m.color==0x961739){
                float d=library::line(4.1f*u)+library::line(4.1f*t);
                float brocade=library::ink(d-.49f,.035f,.036f)+sat(1.f-d*6);
                a=mix(a,rgb(0xffdea6),.111f*brocade);
            }
        }
    }else if(m.finish==Enamel){
        float glint=powf(sat(dot(n,unit({-.49,.649,.573}))),31);
        rim=V{.92,.96,1}*(glint*.43f+.042f);
    }else if(m.finish==Sky){
        float glow=sat((p.y+5.1f)/4.3f);
        // Broad curtains, with rippling teal edges and fainter violet folds.
        V night=mix(rgb(0x32488d),rgb(0x080932),glow);
        float nebula=noise(.215*u,.31*t)*.69f+noise(.7*u,.583*t)*.24f+.07f*b;
        float fold=t+2.64f+3.1f*sinf(.39f*u+.17f*t)+1.6f*nebula;
        float veil=(.185f+.36f*noise(3.6f*u,.39f*t)+.43f*nebula)*sat(1-.09f*abs(t+2.65f));
        V aurora=V{.03,.595,.535}*expf(-abs(fold)*1.46f)+V{.301,.093,.53}*expf(-abs(fold+1.68f)*.94f);
        return night+V{.076,.095,.211}*nebula+aurora*veil+V{.69,.87,1}*sat((fine-.917f)*9);
    }else if(m.finish==Lake){
        if(mode==10){
            // The archive's glazed tiles receive the same soft occlusion and
            // lamplight as the surrounding brass and dark enamel.
            V tile=mix(rgb(0x294072),rgb(0x5276ad),.66f*b+.18f*fine);
            return tile*(V{.084,.092,.132}+energy*1.34f);
        }
        return mix(rgb(0x0d2043),rgb(0x326184),b*.6f+fine*.24f+.17f*noise(u*1.54f,t*37));
    }else if(m.finish==Masonry || m.finish==Tile){
        float y=t*(m.finish==Tile?1.81f:5.13f);
        float x=u*(m.finish==Tile?1.81f:2.26f)+(m.finish==Tile?0:floorf(y)*.5f);
        float joint=min(.5f-abs(fract(x)-.5f),.5f-abs(fract(y)-.5f));
        float edge=sat(1-joint*22);
        k=.715f+.231f*hash2(int(floorf(x)),int(floorf(y)))+.187f*fine+.121f*b+.117f*g;
        k*=1-.55f*edge+.185f*sat(1-abs(joint-.07f)*30);
    }else if(m.finish==Bark){
        float rings=noise(u*14+noise(u*2,t*2),t*2.1f);
        k=.557f+.51f*rings+.18f*fine+.13f*g;
    }else if(m.finish==Starfield){
        float v1=noise(.981f*u,.721f*t);
        float w=sat(.52f+.41f*sinf(t*3.18f+u+1.47f*v1));
        V sky=mix(rgb(0x091633),rgb(0x405497),w*v1+.12f*b);
        if((mode==6 || mode==8) && p.y>3.f){
            float nebula=expf(-abs(p.x-.98f*sinf(p.z*1.72f)-1.2f*v1)*1.72f);
            sky=sky*.83f+V{.052,.294,.342}*(nebula*(.3f+.81f*b));
        }
        return sky+V{.13,.038,.135}*(b*v1)+V{.714,.851,1}*sat((fine-.938f)*14);
    }else if(m.finish==Planet){
        float w=sin(n.y*24.f+2.1f*noise(n.x*4,n.z*3)+n.z*1.7f);
        k=.82f+.13f*w+.14f*b;
        rim=a*(.176f+.19f*sq(1-abs(n.z)))+V{.98,.91,.74}*powf(sat(dot(n,unit({-.44,.62,-.63}))),25);
    }else if(m.finish==Stone || m.finish==Bread){
        k=.81f+.21f*b+.16f*fine+.085f*g;
    }
    V out=a*energy*k+rim;
    auto roll=[](float c) {return c>.825f?.825f+.171f*(1-expf(-5.843f*(c-.825f))):c;};
    return {roll(out.x),roll(out.y),roll(out.z)};
}
static int readInt(){int n;if(fread(&n,4,1,stdin)!=1)exit(2);return n;}
template<class T> vector<T> readArray(){
    vector<T>a(readInt());if(fread(a.data(),sizeof(T),a.size(),stdin)!=a.size())exit(2);
    return a;
}
int main(){
    int size=readInt(),samples=readInt(),mode=readInt();
    auto mats=readArray<Material>();
    auto lamps=readArray<Lamp>();
    auto tris=readArray<Triangle>();
    int pieces=readInt();
    vector<Scene> scenes(pieces);
    for(auto& tri:tris)scenes[tri.piece].planes.emplace_back(tri);
    for(auto& s:scenes)s.build(0,s.planes.size());
    vector<Face> faces;
    for(int i=0;i<int(tris.size());i++){
        auto& q=tris[i];
        if(q.material<0)break; // Only the shadow rays see the remaining faces.
        Face f{};f.a=i;f.b=-1;
        if(i+1<int(tris.size())){
            auto& r=tris[i+1];
            if(q.material==r.material && q.piece==r.piece && len(q.v[0].p-r.v[0].p)<.00001f &&
              len(q.v[2].p-r.v[1].p)<.00001f && dot(q.v[0].n,r.v[0].n)>.995f)f.b=++i;
        }
        f.init(tris);
        f.density=mats[q.material].density;
        V a=q.v[0].p,b=q.v[1].p,c=q.v[2].p;
        if(mode==8 && (mats[q.material].finish==Starfield && a.y>3.f))f.density*=.71f;
        if(mode==8 && a.y>3.24f && mats[q.material].finish==Siding)f.density*=.66f;
        if(mode==0 && max({a.y,b.y,c.y})<-3.70f)f.density*=.33f;
        if(mode==0 && min({a.y,b.y,c.y})>-1.37f)f.density*=.63f;
        if(mode==0 && a.y< -3.61 && q.v[0].n.y<-.85f)f.density*=.12f;
        if(mode==0 && min({a.y,b.y,c.y})> -3.61f && max({f.w,f.h})>9)f.density*=.5f;
        if(mode==3){
            if(max(f.w,f.h)>5.f)f.density*=.58f;
            if(a.y< -3.72f || (q.v[0].n.y<-.96f && a.y< -3.53f))f.density*=.29f;
            if(a.x>29 && (a.y>9.2f || a.y<1.45f))f.density*=.59f;
            if(a.z>-20 && a.z<-15 && a.x>2.3 && a.x<6.57 && a.y<-.98)f.density*=1.43f;
        }
        faces.push_back(f);
    }
    float low=0,high=768;
    for(int i=0;i<17;i++){
        float d=(low+high)*.5f;
        if(pack(faces,size,d)) low=d;else high=d;
    }
    if(low==0 || !pack(faces,size,low)){cerr<<"atlas overflow\n";return 3;}
    cerr<<"Density "<<low<<" for "<<tris.size()<<" triangles\n";
    vector<array<uint8_t,3>> pixels(size*size);
    vector<array<float,2>> uv(tris.size()*3);
    atomic<int> next{0};
    auto job=[&](){
        vector<V> cache;
        while(true){
            int i=next++;
            if(i>=int(faces.size()))return;
            const Face& f=faces[i];auto& tri=tris[f.a];

            auto m=mats[tri.material];const Scene& scene=scenes[tri.piece];
            for(int j=0;j<(f.b>=0?6:3);j++)
                uv[f.a*3+j]={(f.x+.5f+(f.nx-1)*f.ux[j])/size,1-(f.y+.5f+(f.ny-1)*f.uy[j])/size};
            int step=mode==1?6:((mode>=8 && mode<=10)?3:4);
            int w=1+(f.nx+step-2)/step,h=1+(f.ny+step-2)/step;
            cache.resize(w*h);
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                Vertex q=f.sample(tris,x/float(w-1),y/float(h-1));
                if(m.finish==Bulb || m.finish==Sky || m.finish==Pane || m.finish==Moonstone ||
                   m.finish==Opaline || m.finish==Atlas || (m.finish==Lake && mode!=10))cache[x+y*w]={1,1,1};
                else cache[x+y*w]=light(scene,lamps,q,mode,samples);
            }
            for(int y=-pad;y<f.ny+pad;y++)for(int x=-pad;x<f.nx+pad;x++){
                float u=sat(x/float(f.nx-1)),v=sat(y/float(f.ny-1));
                auto q=f.sample(tris,u,v);
                float dx=u*(w-1),dy=v*(h-1);
                int xx=min(w-2,int(dx)),yy=min(h-2,int(dy)),j=xx+yy*w;
                V e=mix(mix(cache[j],cache[j+1],dx-xx),mix(cache[j+w],cache[j+w+1],dx-xx),dy-yy);
                V c=paint(m,q,e,mode);
                auto& o=pixels[f.x+x+(f.y+y)*size];
                for(int k=0;k<3;k++)o[k]=uint8_t(255*sat(c[k])+.5f);
            }
        }
    };
    vector<thread> jobs;
    for(unsigned i=0;i<min(10u,max(1u,thread::hardware_concurrency()));i++)jobs.emplace_back(job);
    for(auto& t:jobs)t.join();
    fwrite(uv.data(),sizeof(uv[0]),uv.size(),stdout);
    fwrite(pixels.data(),3,pixels.size(),stdout);
}
