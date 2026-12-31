// The glass of the garlands: wires, the small drops of the fine strings, ribbed lanterns with a brass cap, clear globes. One mesh for all of them.
Shader "StarlightCabaret/TreeBulb"
{
    Properties { _Levels("Levels", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" }
        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma target 4.0
            #include "GreatTree.cginc"
            sampler2D _Levels; float4 _Levels_TexelSize;
            // vertex: where it hangs; normal: of the glass; uv0: its number, how far down it, of what (0 wire, 1 socket, 2 drop, 3 lantern, 4 globe, 5 brass of those two) plus the turn round it, share along the bough; uv1: offset; uv1.w bough
            struct A { float4 v : POSITION; float3 n : NORMAL; float4 a : TEXCOORD0; float4 o : TEXCOORD1; };
            struct V { float4 p : SV_POSITION; float3 n : TEXCOORD0; float3 w : TEXCOORD1; float4 l : TEXCOORD2; float4 d : TEXCOORD3; UNITY_FOG_COORDS(4) };
            V vert(A i)
            {
                V o; float of = floor(i.a.z); float3 hang = swayed(i.v.xyz, i.a.w, i.o.w, 0) + swung(i.v.xyz, max(0, -i.o.y)); float3 at = mul(unity_ObjectToWorld, float4(hang, 1)).xyz; float far = distance(at, _WorldSpaceCameraPos), grow = of > 2.5 ? max(1, far * .026) : of < .5 ? 1 : max(1, far * .10);
                o.w = mul(unity_ObjectToWorld, float4(hang + i.o.xyz * grow, 1)).xyz; o.p = UnityWorldToClipPos(o.w); o.n = UnityObjectToWorldNormal(i.n); o.d = float4(i.a.y, frac(i.a.z), h1(i.a.x * .37 + 3), 0);
                float k = i.a.x; o.l = float4(tex2Dlod(_Levels, float4((fmod(k, BULBS_WIDE) + .5) * _Levels_TexelSize.x, (floor(k / BULBS_WIDE) + .5) * _Levels_TexelSize.y, 0, 0)).rgb, of); o.l.rgb *= lerp(1, .50, saturate((far - 11) / 14)); UNITY_TRANSFER_FOG(o, o.p); return o;   /* (from afar the glass is drawn larger, not brighter) */
            }
            fixed4 frag(V i) : SV_Target
            {
                float of = i.l.w; float3 n = normalize(i.n), e = normalize(_WorldSpaceCameraPos - i.w), v = mul((float3x3)UNITY_MATRIX_V, n), sky = ShadeSH9(float4(n, 1)), g = i.l.rgb, c; float f = saturate(dot(n, e)), rim = pow(1 - f, 3), bright = max(g.r, max(g.g, g.b)); float3 tint = g / max(bright, .001), own = lerp(tint, float3(1, .90, .76), .30), near_ = g;
                // One window and one low lantern shine back from every glass, wherever one stands: that is what makes it glass.
                float2 h = v.xy - float2(-.36, .46); float spec = exp(-dot(h, h) * 42) + .45 * exp(-dot(v.xy - float2(.46, -.40), v.xy - float2(.46, -.40)) * 60);
                if (of < .5) c = float3(.010, .018, .012) + sky * .03 + g * .02;
                else if (of < 1.5 || of > 4.5) c = float3(.62, .38, .12) * (sky * .8 + .05 + .85 * spec + .18 * rim) + g * .10 * saturate(.6 - n.y);
                else if (of < 2.5) c = g * (.8 + .5 * f) + sky * .1;
                else if (of < 3.5)
                {
                    // Ribs of thicker glass between the panes, a small flame of the lamp's colour behind them.
                    float rib = abs(frac(i.d.y * 8) - .5) * 2, thick = smoothstep(.70, .95, rib), y = (i.d.x - .52) / .30, heart = exp(-y * y) * pow(f, 2.4); c = near_ * lerp(.20 + .34 * f, .10 + .14 * f, thick) + g * (heart * heart * lerp(.80, .25, thick)) + own * (.030 + .07 * rim) + spec * .42 * lerp(1, own, .35);
                }
                else
                {
                    // Clear glass: dark and see-through in the middle but for its small sun, a bright coloured rim, two glints.
                    float2 q = v.xy; float sun = exp(-dot(q, q) * 26) * 1.6 + exp(-abs(q.x) * 26) * exp(-abs(q.y) * 5) * .7 + exp(-abs(q.y) * 26) * exp(-abs(q.x) * 5) * .7; c = near_ * (.05 + .40 * pow(1 - f, 2.6) + .14 * smoothstep(-.2, -.9, v.y)) + g * (sun * .8) + own * .03 + spec * .75 + rim * .12;
                }
                fixed4 r = fixed4(saturate(c), 1); UNITY_APPLY_FOG(i.fogCoord, r); return r;
            }
            ENDCG
        }
    }
}
