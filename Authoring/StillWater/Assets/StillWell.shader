// Clear dark ice in the middle of the pond. It puts the depth behind it far away, once everything solid is drawn, and
// what lies under the ice is drawn into that (queues just after this one).
Shader "StarlightCabaret/StillWell"
{
    Properties{_Shown("Shown",Range(0,1))=1 _Warm("Warm",Range(0,1))=0 _Open("Open",Range(0,1))=0}
    SubShader
    {
        Tags{"Queue"="Geometry+460" "RenderType"="Opaque"}
        Cull Off
        CGINCLUDE
        #include "UnityCG.cginc"
        float _Shown,_Warm,_Open;
        struct v2f{float4 pos:SV_POSITION;float2 p:TEXCOORD0;float3 world:TEXCOORD1;};
        v2f vert(appdata_base v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.p=v.vertex.xz;o.world=mul(unity_ObjectToWorld,v.vertex).xyz;return o;}
        float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
        float noise(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
            return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);}
        float rim(float2 p){float a=atan2(p.y,p.x);return length(p)+.10*sin(a*3+1)+.06*sin(a*7)+.05*(noise(p*5)-.5);}
        ENDCG
        // A depth written by hand is also the one that is tested, so what is in front of the ice is told first.
        Pass
        {
            ZWrite Off ZTest LEqual ColorMask 0
            Stencil{Ref 2 ReadMask 2 WriteMask 2 Comp Always Pass Replace}
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            float4 frag(v2f i):SV_Target{clip(1.55*_Shown-rim(i.p));return 0;}
            ENDCG
        }
        Pass
        {
            ZWrite On ZTest Always
            Stencil{Ref 2 ReadMask 2 WriteMask 2 Comp Equal Pass Zero}
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            struct hole{float4 c:SV_Target;float z:SV_Depth;};
            hole frag(v2f i)
            {
                clip(1.55*_Shown-rim(i.p));
                hole o;
                float3 v=normalize(i.world-_WorldSpaceCameraPos);
                float2 q=i.p+v.xz/max(-v.y,.2)*.7;
                float3 c=float3(.006,.020,.036)+float3(.004,.016,.026)*noise(q*1.7);
                c+=float3(.34,.17,.045)*_Warm*exp(-dot(q,q)*.7);
                o.c=float4(c,1);
                #if defined(UNITY_REVERSED_Z)
                o.z=0;
                #else
                o.z=1;
                #endif
                return o;
            }
            ENDCG
        }
    }
}
