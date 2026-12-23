Shader "StarlightCabaret/Finery"
{
    Properties { _Art ("Art", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        CGPROGRAM
        #pragma target 4.0
        #pragma surface surf Standard fullforwardshadows vertex:vert addshadow nolightmap nodynlightmap nodirlightmap nometa
        #include "Finery.cginc"
        sampler2D _Art; float _Fill;      // a lamp of its own, where no light reaches
        struct appdata
        {
            float4 vertex : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; fixed4 color : COLOR;
            float4 texcoord : TEXCOORD0; float4 texcoord1 : TEXCOORD1; float4 texcoord2 : TEXCOORD2; float4 texcoord3 : TEXCOORD3;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Input
        {
            fixed4 color : COLOR; nointerpolation float4 mat; float4 at; float3 eye; float3 worldNormal; float facing : VFACE; INTERNAL_DATA
        };
        void vert(inout appdata v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            Move(v.vertex.xyz, v.normal, v.texcoord1, v.texcoord2, v.texcoord3);
            float3 t = normalize(cross(v.normal, abs(v.normal.y) < .85 ? float3(0, 1, 0) : float3(0, 0, 1)));
            v.tangent = float4(t, 1);
            o.mat = v.texcoord; o.at = v.texcoord3;
            float3 e = ObjSpaceViewDir(v.vertex);
            // Seen in the surface's own frame: along it, up it, out of it.
            float3 b = cross(v.normal, t);
            o.eye = float3(dot(e, t), dot(e, b), dot(e, v.normal));
        }
        float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
        float2 hash2(float2 p) { float h = hash(p); return float2(h, hash(p + h + 7.1)); }
        float3 Stars(float2 uv, float cell, float size, float tw)
        {
            uv /= cell; float2 c = floor(uv), f = frac(uv); float2 h = hash2(c);
            float2 d = f - (.25 + .5 * h);
            float w = max(length(fwidth(uv)) * .5, size), e = size / w;
            float r = dot(d, d) / (w * w), s = exp(-r * 2.2) * e * e;
            float bright = pow(hash(c + 3.7), 5);
            float twinkle = .75 + .25 * sin(_Clock * (.6 + h.x * 1.7) + h.y * 40);
            return s * bright * lerp(1, twinkle, tw) * lerp(float3(.62, .78, 1), float3(1, .88, .68), h.y) * step(.35, hash(c + 9.2));
        }
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            int kind = (int)(IN.mat.z + .5);
            float ao = IN.color.a, glow = IN.mat.w;
            float3 base = GammaToLinearSpace(IN.color.rgb), emit = 0;
            float metal = IN.mat.x, smooth = IN.mat.y;
            float3 eye = normalize(IN.eye); float2 bump = 0; float2 uv = IN.at.xy;
            float side = IN.facing >= 0 ? 1 : -1; 
            float fres = pow(1 - saturate(abs(eye.z)), 4);
            if (kind == 1)              // brushed
            {
                float g = hash(floor(uv * float2(40, 900))) - .5;
                float k = saturate(1 - fwidth(uv.y) * 700);
                smooth += g * .16 * k; base *= 1 + g * .12 * k;
            }
            else if (kind == 11)        // graining in small circles
            {
                float2 g = uv / .0125; g.x += .5 * fmod(abs(floor(g.y)), 2); float2 f = frac(g) - .5;
                float k = saturate(1 - length(fwidth(g)) * 1.4); float r = length(f) + 1e-4;
                bump = f / r * .22 * k * sin(r * 34); base *= 1 - .16 * k * smoothstep(.38, .5, r);
                // A little lamp behind the plate: the heart is warm in the dark, and beats with the balance.
                float beat = .82 + .18 * cos(_Phase * 12.566371);
                emit = float3(1, .42, .11) * (3.4 * exp(-dot(uv + .02, uv + .02) * 190) + .25) * beat * lerp(.05, 1, _Live);
            }
            else if (kind == 2)         // clear blue enamel over an engine-turned ground
            {
                float2 q = float2(uv.x * 36, uv.y * 105); float wav = q.y + 1.15 * sin(q.x);
                float k = saturate(1 - length(fwidth(q)) * .7);
                float l = abs(frac(wav * .5 + .5) * 2 - 1);
                float sheen = pow(saturate(1 - abs(eye.x * .9 + .35 * cos(q.x))), 3);
                base = lerp(base * .62, base * 1.5 + float3(.004, .014, .06), lerp(.45, l * sheen, k));
                bump = float2(cos(q.x) * .10, .13 * sign(frac(wav * .5) - .5)) * k * .35;
            }
            else if (kind == 3)         // cut scrollwork
            {
                float2 q = uv * float2(3.5 / 1.5708, 1 / .062);
                float4 a = tex2D(_Art, float2(frac(q.x) * .234375 + .0078125, frac(q.y) * .234375 + .0078125));
                float k = saturate(1.3 - length(fwidth(q)) * 7);
                base *= lerp(.82, lerp(.30, 1.12, a.g), k); smooth *= lerp(.92, lerp(.55, 1.05, a.g), k);
                metal *= lerp(1, .35 + .65 * a.g, k);
                bump = (a.rb - .5) * .8 * k;
            }
            else if (kind == 4 && side > 0)     // a window into the night
            {
                float inv = 1 / max(eye.z, .30); float2 run = -eye.xy * inv;   // where the sight line goes, behind the cloth
                run.y = -run.y;
                float2 far = uv + run * .55 + float2(_Clock * .0011, 0);
                float neb = sin(far.x * 9 + sin(far.y * 7) * 1.4) * sin(far.y * 8.5 - far.x * 3.1);
                float band_ = exp(-pow((far.y - .30 + .35 * sin(far.x * 2.4)) * 5.2, 2));
                base = float3(.004, .007, .024);
                float dust = .5 + .5 * sin(far.x * 31 + 2 * sin(far.y * 23)) * sin(far.y * 37 + 2 * sin(far.x * 19));
                emit = lerp(float3(.022, .034, .150), float3(.005, .010, .052), saturate(uv.y * 1.75)) * (.72 + .28 * neb) + lerp(float3(.030, .045, .170), float3(.120, .045, .165), saturate(neb)) * band_ * (.45 + .55 * dust);
                emit += Stars(far, .0105, .10, .3) * 1.1 + Stars(far * 1.7 + 5.2, .0165, .085, .3) * (.5 + 2 * band_) + Stars(uv + run * .24 + 3.1, .030, .066, 1) * 1.7 + Stars(uv + run * .10 + 7.7, .071, .046, 1) * 3.0;
                // Figures among the stars, near enough to slide over the rest.
                float2 c = uv + run * .055; c = float2(c.x / .98 + .5, c.y / .58);
                float4 a = tex2D(_Art, float2(saturate(c.x), .5 + .5 * saturate(1 - c.y)));
                float w = frac(_Clock * .021), trace = saturate((w * 1.5 - a.b) * 9) * saturate((1.12 - w) * 8);
                emit += a.r * float3(.36, .58, 1) * (.09 + .55 * trace) + a.g * float3(1, .95, .82) * 1.7;
                emit += fres * float3(.03, .06, .16);
                smooth = .34; metal = 0; glow = 1;
                emit *= lerp(.25, 1, _Live);
            }
            else if (kind == 5)         // moonlit satin
            {
                float f = .5 + .5 * sin(uv.x * 58 + sin(uv.y * 12) * .8);
                base = lerp(base * .55, base, f); emit = float3(.075, .11, .21) * (.35 + .65 * f) * lerp(.2, 1, _Live); glow = 1;
            }
            else if (kind == 6)         // moonstone
            {
                float n = IN.at.z * 16; bool odd = n > 12.5;
                float hour = fmod(_Hands.x / 6.2831853 * 12 + 11.5, 12) + 1;     // 1..12.99
                float mine = n > .5 && !odd ? saturate(1 - abs(floor(hour) - n)) : 0;
                float sheen = pow(saturate(dot(eye, normalize(float3(.25 * sin(_Clock * .35), .55, .9)))), 6);
                float deep = pow(saturate(eye.z), 1.6);
                float3 milk = lerp(float3(.30, .42, .72), float3(.78, .88, 1), deep);
                emit = lerp(float3(.10, .20, .55), float3(.55, .72, 1), deep * deep) * (.48 + .62 * deep) + float3(.30, .55, 1) * sheen * .6;
                float lit = (n > .5 ? lerp(1, .22, _Hands.w) : 1) * (1 + mine * .9 * (1 - _Hands.w));
                if (odd) { emit = lerp(float3(.05, .045, .05), float3(1.7, 1.15, .52) * (.6 + .5 * deep), _Hands.w); lit = 1; }
                emit *= lit * lerp(.14, 1, _Live); glow = .74; base *= .35;
            }
            else if (kind == 7)         // the little moon
            {
                float3 q = float3(uv, 1); float c = 0;
                float2 p = uv * 3.2; for (int i = 0; i < 3; i++) { float2 g = floor(p), f = frac(p) - .5; float2 h = hash2(g + i * 5.3) - .5; c += smoothstep(.34, .12, length(f - h * .5)) * (.5 - .13 * i); p = p * 1.9 + 4.1; }
                base *= 1 - .45 * c; float rim = saturate(eye.z * 1.1);
                emit = float3(1, .93, .76) * (1 - .72 * c) * (.12 + 1.1 * rim * rim) * lerp(.2, 1, _Live);
            }
            else if (kind == 8) { emit = base * (1.2 + 5 * pow(saturate(eye.z), 3)); glow *= lerp(.5, 1, _Live); }
            else emit = base * lerp(.15, 1, _Live);
            if (kind == 2) { emit = base * .10; glow = 1; }
            if (kind == 0 && glow > .9) emit = float3(.30, .56, 1.25) * lerp(.15, 1, _Live) * (.9 + .1 * sin(_Clock * .9));
            // Bright metal in a dark room still shows a little of the sky and of the floor.
            float3 T = WorldNormalVector(IN, float3(1, 0, 0)), B = WorldNormalVector(IN, float3(0, 1, 0)), N = WorldNormalVector(IN, float3(0, 0, 1));
            float3 nn = normalize(float3(bump, 1)); nn.z *= side;
            float3 wn = normalize(T * nn.x + B * nn.y + N * nn.z);
            float3 we = normalize(T * eye.x + B * eye.y + N * eye.z);
            float3 r = reflect(-we, wn);
            float3 amb = max(ShadeSH9(half4(0, 1, 0, 1)), 0) * .9 + float3(.050, .050, .062);
            float streak = smoothstep(-.05, .22, r.y) * (1 - .60 * smoothstep(.34, .72, r.y)) + .30 * smoothstep(-.30, -.70, r.y) + .5 * pow(saturate(1 - abs(eye.z)), 2);
            emit *= glow;
            emit += metal * base * amb * (streak * 5.0 + .9) * smooth * ao;
            float lampN = .35 + .65 * saturate(wn.y * .45 + dot(wn, we) * .75);
            emit += base * _Fill * (1 - .55 * metal) * lampN * ao * float3(1, .84, .62) * .42 + metal * base * _Fill * streak * .5 * ao * float3(1, .88, .70);
            o.Normal = nn;
            o.Albedo = base * lerp(.45, 1, ao) * (1 + .5 * metal); o.Metallic = metal * .55; o.Smoothness = saturate(smooth); o.Occlusion = ao; o.Emission = emit;
        }
        ENDCG
    }
    Fallback Off
}
