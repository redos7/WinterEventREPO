// Clear glass one sees through: glasses in their rack, jars. It takes a little light away, more at its edges, and lays the room's lamps over it.
Shader "StarlightCabaret/BarGlass"
{
    Properties { _Round("All round", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-60" }
        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            Blend One OneMinusSrcAlpha ZWrite Off Cull Back
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex bar_vert
            #pragma fragment frag
            #include "Bar.cginc"
            float4 frag(BarF i) : SV_Target
            {
                float3 eye = mul(_BarIn, float4(_WorldSpaceCameraPos, 1)).xyz, d = normalize(i.at - eye), n = normalize(i.n); float c = saturate(-dot(n, d)), fres = .05 + .95 * pow(1 - c, 4), edge = pow(1 - c, 3) * .45; float3 lit = _Lit.w > .5 ? _Lit.rgb : i.light.rgb * i.light.rgb * 2;
                float3 shine = room_round(i.at, reflect(d, n), .02) * min(1, fres * 1.4); float glint = pow(saturate(n2(i.at.xz * 90 + d.xz * 40) - .62) * 2.4, 6); return float4(lifted(shine + lit * (.03 + .5 * glint * fres), _Show.x * .6), saturate(edge + fres * .4));
            }
            ENDCG
        }
    }
    FallBack Off
}
