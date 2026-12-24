// Panes of the house and the glasshouse: they only add, more of it the flatter one looks along them.
Shader "StarlightCabaret/StillGlass"
{
    SubShader
    {
        Tags{"Queue"="Transparent-40" "RenderType"="Transparent"}
        Cull Off ZWrite Off Blend One One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct v2f{float4 pos:SV_POSITION;float3 normal:TEXCOORD0;float3 world:TEXCOORD1;float4 color:COLOR;};
            v2f vert(appdata_full v)
            {
                v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.normal=UnityObjectToWorldNormal(v.normal);
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;o.color=v.color;return o;
            }
            float4 frag(v2f i):SV_Target
            {
                float3 v=normalize(_WorldSpaceCameraPos-i.world);
                float f=pow(1-abs(dot(v,normalize(i.normal))),4);
                float3 r=reflect(-v,normalize(i.normal));float up=saturate(-r.y); // own up is the world's down
                float3 sky=lerp(float3(.50,.30,.38),float3(.08,.10,.26),saturate(up*2));
                return float4(i.color.rgb*i.color.rgb*2+sky*f*.55,1);
            }
            ENDCG
        }
    }
}
