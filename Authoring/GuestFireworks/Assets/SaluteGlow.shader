Shader "StarlightCabaret/SaluteGlow"
{
    // Light in the air on one card that turns to the eye. 0: a soft breath; 1: the flash of a burst with its rays; 2: a ball of
    // burning metal (candle, comet head); 3: a ring that runs outwards.
    Properties
    {
        _Mode ("Mode", Float) = 0
        _Reach ("Radius, metres; least size in dots", Vector) = (3, 0, 0, 0)
        _Tone0 ("Colour", Color) = (1, .7, .4, 1)
        _Level ("Strength", Float) = 1
        _Age ("Seconds", Float) = 0
        _Seed ("Chance", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+16" "RenderType" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Cull Off ZWrite Off Blend One One ColorMask RGB
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Salute.cginc"
            float _Mode, _Level, _Age, _Seed; float4 _Reach; half4 _Tone0;
            struct Vertex { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct Pixel { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half3 col : TEXCOORD1; };
            Pixel vert(Vertex v)
            {
                Pixel o; float3 at = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz, view = mul(UNITY_MATRIX_V, float4(at, 1)).xyz; float dist = max(-view.z, .05), least = dot_at(dist) * _Reach.y, r = max(_Reach.x, least); float2 c = v.uv * 2 - 1; view.xy += c * r; view.z += min(.05, dist * .1);
                o.pos = -mul(UNITY_MATRIX_V, float4(at, 1)).z < .06 ? float4(0, 0, 2, 1) : mul(UNITY_MATRIX_P, float4(view, 1)); o.uv = c; o.col = _Tone0.rgb * _Level * min(1, _Reach.x * _Reach.x / max(r * r, 1e-6) * 1.6); return o;
            }
            half4 frag(Pixel i) : SV_Target
            {
                float r2 = dot(i.uv, i.uv), r = sqrt(r2), rim = saturate(1 - r2); rim *= rim; half3 c;
                if (_Mode < .5) c = i.col * (exp2(-5.5 * r2) * .5 + exp2(-22 * r2) * .5) * rim;
                else if (_Mode < 1.5)
                {
                    float a = atan2(i.uv.y, i.uv.x), ray = pow(noise1(a * 5.1 + _Seed * 60 + 40) * noise1(a * 11.7 + _Seed * 90 + 90), 1.6) * 3.4; float core = exp2(-70 * r2), wide = exp2(-7 * r2);
                    c = i.col * (wide * (.30 + ray * exp2(-3.2 * r)) + core * 2.4) * rim + half3(1, .96, .9) * dot(i.col, .34) * core * 3;
                }
                else if (_Mode < 2.5) { float boil = .8 + .4 * noise2(i.uv * 5 + _Age * 7 + _Seed * 20); c = i.col * (exp2(-9 * r2) * .55 + exp2(-42 * r2) * 1.6 * boil) * rim + half3(1, .97, .9) * dot(i.col, .4) * exp2(-120 * r2) * 2.5; }
                else { float w = r - .78; c = i.col * exp2(-w * w * 320) * rim * 6; }
                return half4(c * _SalSight, 0);
            }
            ENDCG
        }
    }
}
