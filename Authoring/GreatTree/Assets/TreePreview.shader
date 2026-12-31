// The host's desk: thirteen small trees side by side, each playing its own pattern by the very rule of the bulbs outside.
Shader "StarlightCabaret/TreePreview"
{
    SubShader { Pass { ZTest Always ZWrite Off Cull Off
        CGPROGRAM
        #pragma vertex vert_img
        #pragma fragment frag
        #pragma target 4.0
        #include "GreatTree.cginc"
        float4 frag(v2f_img i) : SV_Target
        {
            float across = i.uv.x * 13; int id = min(12, (int)floor(across)); float2 q = float2(frac(across) * 2 - 1, i.uv.y * 1.10 - .05); q.x *= .86;
            float wide = .60 * pow(saturate(1 - (q.y - .06) / .90), .92), skirt = .045 * abs(frac(q.y * 8) - .5) * saturate(1 - q.y); float inside = smoothstep(.012, -.012, abs(q.x) - wide - skirt + .02) * step(.05, q.y) * step(q.y, .97);
            float3 c = float3(.028, .070, .048) * (inside * (.65 + .5 * n2(q * float2(38, 60)))); float3 light = 0;
            // The bulbs one would see from the front: rows a hand apart, set off against each other.
            float row = q.y * 21, r0 = floor(row);
            [loop] for (int dy = -1; dy <= 1; dy++)
            {
                float r = r0 + dy + .5, y = r / 21; if (y < .06 || y > .95) continue; float reach = .60 * pow(saturate(1 - (y - .06) / .90), .92); float shift = frac(r * .381966) * .5;
                float s = asin(clamp(q.x / max(reach, .02), -1, 1)) / TAU + .25, n = max(5, floor(reach * 58)), k0 = floor(s * n + shift);
                [loop] for (int dx = -1; dx <= 1; dx++)
                {
                    float turn = (k0 + dx - shift + .5) / n; if (turn < 0 || turn > .5) continue; float2 at = float2(sin((turn - .25) * TAU) * reach, y + .008 * (h1(r * 7 + k0 + dx) - .5)); float d = length((q - at) * float2(1, 1.25));
int pick = (int)(k0 + dx + r0 + dy) & 3; Bulb b; b.turn = turn; b.high = y; b.seed = h1(r * 31.7 + (k0 + dx) * 3.3); b.thread = floor(frac(turn * 2 - y * 5) * 6); b.along = frac(y - turn * .28); b.kind = id == 12 || id == 8 ? (pick == 0 ? LANTERN : NET) : pick == 0 ? LANTERN : pick == 1 ? NET : pick == 2 ? SWAG : ROPE; float3 l = pattern(id, b, _Age.x, _Paint); light += l * (exp(-d * d * 6200) * 1.7 + exp(-d * d * 700) * .30);
                }
            }
            c += light; float star = length((q - float2(0, 1.0)) * float2(1, 1)); c += float3(1, .78, .40) * (exp(-star * star * 1500) + .25 * exp(-star * 26));
            return float4(saturate(c), saturate(inside + max(light.r, max(light.g, light.b)) + exp(-star * 26)));
        }
        ENDCG
    } }
}
