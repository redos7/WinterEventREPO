Shader "StarlightCabaret/GuideGround"
{
    // The light on the ground, in one draw: footsteps, the glow under the star, the ring of frost round the friend, the wave of
    // the host's call. Each is a box; what the ground is inside of it is read out of the depth picture, so a footstep lies on
    // drifts, boards and the edge of a stair as they are, and nothing floats or cuts in.
    Properties { }
    SubShader
    {
        Tags { "Queue" = "Transparent-30" "RenderType" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Cull Front ZWrite Off ZTest Always Blend One OneMinusSrcAlpha ColorMask RGB
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Guide.cginc"
            #define MARKS 48
            float4 _Mark[MARKS];  // place; kind: 0 footstep, 1 glow under the star, 2 ring, 3 wave
            float4 _MarkB[MARKS]; // direction x, z; half its size (a footstep: its length); hard ground 1, snow 0
            float4 _MarkC[MARKS]; // strength; kindled 0..1; melted 0..1; side -1 left, 1 right (wave: how far it has run)
            float4 _GuideAt;      // the star itself, for its image in ice and boards; strength
            struct Vertex { float4 vertex : POSITION; float2 what : TEXCOORD0; };
            struct Pixel { float4 pos : SV_POSITION; float4 screen : TEXCOORD0; float3 ray : TEXCOORD1; nointerpolation float4 a : TEXCOORD2; nointerpolation float4 b : TEXCOORD3; nointerpolation float4 c : TEXCOORD4; };
            Pixel vert(Vertex v)
            {
                Pixel o; UNITY_INITIALIZE_OUTPUT(Pixel, o); o.pos = float4(0, 0, -9, 1); int i = min((int)(v.what.x + .5), MARKS - 1); float4 a = _Mark[i], b = _MarkB[i], c = _MarkC[i]; if (c.x < .002) return o;
                float3 half_ = a.w < .5 ? float3(b.z * 1.35, .16, b.z * 1.35) : a.w < 1.5 ? float3(b.z, .45, b.z) : a.w < 2.5 ? float3(b.z, .35, b.z) : float3(c.w + 2, 4, c.w + 2);
                float3 world = a.xyz + v.vertex.xyz * half_; o.pos = mul(UNITY_MATRIX_VP, float4(world, 1)); o.ray = world - _WorldSpaceCameraPos; o.screen = ComputeScreenPos(o.pos); o.screen.z = -mul(UNITY_MATRIX_V, float4(world, 1)).z; o.a = a; o.b = b; o.c = c; return o;
            }
            // The sole of a felt boot: a broad toe, a waist, a heel, curved a little inwards. Below nought inside.
            float egg(float2 p, float2 r) { return (length(p / r) - 1) * min(r.x, r.y); }
            float sole(float2 p, float side) { p.x -= side * (.010 - 1.1 * p.y * p.y); float toe = egg(p - float2(0, .050), float2(.056, .094)), heel = egg(p + float2(0, .096), float2(.045, .056)), h = saturate(.5 + .5 * (heel - toe) / .080); return lerp(heel, toe, h) - .080 * h * (1 - h); }
            half4 frag(Pixel i) : SV_Target
            {
                float3 at = _WorldSpaceCameraPos + i.ray * (scene_far(i.screen.xy / i.screen.w) / i.screen.z), d = at - i.a.xyz, view = normalize(_WorldSpaceCameraPos - at); float2 p = float2(d.x * i.b.y - d.z * i.b.x, d.x * i.b.x + d.z * i.b.y);
                float hard = i.b.w, power = i.c.x, far = distance(at, _WorldSpaceCameraPos), px = dot_at(far); half3 c = 0; float a = 0;
                if (i.a.w < .5)
                {
                    float flat_ = smoothstep(.15, .07, abs(d.y)); if (flat_ <= 0) return 0; float big = i.b.z / .19; p /= big; float gone = i.c.z, grain = noise2(at.xz * 46), soft = max(.012, px);
                    // It melts from its edge inwards, unevenly, as snow does.
                    float s = sole(p, i.c.w) + gone * .075 + (grain - .5) * .06 * gone, lit = smoothstep(-.035, .035, i.c.y * .40 - .19 - p.y) * step(.001, i.c.y), left = pow(saturate(1 - gone), .7);
                    float body = smoothstep(soft, -soft, s), deep = saturate(-s / .042), spill = exp(-max(s, 0) / .055) * smoothstep(.24, .10, s), glint = crystals(at, view, .45) * (1 - hard) * saturate(2.4 - far * .28);
                    // Not kindled yet: a breath of rime, to be guessed at.
                    float rime = body * (.12 + .30 * noise2(at.xz * 74) + .30 * needles(at.xz * 17)) * (1 - lit); c = Rime * rime * .55; a = rime * .40;
                    // In snow the light stands in the print, brightest where it is deepest, and seeps out amber into the snow round it.
                    half3 inner = lerp(Gold, Pale, deep * deep) * (.60 + .34 * deep) * (.84 + .30 * grain); half3 seep = lerp(Ember, Gold, .50) * .50; float wall = exp(-pow((s + .014) / max(.012, px), 2)) * smoothstep(-.02, .13, p.y);
                    half3 cs = inner * body + Pale * wall * .22 + seep * spill * (1 - body) + Pale * glint * (body + spill) * 1.5; float as = body * .84 + spill * (1 - body) * .52;
                    // On boards and ice it is a film of light, thin in the middle, gathered at the edge.
                    float brim = exp(-pow((s + .006) / max(.019, px), 2)); half3 ch = lerp(Gold, Pale, .30) * (body * (.26 + .26 * saturate(p.y * 4 + .5)) * (.65 + .35 * deep) + brim * .13) + seep * spill * .34; float ah = body * .34 + brim * .10 + spill * .14;
                    c += lerp(lerp(cs, ch, hard), Rime * .5 * dot(lerp(cs, ch, hard), .4), gone * .55) * lit * left; a += lerp(as, ah, hard) * lit * left;
                    return half4(c, saturate(a)) * power * flat_;
                }
                if (i.a.w < 1.5)
                {
                    float r = length(p) / i.b.z, flat_ = smoothstep(.45, .15, abs(d.y)), pool = pow(saturate(1 - r), 1.8);
                    c = Gold * pool * lerp(.40, .10, hard); a = pool * lerp(.44, .09, hard); c += Pale * crystals(at, view, .6) * pool * 2 * (1 - hard) * saturate(3 - far * .3);
                    // The star itself in ice and boards: drawn out towards the one who looks.
                    float3 r3 = float3(-view.x, view.y, -view.z), to = _GuideAt.xyz - at, side = normalize(cross(r3, float3(0, 1, 0))); float t = dot(to, r3); float3 miss = to - r3 * t; float h = dot(miss, side), u = length(miss - side * h), streak = exp(-pow(h / max(.045, px * .8), 2) - pow(u / .30, 2)) * step(0, t) * saturate(1 - r * r); c += Pale * streak * hard * .75; a += streak * hard * .45;
                    return half4(c, saturate(a)) * power * flat_;
                }
                if (i.a.w < 2.5)
                {
                    // Frost that has grown out from round the feet, never a drawn line: it wanders in and out, and a warm light walks round in it.
                    float r = length(d.xz), ang = atan2(d.z, d.x), once = ang / 6.28318 + .5, flat_ = smoothstep(.34, .14, abs(d.y)), R = i.b.z * (.58 + .11 * (noise_round(once, _T * .10, 6) - .5) + .05 * (noise_round(once, 7, 17) - .5));
                    float run = pow(.5 + .5 * cos(ang - _T * .9), 4) + .55 * pow(.5 + .5 * cos(ang * 2 + _T * .5), 6), out_ = saturate((r - R) / (i.b.z * .38)), in_ = saturate((R - r) / (i.b.z * .26));
                    float grown = r > R ? pow(1 - out_, 1.7) : pow(1 - in_, 1.8), ferns = needles_round(once, log(max(r, .02)) * 5.5, 34) * grown * (.35 + .65 * noise_round(once, _T * .12 + 3, 9)), bank = exp(-pow((r - R) / max(.060, px), 2)) * (.45 + .55 * noise2(at.xz * 13)), haze = exp(-pow((r - R) / (i.b.z * .24), 2));
                    c = lerp(Rime, Pale, saturate(run + .15)) * bank * (.26 + .50 * run) + lerp(Rime, Pale, .30 + .65 * run) * ferns * .80 + Gold * haze * (.08 + .30 * run); a = bank * (.24 + .34 * run) + ferns * .52 + haze * (.10 + .24 * run); c += Pale * crystals(at, view, .5) * haze * 1.4 * (1 - hard);
                    return half4(c, saturate(a)) * power * flat_;
                }
                float r = length(d.xz), front = i.c.w, wide = .35 + front * .022, flat_ = smoothstep(4, 2.2, abs(d.y)), ragged = (noise2(at.xz * .8) - .5) * .5; r += ragged;
                // It runs over the ground; a wall only catches a little of its crest.
                float level = smoothstep(.45, .80, abs(normalize(cross(ddx(at), ddy(at)) + 1e-9).y));
                float head = exp(-pow((r - front) / wide, 2)) * lerp(.18, 1, level), wake = r < front ? exp((r - front) / (1.2 + front * .08)) * level : 0; float fade = i.c.x;
                c = Pale * head * .62 + Gold * wake * .26 + Pale * crystals(at, view, .75) * wake * 2.2 * saturate(2.2 - far * .10); a = head * .55 + wake * .28; return half4(c, saturate(a)) * fade * flat_;
            }
            ENDCG
        }
    }
}
