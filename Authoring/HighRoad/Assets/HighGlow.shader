// Soft lights facing the eye. vertex: the middle; uv: the corner; uv2.x: half its size; colour: its light, alpha how much of a star it is.
Shader "StarlightCabaret/HighGlow"
{
    Properties{_Show("Show",Range(0,1))=1 _Twinkle("Twinkle",Range(0,1))=.4}
    SubShader
    {
        Tags{"Queue"="Transparent+40" "RenderType"="Transparent"}
        Cull Off ZWrite Off Blend One One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float _Show,_Twinkle;
            struct a2v{float4 vertex:POSITION;float2 uv:TEXCOORD0;float2 uv2:TEXCOORD1;float4 color:COLOR;};
            struct v2f{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;};
            v2f vert(a2v v)
            {
                v2f o;float4 w=mul(UNITY_MATRIX_V,mul(unity_ObjectToWorld,float4(v.vertex.xyz,1)));
                float beat=1+_Twinkle*.28*sin(_Time.y*(1.1+frac(v.vertex.x*3.7))+v.vertex.z*5);
                w.xy+=v.uv*v.uv2.x;w.xyz-=normalize(w.xyz)*min(v.uv2.x*.8,-w.z*.4);o.pos=mul(UNITY_MATRIX_P,w);o.uv=v.uv;o.color=float4(v.color.rgb*beat,v.color.a);return o;
            }
            float4 frag(v2f i):SV_Target
            {
                float r=length(i.uv);float soft=pow(saturate(1-r),2.4),heart=exp(-r*r*46);
                float2 q=abs(i.uv);float cross=(exp(-q.y*42)*pow(saturate(1-q.x),3)+exp(-q.x*42)*pow(saturate(1-q.y),3));
                float3 c=i.color.rgb*(soft*.42+heart*1.1)+heart*.55*Luminance(i.color.rgb)+i.color.rgb*cross*i.color.a*.8;
                return float4(c*_Show,0);
            }
            ENDCG
        }
    }
}
