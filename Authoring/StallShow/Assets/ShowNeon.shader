Shader "StarlightCabaret/ShowNeon"
{
    // The tubes of the glasses. Vertex red: which tube (0..3 the digits, 4 and 5 the rims, in eighths). _Part 0: the gas, 1: the
    // glass round it, 2: the light that hangs in the air close about it. _Lit: how each digit and the rims burn (two vectors).
    Properties
    {
        _Part ("Part", Float) = 0
        _Lit ("Digits 2 0 2 7", Vector) = (1, 1, 1, 1)
        _Rims ("Left rim, right rim, hue shift, how fast colours wander", Vector) = (1, 1, 0, .05)
        _T ("Room clock", Float) = 0
        _Room ("Light of the room (glass)", Color) = (.10, .11, .16, 1)
        [HideInInspector] _Src ("", Float) = 1
        [HideInInspector] _Dst ("", Float) = 0
        [HideInInspector] _Z ("", Float) = 1
        [HideInInspector] _Mask ("Channels written: the gas also alpha, for its picture on a card", Float) = 14
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-5" "RenderType" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Cull Back ZWrite [_Z] Blend [_Src] [_Dst] ColorMask [_Mask]
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Show.cginc"
            float _Part, _T; float4 _Lit, _Rims; half4 _Room;
            struct Vertex { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct Pixel { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; float3 to : TEXCOORD2; float2 k : TEXCOORD3; };
            Pixel vert(Vertex v) { Pixel o; float3 w = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1)).xyz; o.pos = mul(UNITY_MATRIX_VP, float4(w, 1)); o.uv = v.uv; o.n = UnityObjectToWorldNormal(v.normal); o.to = _WorldSpaceCameraPos - w; o.k = float2(floor(v.color.r * 8 + .5), clear_air(length(o.to), .2)); return o; }
            float burn(float k) { return k < .5 ? _Lit.x : k < 1.5 ? _Lit.y : k < 2.5 ? _Lit.z : k < 3.5 ? _Lit.w : k < 4.5 ? _Rims.x : _Rims.y; }
            // Five gases of a winter fair, one flowing into the next.
            half3 gas(float h)
            {
                h = frac(h) * 5; float f = smoothstep(.25, .75, frac(h)); int a = (int)floor(h); 
                half3 c[6] = { half3(1, .10, .16), half3(1, .44, .06), half3(.12, 1, .46), half3(.10, .56, 1), half3(.68, .16, 1), half3(1, .10, .16) }; return lerp(c[a], c[a + 1], f);
            }
            half4 frag(Pixel i) : SV_Target
            {
                float k = i.k.x, lit = burn(k); float3 n = normalize(i.n), to = normalize(i.to); float ndv = saturate(dot(n, to));
                half3 c = gas(_Rims.z + _T * _Rims.w + k * .17 + i.uv.x * (k > 3.5 ? .4 : .16)); float ends = k > 3.5 ? smoothstep(0, .012, i.uv.x) * smoothstep(1, .988, i.uv.x) : smoothstep(0, .028, i.uv.x) * smoothstep(1, .972, i.uv.x);
                // The gas wanders in the tube, the hum of the mains just to be felt.
                float drift = .90 + .10 * sin(i.uv.x * 46 - _T * 2.6 + k * 2) * sin(i.uv.x * 17 + _T * 1.3), power = lit * lerp(.72, 1, ends) * drift;
                if (_Part < .5) { half3 dead = half3(.16, .16, .18) * (.3 + .7 * ndv) * (_Room.rgb * 3 + .02); half3 hot = lerp(c, 1, .62 * ndv * ndv) * (1.1 + 1.9 * ndv); return half4(lerp(dead, hot, saturate(power)) * i.k.y + hot * max(power - 1, 0) * .6, 1); }
                if (_Part < 1.5)
                {
                    // Glass: a rim that takes the colour, two window lights, and nothing where one looks straight in.
                    float f = pow(1 - ndv, 3); float3 r = reflect(-to, n); float shine = pow(saturate(dot(r, normalize(float3(.35, .85, .4)))), 60) + .5 * pow(saturate(dot(r, normalize(float3(-.6, .5, .5)))), 90);
                    half3 a = _Room.rgb * (f * 1.6 + .05) + c * power * f * .9 + shine * (_Room.rgb * 5 + .12 + c * power * .2); return half4(a * i.k.y, saturate(f * .30));
                }
                // The nearer the middle of this wide shell, the nearer the tube behind it.
                float g = ndv * ndv; g = g * g * .72 + g * .20; /* no HDR in the game: what glows has to be painted */ return half4(c * g * power * i.k.y, 0);
            }
            ENDCG
        }
    }
}
