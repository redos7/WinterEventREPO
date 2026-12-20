// Surface details for the library's lightmaps. All distances are metres in
// the receiving mesh, so the patterns wrap across independently packed faces.
namespace library {
constexpr float pi=3.14159265f;
static float ink(float d,float w,float aa=.006f) {
    return sat((w+aa-fabsf(d))/(2*aa));
}
static float line(float t) { return fabsf(fract(t+.5f)-.5f); }

// The handrails are only a few texels across. Broad reflections continuous
// along the helix survive the mip levels where individual glints shimmer.
static V rail(V n,V energy) {
    float y=unit(n).y;
    V metal=mix(rgb(0x95532b),rgb(0xe7b961),sat(.26f+.95f*y));
    metal=mix(metal,rgb(0xffefb6),expf(-sq((y-.68f)*4.3f))*.87f);
    metal=mix(metal,rgb(0x725067),sat(-1.12f*y));
    return metal*(V{.68,.68,.72}+lo(energy,V{1.48,1.48,1.48})*.36f)
           +V{.18,.14,.092}*expf(-sq((y+.44f)*5.1f));
}

// Polished blue stones with bookmatched veins and a shallow gold setting
// around the brass studs at alternate corners of the archive floor.
static V lapis(V p,V a,V energy,float fine) {
    float x=p.x/.75f,z=p.z/.75f;
    float u=line(x),v=line(z),edge=min(u,v);
    float w=noise(x*2.6f,z*2.6f),grain=noise(x*6,z*6);
    float vein=line(x-z*.73f+.66f*w+.12f*grain+.025f*fine);
    V stone=a*(.84f+.28f*w+.11f*grain+.043f*fine)
           +V{.04,.062,.072}*(ink(vein,.032f,.037f)+.29f*ink(vein,.13f,.09f));
    float cut=ink(edge-.042f,.011f,.018f);
    stone=stone*(.63f+.37f*sat(edge*43))+V{.061,.108,.122}*cut;
    if(line((roundf(x)+roundf(z))*.5f)<.25f){
        float rim=ink(u+v-.161f,.014f,.021f);
        float petal=ink(sqrtf(sq(u-.123f)+sq(v-.123f))-.078f,.011f,.019f);
        stone=mix(stone,rgb(0xdba456),.69f*max(rim,petal));
    }
    return stone*(V{.12,.131,.18}+energy*1.22f);
}

// The long sides of the runner have paired silk borders. Inside, an eight
// point compass and a repeating floret are woven into a cut velvet field.
static V carpet(V p,float pile) {
    float x=fabsf(p.x),z=p.z;
    float edge=min(1.736f-x,min(z-.308f,6.692f-z));
    float along=edge==1.736f-x?z-3.5f:x;
    V gold=rgb(0xf9c773),light=rgb(0xffdfa1),pine=rgb(0x124250);
    V dye=mix(rgb(0x84213e),rgb(0xc9324a),sat(.76f+.24f*pile-edge*.32f));
    float a=x/.36f,b=(z-1.24f)/.36f;
    float u=line(a+b),v=line(a-b);
    float lace=ink(u+v-.39f,.018f,.027f);
    float leaf=ink(sqrtf(sq(u-.20f)+sq(v-.20f))-.166f,.029f,.024f);
    dye=mix(dye,rgb(0xe28058),.20f*max(leaf,lace));
    dye=mix(dye,gold,.49f*sat(1-(min(u,v)+.24f*max(u,v))*15));
    if(edge<.39f) {
        float d=fabsf(edge-.216f);
        float knot=d+line(along*3.14f)*.48f;
        dye=mix(dye,pine,sat((.108f-d)*165));
        dye=mix(dye,rgb(0xaf3944),sat((.076f-knot)*120));
        dye=mix(dye,gold,max(ink(knot-.074f,.008f)*sat((.1f-d)*200),ink(d-.108f,.008f)));
        dye=mix(dye,light,max(ink(d-.137f,.004f),sat((.024f-knot)*65)));
    }
    float y=min(fabsf(z-1.246f),fabsf(z-6.015f)*1.38f);
    float r=sqrtf(x*x+y*y);
    if(r<.74f){
        float t=atan2f(y,x);
        float spoke=line(t*4/pi)*pi/4;
        float petal=r*(cosf(spoke)+1.73f*sinf(spoke));
        float trim=.566f+.038f*cosf(16*t);
        float arc=ink(r-trim,.007f);
        float ray=ink(r-.487f,.021f)*ink(line(16*t/pi),.045f,.049f);
        dye=mix(dye,rgb(0x662138),sat((.532f-r)*120));
        dye=mix(dye,pine,sat((.467f-r)*165));
        dye=mix(dye,rgb(0xa62a3a),sat((.429f-petal)*160));
        dye=mix(dye,gold,max({arc,ray,ink(r-.464f,.009f),ink(petal-.425f,.012f),ink(petal-.366f,.006f)}));
        dye=mix(dye,light,max(ink(r-.537f,.004f),ink(r-.193f,.008f)));
        if(petal<.291f)dye=mix(gold,rgb(0xb17039),sat(.5f+6.f*sinf(t*8)));
        dye=mix(dye,pine,sat((.091f-r)*180));
        dye=mix(dye,light,max(sat((.043f-r)*135),sat((.026f-hypotf(r-.646f,spoke*.32f))*86)));
    }
    return dye*(.965f+.061f*pile);
}

static V opal(V p,V n,V amber,float cloud) {
    float edge=.42f*n.y+.34f*n.z;
    float t=p.y+.024f*sinf(p.x*13+p.z*5);
    float ripple=noise(p.x*17.f+p.z*11.f,t*56+1.25f*noise(p.x*7+t*9,p.z*12));
    return mix(amber,rgb(0xfff7cd),sat(.21f+.36f*cloud+.25f*ripple+edge));
}
static V moonstone(V p) {
    float x=p.x,y=p.y-3.466f;
    float h=noise(5*x,6*y)+.42f*noise(16*x,14*y);
    float vein=noise(x*6.f+h*1.3f,y*9.f+h*1.1f);
    float d=hypotf(x,y);
    float angle=atan2f(y,x);
    float etch=max(ink(d-.897f,.005f),ink(d-.852f,.014f)*ink(line(angle*24/pi),.061f,.046f));
    float honey=sat(.87f*h-.32f+.47f*vein-.17f*x);
    V pearl=mix(rgb(0xffb94e),rgb(0xfffdda),honey);
    return mix(pearl,rgb(0xf29338),max(.18f*ink(vein-.51f,.025f,.023f),.63f*etch));
}

static V atlas(V p,bool sideways) {
    if(sideways)p={p.y+10.32f,p.z+9.24f,p.x-9.35f-.15f+.9f};
    float x=fabsf(p.x)-.271f,y=.6f*(p.y-.904f)+.8f*(p.z-6.947f)-.35f;
    float d=hypotf(x,y), angle=atan2f(y,x);
    float cloud=.68f*noise(14*x,9*y)+.32f*noise(42*x,49*y);
    V inkBlue=mix(rgb(0x0e1a43),rgb(0x148ca9),cloud*expf(-abs(x+.47f*y)*12));
    float orbits=ink(line(20*d),.021f,.043f);
    float wheel=ink(d-.183f,.002f,.002f);
    float grid=ink(line(angle*6/pi),.012f,.028f);
    float ticks=ink(d-.172f,.006f,.002f)*ink(line(angle*30/pi),.071f,.11f);
    V paper=mix(inkBlue,rgb(0x9dcde4),sat(.33f*orbits+.29f*grid)*sat((.18f-d)*250));
    paper=mix(paper,rgb(0xffc45b),sat(.86f*wheel+ticks));
    return paper+V{.81,.79,.55}*sat((noise(122*x,132*y)-.81f)*5);
}

static V dial(V p,V n,V base) {
    if(n.z>-.91f)return base;
    float x=p.x-2.74f,y=p.y-1.89f;
    float r=hypotf(x,y),a=atan2f(y,x);
    float hatch=ink(r-.244f,.011f)*ink(line(a*30/pi),.089f,.063f);
    float sun=ink(r-.134f-.021f*cosf(12*a),.0045f,.004f);
    float rings=max(ink(r-.218f,.003f,.004f),ink(r-.309f,.005f));
    return mix(base,rgb(0x6c3528),.85f*max({hatch,rings,sun}));
}

// Project the arched panes of the two side windows onto the interior.
// The incoming light passes through the actual mullions, shelves and props.
static V windowLight(const Scene& scene,V p,V n) {
    float x=fabsf(p.x);
    if(x<.32f || x>3.58f || p.y>2.63f || p.y<0 || p.z>4.99f || p.z<.66f)return {};
    V ray={p.x>0?1.f:-1.f,.81f,.64f};
    float dx=3.61f-x, z=p.z+ray.z*dx-3.95f,y=p.y+ray.y*dx;
    float border=min(y-.4f,.936f-hypotf(z,max(0.f,y-2.126f)));
    float weight=sat(.5f+border*9)*sat((3.59f-x)*1.9f);
    V l=unit(ray);
    weight*=sat(dot(n,l));
    if(weight<=.01f)return {};
    float d=dx*len(ray);
    float shadow=visibility(scene,p+n*.004f,l,d,min(.121f,.042f*d));
    float leading=y<2.126f?fabsf(fabsf(z)-.477f):
        hypotf(z,y-2.126f)*line(6*atan2f(y-2.126f,z)/pi)*.524f;
    weight*=1.f-.77f*ink(min(leading,fabsf(y-2.126f)),.041f,.064f);
    float streak=sat(.5f+.52f*sinf(7.8f*z+y*.63f)+.19f*noise(z*16,y*8));
    return mix(V{.26,.41,1.06},V{.19,.87,1.02},streak)*(weight*(.072f+.928f*shadow));
}
} // namespace library
