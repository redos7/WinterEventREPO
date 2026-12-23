// Small lights: a soft round glow that only adds. Colour in the vertices.
Shader "StarlightCabaret/StillGlow"
{
    Properties{_Gain("Gain",Float)=1 [Enum(UnityEngine.Rendering.CompareFunction)]_Test("Test",Float)=4 _Lift("Towards the eye",Float)=0}
    SubShader
    {
        Tags{"Queue"="Transparent+10" "RenderType"="Transparent"}
        Cull Off ZWrite Off ZTest [_Test] Blend One One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float _Gain,_Lift;
            struct v2f{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;};
            v2f vert(appdata_full v)
            {
                v2f o;float3 w=mul(unity_ObjectToWorld,v.vertex).xyz;
                w+=normalize(_WorldSpaceCameraPos-w)*_Lift;
                o.pos=mul(UNITY_MATRIX_VP,float4(w,1));o.uv=v.texcoord.xy*2-1;o.color=v.color;return o;
            }
            float4 frag(v2f i):SV_Target
            {
                float r=dot(i.uv,i.uv);
                float g=saturate(1-r);g*=g;
                return float4(i.color.rgb*i.color.a*g*_Gain,1);
            }
            ENDCG
        }
    }
}
