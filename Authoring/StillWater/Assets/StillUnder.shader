// Whatever is under the ice: colour in the vertices, going into the dark with its depth below _Level. _Add: light.
Shader "StarlightCabaret/StillUnder"
{
    Properties
    {
        _MainTex("Paint",2D)="white"{}
        _Tint("Tint",Color)=(1,1,1,1)
        _Level("Level",Float)=-.28
        _Murk("Murk",Float)=.45
        _Side("Which side",Float)=1
        [Enum(UnityEngine.Rendering.BlendMode)]_Src("Src",Float)=5
        [Enum(UnityEngine.Rendering.BlendMode)]_Dst("Dst",Float)=10
        [Enum(UnityEngine.Rendering.CompareFunction)]_Test("Test",Float)=4
        [Toggle]_Write("Write",Float)=1
        _Painted("Garden paint",Float)=0
        [Enum(UnityEngine.Rendering.CullMode)]_Cull("Cull",Float)=2
    }
    SubShader
    {
        Tags{"Queue"="Geometry+470" "RenderType"="Transparent"}
        Blend [_Src] [_Dst] ZWrite [_Write] ZTest [_Test] Cull [_Cull]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;float4 _MainTex_ST,_Tint;float _Level,_Murk,_Side,_Painted;
            struct v2f{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;float3 world:TEXCOORD1;};
            v2f vert(appdata_full v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=TRANSFORM_TEX(v.texcoord,_MainTex);o.color=v.color;o.world=mul(unity_ObjectToWorld,v.vertex).xyz;return o;}
            float4 frag(v2f i):SV_Target
            {
                float depth=(_Level-i.world.y)*_Side;clip(depth+.02);
                float4 c=tex2D(_MainTex,i.uv)*lerp(i.color,float4(i.color.rgb*i.color.rgb*2,1),_Painted)*_Tint;
                float3 d=normalize(i.world-_WorldSpaceCameraPos);
                float way=max(depth,0)/max(abs(d.y),.15);
                float dim=exp(-way*_Murk);
                return float4(c.rgb*dim,c.a);
            }
            ENDCG
        }
    }
}
