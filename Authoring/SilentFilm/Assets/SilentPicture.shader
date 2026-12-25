// The whole picture in black and white, or parts of it; and colour running out over it from a point of the world.
Shader "StarlightCabaret/SilentPicture"
{
    Properties { _MainTex ("Picture", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4x4 _FilmEye;   // the camera's own axes to the world's, without its mirrored z
            float4 _FilmRay;     // half the width and the height of the picture a metre away, 1 where the depth is upside down
            float4 _FilmDepth;   // 1/near - 1/far and 1/far of the picture as it was drawn: the camera may have been given its own far end back since
            float4 _FilmColour;  // where the colour runs from, and how far it has come
            float4 _FilmLook;    // how much of the picture is film, its grain, its flicker, time
            float4 _FilmScratch; // where across the picture, how strong, how wide; how white all of it is
            float4 _FilmSpots[8];
            float _FilmSpotCount;
            float Hash (float2 p) { p = frac(p * float2(123.34, 345.45)); p += dot(p, p + 34.345); return frac(p.x * p.y); }
            float Cloud (float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }
            fixed4 frag (v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                fixed4 c = tex2D(_MainTex, uv);
                float2 at = _FilmRay.z > .5 ? float2(uv.x, 1 - uv.y) : uv;
                float raw = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, at), far = 1 / (raw * _FilmDepth.x + _FilmDepth.y);
                float3 world = mul(_FilmEye, float4((uv * 2 - 1) * _FilmRay.xy * far, far, 1)).xyz;
                // The colour's edge runs like wet paint, never a clean ball.
                float edge = Cloud(world.xz * .9 + world.y * .37) * 1.5 + Cloud(world.xy * 3.1 + world.z) * .4;
                float from = distance(world, _FilmColour.xyz);
                float reach = _FilmColour.w, coloured = reach > 0 ? 1 - smoothstep(reach * .82, reach, from + edge * min(1, reach * .25)) : 0;
                float film = _FilmLook.x * (1 - coloured);
                [loop] for (int k = 0; k < (int)_FilmSpotCount; k++)
                {
                    float4 s = _FilmSpots[k];
                    float d = distance(world, s.xyz);
                    film = max(film, (1 - smoothstep(abs(s.w) * .86, abs(s.w), d)) * saturate(abs(s.w)) * (1 - coloured));
                }
                float grey = dot(c.rgb, float3(.32, .56, .12));
                // The old stock: deep blacks, silver middle, whites that bloom a little.
                float3 old = saturate(grey * 1.18 - .025 + .10 * grey * grey) * float3(1, .992, .965);
                float2 cell = floor(uv * float2(640, 360));
                float grain = Hash(cell + floor(_FilmLook.w * 18) * 7.31) - .5;
                old += grain * _FilmLook.y * (.35 + grey);
                old *= 1 + _FilmLook.z;
                float line_ = saturate(1 - abs(uv.x - _FilmScratch.x - .0012 * sin(uv.y * 23 + _FilmLook.w * 3)) / max(_FilmScratch.z, .0004));
                old += line_ * _FilmScratch.y * (.55 + .45 * Cloud(float2(uv.y * 19, floor(_FilmLook.w * 9))));
                c.rgb = lerp(c.rgb, old, film);
                float2 q = abs(uv * 2 - 1);
                c.rgb *= 1 - _FilmLook.x * (1 - coloured * .7) * .42 * smoothstep(.62, 1.35, length(q));
                c.rgb = lerp(c.rgb, float3(1, .985, .95), _FilmScratch.w);
                return c;
            }
            ENDCG
        }
    }
    Fallback Off
}
