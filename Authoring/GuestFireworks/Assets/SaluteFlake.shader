Shader "StarlightCabaret/SaluteFlake"
{
    // A crystal of ice light with arms to every side of space, each branching round its own axis: it grows from the middle
    // outwards, stands, turns, and breaks into its pieces. What is nearer to the eye is brighter: one sees that it is a body.
    Properties
    {
        _Grow ("Seconds it grows, width, brightness", Vector) = (2.4, .11, 1, 0)
        _Tone0 ("Deep in the ice", Color) = (.06, .30, 1, 1)
        _Tone1 ("Its edges", Color) = (.55, .90, 1.2, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+20" "RenderType" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Cull Off ZWrite Off Blend One One ColorMask RGB
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "SaluteStar.cginc"
            float4 _Grow; half4 _Tone0, _Tone1;
            struct Vertex { float4 vertex : POSITION; float4 uv : TEXCOORD0; float4 b : TEXCOORD1; float4 c : TEXCOORD2; };
            struct Pixel { float4 pos : SV_POSITION; float4 uv : TEXCOORD0; float4 k : TEXCOORD1; };
            Pixel vert(Vertex i)
            {
                // vertex: where a piece begins. uv: side, end, width, born. b: its way, its length. c: chances; w: when it is whole.
                Pixel o; UNITY_INITIALIZE_OUTPUT(Pixel, o); o.pos = float4(0, 0, 2, 1); float age = _At.w, t0 = i.uv.w * _Grow.x, t1 = i.c.w * _Grow.x, grown = saturate((age - t0) / max(t1 - t0, .02)); if (grown <= 0) return o;
                float3 way = i.b.xyz; float len = i.b.w * grown; float gone = age - _Hold.x - i.c.x * _Hold.z; float3 mid = i.vertex.xyz + way * i.b.w * .5, off = way * ((i.uv.y - .5) * len - (grown < 1 ? (i.b.w - len) * .5 : 0)); float dim = 1; float3 fall = 0;
                if (gone > 0)
                {
                    dim = saturate(1 - gone / (1.1 + 1.3 * i.c.y)); if (dim <= 0) return o; float a = gone * (i.c.z - .5) * 9, b2 = gone * (i.c.y - .5) * 9; off = float3(off.x * cos(a) - off.y * sin(a), off.x * sin(a) + off.y * cos(a), off.z); off = float3(off.x * cos(b2) - off.z * sin(b2), off.y, off.x * sin(b2) + off.z * cos(b2));
                    float s = (1 - exp(-1.5 * gone)) / 1.5; fall = to_world(way * .05 + (i.c.xyz - .5) * .14) * s; fall.y -= 2.6 * (gone - s); fall += _SalWind.xyz * gone * .6;
                }
                float3 p = _At.xyz + to_world(mid + off) + fall, dirw = to_world(gone > 0 ? off : way); float3 view = mul(UNITY_MATRIX_V, float4(p, 1)).xyz, dv = mul((float3x3)UNITY_MATRIX_V, dirw); float dist = -view.z; if (dist < .5) return o;
                float2 d = dv.xy - view.xy / view.z * dv.z; float l = length(d); d = l > 1e-5 ? d / l : float2(0, 1); float big = length(_AxisX.xyz), deep = saturate((dist - (length(_At.xyz - _WorldSpaceCameraPos) - big)) / (2 * big)); float px = dot_at(dist), own = _Grow.y * i.uv.z * lerp(1.25, .8, deep), w = max(own, px * .8); view.xy += float2(d.y, -d.x) * i.uv.x * w * 1.7 + d * (i.uv.y * 2 - 1) * w * .6;
                o.pos = mul(UNITY_MATRIX_P, float4(view, 1)); float rho = lerp(i.uv.w, i.c.w, i.uv.y); float tip = exp(-max(age - lerp(t0, t1, i.uv.y * grown), 0) * 3.2) * (i.uv.y > .5 ? 1 : .4);
                float front = (rho - frac(age / 1.9) * 1.5 + .12) * 8, run = exp(-front * front) * step(_Grow.x + .4, age), glint = pow(saturate(sin(age * (1.6 + 2 * i.c.y) + i.c.z * 60)), 18); o.uv = float4(i.uv.x * 1.7, w / px, i.uv.y, 0); o.k = float4(min(1, own / (px * .8)) * dim * _Grow.z * lerp(1.12, .42, deep) * (gone > 0 ? 1 + 1.5 * exp(-gone * 7) : 1), tip, run, glint); return o;
            }
            half4 frag(Pixel i) : SV_Target
            {
                float x = abs(i.uv.x), thin = saturate(i.uv.y * .45 - .5), line_ = exp2(-7 * x * x), rims = exp2(-26 * (x - .80) * (x - .80)) + .30 * exp2(-2.4 * x * x), veil = .16 * exp2(-1.7 * x * x) * saturate(1.7 - x);
                float shape = lerp(line_, rims, thin); half3 c = lerp(_Tone0.rgb, _Tone1.rgb, saturate(shape * .75)) * shape + _Tone0.rgb * veil * 1.6; c *= .72 + 2.1 * i.k.z; c += half3(1, 1.15, 1.35) * (i.k.y * 2.4 + i.k.w * 1.4) * exp2(-5 * x * x); return half4(c * i.k.x * _SalSight, 0);
            }
            ENDCG
        }
    }
}
