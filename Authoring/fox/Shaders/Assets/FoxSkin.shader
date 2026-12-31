Shader "StarlightCabaret/FoxSkin"
{
    // What lies under the fur, and what is bare: nose, mouth, lids, collar, bell. Also casts her shadow.
    Properties
    {
        _MainTex ("Coat", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Under ("Darker under fur", Range(0, 1)) = 0
        _Metal ("Metal", Range(0, 1)) = 0
        _Smooth ("Smooth", Range(0, 1)) = .3
        _Snow ("Snow on her back", Range(0, 1)) = 0
        _Glow ("Night fill", Range(0, 1)) = .1
        _Sheen ("Bright spots of a room it mirrors", Color) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" }
        CGPROGRAM
        #pragma target 3.5
        #pragma surface surf Standard fullforwardshadows vertex:vert nolightmap nometa noinstancing addshadow
        sampler2D _MainTex; half4 _Color, _Sheen; half _Under, _Metal, _Smooth, _Snow, _Glow;
        struct Input { float2 uv_MainTex; float len; float3 worldNormal; float3 viewDir; };
        void vert(inout appdata_full v, out Input o) { UNITY_INITIALIZE_OUTPUT(Input, o); o.len = v.tangent.w; v.tangent = float4(1, 0, 0, 1); }
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            half3 c = tex2D(_MainTex, i.uv_MainTex).rgb * _Color.rgb; half fur = saturate(i.len * 7) * _Under; c *= 1 - .62 * fur; o.Albedo = c; o.Metallic = _Metal; o.Smoothness = lerp(_Smooth, .04, fur);
            float3 r = reflect(-normalize(i.viewDir), i.worldNormal); half sky = smoothstep(-.1, .9, r.y), lamp = pow(saturate(dot(r, normalize(float3(.5, .35, -.6)))), 24) + .6 * pow(saturate(dot(r, normalize(float3(-.7, .2, .3)))), 40);
            o.Emission = c * _Glow + _Sheen.rgb * c * (.35 * sky + 1.6 * lamp) + (1 - _Under) * 0; if (_Under > .5) o.Emission += (1 - saturate(i.len * 9)) * .05 * pow(saturate(r.y), 6);
        }
        ENDCG
    }
    FallBack "Diffuse"
}
