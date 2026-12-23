Shader "StarlightCabaret/FineryClear"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off
        Cull Off
        CGPROGRAM
        #pragma target 4.0
        #pragma surface surf Standard alpha:premul vertex:vert finalcolor:own noshadow nolightmap nodynlightmap nodirlightmap nometa
        #include "Finery.cginc"
        struct appdata
        {
            float4 vertex : POSITION; float3 normal : NORMAL; fixed4 color : COLOR;
            float4 texcoord : TEXCOORD0; float4 texcoord1 : TEXCOORD1; float4 texcoord2 : TEXCOORD2; float4 texcoord3 : TEXCOORD3;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Input { nointerpolation float4 mat; float4 at; float3 eye; };
        void vert(inout appdata v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            Move(v.vertex.xyz, v.normal, v.texcoord1, v.texcoord2, v.texcoord3);
            o.mat = v.texcoord; o.at = v.texcoord3;
            float3 e = normalize(ObjSpaceViewDir(v.vertex));
            o.eye = float3(e.xy, dot(e, v.normal));
        }
        // Light and air take no light from outside: they are what they say, once, whatever lamps there are.
        void own(Input IN, SurfaceOutputStandard o, inout fixed4 color)
        {
            if (IN.mat.z < 9.5) return;
        #ifdef UNITY_PASS_FORWARDADD
            color = 0;
        #else
            color = fixed4(o.Emission, o.Alpha);
        #endif
        }
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            if (IN.mat.z > 9.5 && IN.mat.z < 10.5)     // what the moon leaves behind it
            {
                float t = IN.at.x, a = pow(1 - t, 1.7) * pow(saturate(1 - abs(IN.at.y)), 1.3) * _Live;
                o.Albedo = 0; o.Metallic = 0; o.Smoothness = 0; o.Emission = float3(.62, .78, 1) * a * .55; o.Alpha = a * .10; return;
            }
            if (IN.mat.z > 11.5)    // the air inside the dial
            {
                float q = IN.at.x, a = (.10 + .42 * pow(saturate(q), 5)) * (.85 + .15 * sin(_Clock * .9)) * lerp(.15, 1, _Live);
                o.Albedo = 0; o.Metallic = 0; o.Smoothness = 0; o.Emission = lerp(float3(.10, .16, .42), float3(.22, .40, .95), q) * a * 1.35; o.Alpha = .24; return;
            }
            float f = pow(1 - saturate(abs(IN.eye.z)), 3);
            o.Albedo = float3(.02, .03, .05); o.Metallic = 0; o.Smoothness = .97; o.Alpha = .035 + .30 * f;
            o.Emission = float3(.05, .08, .16) * f * lerp(.4, 1, _Live);
        }
        ENDCG
    }
    Fallback Off
}
