Shader "StarlightCabaret/SaluteWheel"
{
    // Sparks of the fire wheel: thrown from the drivers on its rim against its turning. How far it had turned when a spark left
    // follows from four pushes (_Push: when, how long it takes, how much, radians a second), so nothing has to be remembered.
    Properties
    {
        _Now ("Seconds since the first driver lit", Float) = 0
        _Hub ("Hub (xyz), radius of the rim (w)", Vector) = (0, 1.4, 0, .5)
        _Right ("The wheel's plane: aside", Vector) = (1, 0, 0, 0)
        _Ahead ("The wheel's plane: its face", Vector) = (0, 0, 1, 0)
        _JetA ("Outer drivers: from, to, speed, -", Vector) = (0, 10, 7, 0)
        _JetB ("Inner drivers: from, to, speed, -", Vector) = (10, 20, 7, 0)
        _JetC ("The crown: from, to, speed, -", Vector) = (20, 26, 11, 0)
        _ToneA ("Colour", Color) = (1, .62, .2, 1)
        _ToneB ("Colour", Color) = (.3, 1, .5, 1)
        _ToneC ("Colour", Color) = (1, .8, .5, 1)
        _Floor ("Height of the ground", Float) = 0
        _Share ("Share", Float) = 1
        _Burn ("Brightness", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+21" "RenderType" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Cull Off ZWrite Off Blend One One ColorMask RGB
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Salute.cginc"
            float _Now, _Floor, _Share, _Burn; float4 _Hub, _Right, _Ahead, _JetA, _JetB, _JetC, _Push[4], _SalWind; half4 _ToneA, _ToneB, _ToneC;
            struct Vertex { float4 vertex : POSITION; float4 uv : TEXCOORD0; float4 b : TEXCOORD1; float4 c : TEXCOORD2; }; // uv.z: driver 0..11 (4 outer, 4 inner, crown 8..); uv.w 1: the flame at its mouth
            struct Pixel { float4 pos : SV_POSITION; float3 uv : TEXCOORD0; half3 col : TEXCOORD1; };
            float turned(float t, out float speed) { float a = 0; speed = 0; for (int k = 0; k < 4; k++) { float d = _Push[k].y, x = saturate((t - _Push[k].x) / d); speed += _Push[k].z * x * x * (3 - 2 * x); a += _Push[k].z * d * (x * x * x - .5 * x * x * x * x) + _Push[k].z * max(0, t - _Push[k].x - d); } return a; }
            float runs(float4 j, float t) { return smoothstep(j.x, j.x + .5, t) * (1 - smoothstep(j.y - .6, j.y, t)); }
            Pixel vert(Vertex i)
            {
                Pixel o; UNITY_INITIALIZE_OUTPUT(Pixel, o); o.pos = float4(0, 0, 2, 1); bool flame = i.uv.w > .5; int jet = (int)(i.uv.z + .5), group = jet < 4 ? 0 : jet < 8 ? 1 : 2; if (!flame && i.b.w > _Share) return o;
                float cycle = 1.7, k = _Now / cycle - i.b.x, n = floor(k), born = flame ? _Now : (n + i.b.x) * cycle, lag = _Now - born; if (born < 0) return o; float4 r = frac(i.c * 3.7 + n * float4(.7549, .5698, .4302, .3247)); float4 j = group == 0 ? _JetA : group == 1 ? _JetB : _JetC; float force = runs(j, born); if (force <= .01 || !flame && r.w > force) return o;
                float speed, a = turned(born, speed); float3 up = cross(_Ahead.xyz, _Right.xyz), from, v; half3 tone = group == 0 ? _ToneA.rgb : group == 1 ? _ToneB.rgb : _ToneC.rgb;
                if (group < 2)
                {
                    a += jet * 1.5708 + (group == 1 ? .7854 : 0); float rad = _Hub.w * (group == 0 ? 1 : .66); float3 out_ = _Right.xyz * cos(a) + up * sin(a), round_ = -_Right.xyz * sin(a) + up * cos(a); float way = speed < 0 ? 1 : -1; from = _Hub.xyz + out_ * rad; float weak = saturate(abs(speed) / 9 + .45);
                    v = round_ * way * j.z * (.6 + .5 * r.x) * weak + out_ * (1.2 + 2.2 * r.y) + round_ * speed * rad * .5 + _Ahead.xyz * (r.z - .5) * 1.5 + (hash3(r.x * 311 + r.y * 71) - .5) * .9;
                }
                else { float f = (jet - 8 - 3) / 3. * .98; float3 d = _Right.xyz * sin(f) + up * cos(f); from = _Hub.xyz + d * _Hub.w; v = d * j.z * (.55 + .55 * sqrt(r.x)) * (1 - .10 * abs(f)) + (hash3(r.x * 311 + r.y * 71) - .5) * 1.5; }
                float life = group == 2 ? .8 + 1.2 * r.y : .45 + .95 * r.y * r.y, u = lag / life; float3 p, now;
                if (flame) { float3 d = normalize(v); p = from; now = d; }
                else { if (u >= 1) return o; float drag = 1.5, g = 6.5, e = exp(-drag * lag), w = g / drag; p = from + float3(v.x * (1 - e) / drag, (v.y + w) * (1 - e) / drag - w * lag, v.z * (1 - e) / drag) + _SalWind.xyz * lag * .3; now = float3(v.x * e, (v.y + w) * e - w, v.z * e); if (p.y < _Floor + .02) { float deep = _Floor + .02 - p.y; p.y = _Floor + .02 + min(deep, .5) * .30 * saturate(1.6 - deep); now.y = abs(now.y) * .25; u = max(u, .45); } }
                float3 view = mul(UNITY_MATRIX_V, float4(p, 1)).xyz, vv = mul((float3x3)UNITY_MATRIX_V, now); float dist = -view.z; if (dist < .15) return o; float px = dot_at(dist), l = length(vv.xy); float2 d = l > .001 ? vv.xy / l : float2(0, 1), c = i.uv.xy;
                if (flame) { float len = (.30 + .10 * hash1(floor(_Now * 30) + jet)) * force * (group == 2 ? 1.6 : 1), wide = max(.045, px); view.xy += d * (c.y * .5 + .5) * len + float2(d.y, -d.x) * c.x * wide * 1.6; o.uv = float3(c, 1); o.col = lerp(tone, half3(1.4, 1.2, 1), .55) * 3 * _Burn * force; }
                else
                {
                    float size = .006 + .011 * r.z * r.z, w = max(size, px * .7), long_ = min(l * .032, .34); view.xy += d * c.y * (w + long_ * .5) - d * long_ * .5 + float2(d.y, -d.x) * c.x * w * 1.5; float heat = 1 - u, flash = r.w * 7 - floor(r.w * 7) > .86 ? exp(-pow((u - .7) * 20, 2)) * 3 : 0;
                    o.uv = float3(c, 0); o.col = (lerp(ember(heat * .95), tone * (.35 + 1.5 * heat), .55) * (.4 + 1.4 * heat) + flash) * min(1, size / (px * .7) * 1.6) * _Burn / sqrt(max(_Share, .05));
                }
                o.pos = mul(UNITY_MATRIX_P, float4(view, 1)); return o;
            }
            half4 frag(Pixel i) : SV_Target
            {
                float x = i.uv.x, y = i.uv.y * .5 + .5; i.col *= _SalSight; if (i.uv.z > .5) return half4(i.col * exp2(-6 * x * x / max(1.1 - y, .1)) * (1 - y) * smoothstep(0, .08, y), 0);
                return half4(i.col * exp2(-4 * x * x) * saturate(1 - x * x) * y * y * saturate((1 - y) * 8) * 1.8, 0);
            }
            ENDCG
        }
    }
}
