Shader "StarlightCabaret/GuideAir"
{
    // Everything of the guiding star and the call that is in the air, in one draw: up to six stars (a small cut body that
    // turns, its shine and its ring of frost), the glitter and sparks they shed, the thin beam over the friend. What stands
    // before them is felt out in the depth picture: a call's star shows faintly through walls, the rest goes soft at an edge.
    Properties { }
    SubShader
    {
        Tags { "Queue" = "Transparent+20" "RenderType" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Cull Off ZWrite Off ZTest Always Blend One OneMinusSrcAlpha ColorMask RGB
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Guide.cginc"
            #define STARS 6
            #define FLAKES 240
            float4 _Star[STARS];    // place; half the body's height in metres
            float4 _StarB[STARS];   // strength; how much of it walls let through; turn in radians; how far its rays reach
            float4 _Flake[FLAKES];  // place; size
            float4 _FlakeB[FLAKES]; // a spark's streak in metres (none: a crystal); strength
            float4 _Beam, _BeamB;   // foot, strength; height, half its width, through walls
            struct Vertex { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float4 what : TEXCOORD1; };
            struct Pixel
            {
                float4 pos : SV_POSITION; float4 p : TEXCOORD0;      // place on the quad, kind, strength
                float4 q : TEXCOORD1;                                 // through walls, softness at an edge, a dot of the picture, seed
                float4 screen : TEXCOORD2; float3 n : TEXCOORD3; float3 world : TEXCOORD4;
            };
            Pixel vert(Vertex v)
            {
                Pixel o; UNITY_INITIALIZE_OUTPUT(Pixel, o); o.pos = float4(0, 0, -9, 1); int i = (int)(v.what.y + .5); float kind = v.what.x;
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz, at = 0; float power = 0, through = 0, soft = .1, px = 1, seed = v.what.z;
                if (kind < 1.5)
                {
                    float4 s = _Star[min(i, STARS - 1)], b = _StarB[min(i, STARS - 1)]; power = b.x; through = b.y; if (power < .002) return o;
                    float c = cos(b.z), e = sin(b.z);
                    if (kind < .5)
                    {
                        float3 a = v.vertex.xyz, n = v.normal; a.xz = float2(c * a.x + e * a.z, c * a.z - e * a.x); n.xz = float2(c * n.x + e * n.z, c * n.z - e * n.x);
                        at = s.xyz + a * s.w; o.n = n; soft = .04;
                    }
                    else { float w = s.w * 9; at = s.xyz + (right * v.uv.x + up * v.uv.y) * w; o.p.xy = v.uv * 9; o.n = float3(b.w, b.z, 0); px = dot_at(distance(s.xyz, _WorldSpaceCameraPos)) / s.w; soft = s.w * 2.2; }
                }
                else if (kind < 2.5)
                {
                    float4 s = _Flake[min(i, FLAKES - 1)], b = _FlakeB[min(i, FLAKES - 1)]; power = b.w; if (power < .002) return o;
                    float far = distance(s.xyz, _WorldSpaceCameraPos), least = dot_at(far) * .85, w = max(s.w, least); power *= saturate(s.w / w); power *= smoothstep(.35, 1.1, far);
                    float len = length(b.xyz);
                    if (len > .001) { float3 along = b.xyz / len, side = normalize(cross(along, s.xyz - _WorldSpaceCameraPos)); at = s.xyz + along * v.uv.y * (len * .5 + w) + side * v.uv.x * w; o.n = float3(1, 0, 0); }
                    else { float a = seed * 6.283 + _T * (seed - .5) * 1.4; float2 k = float2(cos(a) * v.uv.x - sin(a) * v.uv.y, sin(a) * v.uv.x + cos(a) * v.uv.y); at = s.xyz + (right * k.x + up * k.y) * w * 1.5; float blink = .5 + .5 * sin(_T * (3 + 5 * v.what.w) + seed * 40); power *= .35 + 1.1 * blink * blink * blink; }
                    o.p.xy = v.uv; px = least / w; soft = .03;
                }
                else
                {
                    if (_Beam.w < .002) return o; power = _Beam.w; through = _BeamB.z; float h = v.uv.y * _BeamB.x; at = _Beam.xyz + float3(0, h, 0); float3 to = at - _WorldSpaceCameraPos; float far = length(to), w = max(_BeamB.y * (1 + .8 * v.uv.y), dot_at(far) * 1.6);
                    power *= saturate(_BeamB.y * 2.5 / w + .35); at += normalize(cross(float3(0, 1, 0), to)) * v.uv.x * w * 2.2; o.p.xy = v.uv; soft = .3;
                }
                o.world = at; o.pos = mul(UNITY_MATRIX_VP, float4(at, 1)); o.p.zw = float2(kind, power); o.q = float4(through, soft, px, seed); o.screen = ComputeScreenPos(o.pos); o.screen.z = -mul(UNITY_MATRIX_V, float4(at, 1)).z; return o;
            }
            // A ray of light: long and thin, never thinner than a dot of the picture.
            float ray(float across, float along, float width, float reach, float px) { float w = max(width, px * .75); return exp(-across * across / (w * w)) * (width / w) * exp(-abs(along) / reach); }
            half4 frag(Pixel i) : SV_Target
            {
                float gap = scene_far(i.screen.xy / i.screen.w) - i.screen.z, open = saturate(gap / i.q.y + (i.p.z < .5 ? 1 : .35)), power = i.p.w; if (gap < -i.q.y) open = 0;
                float seen = max(open, i.q.x); half3 c = 0; float a = 0; float3 view = normalize(_WorldSpaceCameraPos - i.world);
                if (i.p.z < .5)
                {
                    // Cut amber glass with a light in it: warm where one looks through its middle, white where a face catches the night.
                    float3 n = normalize(i.n); float face = saturate(dot(n, view)); half flash = pow(saturate(dot(reflect(-view, n), normalize(float3(.35, .75, -.4)))), 14);
                    c = lerp(Ember * 1.05, Pale, face * face) + flash * .8; a = .92; c *= saturate(power * 1.3); a *= saturate(power * 1.3); return half4(c * open, a * open);
                }
                if (i.p.z < 1.5)
                {
                    float2 p = i.p.xy; float r = length(p), px = i.q.z, reach = i.n.x, edge = smoothstep(9, 1.5, r), turn = sin(i.n.y * .5) * .16; float2 q = float2(cos(turn) * p.x - sin(turn) * p.y, sin(turn) * p.x + cos(turn) * p.y);
                    float core = exp(-r * r * .85), halo = .36 / (1 + r * r * .60), wide = .15 * exp(-r * .50);
                    float breath = .82 + .18 * sin(_T * 2.3 + i.q.w * 9), rays = ray(q.x, q.y, .080, 1.25 * reach * breath, px) + ray(q.y, q.x, .080, 1.0 * reach * breath, px); float2 d = float2(q.x + q.y, q.x - q.y) * .7071; rays += .5 * (ray(d.x, d.y, .06, .7 * reach, px) + ray(d.y, d.x, .06, .7 * reach, px));
                    float round_ = atan2(p.y, p.x) / 6.28318 + .5, ring = exp(-pow((r - 4.1) / .75, 2)) * pow(noise_round(round_, _T * .25, 7), 2) * .045;
                    c = Pale * core * 1.1 + Gold * halo + Ember * wide * 1.6 + Pale * rays * .95 + lerp(Pale, Rime, .55) * ring * reach; a = saturate(core * .8 + halo * .95 + wide * 1.5 + rays * .5);
                    // Behind a wall there is only a glow, no star.
                    half3 veil = Gold * (.55 * exp(-r * r * .16) + .18 * exp(-r * .5)); float va = .5 * exp(-r * r * .16);
                    c = lerp(veil * i.q.x, c, open); a = lerp(va * i.q.x, a, open); return half4(c, a) * edge * power;
                }
                if (i.p.z < 2.5)
                {
                    float2 p = i.p.xy; if (i.n.x > .5) { float s = exp(-p.x * p.x * 4) * smoothstep(1, .2, abs(p.y)); c = lerp(Ember, lerp(Gold, Pale, .35), saturate(power)) * 1.25 * s; return half4(c, s * .5) * open * saturate(power); }
                    float r = length(p), ang = atan2(p.y, p.x), star = pow(abs(cos(ang * 3)), 10) * smoothstep(1, .15, r) * .8 + exp(-r * r * 9); star = lerp(star, exp(-r * r * 2.2), saturate(i.q.z * 1.4 - .25));
                    c = lerp(Pale, lerp(Rime, 1, .4), step(.62, i.q.w)) * star; return half4(c, star * .45) * open * min(power, 1.4);
                }
                float x = i.p.x * 2.2, v = i.p.y, dust = .72 + .28 * noise2(float2(x * 1.5, v * 26 - _T * .55)), body = exp(-x * x * 1.5) * .75 + exp(-x * x * 5) * .25; a = body * smoothstep(0, .16, v) * pow(1 - v, 1.3) * dust * power * seen;
                return half4(lerp(Gold, Pale, .35 + .5 * body) * a, a * .28);
            }
            ENDCG
        }
    }
}
