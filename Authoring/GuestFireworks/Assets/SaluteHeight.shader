// Heights of whatever stands there, drawn once from above.
Shader "StarlightCabaret/SaluteHeight"
{
    CGINCLUDE
    #include "UnityCG.cginc"
    struct Pixel { float4 pos : SV_POSITION; float y : TEXCOORD0; };
    Pixel vert(float4 v : POSITION) { Pixel o; o.pos = UnityObjectToClipPos(v); o.y = mul(unity_ObjectToWorld, v).y; return o; }
    float4 frag(Pixel i) : SV_Target { return float4(i.y, 0, 0, 1); }
    ENDCG
    SubShader { Tags { "RenderType" = "Opaque" } Pass { Cull Off CGPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        ENDCG } }
    SubShader { Tags { "RenderType" = "TransparentCutout" } Pass { Cull Off CGPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        ENDCG } }
}
