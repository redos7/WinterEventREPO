Shader "StarlightCabaret/SaluteSolid"
{
    // What the fireworks are made of (after ShowSolid of the stall's other show pieces): printed paper, tissue, foil, wood, string,
    // wax, silk, ice. Vertex alpha: open air (occlusion). _Char.w: how tall the thing is, for the way it falls to ash.
    Properties
    {
        _MainTex ("Colour", 2D) = "white" {}
        _Relief ("Normal", 2D) = "bump" {}
        _Finish ("r metal, g smooth", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Metal ("Metal", Range(0, 1)) = 0
        _Smooth ("Smooth", Range(0, 1)) = .4
        _Bump ("Relief", Range(0, 2)) = 1
        _Glitter ("Glitter in the plastic", Range(0, 1)) = 0
        _Spark ("Glitter's second colour", Color) = (1, .8, .4, 1)
        _Own ("Shines by itself", Color) = (0, 0, 0, 0)
        _Char ("Burnt from the top: height it has reached, its softness, share fallen to ash, height of the whole", Vector) = (9, .02, 0, .22)
        _Cut ("Nothing below this height (pictures: the stick is cut short)", Float) = -9
        _Hot ("Glow of the burnt rim", Float) = 0
        _Through ("Lets light through (thin silk, ice, tissue)", Range(0, 1)) = 0
        _End ("Fuse: what is left of it reaches this far (0..1); 2: whole", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        CGPROGRAM
        #pragma target 3.5
        #pragma surface surf Standard fullforwardshadows addshadow vertex:vert nolightmap nometa
        #include "Salute.cginc"
        sampler2D _MainTex, _Relief, _Finish; half4 _Color, _Spark, _Own; half _Metal, _Smooth, _Bump, _Glitter, _Hot, _Through; float _End, _Cut; float4 _Char;
        struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; float4 texcoord : TEXCOORD0; float4 texcoord1 : TEXCOORD1; float4 texcoord2 : TEXCOORD2; float4 texcoord3 : TEXCOORD3; fixed4 color : COLOR; };
        struct Input { float2 uv_MainTex; float4 own; float3 viewDir; fixed4 color : COLOR; };
        void vert(inout appdata v, out Input o) { UNITY_INITIALIZE_OUTPUT(Input, o); o.own = float4(v.vertex.xyz, v.texcoord1.x); }
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            clip(i.own.y - _Cut);
            half4 c = tex2D(_MainTex, i.uv_MainTex) * _Color, f = tex2D(_Finish, i.uv_MainTex); half3 n = UnpackNormal(tex2D(_Relief, i.uv_MainTex)); n.xy *= _Bump; half metal = _Metal * f.r, smooth_ = _Smooth * f.g, open = i.color.a; half3 own = _Own.rgb;
            if (i.own.w > 0 && _End < 1.5) { clip(_End - i.own.w); c.rgb *= 1 - .85 * smoothstep(.10, 0, _End - i.own.w); own += half3(1, .34, .06) * smoothstep(.035, 0, _End - i.own.w) * 3; }
            if (_Glitter > 0)
            {
                // Flakes laid at every angle in clear plastic: each flashes when it is turned just so.
                float2 p = i.uv_MainTex * float2(1, 1) * 46, cell = floor(p); float h = hash2(cell), k = hash2(cell + 9.7); float3 flake = normalize(float3(h - .5, k - .5, .55)); float flash = pow(saturate(dot(normalize(i.viewDir), flake)), 26);
                c.rgb = lerp(c.rgb, _Spark.rgb, _Glitter * .55 * step(.45, h)); own += _Spark.rgb * flash * _Glitter * .22 * open; smooth_ = lerp(smooth_, .85, _Glitter * .5); metal = max(metal, _Glitter * .45 * step(.45, h));
            }
            // Thin stuff: its rim gathers the light that goes through it.
            if (_Through > 0) own += c.rgb * _Through * (.10 + .55 * pow(1 - saturate(normalize(i.viewDir).z), 2.5));
            // Soot comes down from the mouth in an uneven edge, with a last glow in it.
            float edge = i.own.y - _Char.x + (fbm2(i.own.xz * 60 + i.own.y * 40) - .5) * _Char.y * 2.2, burnt = smoothstep(-_Char.y, _Char.y, edge); c.rgb = lerp(c.rgb, half3(.020, .017, .016), burnt * .94); metal *= 1 - burnt; smooth_ *= 1 - burnt * .8;
            own += half3(1, .27, .04) * _Hot * smoothstep(.0, .8, burnt) * (.25 + .75 * noise2(i.own.xz * 170 + i.own.y * 90)) * 1.6;
            // Falls to ash from above, with a last red line.
            if (_Char.z > 0) { float left = fbm2(i.own.xz * 75 + i.own.y * 31) * .55 + (1 - i.own.y / max(_Char.w, .01)) * .5 - _Char.z * 1.15; clip(left); own += half3(1, .22, .03) * smoothstep(.05, 0, left) * 1.5; }
            o.Albedo = c.rgb * lerp(1, open, .45); o.Metallic = metal; o.Smoothness = smooth_; o.Normal = normalize(n); o.Occlusion = open; o.Emission = own; o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
