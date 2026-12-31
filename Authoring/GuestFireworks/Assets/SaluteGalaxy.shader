Shader "StarlightCabaret/SaluteGalaxy"
{
    // A galaxy of sparks: a thick disc with a bulge of gold, arms that wind outwards into blue and violet, single stars that
    // flare up. It unrolls out of one point, turns, and is drawn back into it. A quad knows its place in the disc and its chances.
    Properties
    {
        _Now ("Seconds since it opened", Float) = 0
        _Disc ("Radius, thickness, turning a second, winding of the arms", Vector) = (16, 2.4, .33, 2.3)
        _Fall ("Drawn into the middle", Range(0, 1)) = 0
        _Burn ("Brightness", Float) = 1
        _Share ("Share of the stars", Float) = 1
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
            #include "Salute.cginc"
            float _Now, _Fall, _Burn, _Share; float4 _At, _AxisX, _AxisY, _AxisZ, _Disc;
            // vertex: how far out (0..1), how high (-1..1), aside of its arm (radians). uv: corner, kind (0 arm, 1 bulge, 2 between the arms, 3 one that flares), which arm. b: chances.
            struct Vertex { float4 vertex : POSITION; float4 uv : TEXCOORD0; float4 b : TEXCOORD1; };
            struct Pixel { float4 pos : SV_POSITION; float3 uv : TEXCOORD0; half3 col : TEXCOORD1; };
            float3 star(Vertex i, float t)
            {
                float r = i.vertex.x, kind = i.uv.z, out_ = 1 - exp(-max(t, 0) * (1.15 + .7 * i.b.x)), fall = saturate(_Fall * (1.15 - .15 * r) + (t - _Now) * .5 * step(.001, _Fall)), reach = r * out_ * pow(1 - fall, 1.6);
                float a = i.uv.w * 3.14159265 + i.vertex.z + t * _Disc.z * (.90 + .10 / (r + .35)) - (1 - out_) * 4.2 + fall * fall * 3.4 / (r + .22); a += kind == 0 || kind > 2.5 ? _Disc.w * log(r + .10) : 0;
                float high = i.vertex.y * (kind > .5 && kind < 1.5 ? 1 : .16 + .55 * exp(-r * 5)) * _Disc.y * out_ * (1 - fall); if (kind > .5 && kind < 1.5) high = i.vertex.y * r * _Disc.x * .62 * out_ * (1 - fall);
                return _At.xyz + (_AxisX.xyz * cos(a) + _AxisZ.xyz * sin(a)) * reach * _Disc.x + _AxisY.xyz * high;
            }
            Pixel vert(Vertex i)
            {
                Pixel o; UNITY_INITIALIZE_OUTPUT(Pixel, o); o.pos = float4(0, 0, 2, 1); if (i.b.w > _Share || _Now <= 0 || _Fall >= 1) return o; float kind = i.uv.z, r = i.vertex.x;
                float3 p = star(i, _Now), q = star(i, _Now - .07); float3 view = mul(UNITY_MATRIX_V, float4(p, 1)).xyz, was = mul(UNITY_MATRIX_V, float4(q, 1)).xyz; float dist = -view.z; if (dist < .5) return o; float px = dot_at(dist);
                half3 c = kind > .5 && kind < 1.5 ? lerp(half3(1.5, 1.15, .62), half3(1.5, .70, .22), smoothstep(.02, .24, r)) : lerp(lerp(half3(1.5, .72, .30), half3(.42, .70, 1.6), smoothstep(.16, .46, r + .10 * (i.b.y - .5))), half3(.80, .28, 1.6), smoothstep(.62, 1.04, r + .16 * (i.b.z - .5)));
                if (kind < .5 && i.b.x > .955) c = half3(1.6, .22, .42);  // young red clouds along the arms
                float big = _Disc.x, deep = saturate((dist - (length(_At.xyz - _WorldSpaceCameraPos) - big)) / (2 * big)), light = lerp(1.35, .55, deep) * (kind > .5 && kind < 1.5 ? .55 : kind > 1.5 && kind < 2.5 ? .42 : 1);
                float size = .030 + .055 * i.b.z * i.b.z, blink = .70 + .30 * sin(_Now * (3 + 7 * i.b.y) + i.b.x * 60), cross_ = 0;
                if (kind > 2.5) { float when = 1.5 + i.b.y * 8.5, s = _Now - when, flare = s < 0 ? exp(s * 9) : exp(-s * 1.5); size = .06 + .16 * flare; light *= .8 + 5 * flare; cross_ = flare > .12 ? 1 : 0; c = lerp(c, half3(1.5, 1.45, 1.35), flare); }
                light *= (1 + 2.2 * exp(-_Now * 2.2) + 2.5 * _Fall * _Fall) * blink; float least = px * (cross_ > 0 ? 2.4 : .72), w = max(size, least); light *= min(1, pow(size / least, 1.1)); float2 k = i.uv.xy;
                if (cross_ > 0) view.xy += k * w * 1.7;
                else { float2 d = view.xy / dist - was.xy / max(-was.z, .1); float l = length(d) * dist; d = l > 1e-4 ? d * dist / l : float2(0, 1); view.xy += (d * k.y * (1 + min(l * .55 / w, 5)) + float2(d.y, -d.x) * k.x) * w * 1.35; light /= 1 + .30 * min(l * .55 / w, 5); }
                o.pos = mul(UNITY_MATRIX_P, float4(view, 1)); o.uv = float3(k, cross_); o.col = c * light * _Burn * _SalSight / sqrt(max(_Share, .05)); return o;
            }
            half4 frag(Pixel i) : SV_Target
            {
                float r2 = dot(i.uv.xy, i.uv.xy), rim = saturate(1 - r2); if (i.uv.z > .5) { float2 a = abs(i.uv.xy); return half4(i.col * (exp2(-36 * min(a.x, a.y)) * exp2(-4.5 * r2) * rim + 1.2 * exp2(-32 * r2)), 0); }
                return half4(i.col * exp2(-4.4 * r2) * rim * 1.7, 0);
            }
            ENDCG
        }
    }
}
