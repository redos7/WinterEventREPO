Shader "StarlightCabaret/SaluteLight"
{
    // The light of all bursts on the estate, laid over the finished picture in one go: snow, walls, roofs, trees, faces and
    // panes get it by their own colour, slant and gloss (the game draws deferred). What stands between is felt out on a map of
    // the heights seen from above (_SalRoof), so the shadows of houses and firs swing over the snow as a rocket climbs; people
    // are not on that map, their shadows are felt out in the picture itself.
    Properties { }
    SubShader
    {
        Tags { "Queue" = "Transparent-60" }
        Cull Off ZWrite Off ZTest Always
        // The light by itself, worked out once into a sheet of its own; a: how strong it is there.
        Pass
        {
            Blend Off
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Salute.cginc"
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture); sampler2D _CameraGBufferTexture0, _CameraGBufferTexture1, _CameraGBufferTexture2;
            sampler2D _SalRoof; float4 _SalField;   // x0, z0, 1 / side, 1 when there is such a map
            float4x4 _SalEye; float4 _SalRay;       // the eye's axes in the world; half the picture's width and height a metre off
            float4 _SalHouse[4]; float4 _SalHouseHalf[4]; float _SalHouses; // rooms: middle and what comes in through their glass (w); half their size
            float _SalNoGloss;
            struct Pixel { float4 pos : SV_POSITION; };
            Pixel vert(uint id : SV_VertexID) { Pixel o; float2 p = float2((id << 1) & 2, id & 2); o.pos = float4(p * 2 - 1, UNITY_NEAR_CLIP_VALUE, 1); return o; }
            float high(float2 xz) { float2 q = (xz - _SalField.xy) * _SalField.z; if (any(q < 0) || any(q > 1)) return -50; return tex2Dlod(_SalRoof, float4(q, 0, 0)).r; }
            float eye_depth(float2 uv) { return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(uv, 0, 0))); }
            float3 place(float2 uv, float far) { float2 n = uv * 2 - 1; n.y *= _ProjectionParams.x < 0 ? 1 : -1; return mul(_SalEye, float4(n * _SalRay.xy * far, far, 1)).xyz; }
            // 1: nothing between.
            float open_way(float3 at, float3 l, float d, float jitter)
            {
                if (_SalField.w < .5) return 1; float s = 1, step_ = .55, t = step_ * (.5 + jitter);
                for (int k = 0; k < 13; k++) { if (t >= d) break; float3 p = at + l * t; s = min(s, saturate(1 - (high(p.xz) - p.y - .10) / (.18 + .035 * t))); t += step_; step_ *= 1.36; } return s;
            }
            float people(float2 uv, float3 at, float3 l, float jitter)
            {
                float s = 1; for (int k = 0; k < 9; k++)
                {
                    float t = .07 + (k + jitter) * .22; float3 p = at + l * t, v = mul(transpose((float3x3)_SalEye), p - _WorldSpaceCameraPos); if (v.z < .1) break;
                    float2 n = v.xy / (v.z * _SalRay.xy); n.y *= _ProjectionParams.x < 0 ? 1 : -1; if (any(abs(n) > 1)) break; float behind = v.z - eye_depth(n * .5 + .5); if (behind > .05 + .01 * v.z && behind < .75) s = min(s, .18 + .06 * k);
                }
                return s;
            }
            half4 frag(Pixel i) : SV_Target
            {
                float2 uv = i.pos.xy / _ScreenParams.xy; float far = eye_depth(uv); if (far > 170) return 0; float3 at = place(uv, far), eye = normalize(_WorldSpaceCameraPos - at);
                half3 paint = tex2D(_CameraGBufferTexture0, uv).rgb, nn = tex2D(_CameraGBufferTexture2, uv).rgb; half4 gloss = tex2D(_CameraGBufferTexture1, uv); float3 n = nn * 2 - 1; float drawn = dot(nn, nn) > .01 ? 1 : 0;
                if (drawn < .5) { float3 a = ddx(at), b = ddy(at); n = cross(a, b); n = dot(n, eye) < 0 ? -n : n; paint = .5; gloss = 0; } n = normalize(n + 1e-5);
                float under = _SalField.w > .5 ? lerp(1, .35, smoothstep(.5, 1.6, high(at.xz) - at.y)) : 1, jitter = frac(52.9829189 * frac(dot(i.pos.xy, float2(.06711056, .00583715)))), inside = 1;
                for (int h = 0; h < 4; h++) { float3 q = abs(at - _SalHouse[h].xyz) - _SalHouseHalf[h].xyz; if (h < _SalHouses && max(q.x, max(q.y, q.z)) < 0) inside = _SalHouse[h].w; }
                float tight = lerp(6, 420, gloss.a * gloss.a); half3 sum = 0; half strong = 0;
                for (int k = 0; k < SALUTE_LIGHTS; k++)
                {
                    if (k >= _SalCount) break; float3 to = _SalLight[k].xyz - at; float d2 = dot(to, to), d = sqrt(d2); float3 l = to / max(d, .01); half soft = _SalTint[k].w; half3 c = _SalTint[k].rgb / (1 + d2 * _SalLight[k].w);
                    float face = saturate((dot(n, l) + soft) / (1 + soft)); if (face <= 0) continue; float way = 1;
                    if (k < 3 && inside > .9) { way = open_way(at + n * .12, l, d, jitter); if (k == 0 && way > .1 && far < 26 && soft < .5) way *= people(uv, at + n * .05, l, jitter); way = lerp(1, way, 1 - soft * .75); }
                    way = min(way, lerp(1, under, k < 3 ? soft : 1));
                    float3 half_ = normalize(l + eye); float shine = pow(saturate(dot(n, half_)), tight) * (tight + 8) * .04; strong += max(c.r, max(c.g, c.b)) * way * face; sum += c * way * (paint * face + (_SalNoGloss > .5 ? 0 : gloss.rgb * shine * min(face * 4, 1)));
                }
                // Fresh snow glitters: here and there a crystal is turned just so.
                float snow = drawn * smoothstep(.35, .5, min(paint.r, min(paint.g, paint.b))) * step(.7, n.y) * saturate(1.6 - far * .12);
                if (snow > 0) { float2 p = at.xz * 70, cell = floor(p); float h2 = hash2(cell), k2 = hash2(cell + 71.3), turn = frac(h2 * 7 + dot(eye.xz, float2(k2, h2) * 9)); sum *= 1 + snow * 7 * smoothstep(.965, 1, turn) * step(.5, k2) * smoothstep(.34, .05, length(frac(p) - .5)); }
                float seen = inside * (1 - smoothstep(120, 170, far)); return half4(min(sum * seen, 8), strong * seen);
            }
            ENDCG
        }
        // Laid over the picture. Snow under the moon is bright and blue, and gold added to blue is only white: so first what lies
        // there is turned towards the light (twice itself times this; half changes nothing), then the light is added.
        Pass
        {
            Blend DstColor SrcColor ColorMask RGB
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _SalSheet;
            struct Pixel { float4 pos : SV_POSITION; };
            Pixel vert(uint id : SV_VertexID) { Pixel o; float2 p = float2((id << 1) & 2, id & 2); o.pos = float4(p * 2 - 1, UNITY_NEAR_CLIP_VALUE, 1); return o; }
            half4 frag(Pixel i) : SV_Target { half4 l = tex2D(_SalSheet, i.pos.xy / _ScreenParams.xy); half most = max(l.r, max(l.g, l.b)); half3 hue = l.rgb / max(most, 1e-3); half k = saturate(1.15 * l.a / (.55 + l.a)) * smoothstep(0, .01, most) * .86; return half4(lerp(1, .38 + 1.10 * hue, k) * .5, 0); }
            ENDCG
        }
        Pass
        {
            Blend One One ColorMask RGB
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _SalSheet;
            struct Pixel { float4 pos : SV_POSITION; };
            Pixel vert(uint id : SV_VertexID) { Pixel o; float2 p = float2((id << 1) & 2, id & 2); o.pos = float4(p * 2 - 1, UNITY_NEAR_CLIP_VALUE, 1); return o; }
            half4 frag(Pixel i) : SV_Target { half3 l = tex2D(_SalSheet, i.pos.xy / _ScreenParams.xy).rgb; return half4(l / (1 + .35 * max(l.r, max(l.g, l.b))), 0); }
            ENDCG
        }
    }
}
