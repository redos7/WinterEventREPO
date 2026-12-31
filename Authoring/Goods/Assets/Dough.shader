Shader "StarlightCabaret/Goods/Dough"
{
    // What was baked: the thin wafer of a fortune cookie, and the glazed ring of a sushka. Colour by how much heat it had.
    Properties
    {
        _Relief ("Blisters (RG), shade (B), pinholes (A)", 2D) = "gray" {}
        _Pale ("Hardly baked", Color) = (.90,.68,.38,1) _Gold ("Golden", Color) = (.74,.40,.115,1) _Dark ("Dark", Color) = (.30,.115,.028,1)
        _Glaze ("Glaze", Range(0,1)) = 0 _Thin ("Lets light through", Range(0,1)) = 0 _Relieved ("Blisters", Range(0,1)) = 1 _Scale ("Grain a metre", Float) = 16 _Shift ("One differs from the next", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma target 3.5
        #pragma surface surf Goods fullforwardshadows vertex:vert addshadow
        #pragma multi_compile_instancing
        #include "GoodsLight.cginc"
        sampler2D _Relief; fixed4 _Pale,_Gold,_Dark; half _Glaze,_Thin,_Relieved; float _Scale;
        UNITY_INSTANCING_BUFFER_START(Each) UNITY_DEFINE_INSTANCED_PROP(float,_Shift) UNITY_INSTANCING_BUFFER_END(Each)
        struct Input { float3 at; float3 body; float4 color:COLOR; float3 worldNormal; INTERNAL_DATA };
        void vert(inout appdata_full v, out Input i)
        {
            UNITY_INITIALIZE_OUTPUT(Input,i); i.at=v.vertex.xyz; i.body=v.normal; v.tangent=float4(normalize(cross(v.normal,float3(.01,1,.02))),-1);
        }
        void surf(Input i, inout SurfaceOutputGoods o)
        {
            float shift=UNITY_ACCESS_INSTANCED_PROP(Each,_Shift); float3 at=i.at+shift*.37;
            half4 crust=around(_Relief,at,i.body,_Scale), far=around(_Relief,at,i.body,_Scale*.31);
            half baked=saturate(i.color.r*.82+(far.b-.5)*.55+(crust.b-.5)*.32*(.4+.6*_Relieved)+(frac(shift*3.7)-.5)*.16), crumb=i.color.b;
            half3 c=lerp(_Pale.rgb,_Gold.rgb,smoothstep(.12,.58,baked)); c=lerp(c,_Dark.rgb,smoothstep(.62,1.06,baked)*.85);
            c*=lerp(1-.38*_Relieved,1,crust.a); c=lerp(c,_Pale.rgb*half3(1.05,1.0,.92)*(.80+.3*crust.b),crumb*.85);
            half3 n=slope(crust.rg,saturate(_Relieved+crumb*.5)); o.Normal=n; o.CoatNormal=WorldNormalVector(i,normalize(half3(n.xy*.42,n.z)));
            o.Albedo=c; o.Occlusion=lerp(.35,1,i.color.g); o.Smoothness=lerp(.16,.68,_Glaze*_Glaze)*(1-crumb*.6); o.Coat=_Glaze*(1-crumb); o.Gloss=.80+.10*far.a-.08*crust.b;
            o.Through=half3(.95,.50,.17)*_Thin; o.Thick=lerp(.35,.8,baked); o.Metallic=0; o.Alpha=1; o.Emission=roomThrough(WorldNormalVector(i,n),o.Through,o.Thick)*c;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
