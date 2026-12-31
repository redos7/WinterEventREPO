Shader "StarlightCabaret/ShowFlame"
{
    // Small fires on one card that turns to the eye: 0 the wick's flame in a lantern, 1 the white root of the fountain's jet,
    // 2 a round breath of light in the air (never smaller than _Pixel of the picture, so a lantern is still a star far away),
    // 3 the glowing point of a fuse.
    Properties
    {
        _Mode ("Mode", Float) = 0
        _Size ("Width, height, metres", Vector) = (.05, .13, 0, 0)
        _Level ("Strength", Float) = 1
        _Lean ("Where its top is blown, metres", Vector) = (0, 0, 0, 0)
        _Tint ("Colour of the breath of light", Color) = (1, .55, .2, 1)
        _T ("Room clock", Float) = 0
        _Seed ("Its own chance", Float) = 0
        _Pixel ("Least size as a share of the distance", Float) = 0
        _Least ("Seen through fog at least by", Range(0, 1)) = .1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+7" "RenderType" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Cull Off ZWrite Off Blend One One ColorMask RGB
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Show.cginc"
            float _Mode, _Level, _T, _Seed, _Pixel, _Least; float4 _Size, _Lean; half4 _Tint;
            struct Vertex { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct Pixel { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 k : TEXCOORD1; };
            Pixel vert(Vertex v)
            {
                Pixel o; float3 at = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz, to = _WorldSpaceCameraPos - at; float dist = length(to); float2 c = v.uv * 2 - 1; float3 p; float dim = 1, grow = length(unity_ObjectToWorld._m01_m11_m21);
                if (_Mode > 1.5) { float s = max(_Size.x * grow, dist * _Pixel); dim = 1; float3 f = to / max(dist, 1e-3), r = normalize(cross(float3(0, 1, 0), f) + float3(1e-4, 0, 0)), u = cross(f, r); p = at + (r * c.x + u * c.y) * s + f * min(.05, dist * .2); }
                else
                {
                    // Upright, turned about its own axis; seen from above or below it leans towards the eye so as not to vanish.
                    float3 axis = float3(0, 1, 0), r = normalize(cross(axis, to) + float3(1e-4, 0, 0)); float h = v.uv.y; float3 u = normalize(lerp(axis, cross(to / dist, r), .35 * abs(to.y) / dist));
                    p = at + (r * c.x * _Size.x + u * (h - .06) * _Size.y) * grow + _Lean.xyz * h * h;
                }
                o.pos = mul(UNITY_MATRIX_VP, float4(p, 1)); o.uv = c; o.k = float2(clear_air(dist, _Least) * dim, dist); return o;
            }
            half4 frag(Pixel i) : SV_Target
            {
                float2 c = i.uv; half3 rgb; float t = _T + _Seed * 13;
                if (_Mode < .5)
                {
                    float v = c.y * .5 + .5, sway = (noise2(float2(t * 3.3, _Seed * 9)) - .5) * .5 + (noise2(float2(t * 8, v * 2 - t * 5)) - .5) * .3; float x = c.x * 1.25 + sway * v * v;
                    float w = pow(saturate(v * 3.2), .55) * pow(saturate(1.02 - v), .85) * .86; float d = abs(x) / max(w, .001), body = saturate(1 - d) * smoothstep(0, .04, v);
                    float tear = noise2(float2(x * 3 + _Seed, v * 5 - t * 6)); body = saturate(body - tear * .5 * v * v);
                    rgb = heat3(saturate(body * 1.7 - .12 * v)) * smoothstep(0, .30, body) * 1.9 + half3(1, .84, .5) * smoothstep(.35, .9, body) * 1.6;
                    rgb = lerp(rgb, half3(.10, .22, 1.0) * body * 1.3, smoothstep(.17, .03, v)) + half3(1, .45, .12) * .10 * exp2(-5 * dot(c, c)) * saturate(1 - dot(c, c));
                }
                else if (_Mode < 1.5)
                {
                    // The root of the jet: white, straight, trembling, fraying into gold as it rises.
                    float v = c.y * .5 + .5, wide = lerp(.13, .62, pow(v, .8)); float fray = noise2(float2(c.x * 5 + _Seed, v * 7 - t * 16)) * .6 + noise2(float2(c.x * 13, v * 17 - t * 29)) * .4;
                    float x = abs(c.x) / wide, b = saturate(1 - x) * (1 - v) * smoothstep(0, .03, v); b *= lerp(1, .45 + .9 * fray, saturate(v * 1.6 + x * .4));
                    rgb = heat3(saturate(b * 1.9 + .15)) * b * 3.0 + half3(1, .95, .8) * pow(saturate(1 - x * 1.5), 2) * pow(1 - v, 3) * 3;
                }
                else if (_Mode < 2.5) { float r2 = dot(c, c), rim = saturate(1 - r2); rgb = _Tint.rgb * (exp2(-5 * r2) * .55 + exp2(-38 * r2)) * rim * rim * (.93 + .07 * noise2(float2(t * 5, _Seed))); }
                else { float r2 = dot(c, c), n = noise2(c * 3 + t * 9); rgb = heat3(saturate(1.2 - r2 * 1.1 - n * .3)) * exp2(-6 * r2) * saturate(1 - r2) * 2.6; }
                return half4(rgb * _Level * i.k.x, 0);
            }
            ENDCG
        }
    }
}
