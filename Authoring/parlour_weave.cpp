// Original woven illustrations for the nine rooms, in EstateParlours.Toy order.
// c++ -std=c++17 -O2 Authoring/parlour_weave.cpp -I/opt/homebrew/include -L/opt/homebrew/lib -lcairo -o /tmp/weave
// /tmp/weave Mod/FestiveSurfaces/parlours.png
#include <cairo/cairo.h>
#include <algorithm>
#include <cmath>
#include <cstdint>
#include <cstdio>
#include <random>

namespace {
constexpr double pi=3.141592653589793;
constexpr int side=640, size=3*side;
constexpr int cream=0xffdf9b, gold=0xd3934c, red=0xc93e40, snow=0xfdf0d7, blue=0x76cddd;
constexpr int field[]={0x163c39,0x711d34,0x611e29,0x18334b,0x181d44,0x733236,0x0e4149,0x183265,0x34234a};
constexpr int shade[]={0x09262c,0x401526,0x381d24,0x0d2032,0x111333,0x441e2d,0x072337,0x0a1940,0x1d1737};
constexpr int leaf[]={0x559478,0xed8e70,0x8cac78,0x469e96,0x7b83d0,0xefa564,0x65b5a3,0x5aa2dc,0xb46b89};
cairo_t* g;
void ink(int c,double a=1) {cairo_set_source_rgba(g, (c>>16)/255.,(c>>8&255)/255.,(c&255)/255.,a);}
void dot(double x,double y,double r,int c){
    ink(c);cairo_arc(g,x,y,r,0,2*pi);cairo_fill(g);
}
void circle(double r,int c,double line){
    ink(c);cairo_arc(g,0,0,r,0,2*pi);cairo_set_line_width(g,line);cairo_stroke(g);
}
void stroke(double x,double y,double a,double b,double w,int c){
    ink(c);cairo_set_line_width(g,w);cairo_move_to(g,x,y);cairo_line_to(g,a,b);cairo_stroke(g);
}
void rect(double x,double y,double w,double h,int c){
    ink(c);cairo_rectangle(g,x,y,w,h);cairo_fill(g);
}
void start(double x,double y,double t=0){
    cairo_save(g);cairo_translate(g,x,y);cairo_rotate(g,t);
}
void end(){cairo_restore(g);}
void star(double x,double y,int n,double r,int c,double inner=.36){
    start(x,y);
    ink(c);
    for(int i=0;i<2*n;i++){
        double a=pi*i/n,rad=r*(i%2?inner:1);
        cairo_line_to(g,rad*sin(a),-rad*cos(a));
    }
    cairo_close_path(g);cairo_fill(g);end();
}
void flake(double x,double y,double r,int c,int n=6){
    start(x,y);
    for(int i=0;i<n;i++){
        cairo_rotate(g,2*pi/n);
        stroke(0,0,0,r,.046*r,c);
        for(auto k:{1,-1})for(double t:{.41,.65})
            stroke(0,r*t,k*r*.17,r*(t+.16),.038*r,c);
        dot(0,.92*r,.052*r,c);
    }
    star(0,0,n,.35*r,c,.7);end();
}
void sprig(double x,double y,double a,int c){
    start(x,y,a);
    stroke(0,0,0,-50,2,c);
    for(int i=0;i<5;i++)for(auto k:{1,-1}){
        double t=-i*8;
        stroke(0,t,k*(17-2*i),t-16,4,c);
    }
    dot(0,0,5,red);dot(7,4,4,red);dot(-7,4,4,red);end();
}
void picture(int id,int bg,int accent){
    // Folk silhouettes under a stitched evergreen arch.
    switch(id){
        case 0: // Hart, branching antlers
            for(int k:{-1,1}){
                stroke(0,5,k*47,-20,11,cream); stroke(k*47,-20,k*85,-91,8,cream);
                stroke(k*62,-51,k*104,-60,7,cream);stroke(k*41,-17,k*45,-79,7,cream);
                stroke(k*78,-26,k*110,-36,6,cream);stroke(k*65,-51,k*80,-26,6,cream);
                stroke(k*90,-58,k*103,-80,5,cream);
                stroke(k*14,29,k*61,14,19,gold);
            }
            dot(0,43,40,cream);dot(0,68,27,cream);
            for(int k:{-1,1})dot(k*18,41,5,bg);
            dot(0,67,13,red);star(0,-62,8,27,cream);break;
        case 1: // Parcels
            for(int k:{-1,1}){
                start(k*37,-61,k*.62);cairo_scale(g,1.45,.74);circle(25,cream,9);end();
            }
            rect(-76,-14,152,102,accent);rect(-89,-41,178,37,cream);
            rect(-17,-43,34,131,gold);dot(0,-47,16,gold);
            for(int k:{-1,1})flake(k*46,37,24,snow);
            break;
        case 2: // Winter spice
            start(62,22);circle(31,gold,14);end();
            rect(-81,-14,141,80,cream);rect(-74,64,126,14,gold);
            rect(-94,85,183,7,cream);flake(-11,27,34,red);
            for(int j=-1;j<=1;j++){
                ink(gold);cairo_set_line_width(g,6);cairo_move_to(g,-12+j*33,-34);
                cairo_rel_curve_to(g,38,-31,-37,-40,0,-72);cairo_stroke(g);
            }
            break;
        case 3: // Air mail
            for(int k:{-1,1})for(int j=0;j<4;j++)
                stroke(k*50,26-j*16,k*(84+12*j),29-j*27,11,accent);
            rect(-66,-36,132,93,cream);
            for(int k:{-1,1})stroke(0,19,k*65,-36,6,gold);
            dot(0,19,16,red);star(0,19,6,11,cream);star(0,-78,4,20,snow);break;
        case 4: // Armillary sphere
            for(int k=0;k<3;k++){
                start(0,0,k*pi/3);
                cairo_scale(g,1,.32);circle(110,cream,5);dot(87,68,13,snow);end();
            }
            star(0,0,12,58,gold,.41);dot(0,0,22,cream);break;
        case 5: // Mountain pass
            for(int i=0;i<3;i++){
                start(i==0?-62:i==1?65:0,i<2?43:30);double h=i==2?110:70;
                ink(i==2?accent:gold);cairo_move_to(g,-.76*h,0);cairo_line_to(g,0,-h);cairo_line_to(g,.76*h,0);cairo_fill(g);
                ink(cream);cairo_move_to(g,-.34*h,-.57*h);cairo_line_to(g,0,-h);cairo_line_to(g,.34*h,-.57*h);
                cairo_line_to(g,.11*h,-.66*h);cairo_line_to(g,-.08*h,-.55*h);cairo_fill(g);end();
            }
            for(int k=0;k<3;k++)rect(-71+k*17,57+13*k,142-34*k,4,cream);
            star(-61,-70,8,22,cream);break;
        case 6: // Locomotive
            rect(-98,-9,133,46,gold);rect(15,-62,72,99,cream);rect(29,-48,44,33,bg);
            rect(4,-71,94,9,gold);rect(-74,-43,21,52,cream);rect(-81,-46,35,13,gold);
            for(int i=0;i<4;i++){start(-70+i*43,48);dot(0,0,19,bg);circle(16,cream,4);dot(0,0,5,accent);end();}
            for(int i=0;i<3;i++)star(-67+i*23,-65-11*i,6,9+i*3,snow);
            stroke(-106,73,106,73,5,cream);break;
        case 7: flake(0,0,117,blue,8);flake(0,0,71,snow,8);break;
        case 8:
            circle(92,gold,6);
            for(int k=0;k<10;k++){
                cairo_rotate(g,pi/5);stroke(0,0,0,91,4,cream);
                dot(0,92,16,accent);star(0,92,5,12,snow);
            }
            star(0,0,10,37,cream);break;
    }
}
void tile(int id){
    int bg=field[id],dark=shade[id],light=leaf[id];
    rect(-320,-320,640,640,dark);
    rect(-262,-262,524,524,bg);
    for(int k=0;k<4;k++){
        cairo_rotate(g,pi*.5);
        for(int j=0;j<4;j++){
            double r=303-14*j;stroke(-r,r,r,r,j==0?5:2,j==2?light:gold);
        }
        for(int j=-5;j<=5;j++){
            star(j*49,282,4,j%2?16:11,j%2?cream:light,.55);
            dot(j*49,282,3,dark);

        }
        flake(281,281,23,cream);
        flake(195,195,51,light,8);
        for(int j=-2;j<=2;j++)star(j*60,229,4,10,gold);

    }
    dot(0,0,182,dark);circle(183,gold,4);
    for(int i=0;i<24;i++){
        double a=i*pi/12;
        start(161*cos(a),161*sin(a),a);
        star(0,0,4,i%2?8:15,i%2?cream:light,.47);end();
    }
    circle(139,gold,2);picture(id,dark,light);
}
}
int main(int argc,char**argv){
    if(argc!=2)return 2;
    auto* atlas=cairo_image_surface_create(CAIRO_FORMAT_RGB24,size,size);
    g=cairo_create(atlas);cairo_set_line_cap(g,CAIRO_LINE_CAP_ROUND);
    for(int i=0;i<9;i++){
        start((i%3+.5)*side,(i/3+.5)*side);tile(i);end();
    }
    cairo_surface_flush(atlas);
    auto* pixels=cairo_image_surface_get_data(atlas);
    std::mt19937 rng(1901);
    for(int y=0;y<size;y++)for(int x=0;x<size;x++){
        double f=.93+.024*sin(y*2.14)+.021*cos(x*2.5+y*.92)+.019*((rng()%201)/100.-1);
        f*=1-.16*std::pow(std::max(std::abs(x%side-320),std::abs(y%side-320))/320.,3.);
        auto* p=pixels+y*cairo_image_surface_get_stride(atlas)+4*x;
        for(int j=0;j<3;j++)p[j]=static_cast<unsigned char>(p[j]*f);
    }
    cairo_surface_mark_dirty(atlas);
    int result=cairo_surface_write_to_png(atlas,argv[1]);
    if(result)std::fprintf(stderr,"%s\n",cairo_status_to_string(cairo_status_t(result)));
    cairo_destroy(g);cairo_surface_destroy(atlas);return result;
}
