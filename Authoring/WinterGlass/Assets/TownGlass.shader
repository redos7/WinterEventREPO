// The little glasses on the shelves: a bright rim, two windows reflected in each, nothing in between.
Shader "StarlightCabaret/TownGlass"
{
    SubShader
    {
        Tags{"Queue"="Transparent" "RenderType"="Transparent"}
        Cull Back ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct v2f{float4 pos:SV_POSITION;float3 normal:TEXCOORD0;float3 world:TEXCOORD1;};
            v2f vert(appdata_base v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.normal=UnityObjectToWorldNormal(v.normal);o.world=mul(unity_ObjectToWorld,v.vertex).xyz;return o;}
            float pane(float3 r,float3 d,float2 size)
            {
                float3 e=normalize(cross(d,float3(0,1,0))),f=cross(e,d);float z=dot(r,d);if(z<=0)return 0;
                float2 q=float2(dot(r,e),dot(r,f))/z;float2 a=abs(q);
                return smoothstep(size.x,size.x*.86,a.x)*smoothstep(size.y,size.y*.9,a.y)*smoothstep(.012,.03,a.x)*smoothstep(.012,.03,a.y);
            }
            float4 frag(v2f i):SV_Target
            {
                float3 n=normalize(i.normal),v=normalize(_WorldSpaceCameraPos-i.world),r=reflect(-v,n);float ndv=saturate(dot(n,v));
                float rim=pow(1-ndv,2.3);
                float3 c=float3(.66,.84,1)*rim*.95+float3(1,.84,.56)*pane(r,normalize(float3(.55,.42,.72)),float2(.24,.36))*1.0
                    +float3(.60,.76,1)*pane(r,normalize(float3(-.75,.30,.55)),float2(.16,.28))*.65+float3(1,.70,.36)*pow(saturate(dot(r,normalize(float3(.1,.95,.3)))),60)*.9;
                return float4(c,saturate(.045+rim*.30));
            }
            ENDCG
        }
    }
}
