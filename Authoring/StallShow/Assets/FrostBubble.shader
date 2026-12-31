Shader "StarlightCabaret/FrostBubble"
{
    // A soap bubble in the frost. Wet: a film some hundreds of millionths of a millimetre thick, thinner above than below, its
    // colours by thickness and angle as light really makes them, swirling; two windows of light in it, one upright, one on its
    // head. Then ice flowers climb over it from below (_Frost says when each place freezes), it stands still, white and dull.
    // Broken: the same skin in pieces (corner stream a: the middle of its piece and its chance), wet ones shrink to drops.
    Properties
    {
        _Frost ("When it freezes (r), how bright the crystal (g)", 2D) = "white" {}
        _Hall ("What is around, when it is not the open sky", CUBE) = "black" {}
        _Inside ("0 under the sky, 1 in the hall", Float) = 0
        _T ("Room clock", Float) = 0
        _State ("frozen 0..1, seconds since it broke (below 0: whole), its chance, how much it wobbles", Vector) = (0, -1, 0, 1)
        _Kind ("still blown at the ring: how far it is pulled out (0 round), its opening 0..1; drops the ground is under it by (metres)", Vector) = (0, 0, 1, 0)
        _Shard ("Colour of silvered glass in pieces (a 1), for a broken bauble", Color) = (0, 0, 0, 0)
        _Least ("Seen through fog at least by", Range(0, 1)) = .05
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+3" "RenderType" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        ZWrite Off Blend One OneMinusSrcAlpha ColorMask RGB
        CGINCLUDE
        #include "Show.cginc"
        #include "UnityLightingCommon.cginc"
        sampler2D _Frost; samplerCUBE _Hall; float _Inside, _T, _Least; half4 _Shard;
        UNITY_INSTANCING_BUFFER_START(Each)
        UNITY_DEFINE_INSTANCED_PROP(float4, _State)
        UNITY_DEFINE_INSTANCED_PROP(float4, _Kind)
        UNITY_INSTANCING_BUFFER_END(Each)
        struct Vertex { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float4 a : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Pixel { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; float3 world : TEXCOORD2; float3 own : TEXCOORD3; float4 k : TEXCOORD4; UNITY_VERTEX_INPUT_INSTANCE_ID };
        float3 spin(float3 v, float3 axis, float a) { float s = sin(a), c = cos(a); return v * c + cross(axis, v) * s + axis * dot(axis, v) * (1 - c); }
        Pixel make(Vertex v, float side)
        {
            Pixel o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Pixel, o); UNITY_TRANSFER_INSTANCE_ID(v, o); float4 s = UNITY_ACCESS_INSTANCED_PROP(Each, _State), kind = UNITY_ACCESS_INSTANCED_PROP(Each, _Kind);
            float3 p = v.vertex.xyz, n = v.normal; float seed = s.z * 40, soft = s.w * (1 - s.x); float t = _T * 6 + seed;
            // The first ways a drop can swing: egg, pear and a slow quiver.
            float3 ax = normalize(float3(sin(seed), .7, cos(seed * 1.7))), bx = normalize(cross(ax, float3(.3, 1, .2))); float d1 = dot(n, ax), d2 = dot(n, bx);
            float w = .085 * (1.5 * d1 * d1 - .5) * sin(t * 1.9) + .050 * (2.5 * d2 * d2 * d2 - 1.5 * d2) * sin(t * 2.9 + 1) + .035 * d1 * d2 * sin(t * 4.1 + 2); p *= 1 + w * soft;
            if (kind.x > 0) { float back = saturate(-n.z * .5 + .5); p.z -= kind.x * back * back * .9; p.xy *= lerp(1, .62, kind.x * back); } // held by the ring it is drawn out like a pear
            float gone = 1, broken = s.y; float size = length(unity_ObjectToWorld._m00_m10_m20);
            if (broken >= 0)
            {
                float3 mid = v.a.xyz; float r = v.a.w, r2 = frac(r * 7.31), r3 = frac(r * 13.7); bool ice = s.x > .5;
                if (ice)
                {
                    // Thin plates: they burst a little outward, fall, tip over, slide and lie; then the frost has them.
                    float3 out_ = normalize(mid + float3(0, .25, 0)); float speed = lerp(.25, 1.5, r2 * r2) / max(size, .02); float3 way = out_ * speed; way.y += .5 * r3 / max(size, .02); float g = 9 / max(size, .02), low = -kind.z / max(size, .02) + .02; float a = broken, y = mid.y + way.y * a - .5 * g * a * a;
                    float tl = (way.y + sqrt(max(way.y * way.y + 2 * g * (mid.y - low), 0))) / g, stay = min(a, tl); float3 at = mid + way * stay; at.y = a < tl ? y : low; at.xz += way.xz * .10 * (1 - exp(-max(a - tl, 0) * 9)) * tl; float3 axis = normalize(float3(r2 - .5, .2, r3 - .5)); float turn = stay * lerp(4, 17, r3); p = spin(p - mid, axis, turn) * (1 - smoothstep(1.6 + 2 * r, 2.6 + 2 * r, a)) + at; n = spin(n, axis, turn);
                }
                else
                {
                    // Wet: the skin tears open from one point within a blink and is a breath of drops.
                    float far = acos(clamp(dot(normalize(mid), normalize(float3(sin(seed * 3), .55, cos(seed * 3)))), -1, 1)) / 3.1416, tear = broken / .075; if (tear > far) { float a = broken - far * .075; float3 way = normalize(mid) * lerp(.5, 2.2, r2) / max(size, .02) * .35; p = (p - mid) * lerp(.55, .10, saturate(a * 14)) + mid + way * (1 - exp(-a * 7)) / 3 - float3(0, 1.6 * a * a / max(size, .02), 0); gone = 1 - smoothstep(.18, .42 + .2 * r, a); } 
                }
            }
            o.world = mul(unity_ObjectToWorld, float4(p, 1)).xyz; o.n = normalize(mul((float3x3)unity_ObjectToWorld, n)); o.own = v.normal; o.uv = v.uv; o.k = float4(clear_air(length(o.world - _WorldSpaceCameraPos), _Least), gone, kind.y, side); o.pos = mul(UNITY_MATRIX_VP, float4(o.world, 1)); if (gone <= 0) o.pos = float4(0, 0, 2, 1); return o;
        }
        half3 around(float3 d, float blur) { half3 sky = lerp(half3(.30, .36, .50), half3(.055, .075, .16), saturate(d.y * 1.6 + .35)); sky = lerp(sky, half3(.42, .48, .62), smoothstep(-.05, -.6, d.y)); return lerp(sky + ShadeSH9(float4(d, 1)) * .4, texCUBElod(_Hall, float4(d, blur)).rgb * 1.5, _Inside); }
        float pane(float2 p) { p = abs(p); float2 e = smoothstep(1, .82, p); return e.x * e.y * (1 - .8 * smoothstep(.10, .04, min(p.x, p.y))); } // a window with its cross
        half4 paint(Pixel i, float face)
        {
            UNITY_SETUP_INSTANCE_ID(i); float4 s = UNITY_ACCESS_INSTANCED_PROP(Each, _State); float seed = s.z * 40; float3 to = normalize(_WorldSpaceCameraPos - i.world), n = i.n * (dot(i.n, to) < 0 ? -1 : 1); float c = saturate(dot(n, to)), fres = .035 + .965 * pow(1 - c, 4.2);
            // ---- the film
            float up = i.own.y * .5 + .5, flow = _T * .22 * (1 - s.x); float2 q = float2(i.uv.x * 6.2832, up * 4); float2 warp = float2(fbm2(float2(sin(q.x), cos(q.x)) * 1.3 + q.y + flow + seed), fbm2(float2(cos(q.x), sin(q.x)) * 1.7 - q.y * .8 - flow * 1.3 + seed));
            float thick = lerp(690, 170, smoothstep(0, 1.02, up + (warp.x - .47) * .36)) + 230 * (warp.y - .47); float inner = sqrt(1 - (1 - c * c) / 1.77); float3 phase = 4 * 3.14159 * 1.33 * thick * inner / float3(650, 532, 445); half3 film = .5 - .5 * cos(phase); film = lerp(dot(film, .333), film, 1.35); film *= smoothstep(20, 130, thick);
            float3 r = reflect(-to, n); half3 seen = around(r, 1); float lum = dot(seen, half3(.3, .5, .2)); half3 wet = saturate(film) * (seen * 1.1 + lum * .5 + .05) * (.15 + 2.1 * fres);
            // Two lights of the lamp or the moon: one upright on the near skin, one upside down from within.
            float3 l = normalize(_WorldSpaceLightPos0.xyz + float3(0, .35, 0)); float3 cam = mul((float3x3)UNITY_MATRIX_V, n); float2 a = (cam.xy - float2(-.42, .46)) * float2(6.5, 5.2), b = (cam.xy - float2(.40, -.44)) * float2(9, 7.5); half3 lampc = lerp(half3(.85, .92, 1.05), half3(1.1, .86, .58), _Inside); wet += lampc * (pane(a) * .75 + pane(b) * .38) * (.75 + .5 * film);
            half veil = saturate(.05 + .34 * fres) ; half4 col = half4(wet, veil);
            // ---- the ice
            float2 f = tex2D(_Frost, i.uv * float2(2, 1)).rg; float when = f.x * .92 + .04, z = s.x * 1.06, ice = smoothstep(when - .015, when + .015, z), edge = exp(-pow((z - when) / .022, 2)) * step(.001, s.x) * step(s.x, .999);
            if (s.x > 0)
            {
                half ndl = dot(n, l) * .5 + .5, back = pow(saturate(dot(-to, l) * .5 + .5), 2); half3 lit = _LightColor0.rgb * (.55 * ndl + .30 * back) * lerp(1, .5, _Inside) + ShadeSH9(float4(n, 1)) * .8 + around(n, 4) * .55; half crystal = f.y; float2 gp = i.uv * float2(190, 95), gc = floor(gp); float h = hash2(gc + floor(seed)); half glint = step(.86, h) * pow(saturate(.5 + .5 * sin(dot(to, float3(31, 47, 23)) * (1 + h) + h * 60)), 30) * smoothstep(.5, .1, length(frac(gp) - .5));
                half3 white = lit * lerp(half3(.52, .66, .90), half3(1, 1.02, 1.06), crystal) * (.68 + .80 * crystal) + glint * 1.1 + fres * seen * .45; half cover = saturate(.20 + .62 * crystal + .25 * fres); col = lerp(col, half4(white * cover, cover), ice); col.rgb += half3(.75, .92, 1.15) * edge * .55; col.a = saturate(col.a + edge * .2);
            }
            if (_Shard.a > .5) { half3 silver = around(r, 0) * lerp(half3(1, 1, 1), _Shard.rgb * 1.9 + .06, face > 0 ? .85 : .15); half flash = pow(saturate(dot(r, l)), 40); col = half4(silver + flash * 1.3 + _Shard.rgb * (_LightColor0.rgb * .25 + ShadeSH9(float4(n, 1)) * .5), 1); face = 1; }
            // Where it hangs on the ring the skin is open.
            float gone = i.k.y; col *= gone; col.rgb *= i.k.x; if (face < 0) col *= .55; return col;
        }
        ENDCG
        Pass
        {
            Tags { "LightMode" = "ForwardBase" } Cull Front
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            Pixel vert(Vertex v) { return make(v, -1); }
            half4 frag(Pixel i) : SV_Target { return paint(i, -1); }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode" = "ForwardBase" } Cull Back
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            Pixel vert(Vertex v) { return make(v, 1); }
            half4 frag(Pixel i) : SV_Target { return paint(i, 1); }
            ENDCG
        }
    }
}
