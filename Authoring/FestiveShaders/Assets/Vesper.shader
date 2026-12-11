Shader "StarlightCabaret/Wardrobe/Vesper"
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
                // The curtains run along both wings and climb the skirt in waves.
                half3 dye=tex2D(_MainTex,i.uv).rgb;
                if (dye.b < dye.g)
                    return half4(dye*(.92+.08*cos(t*2.3))+.21*edgeLight(i),1);
                float x=abs(i.local.x)*14+i.local.z*6;
                float curtain=sin(x-t*1.7+sin(x*.57+t));
                float y=i.local.y*12+curtain*1.8+t*1.3;
                half3 aurora=lerp(half3(.25,.98,.9),half3(.81,.35,1),.5+.5*sin(y));
                half3 color=lerp(aurora,pigment(i),.36);
                return half4(color*(.82+.19*curtain)+half3(.3,.48,.7)*edgeLight(i),1);
            }
            ENDCG
        }
    }
}
