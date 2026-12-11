Shader "StarlightCabaret/Wardrobe/Kitty"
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
                // The bell throws a narrow band of reflected golden light as it rings.
                float a=dot(normalize(i.normal), normalize(i.eye));
                float arc=abs(a)-.58-.24*sin(t*3.2+i.local.y*13);
                float flash=exp2(-140*arc*arc);
                return half4(pigment(i)*(.7+.35*edgeLight(i))+half3(1,.76,.29)*flash,1);
            }
            ENDCG
        }
    }
}
