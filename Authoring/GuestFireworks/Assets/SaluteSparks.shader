Shader "StarlightCabaret/SaluteSparks"
{
    // Single sparks: shed by the stars on their way (0: glitter that flashes a little after it has left), thrown out as a star
    // ends (1: crackle), or snow that comes down from a broken crystal (2). A quad knows its star's throw and its own chances.
    Properties
    {
        _Kind ("0 glitter, 1 crackle, 2 snow", Float) = 0
        _Grain ("Size, seconds of life, kick, fall", Vector) = (.05, 1, 1.2, 2.4)
        _Burn ("Brightness, share that flashes, cycle of births, -", Vector) = (1, .5, 1.3, 0)
        _Tone0 ("Colour", Color) = (1, .6, .2, 1)
        _Tone1 ("Colour of the flash", Color) = (1, .9, .7, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+22" "RenderType" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Cull Off ZWrite Off Blend One One ColorMask RGB
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "SaluteStar.cginc"
            float _Kind; float4 _Grain, _Burn; half4 _Tone0, _Tone1;
            struct Vertex { float4 vertex : POSITION; float4 uv : TEXCOORD0; float4 b : TEXCOORD1; float4 c : TEXCOORD2; }; // c: own chances
            struct Pixel { float4 pos : SV_POSITION; float3 uv : TEXCOORD0; half3 col : TEXCOORD1; };
            Pixel vert(Vertex i)
            {
                Pixel o; UNITY_INITIALIZE_OUTPUT(Pixel, o); o.pos = float4(0, 0, 2, 1); float age = _At.w; if (i.c.w > _Form.z || age <= 0) return o;
                float life = burns(i.b), born, lag; float3 p, along = 0; half3 col; float size = _Grain.x * (.55 + .9 * i.c.y * i.c.y), cross_ = 0;
                if (_Kind > 1.5)
                {
                    // Snow from where the crystal broke: it leaves in its own time, flutters, turns, and shines when a face is turned to one.
                    born = _Hold.x + i.b.x * _Hold.z; lag = age - born; float3 from = _At.xyz + to_world(i.vertex.xyz); float fall = _Grain.w * (.7 + .6 * i.c.x), sway = .35 + .5 * i.c.y;
                    // Before it breaks they already glint in the crystal.
                    float t = max(lag, 0), clock = lag < 0 ? age * .55 : t; float3 kick = to_world(float3(i.c.x - .5, i.c.y - .5, i.c.z - .5)) * .9; p = from + kick * (1 - exp(-1.6 * t)) * _Grain.z + _SalWind.xyz * t * .9; p.y -= fall * (t - (1 - exp(-1.8 * t)) / 1.8);
                    p.xz += sway * float2(sin(t * (1.1 + i.c.z) + i.c.x * 40), cos(t * (.9 + i.c.x) + i.c.y * 40)) * saturate(t * .4);
                    float lies = p.y < _Hold.w ? 1 : 0, down = (from.y - _Hold.w) / fall; p.y = max(p.y, _Hold.w + .015); float melt = lies > 0 ? saturate(1 - (t - down) / (2.5 + 3 * i.c.y)) : 1; if (melt <= 0) return o;
                    float turn = sin((lies > 0 ? down : clock) * (3 + 6 * i.c.z) + i.c.y * 50 + (lies > 0 ? age * .15 : 0)), glint = pow(saturate(turn), 14); float seen = lag < 0 ? .95 * smoothstep(_Fly.x, _Fly.x + 1.1, age) : 1;
                    float power = (.22 + 1.7 * glint) * melt * seen; col = lerp(_Tone0.rgb, _Tone1.rgb, glint) * power * _Burn.x; cross_ = glint > .35 && i.c.w < .16 * _Form.z ? 1 : 0; size *= 1 + cross_ * 2.6 * glint;
                }
                else if (_Kind > .5)
                {
                    // Crackle: it goes off somewhere round the place where its star ended.
                    born = life * (.86 + .22 * i.c.z) + i.b.w * .25; lag = age - born; float d = .10 + .16 * i.c.y; if (lag < 0 || lag > d) return o; float e = life * .98;
                    p = star(i.vertex.xyz, i.uv.z, i.b, e) + (hash3(i.c.x * 913 + i.c.y * 57) - .5) * _Grain.z * 2 * (.4 + i.c.z); p.y -= _Fly.z / _Fly.y * (born - e); float u = lag / d; col = lerp(_Tone1.rgb, _Tone0.rgb, u) * (1 - u) * (1 - u) * 3 * _Burn.x; size *= 3.5 * (1.2 - u * .5); cross_ = 1;
                }
                else
                {
                    float cycle = _Burn.z, k = age / cycle - i.c.x, n = floor(k); born = (n + i.c.x) * cycle; lag = age - born; float3 r = frac(i.c.yzw * 7.13 + n * float3(.7549, .5698, .4302)); float mine = _Grain.y * (.35 + .65 * r.x);
                    if (born < .03 || born > life || lag > mine) return o; float3 kick = hash3(n * 17.3 + i.c.y * 411 + i.b.x * 97) - .5; float s = (1 - exp(-2.2 * lag)) / 2.2;
                    float3 a = star(i.vertex.xyz, i.uv.z, i.b, born), b2 = star(i.vertex.xyz, i.uv.z, i.b, born + .02); float3 v = (b2 - a) / .02; p = a + v * .22 * s + kick * _Grain.z * 2 * s + _SalWind.xyz * _Fly.w * (lag - s); p.y -= _Grain.w * (lag - s); along = v * .22 + kick * _Grain.z * 2 - float3(0, _Grain.w * lag, 0);
                    float u = lag / mine, flash = r.y < _Burn.y ? exp(-pow((u - .35 - .5 * r.z) * 22, 2)) : 0; col = ember(.62 * (1 - u)) * _Tone0.rgb * (1 - u) * 1.1 + _Tone1.rgb * flash * 3.6; col *= _Burn.x * lerp(.25, 1, saturate((life - born) / (life * .3))); size *= 1 + 1.3 * flash; cross_ = flash > .5 && r.z > .72 ? 1 : 0; size *= 1 + cross_ * 3;
                    if (p.y < _Hold.w) return o;
                }
                float3 view = mul(UNITY_MATRIX_V, float4(p, 1)).xyz; float dist = -view.z; if (dist < .2) return o; float px = dot_at(dist), least = px * (cross_ > 0 ? 2.2 : .75), w = max(size, least); col *= min(1, size / least);
                float2 c = i.uv.xy; if (cross_ > 0) { float a = i.c.z * 6.28; view.xy += mul(float2x2(cos(a), -sin(a), sin(a), cos(a)), c) * w * 1.5; }
                else { float3 vv = mul((float3x3)UNITY_MATRIX_V, along); float l = length(vv.xy); float2 d = l > .01 ? vv.xy / l : float2(0, 1); view.xy += (d * c.y * (1 + min(l * .05 / w, 3)) + float2(d.y, -d.x) * c.x) * w * 1.4; }
                o.pos = mul(UNITY_MATRIX_P, float4(view, 1)); o.uv = float3(c, cross_); o.col = col / sqrt(max(_Form.z, .05)); return o;
            }
            half4 frag(Pixel i) : SV_Target
            {
                i.col *= _SalSight; float r2 = dot(i.uv.xy, i.uv.xy), rim = saturate(1 - r2); if (i.uv.z > .5) { float2 a = abs(i.uv.xy); return half4(i.col * (exp2(-34 * min(a.x, a.y)) * exp2(-4.5 * r2) * rim + 1.3 * exp2(-30 * r2)), 0); }
                return half4(i.col * exp2(-4 * r2) * rim * 1.5, 0);
            }
            ENDCG
        }
    }
}
