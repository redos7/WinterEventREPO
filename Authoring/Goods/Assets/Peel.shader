Shader "StarlightCabaret/Goods/Peel"
{
    // The skin of a mandarin: oil glands that light shines into, a waxy coat, white pith on its inner side; and the leaves.
    Properties
    {
        _Relief ("Pores (RG), glands (B), unevenness (A)", 2D) = "gray" {}
        _Fibre ("Pith", 2D) = "gray" {}
        _Skin ("Skin", Color) = (.93,.36,.035,1)
        _Mist ("Oil on it", Range(0,1)) = 0
        _Fade ("Dries up", Range(0,1)) = 0
        [Toggle] _Leaf ("Leaves", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma target 3.5
        #pragma surface surf Goods fullforwardshadows vertex:vert addshadow
        #pragma multi_compile_instancing
        #include "GoodsLight.cginc"
        sampler2D _Relief,_Fibre; half _Mist,_Fade,_Leaf; fixed4 _Skin;
        struct Input { float2 at; float4 color:COLOR; float3 viewDir; float3 worldNormal; INTERNAL_DATA };
        void vert(inout appdata_full v, out Input i)
        {
            UNITY_INITIALIZE_OUTPUT(Input,i); i.at=v.texcoord.xy; v.tangent=float4(normalize(cross(v.normal,float3(.01,1,.02))),-1);
        }
        void surf(Input i, inout SurfaceOutputGoods o)
        {
            float2 uv=float2(i.at.x*8,i.at.y*4);
            half4 pore=tex2D(_Relief,uv); half3 n; half outer=step(.5,i.color.a);
            half shade=tex2D(_Relief,i.at*float2(2,1)).a;
            if(_Leaf>.5&&i.color.b>.75)
            {
                // Along the leaf r, from its middle rib g: veins that branch forward, a paler rib, a lighter underside.
                half rib=exp(-i.color.g*i.color.g*160), vein=pow(.5+.5*cos((i.color.r*9-i.color.g*2.3)*6.2832),14)*(1-i.color.g*.6);
                half3 green=lerp(half3(.035,.115,.022),half3(.085,.21,.035),shade); green=lerp(green,half3(.20,.34,.10),saturate(rib*.8+vein*.35));
                o.Albedo=green*(outer>.5&&i.color.a>.75?1:1.35); n=normalize(half3((vein-.25)*.35,(rib-.3)*.2,1));
                o.Smoothness=.52; o.Through=half3(.30,.52,.06); o.Thick=.30+.35*rib; o.Coat=.55; o.Gloss=.72;
            }
            else if(_Leaf>.5) { o.Albedo=half3(.10,.085,.035); n=half3(0,0,1); o.Smoothness=.25; o.Through=0; o.Thick=1; o.Coat=0; o.Gloss=.5; }
            else
            {
                half3 skin=_Skin.rgb*lerp(half3(.86,.74,.7),half3(1.10,1.16,1.3),shade);
                skin=lerp(skin,skin*half3(.80,.62,.5),pore.b*.55); skin=lerp(skin,half3(.35,.36,.05),i.color.r*.55);
                half3 pith=half3(.93,.82,.62)*(.82+.25*tex2D(_Fibre,i.at*float2(12,6)).b);
                o.Albedo=lerp(pith,skin,outer); n=slope(lerp(tex2D(_Fibre,i.at*float2(12,6)).rg,pore.rg,outer),lerp(1.2,.95,outer));
                o.Smoothness=lerp(.12,.46+.10*shade,outer)*(1-.5*_Fade); o.Through=lerp(half3(.95,.52,.20),half3(1,.36,.03),outer); o.Thick=lerp(.42,.34,pore.b*outer);
                o.Coat=outer*(.42+.5*_Mist); o.Gloss=.62+.26*_Mist; o.Albedo*=1-.35*_Fade;
            }
            o.Normal=n; o.CoatNormal=WorldNormalVector(i,normalize(half3(n.xy*.75,n.z)));
            o.Occlusion=saturate(i.color.g*.6+.4+_Leaf); o.Metallic=0; o.Alpha=1;
            o.Emission=o.Albedo*roomThrough(WorldNormalVector(i,n),o.Through,o.Thick);
        }
        ENDCG
    }
    FallBack "Diffuse"
}
