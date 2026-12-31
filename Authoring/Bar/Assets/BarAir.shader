// What moves in the bar's air, all in one drawing: tongues of fire, sparks, steam of the boiler, dust in the lamps' light, a thin haze under each lamp, a soft light round what shines, snow blown
// in at the street door, smoke of the chimney. Everything is worked out from the room's clock, so everybody sees the same. uv: the corner (-1..1), kind, its own number; uv1: sizes and what it needs.
Shader "StarlightCabaret/BarAir"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Bar.cginc"
            float4 _Air;                       // x the street door open 0..1, y the hall's door, z how much of the haze is drawn, w steam of the boiler 0..1
            float4 _Walk[8]; float4 _Pace[8];  // guests near: where, and which way they go: the haze goes with them
            struct V { float4 vertex : POSITION; float3 normal : NORMAL; float4 paint : COLOR; float4 uv : TEXCOORD0; float4 more : TEXCOORD1; };
            struct F { float4 pos : SV_POSITION; float4 uv : TEXCOORD0; float4 paint : TEXCOORD1; float4 more : TEXCOORD2; float3 at : TEXCOORD3; float3 n : TEXCOORD4; };
            float h1(float p) { p = frac(p * .1031); p *= p + 33.33; p *= p + p; return frac(p); }
            F vert(V v)
            {
                F o; int k = (int)(v.uv.z + .5); float seed = v.uv.w, t = _BarTime.x; float3 p = v.vertex.xyz, eye = mul(_BarIn, float4(_WorldSpaceCameraPos, 1)).xyz; float2 c = v.uv.xy, size = v.more.xy; float fade = 1; float3 f = normalize(eye - p), r = normalize(cross(float3(0, 1, 0), f)), u = cross(f, r);
                if (k == 0) { u = float3(0, 1, 0); r = normalize(cross(u, float3(f.x, 0, f.z))); p += r * c.x * size.x + u * (c.y * .5 + .5) * size.y * (.80 + .30 * _BarTime.y * n2(float2(t * 1.3, seed))); }
                else if (k == 1) { float life = frac(t * v.more.z + seed * 7.31), a = seed * 97; p += float3(sin(a + life * 5) * .10, life * v.more.w, cos(a * 1.7 + life * 4) * .06) ; fade = saturate(life * 9) * saturate((1 - life) * 2.5) * step(.35, h1(floor(t * v.more.z + seed * 7.31) + seed * 31)); p += (r * c.x + u * c.y) * size.x * fade; }
                else if (k == 2 || k == 7) { float life = frac(t * v.more.z + seed), grow = lerp(.25, 1.3, life); float3 way = k == 2 ? float3(.05 * sin(t * .4 + seed * 9), life * v.more.w, -.10 * life) : float3((.5 + .3 * sin(t * .13)) * life * v.more.w * .5, life * v.more.w, -.3 * life * v.more.w); p += way; float a = seed * 6.28 + t * .15; float2 q = float2(c.x * cos(a) - c.y * sin(a), c.x * sin(a) + c.y * cos(a)); p += (r * q.x + u * q.y) * size.x * grow; fade = saturate(life * 6) * pow(1 - life, 1.6) * (k == 2 ? _Air.w : 1); }
                else if (k == 3) { float3 q = float3(sin(t * .11 + seed * 41), sin(t * .07 + seed * 23), cos(t * .09 + seed * 67)) * v.more.w; p += q; [unroll] for (int g = 0; g < 8; g++) { float3 d = p - _Walk[g].xyz; float near = exp(-dot(d, d) * 1.8) * _Walk[g].w; p += _Pace[g].xyz * near * .30; } f = normalize(eye - p); r = normalize(cross(float3(0, 1, 0), f)); u = cross(f, r); float dist = length(eye - p); p += (r * c.x + u * c.y) * size.x * (1 + dist * .10); fade = saturate(1.2 - dist * .12) * (.35 + .65 * pow(.5 + .5 * sin(t * (.6 + seed) + seed * 50), 3)); }
                else if (k == 5) { float life = frac(t * v.more.z + seed), a = seed * 89; p += float3(-life * v.more.w, -life * life * 1.1 + .15 * sin(a + life * 9), .35 * sin(a * 1.3 + life * 6) * life); p += (r * c.x + u * c.y) * size.x; fade = _Air.x * saturate(life * 8) * saturate((1 - life) * 3); }
                else if (k == 6) { float d = length(eye - p); p += f * min(.06, d * .1) + (r * c.x + u * c.y) * size.x; }
                o.at = p; o.pos = UnityWorldToClipPos(mul(p - float3(_BarIn._m03, _BarIn._m13, _BarIn._m23), (float3x3)_BarIn)); o.uv = v.uv; o.paint = v.paint; o.more = v.more; o.more.x = fade; o.n = v.normal; return o;
            }
            float4 air(F i)
            {
                int k = (int)(i.uv.z + .5); float2 c = i.uv.xy; float seed = i.uv.w, t = _BarTime.x, fade = i.more.x; float3 tint = i.paint.rgb; float d2 = dot(c, c), soft = saturate(1 - d2); soft *= soft;
                if (k == 0)
                {
                    // A tongue: hollow and blue at its foot, white gold in the middle, torn at the tip by what rises through it.
                    float y = c.y * .5 + .5, up = t * 1.9 + seed * 17, tear = n2(float2(c.x * 2.2 + seed * 31, y * 2.4 - up)) * .65 + n2(float2(c.x * 5.1 + seed * 13, y * 5.2 - up * 1.7)) * .35, lean = c.x + (n2(float2(y * 1.7 - up * .6, seed * 7)) - .5) * y * 1.1, wide = lerp(.80, .10, pow(y, .8)) * smoothstep(0, .12, y), body = smoothstep(wide, wide * .25, abs(lean)) * smoothstep(1.0, .35, y + (tear - .5) * 1.1) * smoothstep(1, .84, y) * smoothstep(0, .16, y), heart = body * smoothstep(.55, .0, abs(lean) / max(wide, .01)) * smoothstep(.85, .1, y);
                    float3 fire = lerp(float3(1, .22, .02), float3(1, .62, .16), heart) * body + float3(.55, .42, .22) * heart * heart; fire += float3(.02, .05, .17) * body * smoothstep(.26, .06, y); return float4(fire * tint * _BarTime.y, body * .25);
                }
                if (k == 1) return float4(float3(1.4, .55, .12) * soft * fade * _BarTime.y, 0);
                if (k == 2 || k == 7) { float w = n2(c * 1.6 + float2(seed * 40, t * .35)) * .6 + n2(c * 3.7 - float2(t * .5, seed * 20)) * .4, a = soft * smoothstep(.25, .75, w) * fade * i.more.y; return float4(tint * a, a * .8); }
                if (k == 3) return float4(tint * (soft * fade * i.more.y), 0);
                if (k == 4)
                {
                    // Under a shade the haze shows the lamp's cone: thickest under the lamp, moving slowly, stirred by whoever walks through it.
                    float3 eye = mul(_BarIn, float4(_WorldSpaceCameraPos, 1)).xyz, way = normalize(i.at - eye); float side = pow(saturate(abs(dot(normalize(i.n), way))), 1.7), down = c.y, dist = length(i.at - eye); float3 q = i.at; [unroll] for (int g = 0; g < 8; g++) { float3 d = q - _Walk[g].xyz; q -= _Pace[g].xyz * exp(-dot(d, d) * 1.1) * _Walk[g].w * .55; }
                    float smoke = n2(q.xz * 1.7 + float2(q.y * 1.1 - t * .05, t * .035)) * .6 + n2(q.xy * 3.1 + float2(t * .04, q.z * 2)) * .4; return float4(tint * (side * pow(1 - down, 1.5) * smoothstep(0, .06, down) * smoothstep(.15, .85, smoke) * _Air.z * saturate(dist * .8 - .15)), 0);
                }
                if (k == 5) { float a = soft * fade; return float4(tint * a, a * .9); }
                // The glow along the sign's tubes: a band that lies on them, bright in its middle.
                if (k == 8) { float e = saturate(1 - sqrt(d2)); return float4(tint * (e * e * i.more.y * _BarTime.z * _Show.w), 0); }
                return float4(tint * (pow(saturate(1 - sqrt(d2)), 2.4) * i.more.y * (seed > .5 ? _BarTime.z : 1)), 0);
            }
            float4 frag(F i) : SV_Target { float4 c = air(i); c.rgb = lifted(c.rgb, _Show.y); return c; }
            ENDCG
        }
    }
    FallBack Off
}
