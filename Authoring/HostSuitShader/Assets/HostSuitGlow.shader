// Small loose things round a suit (sparks, smoke, down): one quad each. uv.z says which: 0 a round glow, 1 a spark, 2 smoke,
// 3 a down feather, 4 a snowflake, 5 a flower of frost on the ground, 6 a grain of light (HostFrost.cs).
Shader "StarlightCabaret/HostSuitGlow"
{
    Properties { _MainTex ("Art", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-20" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha  ZWrite Off  Cull Off  Offset -1, -1
        Pass
        {
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float4 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float4 uv : TEXCOORD0; fixed4 color : COLOR; UNITY_FOG_COORDS(1) };
            float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float noise(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y); }
            v2f vert(appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.color = v.color; UNITY_TRANSFER_FOG(o, o.pos); return o; }
            float4 frag(v2f i) : SV_Target
            {
                float2 q = i.uv.xy * 2 - 1; float r = length(q), a = i.color.a; float3 tint = GammaToLinearSpace(i.color.rgb); float4 c;
                if (i.uv.z < .5) { float g = pow(saturate(1 - r), 2.2) * a; c = float4(tint * g * 1.8, 0); }
                else if (i.uv.z < 1.5) { float g = saturate((.42 - r) * 6) * a, h = pow(saturate(1 - r), 3) * a; c = float4(lerp(tint, 1, .55) * g * 2.2 + tint * h, g * .5); }
                else if (i.uv.z < 2.5) { float n = noise(q * 1.7 + i.uv.w * 9) * .65 + noise(q * 4.1 - i.uv.w * 5) * .35, g = saturate(1 - r) * smoothstep(.18, .75, n + (1 - r) * .35) * a; c = float4(tint * (ShadeSH9(half4(0, 1, 0, 1)) * .7 + .20) * g, g); }
                else if (i.uv.z < 3.5) { float bend = q.x + .28 * q.y * q.y - .1, w = .34 * sqrt(saturate(1 - q.y * q.y)), g = saturate((w - abs(bend)) * 9) * a; float rib = saturate(1 - abs(bend) * 14); c = float4(tint * (.75 + .35 * rib) * (ShadeSH9(half4(0, 1, 0, 1)) * .6 + .45) * g, g); }
                else if (i.uv.z < 5.5)
                {
                    // Six arms with their branches, each flower its own: how many, how long, how steep comes from uv.w.
                    bool lies = i.uv.z > 4.5; float s = i.uv.w, t = atan2(q.y, q.x) / 1.0471976, px = max(fwidth(q.x) + fwidth(q.y), .004); t = abs(frac(t) - .5) * 1.0471976; float2 p = r * float2(cos(t), sin(t));
                    float w = lies ? .030 : .072, d = max(abs(p.y) - w * (1.1 - r), p.x - .94); int n = lies ? 4 : 3;
                    for (int k = 0; k < n; k++) { float x = (k + .75 + .35 * s) / (n + .6), l = .34 * (1 - x) + .10 + .10 * frac(s * 7.3 + k * .37); float2 b = float2(cos(.95 + .25 * s), sin(.95 + .25 * s)), o = p - float2(x * .86, 0); float e = clamp(dot(o, b), 0, l); d = min(d, length(o - b * e) - w * .72 * (1.1 - e / l * .6)); }
                    float g = saturate(.5 - d / px) * a * saturate(1.6 - px * 6), mist = lies ? pow(saturate(1 - r), 1.6) * .22 * a : 0; float3 lit = ShadeSH9(half4(0, 1, 0, 1)) * .7 + .55;
                    c = float4(tint * lit * (g * (lies ? 1.7 : 1.6) + mist * 1.3), saturate(g * .85 + mist));
                }
                else { float star = saturate(1 - r) * (pow(saturate(1 - abs(q.x) * 5), 2) + pow(saturate(1 - abs(q.y) * 5), 2)) * .8 + pow(saturate(1 - r * 1.8), 3) * 1.6; c = float4(lerp(tint, 1, .5) * star * a * 2.4, 0); }
                UNITY_APPLY_FOG_COLOR(i.fogCoord, c.rgb, unity_FogColor.rgb * c.a); return c;
            }
            ENDCG
        }
    }
    Fallback Off
}
