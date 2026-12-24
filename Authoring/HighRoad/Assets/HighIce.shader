// Cut ice with a light inside it. colour.a: how much of that light a part holds. uv: -1..1 over each cut face, so that its edges can
// catch the light; uv2.x 1: a thin pane with frost grown on it (uv is then its place in the frost).
Shader "StarlightCabaret/HighIce"
{
    Properties{_Show("Show",Range(0,1))=1 _Glow("Glow",Range(0,2))=1}
    SubShader
    {
        Tags{"Queue"="Transparent-5" "RenderType"="Transparent"}
        ZWrite On Cull Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "HighLight.cginc"
            float _Show,_Glow;sampler2D _HighFrost;
            struct a2v{float4 vertex:POSITION;float3 normal:NORMAL;float4 color:COLOR;float2 uv:TEXCOORD0;float2 uv2:TEXCOORD1;};
            struct v2f{float4 pos:SV_POSITION;float3 n:TEXCOORD0;float3 w:TEXCOORD1;float3 uv:TEXCOORD2;float4 color:COLOR;};
            v2f vert(a2v v){v2f o;o.w=mul(unity_ObjectToWorld,v.vertex).xyz;o.n=UnityObjectToWorldNormal(v.normal);o.pos=UnityObjectToClipPos(v.vertex);o.color=v.color;o.uv=float3(v.uv,v.uv2.x);return o;}
            float4 frag(v2f i):SV_Target
            {
                float t=_Time.y;float3 e=normalize(_WorldSpaceCameraPos-i.w),n=normalize(i.n);if(dot(n,e)<0)n=-n;
                [branch]if(i.uv.z>.5)
                {
                    float f=tex2D(_HighFrost,i.uv.xy).r;float rim=1-saturate(abs(dot(n,e)));rim*=rim;
                    float3 g=lerp(float3(.55,.80,1),aurora(i.w.x*2+i.w.y*3,t,.6),.35);
                    float glint=pow(saturate(dot(reflect(-e,normalize(n+(f-.5)*.35)),float3(-.35,.55,.76))),18);
                    float3 c=g*(.06+f*(.42+.35*_Glow))+heaven(reflect(-e,n),t)*(.12+.5*rim)+glint*f*.6;
                    float a=.07+.42*f+.2*rim;a*=i.color.a;
                    clip(a*_Show-.012);return float4(c*i.color.a*_Show,a*_Show);
                }
                float2 b=abs(i.uv.xy);float edge=smoothstep(.72,.98,b.x),grow=noise(i.w.xy*2.3+i.w.z*1.7);
                n=normalize(n+(grow-.5)*.16);
                float f0=1-saturate(dot(n,e)),fres=.05+.95*f0*f0*f0*f0;
                float3 deep=refract(-e,n,.76),back=heaven(reflect(-e,n),t);
                // What one sees in it: the sky bent through it, and pale veils that hang at some depth under its face.
                float3 in_=i.w+deep*.34;float veil=fbm2(in_.xy*float2(1.7,.55)+in_.z*1.3),core=fbm2((i.w+deep*.12).zy*float2(5.2,1.6)+i.w.x*3.1);
                float3 c=heaven(deep,t)*float3(.72,.96,1.02)*.85+back*fres*1.25;
                c+=float3(.30,.52,.62)*smoothstep(.52,.80,veil)*.42+float3(.7,.9,1)*smoothstep(.70,.86,core)*.10;
                c+=lerp(i.color.rgb,1,.35)*edge*(.26+.38*_Glow*i.color.a);
                float moon=pow(saturate(dot(reflect(-e,n),normalize(float3(-.30,.52,.80)))),42);c+=float3(.85,.95,1)*moon*1.1;
                float breath=.80+.20*sin(i.w.y*1.1-t*.5+veil*4);
                c+=i.color.rgb*i.color.a*_Glow*breath*(.62+.6*(1-f0));
                float a=saturate(.44+.45*fres+.30*i.color.a+.22*smoothstep(.45,.8,veil)+edge*.25);
                return float4(c*a*_Show,a*_Show);
            }
            ENDCG
        }
    }
}
