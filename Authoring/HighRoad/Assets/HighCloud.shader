// A cloud one may stand on: many soft rounds that melt into one another, lit by the moon from above and by the light below.
Shader "StarlightCabaret/HighCloud"
{
    Properties{_Show("Show",Range(0,1))=1}
    SubShader
    {
        Tags{"Queue"="Transparent-10" "RenderType"="Transparent"}
        Pass
        {
            ZWrite Off Cull Back Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "HighLight.cginc"
            float _Show;
            struct a2v{float4 vertex:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;};
            struct v2f{float4 pos:SV_POSITION;float3 n:TEXCOORD0;float3 w:TEXCOORD1;float2 uv:TEXCOORD2;};
            v2f vert(a2v v){v2f o;o.w=mul(unity_ObjectToWorld,v.vertex).xyz;o.n=UnityObjectToWorldNormal(v.normal);o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv;return o;}
            float4 frag(v2f i):SV_Target
            {
                float t=_Time.y;float3 n=normalize(i.n),e=_WorldSpaceCameraPos-i.w;float far=length(e);e/=far;
                float wisp=fbm(i.w.xz*1.1+float2(t*.05,i.w.y*1.3)),wisp2=fbm(i.w.xy*1.7-t*.04+i.w.z);
                float face=saturate(dot(n,e));
                // uv.x 1: the level top, which fades to its rim; 0: a round
                float a=lerp(smoothstep(.02,.85,face-.30*(wisp-.35))*.62,smoothstep(0,.35,i.uv.y+(wisp-.5)*.35)*.94,i.uv.x);
                a*=smoothstep(.15,1.6,far);
                float lit=saturate(n.y*.55+.5);
                float3 c=lerp(float3(.20,.26,.46),float3(.80,.88,1.02),lit*lit*(.72+.45*wisp2));
                c+=aurora(i.w.x*1.3+i.w.z,t,.35)*(.10+.34*(1-lit));
                return float4(c*.92,a*_Show);
            }
            ENDCG
        }
    }
}
