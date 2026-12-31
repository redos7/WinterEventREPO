// Everything solid of the bar: wood, brass, velvet, tiles, stone, tin, paper, oak, resin with fir in it, frosted panes, prints. What a face is made of is the fourth number of its colour.
Shader "StarlightCabaret/BarSolid"
{
    Properties { _Sheet("Prints", 2D) = "gray" {} _Ferns("Frost", 2D) = "black" {} _Round("All round", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "Deferred" }
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex bar_vert
            #pragma fragment frag
            #pragma multi_compile ___ UNITY_HDR_ON
            #include "Bar.cginc"
            void frag(BarF i, out half4 diffuse : SV_Target0, out half4 spec : SV_Target1, out half4 normal : SV_Target2, out half4 light : SV_Target3)
            {
                float3 glow, colour, n; bar_face(i, mul(_BarIn, float4(_WorldSpaceCameraPos, 1)).xyz, glow, colour, n); float3 w = normalize(mul(n, (float3x3)_BarIn));
                // (Occlusion 0: neither the sky's own light nor its mirror image belongs indoors. Out of doors the bar is lit as the rest of the estate is.)
                diffuse = half4(colour, _Out.x > .5 ? .6 : 0); spec = 0; normal = half4(w * .5 + .5, 1);
                #ifdef UNITY_HDR_ON
                light = half4(glow, 1);
                #else
                light = half4(exp2(-glow), 1);
                #endif
            }
            ENDCG
        }
        Pass
        {
            // For cameras that draw straight on (the guests' pictures): the bar as it is, without lamps from elsewhere.
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex bar_vert
            #pragma fragment frag
            #include "Bar.cginc"
            #include "UnityLightingCommon.cginc"
            float4 frag(BarF i) : SV_Target { float3 glow, colour, n; bar_face(i, mul(_BarIn, float4(_WorldSpaceCameraPos, 1)).xyz, glow, colour, n); if (_Out.x > .5) glow += colour * _LightColor0.rgb * saturate(dot(normalize(mul(n, (float3x3)_BarIn)), _WorldSpaceLightPos0.xyz)) * .6; else glow += counted(i.at, n) * colour * .9; return float4(glow, 1); }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"
            struct v2f { V2F_SHADOW_CASTER; };
            v2f vert(appdata_base v) { v2f o; TRANSFER_SHADOW_CASTER_NORMALOFFSET(o) return o; }
            float4 frag(v2f i) : SV_Target { SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
    FallBack Off
}
