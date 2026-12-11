// The light round the lettering (2.25 signs pass 2), added over the scene in one draw per batch: a soft halo behind each marquee bulb
// and fairy light, the bloom round the marquee and the star, a station lamp's cone of light (swinging with the lamp), the cold halo
// of the ice. Quads in the board's plane with a radial falloff (uv0: -1..1); colour from the vertex; level by fx kind like the board's.
Shader "StarlightCabaret/LetteringGlow"
{
    Properties { _Strength ("Strength", Range(0,4)) = 1 }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lettering.cginc"
            float _Strength;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; float4 uv2 : TEXCOORD2; float4 uv3 : TEXCOORD3; };
            struct v2f { float4 pos : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float level : TEXCOORD1; float facing : TEXCOORD2; UNITY_FOG_COORDS(3) };

            v2f vert(appdata v)
            {
                v2f o;
                float3 wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 wn = UnityObjectToWorldNormal(v.normal);
                float hidden;
                RedBoardMotion(wpos, wn, v.uv2, v.uv3, hidden);
                o.pos = UnityWorldToClipPos(float4(wpos, 1));
                o.color = v.color;
                o.uv = v.uv;
                int kind = (int)round(v.uv3.x);
                float level = 1;
                if (kind == FX_HALO)
                {
                    // uv3.w: 0 a bulb's halo, 1 the bloom round the whole marquee, 2 a fairy light, 3 the star, 4 the ice's breath
                    int which = (int)round(v.uv3.w);
                    if (which == 0) level = RedBulb(v.uv3.y, v.uv3.z, 40);
                    else if (which == 1) level = (.55 + .2 * sin(_RedLT * .8)) * max(.35, _RedMarquee.x);
                    else if (which == 2) level = RedFairy(v.uv3.y, v.uv3.z);
                    else if (which == 3) level = (.75 + .25 * sin(_RedLT * 1.6)) * max(.4, _RedMarquee.x);
                    else level = .55 + .45 * sin(_RedLT * .9 + v.uv3.z * 6.283);
                }
                else if (kind == FX_CONE) level = .94 + .06 * RedNoise(float2(_RedLT * 1.5, v.uv3.z * 9));
                o.level = level;
                // fade a flat glow seen edge-on
                float3 V = normalize(_WorldSpaceCameraPos - wpos);
                o.facing = kind == FX_CONE ? 1 : saturate(abs(dot(wn, V)) * 1.6);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float r2 = dot(i.uv, i.uv);
                // a cone (alpha < .5): uv.y 0 at the lamp, 1 where its light ends; else a round glow
                float fall = i.color.a < .5 ? pow(saturate(1 - i.uv.y), 1.5) * pow(saturate(1 - abs(i.uv.x)), 2) * saturate(i.uv.y * 8) * .6 : exp(-r2 * 3.2) * saturate(1 - r2);
                float3 c = i.color.rgb * fall * i.level * i.facing * _Strength;
                UNITY_APPLY_FOG_COLOR(i.fogCoord, c, fixed4(0, 0, 0, 0));
                return float4(c, 0);
            }
            ENDCG
        }
    }
}
