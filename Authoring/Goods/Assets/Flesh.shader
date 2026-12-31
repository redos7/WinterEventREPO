Shader "StarlightCabaret/Goods/Flesh"
{
    // A mandarin's segments: juice sacs under a thin skin, lit from inside when there is a lamp behind them, white threads.
    Properties { _Relief ("Sacs (RG), each one's shade (B), threads (A)", 2D) = "gray" {} _Juice ("Juice", Color) = (1,.40,.05,1) _Wet ("Bitten and wet", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma target 3.5
        #pragma surface surf Goods fullforwardshadows vertex:vert addshadow
        #pragma multi_compile_instancing
        #include "GoodsLight.cginc"
        sampler2D _Relief; fixed4 _Juice; half _Wet;
        struct Input { float2 at; float4 color:COLOR; float3 viewDir; float3 worldNormal; INTERNAL_DATA };
        void vert(inout appdata_full v, out Input i)
        {
            UNITY_INITIALIZE_OUTPUT(Input,i); i.at=v.texcoord.xy; v.tangent=float4(normalize(cross(v.normal,float3(.01,1,.02))),-1);
        }
        void surf(Input i, inout SurfaceOutputGoods o)
        {
            const float2 cells=float2(.17,.40); half4 sac=tex2D(_Relief,i.at*cells);
            // The sacs lie under the skin: seen a little deeper than the surface.
            float2 deeper=i.at-normalize(i.viewDir).xy*.012; half under=tex2D(_Relief,deeper*cells).b;
            half thread=saturate(tex2D(_Relief,i.at*float2(.8,.9)+.37).a*.8*(1-.4*i.color.g)+pow(i.color.b,2)*.85);
            half3 juice=_Juice.rgb*lerp(half3(.80,.66,.45),half3(1.04,1.14,1.35),under);
            o.Albedo=lerp(juice*lerp(.80,.98,sac.b),half3(.98,.88,.72),thread*.72);
            half3 n=slope(sac.rg,.20*(1-thread*.7)); o.Normal=n; o.CoatNormal=WorldNormalVector(i,normalize(half3(n.xy*.22,n.z))); // (the skin over the sacs is taut: its shine is broad, not combed)
            o.Smoothness=.30+.25*_Wet; o.Coat=.70+.30*_Wet; o.Gloss=.58+.28*_Wet;
            o.Through=half3(2.1,.92,.07)*lerp(.62,1.38,under)*(1-thread*.6); o.Thick=saturate(i.color.r*.34+thread*.25); o.Occlusion=lerp(.45,1,i.color.g);
            o.Metallic=0; o.Alpha=1; o.Emission=roomThrough(WorldNormalVector(i,n),o.Through,o.Thick)*.8;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
