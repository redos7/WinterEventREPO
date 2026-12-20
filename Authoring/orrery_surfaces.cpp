// Build with c++ -O3 -std=c++17 orrery_surfaces.cpp -lpng -o orbits
// ./orbits ../Mod/SkyArt   (no external imagery, linear interpolation in display RGB)
#include <algorithm>
#include <cmath>
#include <cstdint>
#include <string>
#include <vector>
#include <png.h>

using namespace std;
constexpr double pi=3.141592653589793;
struct V {
    double x,y,z;
    V operator+(V p) const {return {x+p.x,y+p.y,z+p.z};}
    V operator*(double f) const {return {x*f,y*f,z*f};}
    double dot(V p) const {return x*p.x+y*p.y+z*p.z;}
};
double sat(double x){return clamp(x,0.,1.);}
double smooth(double x){x=sat(x);return x*x*(3-2*x);}
V mix(V a,V b,double f){return a+(b+a*(-1))*sat(f);}
double noise(V p){
    int x=floor(p.x),y=floor(p.y),z=floor(p.z);
    double a=smooth(p.x-x),b=smooth(p.y-y),c=smooth(p.z-z),v=0;
    for(int i=0;i<=1;i++)for(int j=0;j<=1;j++)for(int k=0;k<=1;k++){
        uint32_t h=(x+i)*4219347u+(y+j)*659423u+(z+k)*3011911u;
        h^=h>>16;h*=0x7feb352du;h^=h>>15;h*=0x846ca68bu;h^=h>>16;
        v+=(i?a:1-a)*(j?b:1-b)*(k?c:1-c)*(2.*h/4294967295.-1);
    }
    return v;
}
double field(V n,double frequency){
    double a=.62,r=0;
    for(int i=0;i<6;i++,a*=.55,frequency*=2.07)r+=noise(n*frequency)*a;
    return r;
}
V surface(double longitude,double latitude){
    return {sin(longitude)*cos(latitude),sin(latitude),-cos(longitude)*cos(latitude)};
}
V frost(V n){
    double d=field(n,3.7),f=field(n,13),l=abs(n.y+n.x*.19);
    double shelf=l+.54*d+.15*f;
    V c=mix({13,48,137},{18,211,235},.27+shelf*.6+f*.5);
    c=mix(c,{109,241,254},smooth((shelf-.52)*10));
    c=mix(c,{246,255,248},smooth((shelf-.64)*27)*(.91+.35*f));
    double fault=abs(field(n+V{d,.2*f,d}*.12,6)+.2*f);
    return c+V{65,115,111}*(smooth(1-fault*35)*smooth(.71-shelf))
            +V{92,119,169}*(.31*smooth((f+.1)*2.8));
}
V jovian(V n){
    // Shear the cloud belts into a vortex on the lit side.
    double lat=n.y*.946-n.x*.323,dx=(n.x+.28)*.76,dy=(lat-.33)*1.57;
    double r=sqrt(dx*dx+dy*dy)+.024*field(n,18),spin=3.6*exp(-r*r*21);
    double w=lat+(dy*(cos(spin)-1)+dx*sin(spin))*.59*smooth(-n.z*4);
    double f=field(n+V{0,w*3,0},6);
    w+=.045*field(n,4)+.019*f;
    double bands=.45+.3*sin(w*15+.6*sin(w*8))+.12*sin(w*71)+.094*sin(w*187)+.22*f;
    V c=mix({128,30,37},{255,103,44},bands*1.34);
    c=mix(c,{255,218,133},smooth((bands-.56)*2.9));
    if(n.z<0)c=mix(c,mix({190,46,27},{255,194,94},smooth((r-.084)*20)),smooth((.17-r)*37));
    // Shadow under the inner ring.
    return c*(1-.25*smooth(1-abs((lat+.32+n.z*.17)*19)));
}
struct Basin{V pos;double radius;};
vector<Basin> basins;
V luna(V n){
    double rough=field(n,12),m=field(n,3.6)+.19*rough;
    V c=mix({121,112,128},{242,222,177},smooth((m+.36)*4.1))*(1+.17*rough);
    // Give each crater a recessed bowl, a sunward lip and faint ejecta rays.
    for(auto b:basins){
        double d=2*(1-n.dot(b.pos))/(b.radius*b.radius);
        if(d>3.7)continue;
        double t=sqrt(max(d,0.))+.053*rough;
        V off=(n+b.pos*(-1))*(1/b.radius);
        double sun=(-off.x+off.y)*.7;
        double rim=smooth(1-abs(t-1.)*5);
        double ray=pow(abs(sin(atan2(off.y,off.x)*18+rough*7)),14)*smooth(2-t);
        c=c*(1+(.31+.34*sun)*rim+.086*ray-smooth((.98-t)*9)*(.32+.55*sun));
    }
    return c;
}
V paint(int i,V n){
    V base=i==0?frost(n):i==1?jovian(n):luna(n);
    double light=n.dot({-.52,.66,-.55});
    double rim=pow(1-abs(n.z),3.2);
    V edge=i==0?V{105,209,255}:i==1?V{255,136,56}:V{211,192,172};
    V shade=mix(V{17,19,53}+base*.12,base*1.09,smooth((light+.39)*.83));
    shade=shade+V{35,45,85}*(pow(1-sat(light+.72),2));
    double glint=pow(sat(n.dot({-.301,.367,-.88})),i==0?42:18);
    V lit=shade+edge*(rim*(.36+.32*sat(light)))+V{87,74,50}*(glint*(i==0?.7:i==1?.37:.18));
    // Compress only the highlights so the polar cap retains its blue shadows.
    auto film=[](double t){return t<202?t:255-53*exp((202-t)/53);};
    return {film(lit.x),film(lit.y),film(lit.z)};
}

int main(int argc,char**argv){
    if(argc!=2)return 2;
    basins={{surface(-.52,.21),.215},{surface(.22,-.35),.172},{surface(.51,.37),.134},{surface(-.30,-.56),.094}};
    uint32_t seed=9642;
    auto random01=[&](){seed=seed*1664525u+1013904223u;return seed/4294967296.;};
    for(int i=0;i<490;i++){
        V n=surface((random01()*2-1)*pi,asin(random01()*2-1));
        double r=.013+.13*pow(random01(),3.)*exp(-i*.007);
        bool ok=true;
        for(auto b:basins)if(2*(1-n.dot(b.pos))<pow(b.radius+r,2)){ok=false;break;}
        if(ok)basins.push_back({n,r});
    }
    constexpr int w=768,h=w/2;
    vector<unsigned char> pixels(w*h*3);
    for(int i=0;i<3;i++){
        int dest=0;
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            V rgb{};
            for(double u:{.25,.75})for(double v:{.25,.75})
                rgb=rgb+paint(i,surface(((x+u)/w-.5)*2*pi,(.5-(y+v)/h)*pi))*.25;
            for(auto c:{rgb.x,rgb.y,rgb.z})pixels[dest++]=round(clamp(c,0.,255.));
        }
        png_image image{};
        image.version=PNG_IMAGE_VERSION;image.width=w;image.height=h;image.format=PNG_FORMAT_RGB;
        auto path=string(argv[1])+"/Orbit"+to_string(i)+".png";
        if(!png_image_write_to_file(&image,path.c_str(),0,pixels.data(),0,nullptr))return 1;
    }
}
