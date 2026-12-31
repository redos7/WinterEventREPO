Shader "StarlightCabaret/ShowSmoke"
{
    // Smoke of the fountain (and the last thread of a lantern): puffs that know their own birth, lit gold from the jet below.
    Properties
    {
        _Foot ("Foot (xyz), mouth over it (w)", Vector) = (0, 0, 0, .22)
        _Wind ("Wind", Vector) = (.2, 0, .1, 0)
        _Age ("Seconds since the jet began", Float) = 0
        _Span ("Seconds it burns", Float) = 30
        _Glow ("Light from below now", Float) = 1
        _Thread ("1: a thin thread from the mouth, after it has gone out", Float) = 0
        _Thick ("Opacity", Float) = 1
        _Night ("Colour of unlit smoke", Color) = (.16, .17, .22, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+4" "RenderType" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Cull Off ZWrite Off Blend One OneMinusSrcAlpha ColorMask RGB
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Show.cginc"
            float4 _Foot, _Wind; float _Age, _Span, _Glow, _Thread, _Thick; half4 _Night;
            struct Vertex { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 a : TEXCOORD1; float4 b : TEXCOORD2; };
            struct Pixel { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 col : TEXCOORD1; float2 seed : TEXCOORD2; UNITY_FOG_COORDS(3) };
            Pixel vert(Vertex i)
            {
                Pixel o; UNITY_INITIALIZE_OUTPUT(Pixel, o); o.pos = float4(0, 0, 2, 1); bool thread = _Thread > .5;
                float cycle = thread ? 3.2 : 6.5, k0 = _Age / cycle - i.a.x, n = floor(k0), birth = (n + i.a.x) * cycle, age = _Age - birth; if (birth < 0) return o;
                float4 r = frac(i.a.yzwy + n * float4(.7549, .5698, .4302, .3247) + i.b * .61);
                float force = thread ? saturate(birth * 2) * (1 - smoothstep(_Span + 1, _Span + 6, birth)) * step(_Span, birth + 1) : flow_at(birth, _Span); if (force < .02) return o;
                float u = age / cycle, y0 = thread ? 0 : lerp(.05, 1.5, r.x) * force, rise = thread ? .42 * age : 1.5 * (1 - exp(-.55 * age)) + .16 * age;
                float3 at = float3(0, _Foot.w + y0 + rise, 0) + _Wind.xyz * (age * (thread ? .5 : .55 + .5 * r.y)); float sway = thread ? .035 * u : .16;
                at.xz += (r.zw - .5) * (thread ? .008 : .35 * force) + (thread ? 1 : .6 + 1.6 * u) * sway * float2(sin(age * 1.6 + r.x * (thread ? 1 : 6)), cos(age * 1.3 + r.y * (thread ? 1 : 6))) * (thread ? 1 + 3 * u : 1);
                float size = thread ? lerp(.012, .10, u) : lerp(.16, .78, sqrt(u)) * lerp(.8, 1.25, r.w);
                float3 world = _Foot.xyz + at, view = mul(UNITY_MATRIX_V, float4(world, 1)).xyz; float2 c = i.uv * 2 - 1; float ang = r.z * 6.28 + age * (r.x - .5) * .7;
                view.xy += mul(float2x2(cos(ang), -sin(ang), sin(ang), cos(ang)), c) * size; float dist = -view.z;
                float a = smoothstep(0, .16, u) * (1 - smoothstep(.45, 1, u)) * force * (thread ? .30 : .15) * _Thick * smoothstep(.25, 1.1, dist);
                // Lit by what burns below, most where it is near.
                float warm = _Glow * (thread ? 0 : 1.15 / (1 + 1.6 * at.y * at.y * .35 + 3 * dot(at.xz, at.xz)));
                o.pos = mul(UNITY_MATRIX_P, float4(view, 1)); o.uv = c; o.col = half4(_Night.rgb + half3(1, .58, .22) * warm * .8, a); o.seed = r.xy * 40; UNITY_TRANSFER_FOG(o, o.pos); return o;
            }
            half4 frag(Pixel i) : SV_Target
            {
                float2 p = i.uv; float n = fbm2(p * 1.7 + i.seed), soft = saturate(1 - length(p) * (1.25 - .45 * n)); float a = smoothstep(0, .75, soft) * i.col.a * (.55 + .8 * n);
                half4 c = half4(i.col.rgb * (.75 + .5 * n), 1); UNITY_APPLY_FOG(i.fogCoord, c); return half4(c.rgb * a, a);
            }
            ENDCG
        }
    }
}
