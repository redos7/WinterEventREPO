// Ice with a light inside it. colour.a: how much of that light a part holds.
Shader "StarlightCabaret/HighIce"
{
    Properties{_Show("Show",Range(0,1))=1 _Glow("Glow",Range(0,2))=1}
    SubShader
    {
        Tags{"Queue"="Transparent-5" "RenderType"="Transparent"}
        ZWrite On Cull Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "HighLight.cginc"
            float _Show,_Glow;
            struct a2v{float4 vertex:POSITION;float3 normal:NORMAL;float4 color:COLOR;};
            struct v2f{float4 pos:SV_POSITION;float3 n:TEXCOORD0;float3 w:TEXCOORD1;float4 color:COLOR;};
            v2f vert(a2v v){v2f o;o.w=mul(unity_ObjectToWorld,v.vertex).xyz;o.n=UnityObjectToWorldNormal(v.normal);o.pos=UnityObjectToClipPos(v.vertex);o.color=v.color;return o;}
            float4 frag(v2f i):SV_Target
            {
                float t=_Time.y;float3 e=normalize(_WorldSpaceCameraPos-i.w),n=normalize(i.n);if(dot(n,e)<0)n=-n;
                float crack=fbm(i.w.xy*1.7+i.w.z*1.1),vein=smoothstep(.47,.5,crack)*(1-smoothstep(.5,.53,crack));
                n=normalize(n+(crack-.5)*.35);
                float rim=pow(1-saturate(dot(n,e)),2.6),moon=pow(saturate(dot(reflect(-e,n),normalize(float3(-.35,.78,.42)))),28);
                float3 a=aurora(i.w.x*2+i.w.z*2,t,.25+.5*frac(i.w.y*.06));
                float inner=.5+.5*sin(i.w.y*1.7-t*.5+crack*5);
                float3 c=i.color.rgb*(.20+.22*saturate(n.y))+a*(.16+.85*rim)+moon*.9+vein*float3(.35,.5,.55);
                c+=i.color.rgb*i.color.a*_Glow*(.62+.38*inner)*1.5;
                return float4(c,_Show*saturate(.34+.55*rim+.45*i.color.a+vein*.25));
            }
            ENDCG
        }
    }
}
