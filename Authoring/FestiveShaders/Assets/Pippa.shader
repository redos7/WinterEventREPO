Shader "StarlightCabaret/Wardrobe/Pippa"
{
    Properties
    {
        _MainTex ("Lamp palette", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _CabaretTime ("Unscaled time", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Geometry+10" "RenderType"="Opaque" }
        Cull Off ZWrite Off ZTest LEqual Offset -1, -1
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "WardrobeLighting.cginc"
            half4 frag(Varyings i) : SV_Target
            {
                float t=_CabaretTime;
                // Glints travel diagonally along the embroidered sugar crystals.
                float d=dot(i.local,float3(1,.56,.31))-.97*(frac(t*.43)-.5);
                float glint=exp2(-720*d*d);
                float pearl=.5+.5*sin(i.local.y*42+i.local.z*11+t*3.1);
                half3 silk=lerp(half3(.68,.38,.94),half3(1,.84,.95),pearl);
                return half4(pigment(i)*silk+glint*half3(.84,.93,1)+edgeLight(i)*.18,1);
            }
            ENDCG
        }
    }
}
