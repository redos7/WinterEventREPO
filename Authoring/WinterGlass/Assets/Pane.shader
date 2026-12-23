// A curved pane with another view behind it. The picture is looked up through the
// matrix it was taken with, so an older picture still stands where it belongs.
Shader "StarlightCabaret/WinterPane"
{
    Properties
    {
        _MainTex("View",2D)="black"{}
        _Bend("Bend",Float)=.012
        _Frost("Frost",Range(0,1))=.7
        _Shown("Shown",Range(0,1))=1
        [Enum(UnityEngine.Rendering.CullMode)]_Cull("Cull",Float)=1
    }
    SubShader
    {
        Tags{"Queue"="Geometry+490" "RenderType"="Opaque"}
        Cull [_Cull] ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4x4 _PaneView;
            float _Bend,_Frost,_Shown;
            struct v2f{float4 pos:SV_POSITION;float3 normal:TEXCOORD0;float3 world:TEXCOORD1;};
            v2f vert(appdata_base v)
            {
                v2f o;o.pos=UnityObjectToClipPos(v.vertex);
                o.normal=UnityObjectToWorldNormal(v.normal);
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;return o;
            }
            float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5);}
            float noise(float2 p)
            {
                float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            float4 frag(v2f i):SV_Target
            {
                float3 n=normalize(i.normal),d=normalize(i.world-_WorldSpaceCameraPos);
                float edge=1-saturate(dot(n,d));
                float4 q=mul(_PaneView,float4(i.world,1));
                float2 uv=q.xy/max(q.w,1e-4)*.5+.5;
                uv+=mul((float3x3)UNITY_MATRIX_V,n).xy*_Bend*edge*edge*4;
                float3 c=tex2D(_MainTex,uv).rgb*_Shown;
                float around=atan2(n.z,n.x)*6;
                float ice=saturate(noise(float2(around*3,n.y*30))*.6-.05-n.y*3)*_Frost;
                c=lerp(c*1.02,float3(.34,.43,.52),ice);
                c+=float3(.55,.75,1)*(.02+.30*pow(edge,4));
                return float4(c,1);
            }
            ENDCG
        }
    }
}
