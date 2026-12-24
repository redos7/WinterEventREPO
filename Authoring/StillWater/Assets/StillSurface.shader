// The water as seen from its own side. What shows through it is the real estate in winter, drawn before it.
Shader "StarlightCabaret/StillSurface"
{
    Properties{_Deep("Deep",Color)=(.012,.030,.060,1) _Ring("Golden ring",Range(0,1))=0}
    SubShader
    {
        Tags{"Queue"="Transparent-60" "RenderType"="Transparent"}
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float4 _Deep;float _Ring;
            float4 _StillSteps[24];                 // world xz, when, how strong
            float4 _StillShine[14],_StillShineGlow[14];
            struct app{float4 vertex:POSITION;float4 color:COLOR;};
            struct v2f{float4 pos:SV_POSITION;float3 world:TEXCOORD0;float3 own:TEXCOORD1;float edge:TEXCOORD2;};
            v2f vert(app v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.world=mul(unity_ObjectToWorld,v.vertex).xyz;o.own=v.vertex.xyz;o.edge=v.color.r;return o;}
            float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
            float noise(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);}
            float swell(float2 p){float t=_Time.y;return noise(p*1.3+float2(t*.21,t*.13))*.6+noise(p*3.1-float2(t*.31,-t*.22))*.3;}
            float4 frag(v2f i):SV_Target
            {
                float2 p=i.own.xz;const float e=.05;
                float a=swell(p);float2 slope=float2(swell(p+float2(e,0))-a,swell(p+float2(0,e))-a)/e*.10;
                float crest=0;
                [loop]for(int k=0;k<24;k++)
                {
                    float age=_Time.y-_StillSteps[k].z;if(_StillSteps[k].w<=0||age>2.6)continue;
                    float2 d=i.world.xz-_StillSteps[k].xy;float r=length(d),w=age*.85;
                    float ring=exp(-pow((r-w)*9,2))*exp(-age*1.5)*_StillSteps[k].w;
                    crest+=ring;slope+=float2(d.x,-d.y)/max(r,.02)*ring*.5;
                }
                float3 n=normalize(float3(-slope.x,1,-slope.y));
                float3 v=normalize(_WorldSpaceCameraPos-i.world);v.yz=-v.yz;      // into its own upright metres
                float facing=saturate(dot(v,n));float f=.03+.97*pow(1-facing,5);
                float3 r=reflect(-v,n);float west=saturate(dot(normalize(r.xz+1e-4),normalize(float2(-.55,-.84)))*.5+.5);
                float3 sky=lerp(lerp(float3(.44,.27,.40),float3(1.2,.60,.27),west*west*west),float3(.075,.09,.25),saturate(r.y*2.0));
                float3 c=lerp(_Deep.rgb,sky,saturate(f*1.6));float alpha=saturate(.10+f*.62);
                float3 shine=0;
                [unroll]for(int q=0;q<14;q++)
                {
                    float3 d=_StillShine[q].xyz-i.world;d.yz=-d.yz;float far=length(d);
                    float s=pow(saturate(dot(r,d/max(far,.01))),260);
                    shine+=_StillShineGlow[q].rgb*s*step(.01,_StillShine[q].w)*2.2;
                }
                float round=length(p/float2(1,.62));
                shine+=float3(1,.62,.2)*_Ring*exp(-pow((round-5.3)*1.7,2));
                shine+=crest*float3(.55,.5,.6)*.5;
                float deep=1-smoothstep(.9,1.35,length(p)+.12*(noise(p*3+_Time.y*.2)-.5));
                c=lerp(c,_Deep.rgb*.6,deep*.85);alpha=lerp(alpha,.93,deep);
                float glint=saturate(max(shine.r,max(shine.g,shine.b)));
                c=lerp(c,shine/max(glint,.001),glint);alpha=max(alpha,glint)*i.edge;
                return float4(c,alpha);
            }
            ENDCG
        }
    }
}
