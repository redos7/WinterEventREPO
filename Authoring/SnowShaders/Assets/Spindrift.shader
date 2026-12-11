// Spindrift (2.25 drifts-b): fine snow the wind lifts off a crest. A soft, faintly lit wisp for a stretched-billboard
// particle: brighter against the light, fading where it meets the ground so it never shows a hard edge.
Shader "StarlightCabaret/Spindrift"
{
    Properties
    {
        _Tint ("Tint", Color) = (.72,.80,.95,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+2" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest LEqual
        Blend SrcAlpha One          // (drifts-c) added light only: never a grey smudge over the bright snow
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Tint;
            // (2.25 drifts-c) lit by the lamps and fires near it and by the moon, brightest looking towards the light,
            // so it reads at night (Mod/SnowShed.cs WarmLights sets these)
            float4 _SnowLights[8], _SnowLightColor[8], _SnowMoon, _SnowMoonDir;
            struct Vertex { float4 vertex:POSITION; fixed4 color:COLOR; float2 uv:TEXCOORD0; };
            struct Pixel { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR0; half3 sky:TEXCOORD1; };
            Pixel vert(Vertex v)
            {
                Pixel o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.uv; o.color=v.color;
                float3 w=mul(unity_ObjectToWorld,v.vertex).xyz;
                half3 lit=ShadeSH9(half4(0,1,0,1))*1.2+.03;
                float3 look=normalize(w-_WorldSpaceCameraPos);
                lit+=_SnowMoon.rgb*(.3+1.4*pow(saturate(dot(look,_SnowMoonDir.xyz)),5));
                for (int k=0;k<4;k++)
                {
                    float3 d=_SnowLights[k].xyz-w; float far=length(d);
                    half f=saturate(1-far/(_SnowLights[k].w*1.6)); f*=f;
                    lit+=_SnowLightColor[k].rgb*f*(1.2+1.6*pow(saturate(dot(look,d/max(far,.001))),4));
                }
                o.sky=lit;
                return o;
            }
            half4 frag(Pixel i):SV_Target
            {
                float2 d=i.uv*2-1;
                half a=saturate(1-dot(d,d)); a*=a;
                half3 c=_Tint.rgb*i.sky;
                return half4(c*i.color.rgb,a*i.color.a*_Tint.a);
            }
            ENDCG
        }
    }
}
