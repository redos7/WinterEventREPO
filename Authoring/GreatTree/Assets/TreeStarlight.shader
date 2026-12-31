// What the star gives off and what the air round the tree does with light. One mesh of small squares; uv0.x says what each is, uv0.y its chance, uv0.zw
// its corner: 2 the star's halo, 4 snow near the garlands. No needles, no beams, and nothing falls out of the star: a lamp of glass in frosty air.
// _Star: x how bright, y seconds since it woke, z the room, w how high the show goes; _Burst: how far its lamp has grown (the finale's two great moments).
Shader "StarlightCabaret/TreeStarlight"
{
    Properties { _Flash("Flash", Float) = 0 _Star("Star", Vector) = (1, 100, 0, 0) _Glow("Garlands' light", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+6" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One OneMinusSrcColor ZWrite Off Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.0
            #include "GreatTree.cginc"
            float4 _Star; float _Flash, _Burst; sampler2D _Glow; float4 _Foot;
            struct A { float4 v : POSITION; float4 a : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float4 q : TEXCOORD0; float4 c : TEXCOORD1; };
            V vert(A i)
            {
                V o; float s = i.a.y, t = _Star.z; float3 mid = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz, eye = _WorldSpaceCameraPos; float far = distance(mid, eye); o.q = float4(i.a.zw, 1, 0); float pix = 2 / (abs(UNITY_MATRIX_P[1][1]) * _ScreenParams.y);
                if (i.a.x < 2.5) { float3 view = mul(UNITY_MATRIX_V, float4(mid, 1)).xyz; view *= 1 - 1.6 / max(far, 3); float reach = 6.2 * (1 + 2 * _Burst) + 13 * saturate(_Burst * 2); view.xy += i.a.zw * reach; o.p = mul(UNITY_MATRIX_P, float4(view, 1)); o.q = float4(i.a.zw * reach, reach, _Burst); o.c = float4(float3(1, .64, .28) * (_Star.x * (1 + .025 * sin(t * .9) + .25 * _Flash) * lerp(.14, 1, saturate((far - 5) / 14))), 2);   /* (close by one looks at the glass, not through its glow) */ }
                else
                {
                    // Snow close to the tree takes the light of the side it falls past.
                    float3 foot = _Foot.xyz; float y = frac(h1(s * 11.3) - t * (.030 + .016 * h1(s * 3.7))) * 15.5 - .3, a = s * TAU * 53 + .10 * t * (h1(s * 19) - .5) + .3 * sin(t * .3 + s * 60), off = .25 + 3.4 * h1(s * 83) * h1(s * 29), r = radius_(saturate(y / TREE_TALL)) + off; float3 w = foot + float3(cos(a) * r, y, sin(a) * r) + float3(_Wind.x, 0, _Wind.z) * (.3 * _Wind.w * sin(t * .7 + s * 9)); float d = distance(w, eye);
                    float3 l = tex2Dlod(_Glow, float4(a / TAU, saturate(y / TREE_TALL), 0, 0)).rgb; float turn = pow(.5 + .5 * sin(t * (1.2 + 2.2 * h1(s * 71)) + s * 300), 5); float3 to = w - mid; float3 c = l * ((.35 + 1.5 * turn) / (1 + off * off * .8)) + float3(1, .66, .32) * (_Star.x * (.35 + .8 * turn) * exp(-dot(to, to) * .22) * 1.4) + float3(.05, .06, .08); float size = max(.011, 1.05 * pix * d); float3 view = mul(UNITY_MATRIX_V, float4(w, 1)).xyz; view.xy += i.a.zw * size; o.p = mul(UNITY_MATRIX_P, float4(view, 1)); o.c = float4(c * smoothstep(.4, 1.2, d), 1);
                }
                #if defined(FOG_EXP2)
                float f = unity_FogParams.x * far; o.c.rgb *= max(.5, exp2(-f * f));
                #endif
                return o;
            }
            fixed4 frag(V i) : SV_Target
            {
                if (i.c.a > 1.5)
                {
                    // Bright at the glass, a tenth at two metres, nothing at five; a little uneven, as in frosty mist. When the lamp grows it is three times as wide, with a broad, faint,
                    // soft-edged light that stands in the haze.
                    float r = length(i.q.xy), reach = i.q.z, burst = i.q.w, x = r / (1 + 2 * burst), a = atan2(i.q.y, i.q.x); clip(reach - r); float mist = .84 + .32 * n2(i.q.xy * .9 + float2(_Star.z * .05, 3)) * (.6 + .4 * n2(i.q.xy * 2.3 - _Star.z * .04));
                    float halo = (.50 * exp(-x * 1.18) + .10 * exp(-x * x * .9)) * lerp(.55, 1, smoothstep(.15, 1.5, x)) /* (round the glass, not over it) */ + .62 * exp(-r * r * 6.5) * lerp(.35, 1, saturate(i.c.a - 1)) /* (and the lamp itself, seen through it) */ * smoothstep(5.4, 2.2, x), rays = .5 + .5 * ring2(a / TAU, .5, 26) + .35 * ring2(a / TAU + .31, 1.5, 11), broad_ = burst * .20 * rays * exp(-r * .16) * smoothstep(reach, reach * .45, r) * smoothstep(.3, 2, r);
                    return fixed4(saturate(i.c.rgb * ((halo * mist * (1 - .40 * burst) + broad_) * smoothstep(reach, reach * .8, r))), 1);
                }
                float r = dot(i.q.xy, i.q.xy); clip(1 - r); return fixed4(saturate(i.c.rgb * (exp(-r * 6) * 1.5)), 1);
            }
            ENDCG
        }
    }
}
