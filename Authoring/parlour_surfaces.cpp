// Original material maps for the nine parlours. Build on macOS with
// c++ -std=c++17 -O3 Authoring/parlour_surfaces.cpp -I/opt/homebrew/include -L/opt/homebrew/lib -lpng -lcairo -o /tmp/surfaces
// /tmp/surfaces Mod/FestiveSurfaces/
#include <algorithm>
#include <cmath>
#include <cstdint>
#include <cstdio>
#include <string>
#include <vector>
#include <png.h>
#include <cairo/cairo.h>

namespace {
using std::cos; using std::sin; using std::abs; using std::max; using std::min;
const double tau=6.283185307179586;
std::string dir;
double clamp(double v){return std::clamp(v,0.,1.);}
double frac(double v){return v-floor(v);}
double smooth(double t){return t*t*(3-2*t);}
double mix(double a,double b,double t){return a+(b-a)*t;}
double hash(int x,int y){
    uint32_t n=uint32_t(x)*283923481u+uint32_t(y)*18234737u;
    n^=n>>15;n*=0x7feb352du;n^=n>>12;n*=0x846ca68bu;n^=n>>16;
    return (n&0xffffff)/16777216.-.5;
}
double noise(double x,double y,int nx,int ny){
    x*=nx;y*=ny;
    int i=((int)floor(x)%nx+nx)%nx,j=((int)floor(y)%ny+ny)%ny,k=(i+1)%nx,l=(j+1)%ny;
    return mix(mix(hash(i,j),hash(k,j),smooth(frac(x))),mix(hash(i,l),hash(k,l),smooth(frac(x))),smooth(frac(y)));
}
double cloud(double u,double v){
    return noise(u,v,4,4)+.55*noise(u,v,9,9)+.31*noise(u,v,19,19)+.2*noise(u,v,43,43);
}
struct RGB {
    double r,g,b;
    RGB(double x,double y,double z):r(x),g(y),b(z){}
    RGB(int c):RGB(c>>16,c>>8&255,c&255){}
    RGB operator*(double f)const{return RGB(r*f,g*f,b*f);}
    RGB operator+(RGB q)const{return RGB(r+q.r,g+q.g,b+q.b);}
};
struct Pixels{
    int w,h;
    std::vector<unsigned char> buf;
    Pixels(int w,int h):w(w),h(h),buf(w*h*4){}
    void set(int x,int y,RGB v,double a=1){
        unsigned char* p=buf.data()+4*(y*w+x);
        auto byte=[](double f){return (unsigned char)std::clamp(f+.5,0.,255.);};
        p[0]=byte(v.r);p[1]=byte(v.g);p[2]=byte(v.b);p[3]=byte(a*255);
    }
    void save(std::string name){
        png_image im{};im.version=PNG_IMAGE_VERSION;im.width=w;im.height=h;im.format=PNG_FORMAT_RGBA;
        if(!png_image_write_to_file(&im,(dir+"parlour_"+name+".png").c_str(),0,buf.data(),0,nullptr)){
            fprintf(stderr,"%s\n",im.message);exit(1);
        }
    }
};
double wood(double u,double v){
    double wave=u+.029*noise(u,v,4,2)+.012*noise(u,v,9,3)+.005*noise(u,v,21,6);
    double fibre=sin(tau*(wave*33+.78*noise(u,v,16,4)));
    return .26*noise(wave,v,12,2)+.145*noise(wave,v,73,4)+.088*noise(wave,v,168,12)
        -.097*pow(.5+.5*fibre,10)+.04*fibre+.055*noise(wave,v,311,42);
}
double damask(double u,double v){
    double x=abs(frac(u*4+.5)-.5),y=frac(v*4+.5)-.5;
    double d=abs(x+abs(y)-.48);
    double leaf=pow((x-.083-.42*y)/.084,2)+pow((y-.08)/.14,2);
    double stem=abs(x-.22*sin((y+.30)*8));
    return (d<.012?.38:0)+(leaf<1?.31:0)+(stem<.017&&y<.15&&y>-.3?.48:0)
        +(hypot(x,y+.18)<.057?.82:0)+(hypot(x-.23,y+.10)<.026?.94:0);
}
double flake(double u,double v){
    double x=frac(u*4+.5)-.5,y=frac(v*4+.5)-.5;
    double t=(frac(atan2(y,x)*6/tau+.5)-.5)*tau/6,r=hypot(x,y);
    double a=cos(t)*r,b=abs(sin(t)*r);
    return ((b<.018&&a<.314)||(a>.14&&a<.235&&abs(a-.14-b)<.023)||r<.066||(x*x+y*y>.25&&r>.644))?1.:0.;
}
double veins(double u,double v){
    double a=sin(12*tau*u+2.8*sin(v*tau*2)+2*cloud(u,v));
    return pow(.5+.5*a,14);
}
enum Surface {Lacquer,Leather,Wool,Porcelain,Velour,Foil,Lamp,Ice,Needles,Wood,Pastry,Sky,Paper,Print,Sugar};
struct Finish {int rgb;Surface type;double metallic,gloss,glow;};
// Order matches EstateFinishes.cs. Light sources have their own cells.
const Finish samples[]={
    {0x12182b,Lacquer,.22,.46,.17},{0x171628,Leather,.09,.34,.12},{0x637183,Wool,0,.23,.13},
    {0xc4505c,Porcelain,.01,.33,.18},{0xdfebfc,Wool,.01,.26,.21},{0xffdeb1,Porcelain,.03,.38,.19},
    {0xb52231,Velour,.03,.26,.18},{0x65172b,Velour,.03,.22,.16},{0x0a5b45,Lacquer,.06,.3,.18},
    {0xd69841,Foil,.34,.55,.25},{0xffbe62,Lamp,0,.38,1.02},{0x99defe,Lamp,.04,.4,1.03},
    {0x45d7bc,Ice,.18,.41,.38},{0x258bca,Ice,.18,.57,.28},{0x83dbed,Ice,.13,.52,.38},
    {0x155392,Ice,.24,.46,.26},{0x389fc9,Ice,.18,.47,.29},{0x093d30,Needles,.04,.21,.11},
    {0x26764b,Needles,.04,.23,.15},{0x92452b,Wood,.03,.29,.14},{0xe99e60,Porcelain,.01,.15,.20},
    {0x401f52,Sky,.02,.24,.22},{0x133954,Lacquer,.09,.31,.16},{0x522421,Wood,.06,.32,.12},
    {0xe4bd84,Paper,.01,.16,.19},{0x9b1424,Print,.05,.25,.19},{0x0c493b,Print,.04,.28,.18},
    {0x442556,Print,.04,.26,.19},{0xa24b1e,Pastry,.02,.19,.19},{0xfadfbb,Sugar,.02,.21,.18}
};
struct Pixel {RGB rgb;double relief;};
Pixel sample(Finish f,double x,double y,double dust){
    double c=cloud(x,y),grain=.105*dust;
    double m=1+c*.15+grain,h=.045*c+.018*dust;
    double filigree=0;
    switch(f.type){
    case Wood:{double w=wood(x,y);m+=w;h+=w*.42;break;}
    case Velour:case Wool:case Print:{
        double thread=sin(tau*(x*118+y*13))*sin(tau*(y*105-x*13));
        m+=.11*thread+.14*noise(x,y,50,53);h+=.039*thread;
        if(f.type==Print)filigree=.83*flake(x,y);
        if(f.type==Velour)filigree=.14*damask(x,y);
        break;}
    case Foil:{
        double brush=noise(x,y,8,110);
        m+=.105*brush+.075*sin(tau*(3*y+1.3*c))+.11*noise(x,y,22,26);h+=.015*brush;
        break;}
    case Ice:{
        double line=veins(x,y);
        m+=.59*c+.11*floor(noise(x+y,y,7,6)*7)+.14*line;
        h+=.13*line+.14*c;
        if(dust>.485)m+=.46;
        break;}
    case Sky:{
        m+=.66*c+.36*noise(x+y,y,15,15);
        if(dust>.491)m+=1.38;
        break;}
    case Pastry:case Sugar:{
        double crumbs=noise(x,y,57,64);
        double hole=std::max(0.,-crumbs-.13);
        m+=(f.type==Pastry?.52:.24)*(crumbs-hole)+.12*dust;h+=.056*crumbs;
        break;}
    case Needles: m+=.59*noise(x+.3*y,y,67,3);break;
    case Leather: m+=.22*noise(x,y,67,54);break;
    case Paper: m+=.105*noise(x,y,140,32);break;
    case Lacquer: m+=.52*wood(x,y);h*=.52;break;
    default:m=1+.07*c+.045*dust;h*=.34;
    }
    return {RGB(f.rgb)*(m*(1-filigree))+RGB(0xffc16a)*filigree,h+.054*filigree};
}
void atlas(){
    constexpr int n=320;
    Pixels color(n*6,n*5),normal(n*3,n*5/2),metal(6*24,5*24),light(6*64,5*64);
    for(int id=0;id<30;id++){
        auto mat=samples[id];int tx=id%6,ty=id/6;
        std::vector<double> heights(n*n);
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
            auto p=sample(mat,(x+.5)/n,(y+.5)/n,hash(x,y));
            color.set(tx*n+x,ty*n+y,p.rgb);heights[y*n+x]=p.relief;
            if(x%5==2&&y%5==2)light.set(tx*64+x/5,ty*64+y/5,p.rgb*sqrt(mat.glow)*.88);
        }
        auto at=[&](int x,int y){return heights[(y+n)%n*n+(x+n)%n];};
        for(int y=0;y<n;y+=2)for(int x=0;x<n;x+=2){
            double a=at(x-1,y)-at(x+1,y),b=at(x,y+1)-at(x,y-1);
            normal.set(tx*n/2+x/2,ty*n/2+y/2,RGB(127+287*a,127+287*b,253));
        }
        for(int y=0;y<24;y++)for(int x=0;x<24;x++)metal.set(tx*24+x,ty*24+y,RGB(mat.metallic*255,0,0),mat.gloss+.092*hash(x,y));
    }
    color.save("pigment");normal.save("relief");metal.save("reflectance");light.save("glow");
}
void interiors(){
    const int n=512;
    Pixels walnut(n,n),cloth(n,n),frost(n,n),flooring(n,n),brass(n,n);
    for(int y=0;y<n;y++)for(int x=0;x<n;x++){
        double u=(x+.5)/n,v=(y+.5)/n,grain=hash(x,y),c=cloud(u,v);
        double w=wood(u,v),d=damask(u,v);
        walnut.set(x,y,RGB(0xddbaa0)*(.85+1.08*w+.09*grain+.09*c));
        cloth.set(x,y,RGB(0xcebcb6)*(.79+.12*c+.08*grain+.075*sin(tau*(151*u+167*v)))+RGB(0xf7d18e)*(.41*d));
        brass.set(x,y,RGB(0xf6d9a4)*(.82+.11*grain+.14*c+.16*noise(u,v,9,245)));
        frost.set(x,y,RGB(0x9bbdda)*(.81+.48*c+.11*grain+.16*veins(u,v))+RGB(0xc8fbff)*(.27*flake(u,v)));
        int i=int(8*u),j=int(2*v+i*.39);
        double edge=min(min(frac(u*8),1-frac(u*8))*.125,min(frac(v*2+i*.39),1-frac(v*2+i*.39))*.5)*n;
        double depth=edge<1?.35:edge<2?1.23:edge<4?.82:1.;
        double plank=wood(frac(u+.53*j-.16*i),v);
        flooring.set(x,y,RGB(0x8e5944)*depth*(.87+.29*hash(i,j)+1.2*plank+.103*grain+.14*c));
    }
    walnut.save("walnut");cloth.save("brocade");frost.save("frost");flooring.save("boards");brass.save("brass");
}
}
// Letterpress dial and celestial engraving. Hands and constellation lines are separate moving pieces.
void engraving(bool sky){
    auto surface=cairo_image_surface_create(CAIRO_FORMAT_RGB24,1024,1024);
    auto c=cairo_create(surface);
    cairo_translate(c,512,512);
    auto wash=cairo_pattern_create_radial(0,-70,90,0,0,520);
    if(sky){
        cairo_pattern_add_color_stop_rgb(wash,0,.106,.146,.32);
        cairo_pattern_add_color_stop_rgb(wash,.74,.054,.078,.208);
        cairo_pattern_add_color_stop_rgb(wash,1,.18,.095,.245);
    }else{
        cairo_pattern_add_color_stop_rgb(wash,0,.93,.76,.505);
        cairo_pattern_add_color_stop_rgb(wash,.7,1,.90,.72);
        cairo_pattern_add_color_stop_rgb(wash,1,.67,.404,.192);
    }
    cairo_set_source(c,wash);cairo_paint(c);cairo_pattern_destroy(wash);
    auto ink=[&](int hex,double alpha=1){cairo_set_source_rgba(c,(hex>>16)/255.,((hex>>8)&255)/255.,(hex&255)/255.,alpha);};
    auto ring=[&](double x,double y,double r,double width){
        cairo_set_line_width(c,width);cairo_arc(c,x,y,r,0,tau);cairo_stroke(c);
    };
    auto line=[&](double x,double y,double X,double Y,double width){
        cairo_set_line_width(c,width);cairo_move_to(c,x,y);cairo_line_to(c,X,Y);cairo_stroke(c);
    };
    int gold=sky?0xe7bb6e:0x924719,navy=sky?0x8fb7d5:0x211126;
    ink(navy);ring(0,0,496,9);ring(0,0,448,3);ring(0,0,441,1.8);
    ink(gold);ring(0,0,506,3);ring(0,0,486,4);ring(0,0,304,7);ring(0,0,314,3);
    for(int i=0;i<240;i++){
        ink(i%20?navy:gold);
        line(0,-486,0,i%20==0?-449:i%4==0?-462:-479,i%20==0?10:i%4==0?4:2);
        cairo_rotate(c,tau/240);
    }
    const char* hours[]={"XII","I","II","III","IV","V","VI","VII","VIII","IX","X","XI"};
    cairo_select_font_face(c,"Georgia",CAIRO_FONT_SLANT_NORMAL,CAIRO_FONT_WEIGHT_BOLD);
    cairo_set_font_size(c,86);
    for(int i=0;i<12;i++){
        if(!sky){
            cairo_text_extents_t ext;cairo_text_extents(c,hours[i],&ext);
            ink(navy);cairo_move_to(c,-ext.width/2-ext.x_bearing,-377-ext.height/2-ext.y_bearing);cairo_show_text(c,hours[i]);
        }
        ink(gold,.75);
        if(sky){
            ring(0,-382,38,2.8);
            for(int j=-36;j<=36;j++){
                double span=sqrt(36*36-j*j),term=span*cos(i*tau/12);
                if(i>6)line(-span,j-382,term,j-382,1.3);
                else line(term,j-382,span,j-382,1.3);
            }
        }
        ink(sky?navy:gold,sky?.35:.48);
        ring(0,-148,145,2);
        line(0,-58,0,-303,2.5);
        for(int j:{-1,1}){
            line(0,-155,j*29,-190,4);
            line(0,-182,j*42,-229,5);
            line(0,-213,j*29,-245,3);
        }
        cairo_rotate(c,tau/24);
        ink(gold);ring(0,-380,6,5);ring(0,-331,4,4);ring(0,-423,4,4);
        cairo_rotate(c,tau/24);
    }
    ink(gold);ring(0,0,103,4);ring(0,0,95,2);
    if(sky)for(int i=0;i<3300;i++){
        double x=hash(i,342)*1024,y=hash(i,572)*1024;
        ink(0xffefd5,.4+hash(i,4)*.6);
        ring(x,y,1+hash(i,5),1.6);
    }
    cairo_surface_write_to_png(surface,(dir+(sky?"parlour_orrery.png":"parlour_clock.png")).c_str());
    cairo_destroy(c);cairo_surface_destroy(surface);
}
int main(int argc,char**argv){
    if(argc!=2)return 2;
    dir=argv[1];engraving(false);engraving(true);atlas();interiors();
}
