Shader "StarlightCabaret/Wardrobe/Pixie"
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
                // A double heartbeat runs along the marquee, leaving the letters readable.
                float beat=frac(t*.73-.19*i.local.x);
                float pulse=exp2(-240*(beat-.23)*(beat-.23))+.69*exp2(-250*(beat-.47)*(beat-.47));
                float chase=.5+.5*cos(37*i.local.x+13*i.local.y-t*6);
                return half4(pigment(i)*(.8+.27*chase)+half3(1,.49,.66)*pulse*.64,1);
            }
            ENDCG
        }
    }
}
