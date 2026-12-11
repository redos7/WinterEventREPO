Shader "StarlightCabaret/Wardrobe/Nyx"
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
                // Discrete equalizer rows, alternating between the two hair colours.
                float row=floor(i.local.y*61);
                float stepTime=floor(t*9);
                float sweep=frac((row+stepTime)/13);
                float band=1-smoothstep(.03,.32,abs(sweep-.5));
                float hue=step(.5,frac(stepTime/32+.55*sign(i.local.x)));
                half3 led=lerp(half3(.11,.91,1),half3(1,.08,.53),hue);
                return half4(pigment(i)*(.67+.32*band)+led*band*.67+.13*edgeLight(i),1);
            }
            ENDCG
        }
    }
}
