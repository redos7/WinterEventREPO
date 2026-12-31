Shader "StarlightCabaret/SaluteStars"
{
    // Stars with their tails, one draw a burst. A corner of the mesh knows its star's throw (POSITION, uv.z), its side and its
    // place along the tail (uv.xy, -1: the round front) and four chances (b). The tail is what the star left behind: older
    // means cooler, lower, wider, and it breaks up into single grains.
    Properties
    {
        _Size ("Half width, widening a second, grains a second, how much it is grains", Vector) = (.07, .05, 40, .8)
        _Burn ("Brightness, cooling of the tail, extra light of the head, flicker", Vector) = (1, 1, 1, .2)
        _Tone0 ("Colour at first", Color) = (1, 1, 1, 1)
        _Tone1 ("Second colour", Color) = (1, 1, 1, 1)
        _Tone2 ("Last colour", Color) = (1, 1, 1, 1)
        _Turn ("The colours run from the middle outwards: from, to; again from, to", Vector) = (99, 100, 99, 100)
        _Mix ("How much the tail is glowing coal instead of colour", Range(0, 1)) = .5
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
            float4 _Size, _Burn, _Turn; half4 _Tone0, _Tone1, _Tone2; float _Mix;
            struct Vertex { float4 vertex : POSITION; float4 uv : TEXCOORD0; float4 b : TEXCOORD1; };
            struct Pixel { float4 pos : SV_POSITION; float4 uv : TEXCOORD0; half3 col : TEXCOORD1; float4 g : TEXCOORD2; };
            Pixel vert(Vertex i)
            {
                Pixel o; UNITY_INITIALIZE_OUTPUT(Pixel, o); o.pos = float4(0, 0, 2, 1);
                float age = _At.w, life = burns(i.b), end = min(age, life), cap = i.uv.y < 0 ? 1 : 0, along = pow(max(i.uv.y, 0), 1.35);
                if (age <= 0 || i.b.w > _Form.z || age - life > _Last.z * 1.05) return o;
                float te = max(end - along * _Last.z, 0), lag = age - te, near = te + .02;
                float3 p = star(i.vertex.xyz, i.uv.z, i.b, te) + left_behind(lag), q = star(i.vertex.xyz, i.uv.z, i.b, near) + left_behind(max(lag - .02, 0));
                float deep = _Hold.w - p.y; p.y = max(p.y, _Hold.w); q.y = max(q.y, _Hold.w); // what comes down goes out in the snow, a hand deep
                float3 view = mul(UNITY_MATRIX_V, float4(p, 1)).xyz, ahead = mul(UNITY_MATRIX_V, float4(q, 1)).xyz; float dist = -view.z; if (dist < .15) return o;
                float2 dir = ahead.xy / max(-ahead.z, .1) - view.xy / dist; float len = length(dir); dir = len > 1e-5 ? dir / len : float2(0, 1);
                float px = dot_at(dist), own = _Size.x * (.75 + .5 * i.b.z) * lerp(1, .55, saturate(along * 1.2)) + _Size.y * lag, w = max(own, px * .8);
                view.xy += float2(dir.y, -dir.x) * i.uv.x * w * 1.6 + dir * cap * w * 1.6;
                o.pos = mul(UNITY_MATRIX_P, float4(view, 1)); o.uv = float4(i.uv.x * 1.6, cap * 1.6, te, lag);
                // Colour: each wave runs from the middle of the flower to its rim.
                float far = saturate(length(p - _At.xyz) * _Fly.y / max(_Fly.x * i.uv.z, .01)); if (_Form.x > 1.5) far = saturate(length(i.vertex.xyz) * _Form.y);
                float one = smoothstep(far - .10, far + .10, (age - _Turn.x) / max(_Turn.y - _Turn.x, .01) * 1.25 - .12), two = smoothstep(far - .10, far + .10, (age - _Turn.z) / max(_Turn.w - _Turn.z, .01) * 1.25 - .12);
                half3 tone = lerp(lerp(_Tone0.rgb, _Tone1.rgb, one), _Tone2.rgb, two);
                float heat = exp(-_Burn.y * lag), left = saturate((life - te) / max(life * .30, .05)), start = 1 - exp(-te * 30);
                // The first tenths are white with heat, whatever the star is made of.
                float white = exp(-te * 7) * exp(-lag * 5); half3 coal = ember(.18 + .80 * heat * (.55 + .45 * left)); half3 body = lerp(tone * heat, coal * heat, _Mix * saturate(lag * 4 + .15));
                body = lerp(body, half3(1.7, 1.55, 1.3), white * .8);
                float dim = lerp(.12, 1, left) * min(1, own / (px * .8)) * lerp(.45, 1, start), flick = 1 - _Burn.w * hash1(floor(age * 24) + i.b.y * 731);
                float head = exp(-lag * 26) * (age < life ? 1 : 0);
                float heart = _Form.x < 1.5 ? lerp(.035, 1, smoothstep(.04, .80, length(p - _At.xyz) * _Fly.y / max(_Fly.x, .01))) / (1 + .22 * max(0, w / px - 1.2)) : 1; if (_AxisY.w > .5) heart = 1;
                o.col = (body * heart + tone * head * _Burn.z * lerp(.35, 1, heart)) * _Burn.x * dim * flick / sqrt(max(_Form.z, .05)); o.col *= saturate(1 - deep * 5);
                o.g = float4(i.b.x * 97 + i.b.z * 31, w / px, saturate(lag * 5) * _Size.w, _Last.z); return o;
            }
            half4 frag(Pixel i) : SV_Target
            {
                float x = i.uv.x, r2 = x * x + i.uv.y * i.uv.y, wire = exp2(-9 * r2) + .22 * exp2(-2.2 * r2) * saturate(1.7 - r2);
                // Grains: born one after another, each with a place of its own across the tail, a life and a flicker.
                float s = i.uv.z * _Size.z, fine = fwidth(s); float lanes = i.g.y > 3 ? 3 : 1; float2 c = float2(s, (x / 3.2 + .5) * lanes), id = floor(c), f = frac(c) - .5; float h = hash2(id + i.g.x), k = hash2(id.yx + i.g.x + 7.7);
                float live = smoothstep(0, .25, h * 1.25 - i.uv.w / max(i.g.w, .1)), grain = exp2(-14 * (f.x + (k - .5) * .5) * (f.x + (k - .5) * .5) - (lanes > 1 ? 10 : 0) * (f.y + (h - .5) * .4) * (f.y + (h - .5) * .4)) * live * 3.2 * (.4 + h);
                float shape = lerp(wire, lerp(grain * exp2(-1.4 * r2), wire * .9, saturate(fine * 1.6 - .3)), i.g.z);
                return half4(i.col * shape * _SalSight, 0);
            }
            ENDCG
        }
    }
}
