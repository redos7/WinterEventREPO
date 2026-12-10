// Every signboard of a batch in one draw (2.25 signs pass 2): the estate's materials (oak, brass, petrol enamel, fresh snow...) as a
// palette chosen per vertex (colour.r), their textures in one atlas, and each part's life by its fx kind (uv3.x): chasing bulbs and the
// marquee star, snow that sparkles, shrinks and slides off when the sign is hit, frost creeping over the ice and its cold breath,
// icicles that glint and drip, gilt that a sweep of light runs along, bells and lamps that sway, a lamp's pool on the enamel, the
// warmth of gingerbread and a fire's flicker on the carved ridges. The sign itself swings on its chains (Lettering.cginc).
Shader "StarlightCabaret/LetteringBoard"
{
    Properties
    {
        _Atlas ("Estate textures (4x4 cells)", 2D) = "white" {}
        _Ambient ("Night fill", Range(0,1)) = .0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 250
        CGPROGRAM
        #pragma surface surf Standard vertex:vert fullforwardshadows addshadow
        #pragma target 3.5
        #include "UnityCG.cginc"
        #include "Lettering.cginc"

        sampler2D _Atlas;
        float _Ambient;
        float4 _PaintColor[32];   // albedo
        float4 _PaintPbr[32];     // x smoothness, y metallic, z atlas cell (-1 none), w emission strength
        float4 _PaintEmit[32];    // emission colour
        float4 _PaintTile[32];    // the texture's tiling (the estate material's)

        struct Input
        {
            float2 uv_Atlas;
            float4 vdata;     // paint index, kind, order, seed
            float4 extra;     // uv3.w, sign index, pool (lamp) x,y in board units
            float3 worldPos;
            float3 viewDir;
            float3 worldNormal;
        };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            float4 uv2 = v.texcoord2, uv3 = v.texcoord3;
            float3 wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
            float3 wn = UnityObjectToWorldNormal(v.normal);
            float hidden;
            RedBoardMotion(wpos, wn, uv2, uv3, hidden);
            if (hidden > 0) wpos = mul(unity_ObjectToWorld, float4(uv2.xyz, 1)).xyz;
            v.vertex = mul(unity_WorldToObject, float4(wpos, 1));
            v.normal = normalize(mul(wn, (float3x3)unity_ObjectToWorld));
            o.vdata = float4(v.color.r * 255.0, uv3.x, uv3.y, uv3.z);
            // the lamp pool: where this vertex is from its lamp's hook (world), as the lamp swings
            float pool = 0;
            int kind = (int)round(uv3.x);
            if (kind == FX_POOL)
            {
                int i = clamp((int)round(uv2.w), 0, 63);
                float3 hook = mul(unity_ObjectToWorld, float4(uv2.xyz, 1)).xyz;
                float3 axis = i > 0 ? _RedSignAxis[i].xyz : float3(1, 0, 0);
                float swing = i > 0 ? _RedSign[i].w : 0;
                float3 n = normalize(cross(axis, float3(0, 1, 0)) + 1e-5);
                float3 spot = hook + RedRotate(float3(0, -uv3.w, 0), axis, swing * 2.5);   // the pool's centre, uv3.w under the hook, sweeping as the lamp swings
                float3 d = wpos - spot; d -= dot(d, n) * n;                                // across the board's face
                pool = exp(-dot(d, d) / (uv3.w * uv3.w * .55));
            }
            o.extra = float4(kind == FX_POOL ? 0 : uv3.w, uv2.w, pool, 0);
        }

        float4 AtlasSample(float cell, float2 uv)
        {
            if (cell < 0) return 1;
            float2 c = float2(fmod(cell, 4), floor(cell / 4)) * .25;
            float2 f = frac(uv * .5);
            float2 dx = ddx(uv * .5) * .25, dy = ddy(uv * .5) * .25;
            return tex2Dgrad(_Atlas, c + .004 + f * (.25 - .008), dx, dy);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            int paint = clamp((int)round(IN.vdata.x), 0, 31);
            int kind = (int)round(IN.vdata.y);
            float order = IN.vdata.z, seed = IN.vdata.w;
            float4 pbr = _PaintPbr[paint];
            float3 albedo = _PaintColor[paint].rgb * AtlasSample(pbr.z, IN.uv_Atlas * _PaintTile[paint].xy).rgb;
            float3 emit = _PaintEmit[paint].rgb * pbr.w;
            float smooth = pbr.x, metal = pbr.y;
            float3 V = normalize(IN.viewDir);

            if (kind == FX_BULB)       { float l = RedBulb(order, seed, IN.extra.x); emit = float3(1, .72, .38) * 2.2 * l; albedo *= .4 + .6 * l; }
            else if (kind == FX_FAIRY) { float l = RedFairy(order, seed); float3 hue = frac(order * 7.0) < .34 ? float3(1, .35, .25) : frac(order * 7.0) < .67 ? float3(1, .8, .35) : float3(.45, .85, .45); emit = hue * 1.6 * l; }
            else if (kind == FX_STAR)  { float l = .75 + .25 * sin(_RedLT * 1.6); emit = float3(1, .82, .4) * 1.8 * l * max(.4, _RedMarquee.x); }
            else if (kind == FX_SNOW)
            {
                smooth = .35;
                emit += float3(.85, .92, 1) * RedSparkle(IN.worldPos, V, 55) * 1.4;
            }
            else if (kind == FX_ICE)
            {
                // Hoar creeping in from the rim and drawing back over a minute; the ice breathing a cold light under it.
                float r = IN.extra.x;
                float n = RedNoise(IN.worldPos.xz * 23 + IN.worldPos.y * 17) * .6 + RedNoise(IN.worldPos.xy * 61) * .4;
                float reach = .62 + .12 * sin(_RedLT * .1 + seed * 6.283);
                float frost = smoothstep(reach - .08, reach + .08, r + (n - .5) * .45);
                albedo = lerp(albedo, float3(.82, .9, .98), frost * .75);
                smooth = lerp(.9, .3, frost);
                float breathe = .55 + .45 * sin(_RedLT * .9 + seed * 6.283);
                emit += float3(.18, .42, .85) * .55 * breathe * (1 - frost) * (1 - r * .6);
                emit += float3(.8, .9, 1) * RedSparkle(IN.worldPos, V, 70) * frost;
            }
            else if (kind == FX_ICICLE || kind == FX_DROP)
            {
                smooth = .95;
                float fres = pow(1 - saturate(abs(dot(normalize(IN.worldNormal), V))), 3);
                emit += float3(.55, .75, 1) * (.15 + .5 * fres) + float3(1, 1, 1) * RedSparkle(IN.worldPos, V, 90) * 1.2;
            }
            else if (kind == FX_GILT || kind == FX_BELL)
            {
                emit += float3(1, .78, .4) * RedGlint(IN.worldPos) * 1.1;
                smooth = max(smooth, .75); metal = max(metal, .85);
            }
            else if (kind == FX_LAMP)  { emit = float3(1, .78, .45) * 2.4 * (.94 + .06 * RedNoise(float2(_RedLT * 1.5, seed * 9))); }
            else if (kind == FX_WARM)  { emit += albedo * .22 * (.9 + .1 * sin(_RedLT * .7 + seed * 6)); smooth = max(smooth, .55); emit += float3(1, .95, .85) * RedSparkle(IN.worldPos, V, 80) * .8; }
            else if (kind == FX_EMBER) { emit += float3(1, .5, .18) * .16 * (.7 + .3 * RedNoise(float2(_RedLT * 1.8, seed * 5 + IN.worldPos.x))); }
            if (IN.extra.z > 0) { emit += (albedo * 1.6 + float3(.30, .22, .12)) * float3(1, .8, .55) * IN.extra.z; smooth = max(smooth, .8); }      // wet enamel under the lamp

            o.Albedo = albedo;
            o.Metallic = metal;
            o.Smoothness = smooth;
            o.Emission = emit + albedo * _Ambient;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
