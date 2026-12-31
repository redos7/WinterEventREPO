Shader "StarlightCabaret/SaluteSmoke"
{
    // The smoke a burst leaves: hardly seen by itself in the night, but every burst after it lights it up from inside.
    Properties
    {
        _Puff ("Reach, size, seconds, opacity", Vector) = (8, 4, 9, .16)
        _Night ("What the night gives it", Color) = (.020, .026, .044, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+12" "RenderType" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Cull Off ZWrite Off Blend One OneMinusSrcAlpha ColorMask RGB
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "SaluteStar.cginc"
            float4 _Puff; half4 _Night;
            struct Vertex { float4 vertex : POSITION; float4 uv : TEXCOORD0; float4 b : TEXCOORD1; };
            struct Pixel { float4 pos : SV_POSITION; float4 uv : TEXCOORD0; half3 a : TEXCOORD1; half3 b : TEXCOORD2; float2 seed : TEXCOORD3; };
            Pixel vert(Vertex i)
            {
                Pixel o; UNITY_INITIALIZE_OUTPUT(Pixel, o); o.pos = float4(0, 0, 2, 1); bool climb = _Form.x > 2.5; float born = climb ? i.b.x * _Fly.x : 0, age = _At.w - born, u = age / (_Puff.z * (.6 + .4 * i.b.y)); if (age <= 0 || u >= 1) return o;
                float3 p = climb ? star(0, 0, i.b, born) + (i.b.yzw - .5) * .5 * _Puff.x : _At.xyz + to_world(i.vertex.xyz) * _Puff.x * (1 - exp(-3.2 * age)) * i.uv.z; p += _SalWind.xyz * age * .8 + float3(0, .10 * age - (climb ? 0 : .012 * age * age), 0);
                float size = _Puff.y * (.5 + .5 * i.b.z) * lerp(.35, 1, 1 - exp(-1.6 * age)) * (1 + .09 * age); float3 view = mul(UNITY_MATRIX_V, float4(p, 1)).xyz; float dist = -view.z; float2 c = i.uv.xy, q; float ang = i.b.w * 6.28 + (i.b.x - .5) * age * .25; q = mul(float2x2(cos(ang), -sin(ang), sin(ang), cos(ang)), c) * size;
                float3 rt = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz; view.xy += q; o.pos = mul(UNITY_MATRIX_P, float4(view, 1)); o.uv = float4(c, smoothstep(0, .05, u) * (1 - smoothstep(.35, 1, u)) * _Puff.w * smoothstep(.5, 3, dist), i.b.x); o.seed = i.b.xy * 40;
                // Light from the bursts on this side of the puff and on the other: a ball of smoke has a bright and a dark side.
                float3 s = rt * q.x + up * q.y; half3 mid = lit_by_all(p); o.a = _Night.rgb + (lit_by_all(p + s * .9) * .12 + mid * .04) * _SalSight; return o;
            }
            half4 frag(Pixel i) : SV_Target
            {
                // Torn, not round: the edge is eaten away by its own noise.
                float2 p = i.uv.xy; float2 q = p + (float2(noise2(p * 1.7 + i.seed), noise2(p * 1.7 - i.seed.yx)) - .5) * .9; float n = fbm2(q * 1.3 + i.seed), m = fbm2(q * 3.1 - i.seed.yx); float r = length(p), body = saturate(1.15 - r * 1.15) * saturate(n * 2.6 - .62 - .55 * r), a = saturate(body * (.35 + 1.5 * m) * i.uv.z * 1.6) * smoothstep(1, .7, r);
                return half4(i.a * (.55 + .9 * m) * a, a);
            }
            ENDCG
        }
    }
}
