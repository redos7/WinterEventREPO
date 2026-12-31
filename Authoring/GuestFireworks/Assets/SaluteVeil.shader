Shader "StarlightCabaret/SaluteVeil"
{
    // Northern lights drawn by a comet: three curtains hang from its way, unfold, fold, and breathe. Rays run up in them;
    // where a fold is seen along its edge there is more light on the way to the eye.
    Properties
    {
        _Now ("Seconds since the comet left", Float) = 0
        _Sheet ("Height, folds, brightness, -", Vector) = (9, 2.6, 1, 0)
        _Fade ("Gone", Range(0, 1)) = 0
        _Low ("Hem", Color) = (.20, 1, .45, 1)
        _Mid ("Middle", Color) = (.03, .62, .78, 1)
        _High ("Top", Color) = (.52, .12, 1, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+10" "RenderType" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Cull Off ZWrite Off Blend One One ColorMask RGB
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "SaluteWay.cginc"
            float _Now, _Fade; float4 _Sheet; half4 _Low, _Mid, _High;
            struct Vertex { float4 vertex : POSITION; }; // along the way, up the sheet, which sheet
            struct Pixel { float4 pos : SV_POSITION; float4 uv : TEXCOORD0; float2 k : TEXCOORD1; };
            float3 hem(float u, float s, float now, out float age)
            {
                float t = u * _WayTime.x; age = now - t - s * .55; float3 p = way(t).xyz, f = way_dir(t), n = normalize(cross(float3(0, 1, 0), f) + float3(1e-4, 0, 0)); float free = 1 - exp(-max(age, 0) * .22), a = _Sheet.y * free;
                float w = _WayTime.x; float slow = now * .16 + s * 2.1; p += n * a * (.95 * sin(u * 21 + slow * 1.7) + .50 * sin(u * 47 - slow * 2.3 + s) + .22 * sin(u * 103 + slow * 3.1)); p += f * a * (.55 * cos(u * 47 - slow * 2.3 + s) + .20 * cos(u * 103 + slow * 3.1));
                p += n * (s - 1) * 6.5 * free; p.y += (s - 1) * 1.3 * free + .7 * free * sin(u * 13 - slow); return p;
            }
            Pixel vert(Vertex i)
            {
                Pixel o; UNITY_INITIALIZE_OUTPUT(Pixel, o); o.pos = float4(0, 0, 2, 1); float u = i.vertex.x, v = i.vertex.y, s = i.vertex.z, age, a2; float3 p = hem(u, s, _Now, age); if (age <= 0) return o; float3 q = hem(min(u + .004, 1), s, _Now, a2), d = normalize(q - p + 1e-4);
                float tall = _Sheet.x * (.55 + .75 * noise1(u * 13 + _Now * .11 + s * 9)) * smoothstep(0, 4.5, age) * (1 - .15 * s); float3 up = normalize(float3(.10, 1, -.07) + d * .10 * sin(u * 29 + _Now * .2)); p += up * tall * v; float3 eye = normalize(_WorldSpaceCameraPos - p), flat_ = normalize(cross(d, up)); float edge = abs(dot(eye, flat_));
                o.pos = mul(UNITY_MATRIX_VP, float4(p, 1)); float ends = smoothstep(.17, .34, u) * smoothstep(1, .84, u), out_ = saturate((1 - _Fade) * 1.6 - .6 * noise1(u * 11 + s * 5)); o.uv = float4(u, v, s, smoothstep(0, 1.4, age)); o.k = float2(lerp(2.3, .75, saturate(edge * 1.35)) * ends * out_ * _Sheet.z, exp(-age * 1.1)); return o;
            }
            half4 frag(Pixel i) : SV_Target
            {
                float u = i.uv.x, v = i.uv.y, s = i.uv.z, t = _Now; float far = _WayTime.x; float ray = noise2(float2(u * 190 + s * 50 + t * .35, v * .5 + t * .13)), fine = noise2(float2(u * 620 + s * 90 - t * .6, v * .4 + t * .21)); float rays = pow(saturate(ray * 1.15), 1.7) * (.55 + .75 * fine) * 1.6 + .22;
                float reach = .55 + .45 * noise2(float2(u * 120 + s * 20 + t * .2, 3)), up = saturate(v / reach), body = smoothstep(0, .05, v) * pow(1 - up, 1.7), low = exp2(-v * 14) * smoothstep(0, .035, v);
                float breath = .62 + .38 * sin(t * .55 + u * 8 + s * 2.2) * sin(t * .31 - u * 17 + s); half3 c = lerp(_Low.rgb, _Mid.rgb, smoothstep(.04, .30, v)); c = lerp(c, _High.rgb * 1.5, smoothstep(.16, .62, v + .25 * (noise2(float2(u * 23 + s * 7, t * .1)) - .5) + .10 * s));
                c = c * body * rays * .55 + lerp(_Low.rgb, half3(.75, 1.1, .9), .35) * low * (.35 + .8 * ray) * .55; c = c * breath + half3(.6, 1, .9) * i.k.y * exp2(-v * 9) * 1.4; return half4(c * i.k.x * i.uv.w * _SalSight, 0);
            }
            ENDCG
        }
    }
}
