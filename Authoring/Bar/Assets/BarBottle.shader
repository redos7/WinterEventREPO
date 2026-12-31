// Seventy bottles before the lit wall, in one drawing and without anything transparent: every point of the glass knows how thick it is there, how deep under the drink's surface, and which part of
// the lit wall one sees through its round (a full bottle turns it over, an empty one does not). uv.z the bottle's radius there, uv.w metres over the drink.
Shader "StarlightCabaret/BarBottle"
{
    Properties { _Round("All round", 2D) = "black" {} }
    CGINCLUDE
    #include "Bar.cginc"
    float3 seen(BarF i)
    {
        float3 eye = mul(_BarIn, float4(_WorldSpaceCameraPos, 1)).xyz, d = normalize(i.at - eye), n = normalize(i.n), tint = i.paint.rgb * i.paint.rgb; float a = i.uv.z, b = i.uv.w, c = saturate(-dot(n, d)); bool full = b < 0;
        float ior = full ? 1.36 : 1.03, s = sqrt(max(0, 1 - c * c)) / ior, thick = 2 * a * sqrt(max(0, 1 - s * s)), bend = (1 - 1 / ior) * 2.6; float3 e = float3(d.x - n.x * bend * (1 - c) * 1.4, d.y - n.y * bend * .5, d.z - n.z * bend * .2);
        float light = .04 * _Back.w; if (e.z > .05) light = shelf_light(i.at.xy + e.xy * ((_Back.x - i.at.z) / e.z)); light *= (1 - .86 * (1 - smoothstep(.04, .34, c))) * 1.25;
        float k = thick / .07; float3 left = full ? pow(max(tint, .001), k * 1.15) : lerp(1, tint, .22); float rim = smoothstep(.004, 0, abs(b)) * .35; float3 through = light * float3(1, .72, .46) * (left * float3(1, 1, 1.25) + rim);
        // Gold dust in the one that has it, turning slowly as one walks by.
        float fres = .04 + .96 * pow(1 - c, 5); return lifted(through * (1 - fres) * .9 + room_round(i.at, reflect(d, n), .04) * min(1, fres * 1.5), _Show.x);
    }
    ENDCG
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+2" }
        Pass
        {
            Tags { "LightMode" = "Deferred" }
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex bar_vert
            #pragma fragment frag
            #pragma multi_compile ___ UNITY_HDR_ON
            void frag(BarF i, out half4 diffuse : SV_Target0, out half4 spec : SV_Target1, out half4 normal : SV_Target2, out half4 light : SV_Target3)
            {
                float3 c = seen(i); diffuse = half4(.05, .05, .05, 0); spec = half4(.04, .04, .04, .9); normal = half4(normalize(mul(normalize(i.n), (float3x3)_BarIn)) * .5 + .5, 1);
                #ifdef UNITY_HDR_ON
                light = half4(c, 1);
                #else
                light = half4(exp2(-c), 1);
                #endif
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex bar_vert
            #pragma fragment frag
            float4 frag(BarF i) : SV_Target { return float4(seen(i), 1); }
            ENDCG
        }
    }
    FallBack Off
}
