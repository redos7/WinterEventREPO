Shader "StarlightCabaret/Wardrobe/Belle"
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
                // Bulbs switch on in groups of three around the carousel canopy.
                float a=atan2(i.local.x,i.local.z+.00001);
                float index=floor((a+3.141593)*3.81972);
                float chase=.5+.5*cos((index-floor(t*7))*1.047198);
                float filament=.56+.53*chase*chase;
                return half4(pigment(i)*filament+half3(.65,.44,.22)*pow(chase,6),1);
            }
            ENDCG
        }
    }
}
