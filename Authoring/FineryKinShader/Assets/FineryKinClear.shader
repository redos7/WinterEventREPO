// What one looks through: the glass, the water, the wings, the lights. Drawn after everything solid and before the falling
// snow; its far half first, then the near half. The head stands between the two by itself.
Shader "StarlightCabaret/FineryKinClear"
{
    Properties { _Solid ("Keeps what is behind it out", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="AlphaTest+40" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        CGINCLUDE
        #pragma target 4.0
        #pragma multi_compile_fog
        #include "UnityCG.cginc"
        #include "Kin.cginc"
        struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float4 uv0 : TEXCOORD0; float4 uv1 : TEXCOORD1; float4 uv2 : TEXCOORD2; float4 uv3 : TEXCOORD3; };
        struct v2f { float4 pos : SV_POSITION; nointerpolation float kind : TEXCOORD0; float4 at : TEXCOORD1; float3 spot : TEXCOORD2; float3 normal : TEXCOORD3; float3 world : TEXCOORD4; float weight : TEXCOORD5; UNITY_FOG_COORDS(6) };
        v2f vert(appdata v)
        {
            v2f o; float3 p = v.vertex.xyz, n = v.normal; Move(p, n, v.uv1, v.uv2, v.uv3);
            o.pos = UnityObjectToClipPos(float4(p, 1)); o.kind = v.uv0.z; o.at = v.uv3; o.spot = p; o.normal = n; o.world = mul(unity_ObjectToWorld, float4(p, 1)).xyz; o.weight = v.uv2.w;
            UNITY_TRANSFER_FOG(o, o.pos); return o;
        }
        // Snow going round inside the ball: flakes on three shells, each turning at its own pace.
        static const float3 Mid = float3(0, 1.545 - Origin, 0); static const float Ball = .440;
        float Flakes(float3 p, float3 d, float px, bool far)
        {
            float3 m = p - Mid; float b = dot(m, d), sum = 0;
            for (int i = 0; i < 3; i++)
            {
                float R = Ball * (.94 - .13 * i), c = dot(m, m) - R * R, k = b * b - c; if (k < 0) continue;
                float3 q = m + d * (-b + (far ? 1 : -1) * sqrt(k)); if ((dot(q, d) > 0) != far) continue;
                float rho = length(q.xz); if (rho < .07 || q.y < -.215) continue;
                float n = 13 - 2 * i, row = .078; float swirl = _Flow * (.34 + .13 * i) * lerp(.25, 1, _Live) + q.y * (3.4 - i * 1.7);
                float2 u = float2((atan2(q.x, q.z) + swirl) * n / 6.2831853, (q.y + _Flow * .030 * (1 + .4 * i)) / row), cell = floor(u); cell.x = fmod(cell.x + n * 64, n);
                float h = hash(cell + i * 17.3), g = hash(cell * 1.7 + 9.1 + i); float2 f = frac(u) - .5 - (float2(h, g) - .5) * .55; f *= float2(6.2831853 / n * rho, row); f.x -= f.y * (3.4 - i * 1.7) * rho;
                float size = lerp(.0062, .0145, h * h); float e = length(f);
                sum += (saturate((size - e) / max(px, .0015) + .5) * .95 + .30 * exp(-e * e / (size * size * 5))) * step(.30, g) * smoothstep(.07, .16, rho);
            }
            return sum;
        }
        float4 Shade(v2f i, bool far)
        {
            float3 look = normalize(i.world - _WorldSpaceCameraPos), N = normalize(UnityObjectToWorldNormal(i.normal)); if (dot(N, look) > 0) N = -N;
            float nv = saturate(-dot(N, look)), rim = 1 - nv; float3 amb = Ambient(); float4 c = 0; int kind = (int)(i.kind + .5);
            if (kind == 20)
            {
                float3 d = normalize(mul((float3x3)unity_WorldToObject, look)); float px = length(fwidth(i.spot));
                float snow = Flakes(i.spot, d, px, far); float3 white = float3(.86, .93, 1);
                if (far)
                {
                    float up = saturate((i.spot.y - Mid.y) / Ball * .5 + .5);
                    c = float4(float3(.050, .100, .27) * (1.1 - .5 * up) + white * snow * .75, saturate(.42 + snow * .6));
                    c.rgb += float3(.20, .34, .62) * pow(rim, 2.2) * .40;
                }
                else
                {
                    // The glass itself: a bright edge, a tall window high on one side, its small answer low on the other.
                    float3 vn = mul((float3x3)UNITY_MATRIX_V, N); float r = length(vn.xy), a = atan2(vn.y, vn.x);
                    float pane = smoothstep(.62, .67, r) * smoothstep(.88, .83, r) * smoothstep(.62, .54, abs(a - 2.25)); pane *= 1 - .75 * smoothstep(.030, .012, abs(a - 2.32));
                    float low = smoothstep(.76, .80, r) * smoothstep(.90, .87, r) * smoothstep(.34, .26, abs(a + .72));
                    float edge = smoothstep(.38, .92, rim); edge *= edge; float room = smoothstep(.62, 1.35, Room(reflect(look, N)));
                    float3 g = float3(.66, .84, 1) * edge * 1.15 + white * (pane * .95 + low * .55) + float3(.80, .90, 1) * room * (.05 + .30 * rim);
                    c = float4(g + white * snow * 1.15, saturate(edge * .72 + pane * .62 + low * .40 + room * .10 + snow * .70 + .015));
                }
                c.rgb *= amb * 1.05;
            }
            else if (kind == 21)
            {
                // Water hanging in folds: light runs down it in a net, the edge breaks white.
                float2 uv = i.at.xy; float t = i.weight; float shade = lerp(.45, 1.12, smoothstep(.0, .9, saturate(.5 + .5 * i.at.w)));
                float2 q = float2(uv.x * 7.5, uv.y * 5.2 + _Clock * .33); q += .32 * float2(noise(q * 1.3 + _Clock * .21), noise(q * 1.3 + 7 - _Clock * .17));
                float n1 = noise(q), n2 = noise(q * 1.9 + float2(3.1, _Clock * .24)); float w = fwidth(n1) * 1.2;
                float net = smoothstep(.085 + w, .0, abs(n1 - .5)) * .8 + smoothstep(.07 + w, .0, abs(n2 - .5)) * .45;
                float foam = smoothstep(.030, .006, i.at.z + .010 * noise(uv * 40));
                float3 deep = lerp(float3(.008, .30, .36), float3(.020, .78, .70), smoothstep(.55, 1, t));
                float3 col = deep * shade * (.75 + .5 * nv) + float3(.35, .95, .85) * net * (.20 + .30 * shade) + float3(.45, .85, .95) * pow(rim, 2.4) * .55 + float3(.85, 1, 1) * (foam * .60 + .35 * smoothstep(.75, 1.3, Room(reflect(look, N))));
                float in_ = smoothstep(.50, .64, t), al = saturate(.70 + .25 * net + .5 * foam + .30 * rim - .08 * smoothstep(.7, 1, t)) * in_;
                c = float4(col * amb * in_, al); if (far) c *= .75;
            }
            else if (kind == 23)
            {
                float2 uv = i.at.xy; float v = abs(uv.x); float vein = smoothstep(.10, .02, abs(frac(uv.y * 5 + v * .5) - .5)) * .5 + smoothstep(.75, 1, v) + smoothstep(.93, 1, uv.y);
                float3 film = .55 + .45 * cos(6.2831853 * (nv * .8 + uv.y * .7 + float3(.05, .35, .62)));
                c = float4((film * float3(.60, .90, 1) * 1.0 + vein * .80 + .15) * amb, .50 + .40 * saturate(vein)) * .95;
            }
            else
            {
                // The lights: a curtain of rays that hangs from one edge, green to violet, brighter where it folds.
                float v = i.at.x * .5 + .5, u = i.at.y, own = i.at.z; float flow = _Clock * .22;
                float rays = noise(float2(u * 17 - flow * 3, v * 1.1 + flow)) * .60 + noise(float2(u * 41 - flow * 5, v * .8)) * .40;
                float hang = pow(saturate(v), .8), edge = smoothstep(1, .90, v) * smoothstep(0, .16, v);
                float ends = own > .5 ? smoothstep(0, .06, u) * smoothstep(1, .74, u) : smoothstep(0, .05, u) * smoothstep(1, .95, u);
                float k = saturate(1.02 - v * .95 + .38 * (noise(float2(u * 3.4 - flow, 5)) - .5) + u * .22);
                float3 hue = Aurora(k); float fold = .55 + .75 * pow(rim, 1.3);
                float a = edge * ends * (.36 + .62 * rays) * fold;
                float3 col = hue * a * 1.25 + (hue * .4 + .6) * a * smoothstep(.62, .95, rays) * .55 + hue * smoothstep(.80, .90, v) * smoothstep(1, .93, v) * ends * .5;
                float2 cell = floor(float2(u * 26, v * 6)), f = frac(float2(u * 26, v * 6)) - .5; float h = hash(cell); col += step(.86, h) * saturate((.17 - length(f)) * 9) * (.5 + .5 * sin(_Clock * 2 + h * 60)) * ends * edge * .9;
                c = float4(col, saturate(a * .82)) * lerp(.45, 1, _Live);
            }
            UNITY_APPLY_FOG_COLOR(i.fogCoord, c.rgb, unity_FogColor.rgb * c.a);
            return c;
        }
        ENDCG
        Pass
        {
            Cull Front  ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(v2f i) : SV_Target { return Shade(i, true); }
            ENDCG
        }
        Pass
        {
            Cull Back  ZWrite [_Solid]
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(v2f i) : SV_Target { return Shade(i, false); }
            ENDCG
        }
    }
    Fallback Off
}
