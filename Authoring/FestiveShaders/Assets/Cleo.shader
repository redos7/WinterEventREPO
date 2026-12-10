Shader "StarlightCabaret/Wardrobe/Cleo"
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
                // Thin nacre on the pearls changes from champagne to frosted mint.
                float fresnel=edgeLight(i);
                float iridescence=.5+.5*cos(5*fresnel+t*1.55+3*i.local.y);
                half3 pearl=lerp(half3(.76,1,.92),half3(1,.9,.74),iridescence);
                return half4(pigment(i)*pearl+.26*fresnel+.085*iridescence,1);
            }
            ENDCG
        }
    }
}
