Shader "StarlightCabaret/Wardrobe/Marta"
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
                // Independent warm pulses on the pin lights, like candle flames.
                float seed=dot(i.local,float3(12.7,5.3,8.4));
                float fire=.54+.20*sin(4*t+seed)+.13*sin(8.4*t-seed)+.078*sin(t*15+seed);
                half3 warmth=lerp(half3(1,.44,.16),half3(1,.96,.74),fire);
                return half4(pigment(i)*warmth*(.70+fire*.6)+half3(.23,.14,.02)*fire,1);
            }
            ENDCG
        }
    }
}
