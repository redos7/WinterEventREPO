Shader "StarlightCabaret/Goods/Nut"
{
    // A roasted chestnut: polished brown shell with darker streaks towards its point, the pale rough scar at its foot, a cross cut
    // that opened in the heat with golden flesh in it, and embers of the pan still under the shell. Also the peeled kernel.
    Properties { _Grain ("Grain", 2D) = "gray" {} _Heat ("Hot", Range(0,1)) = 1 _Kernel ("Peeled", Range(0,1)) = 0 _Shift ("One differs from the next", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma target 3.5
        #pragma surface surf Goods fullforwardshadows vertex:vert addshadow
        #pragma multi_compile_instancing
        #include "GoodsLight.cginc"
        sampler2D _Grain; half _Heat,_Kernel;
        UNITY_INSTANCING_BUFFER_START(Each) UNITY_DEFINE_INSTANCED_PROP(float,_Shift) UNITY_INSTANCING_BUFFER_END(Each)
        struct Input { float3 at; float3 body; float4 color:COLOR; float2 foot; float3 worldNormal; INTERNAL_DATA };
        void vert(inout appdata_full v, out Input i)
        {
            UNITY_INITIALIZE_OUTPUT(Input,i); i.at=v.vertex.xyz; i.body=v.normal; i.foot=v.texcoord.xy; v.tangent=float4(normalize(cross(v.normal,float3(.01,1,.02))),-1);
        }
        void surf(Input i, inout SurfaceOutputGoods o)
        {
            float shift=UNITY_ACCESS_INSTANCED_PROP(Each,_Shift); half4 g=around(_Grain,i.at+shift*.21,i.body,22), fine=around(_Grain,i.at+shift,i.body,60);
            // Streaks run from foot to point.
            half streak=tex2D(_Grain,float2(i.foot.x*5+shift,i.foot.y*.35)).b, scar=i.color.r, cut=i.color.b*(1-_Kernel);
            half3 shell=lerp(half3(.105,.026,.010),half3(.255,.078,.026),saturate(streak*1.1+(g.a-.5)*.5)); shell=lerp(shell,half3(.045,.014,.008),saturate((i.color.a-.72)*2.2));
            shell=lerp(shell,half3(.50,.36,.21)*(.75+.5*fine.b),scar);
            // The shell's char at the lips of the cut, and the flesh.
            shell=lerp(shell,half3(.030,.013,.008),smoothstep(.02,.35,cut)*(1-smoothstep(.45,.85,cut)));
            half3 flesh=lerp(half3(.93,.63,.24),half3(.80,.42,.13),saturate(g.b*1.2-.2)); half inside=max(smoothstep(.5,.9,cut),_Kernel);
            half3 n=slope(lerp(half2(.5,.5),fine.rg,lerp(.22,.75,max(scar,inside))),1); o.Normal=n; o.CoatNormal=WorldNormalVector(i,normalize(half3(n.xy*.3,n.z)));
            o.Albedo=lerp(shell,flesh,inside); o.Smoothness=lerp(.55,.18,max(scar,inside)); o.Coat=(1-max(scar,inside))*.95+inside*.25; o.Gloss=lerp(.80+.08*g.b,.6,inside);
            o.Through=half3(.95,.50,.16)*inside; o.Thick=lerp(1,.45,inside); o.Occlusion=lerp(.4,1,i.color.g); o.Metallic=0; o.Alpha=1;
            half breath=.82+.18*sin(_Time.y*2.3+shift*9);
            o.Emission=roomThrough(WorldNormalVector(i,n),o.Through,o.Thick)*flesh+half3(1.0,.27,.035)*_Heat*breath*(smoothstep(.55,1,cut)*.42+smoothstep(.02,.30,cut)*(1-smoothstep(.30,.60,cut))*.30);
        }
        ENDCG
    }
    FallBack "Diffuse"
}
