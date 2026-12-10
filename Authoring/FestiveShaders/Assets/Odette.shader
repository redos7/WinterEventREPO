Shader "StarlightCabaret/Wardrobe/Odette"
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
                // A pair of intersecting ripples casts caustics onto cut ice.
                float2 p=i.local.xy*43+i.local.z*float2(13,-7);
                float wave=sin(p.x+sin(p.y+t)+t*1.6)+cos(p.y*1.4-t*1.3);
                float ray=1-smoothstep(.03,.39,abs(wave));
                half3 ice=pigment(i)*(.67+.2*sin(t*1.8+p.y*.24));
                return half4(ice+half3(.78,.95,1)*(.65*edgeLight(i)+.57*ray),1);
            }
            ENDCG
        }
    }
}
