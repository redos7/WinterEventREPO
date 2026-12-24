// Fine drawing with light. uv2.x says what: 0 a line (uv.x across -1..1, uv.y metres along, uv2.y how long it is), 1 a star's setting in the
// floor (uv the square), 2 a dotted way from star to star, 3 rings going out over the snow, 4 the pale breath about a figure,
// 5 a petal of the flower in the middle, 6 a fine thread. colour: its light; alpha: how warm, or how far it has come.
Shader "StarlightCabaret/HighThread"
{
    Properties{_Show("Show",Range(0,4))=1 _Size("Size",Float)=1}
    SubShader
    {
        Tags{"Queue"="Transparent+34" "RenderType"="Transparent"}
        Cull Off ZWrite Off Blend One One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "HighLight.cginc"
            float _Show,_Size;
            struct a2v{float4 vertex:POSITION;float2 uv:TEXCOORD0;float2 uv2:TEXCOORD1;float4 color:COLOR;};
            struct v2f{float4 pos:SV_POSITION;float4 uv:TEXCOORD0;float4 color:COLOR;};
            v2f vert(a2v v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=float4(v.uv,v.uv2);o.color=v.color;return o;}
            float line_(float d,float w){return exp(-d*d/(w*w));}
            // How far a star with n straight-edged points reaches at an angle.
            float spike(float a,float n,float R,float r){float b=3.14159/n;a=abs(frac(a/(2*b)+.5)-.5)*2*b;return r*sin(b)*R/max(r*sin(b)*cos(a)+(R-r*cos(b))*sin(a),.001);}
            float bar(float2 p,float2 a,float2 b){float2 d=b-a,q=p-a;return length(q-d*saturate(dot(q,d)/dot(d,d)));}
            float4 frag(v2f i):SV_Target
            {
                float t=_Time.y;float2 p=i.uv.xy;float kind=i.uv.z,warm=i.color.a;float3 c=i.color.rgb;float v=0,white=0;
                if(kind<.5)
                {
                    // Thin at its middle, held by the stars at both ends; a slow shimmer goes along it.
                    float s=p.y/_Size,l=i.uv.w/_Size,mid=saturate(min(s,l-s)/max(l*.5,.01)),u=abs(p.x);
                    float slow=noise(float2(s*1.1-t*.35,3.7+l)),slower=noise(float2(s*.35+t*.12,l*3));
                    float w=lerp(.34,.10,sqrt(mid))*(.7+.6*slower);
                    v=line_(u,w)*(.30+.85*slow*slow)+.26*exp(-u*4.0)*(.4+1.0*slower)*(1-u);white=line_(u,w*.5)*(.10+.75*slow*slow);
                    float b=frac(s*.28-t*.10);v+=line_(u,.16)*exp(-pow((b-.5)*16,2))*1.0;
                    float ends=saturate(min(s,l-s)*3+.15);
                    // In the sky it is far and thin: a breath of colour that comes and goes between its stars, never a drawn stroke.
                    float sky=saturate(_Size-3),ebb=.25+.75*smoothstep(.25,.75,noise(float2(s*.8-t*.16,l*7+3)));
                    v=lerp(v,(exp(-u*u*26)*.50+exp(-u*3.6)*(1-u)*.42)*ebb*lerp(1,.62,mid),sky);white*=lerp(1,.10*ebb,sky);v*=ends;white*=ends;
                }
                else if(kind<1.5)
                {
                    float r=length(p),a=atan2(p.x,p.y);
                    // Eight cut points, a fine ring round them. Empty it is an engraving; stood on, the ring fills with light and the feet stay free.
                    float reach=max(spike(a,4,.70,.15),spike(a+.7854,4,.44,.17));
                    float star=(1-smoothstep(reach-.03,reach+.01,r)),cut=line_(r-reach,.018)+.6*star*line_(sin(a*4)*r,.014);
                    float ring=line_(r-.80,.016+.030*warm),outer=line_(r-.90,.010);
                    float beat=.5+.5*sin(t*1.1-i.uv.w*.70);beat*=beat;
                    float wave=frac(t*.22+i.uv.w*.083);wave=line_(r-lerp(.25,.80,wave),.05)*(1-wave)*wave*3;
                    v=star*(.13+.16*beat)*(1-.75*warm)+cut*(.40+.35*beat)+ring*(.42+.45*beat+1.35*warm)+outer*.25+wave*(1-warm)*.45;
                    v+=warm*(.30*smoothstep(.30,.80,r)*(1-smoothstep(.80,1,r))+.55*line_(r-.80-.05*sin(a*8+t*1.4),.055));
                    white=ring*warm*.6+cut*.12;
                }
                else if(kind<2.5)
                {
                    float s=p.y,l=i.uv.w,d=frac(s*2.6-t*.9*warm)-.5;float2 q=float2(p.x*.16,d/2.6);
                    float bead=exp(-dot(q,q)*620);float go=frac(t*.33);float near=exp(-pow((s/l-go*1.25+.1)*4.5,2));
                    v=bead*(.22+1.1*near)*saturate(min(s,l-s)*2.5);white=v*.4;
                }
                else if(kind<3.5)
                {
                    // uv: metres from the middle; colour.a: how old the touch is (1: long past, a quiet slow beat remains)
                    float r=length(p),age=warm;float first=(1-smoothstep(.55,1,age))*line_(r-age*4.6,.30+.5*age)*1.5;
                    float w1=frac(t*.20),w2=frac(t*.20+.5);
                    float calm=(line_(r-w1*3.2,.16)*(1-w1)*w1+line_(r-w2*3.2,.16)*(1-w2)*w2)*1.5+.34*exp(-r*r*.42);
                    float grain=noise(p*5+t*.2);v=(first+calm)*(.65+.7*grain)*(1-smoothstep(3.6,4.6,r));white=first*.25;
                }
                else if(kind<4.5)
                {
                    float u=abs(p.x),s=p.y/_Size;float f=fbm2(float2(p.x*1.6+t*.03,s*.55-t*.05)+i.uv.w);
                    float side=(1-u);side*=side;v=(side*smoothstep(.26,.72,f)*1.15+side*side*.20)*warm;
                }
                else if(kind<5.5)
                {
                    // An arm of a snow crystal: a stem, twigs in pairs, a cut stone at its end.
                    float2 q=float2(abs(p.x)*.62,p.y*1.52);
                    float d=min(bar(q,float2(0,.05),float2(0,1.10)),min(bar(q,float2(0,.42),float2(.19,.60)),bar(q,float2(0,.70),float2(.24,.93))));d=min(d,bar(q,float2(0,.22),float2(.10,.31)));
                    float gem=q.x*1.7+abs(q.y-1.27)-.17,cut=line_(d,.016)+line_(gem,.018),soft=exp(-d*15)+exp(-max(gem,0)*13);
                    v=cut*(.34+.55*warm)+soft*(.03+.34*warm*(.75+.25*sin(t*.8+i.uv.w)))+(1-smoothstep(-.02,.01,gem))*(.06+.26*warm);v*=smoothstep(0,.04,p.y)*(1-smoothstep(.94,1,p.y));white=cut*warm*.16;
                }
                else {float u=abs(p.x);v=line_(u,.42)*warm*(.45+.55*noise(float2(p.y*1.3-t*1.4,i.uv.w)));white=v*.3;}
                return float4((c*v+lerp(c,1,.6)*white)*_Show,0);
            }
            ENDCG
        }
    }
}
