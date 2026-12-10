Shader "StarlightCabaret/Wardrobe/Ruby"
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
                // A spotlight breaks up into facet reflections as the stones turn.
                float3 n=normalize(i.normal);
                float3 l=normalize(float3(sin(2.4*t),.48,cos(2.4*t)));
                float spot=pow(saturate(dot(reflect(-normalize(i.eye),n),l)),13);
                float fire=pow(saturate(.5+.5*cos(24*i.local.x-5*t+8*n.y)),6);
                return half4(pigment(i)*(.77+.34*fire)+half3(1,.82,.64)*(spot+.32*fire),1);
            }
            ENDCG
        }
    }
}
