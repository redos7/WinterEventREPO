Shader "StarlightCabaret/Goods/Stain"
{
    // Juice on snow, wood and stone: it dyes what it lies on, shines while it is wet, and dries to a faint edge.
    Properties { _MainTex ("Slope (RG), film (B), pulp (A)", 2D) = "black" {} _Juice ("Juice", Color) = (1,.45,.05,1) _Dry ("Dry", Range(0,1)) = 0 _Fade ("Gone", Range(0,1)) = 0 _Tile ("Which of four", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Geometry+30" "IgnoreProjector"="True" }
        Offset -1,-1 ZWrite Off
        CGPROGRAM
        #pragma target 3.5
        #pragma surface surf Goods alpha:fade vertex:vert noshadow
        #include "GoodsLight.cginc"
        sampler2D _MainTex; fixed4 _Juice; half _Dry,_Fade; float4 _Tile;
        struct Input { float2 at; float3 worldNormal; INTERNAL_DATA };
        void vert(inout appdata_full v, out Input i) { UNITY_INITIALIZE_OUTPUT(Input,i); i.at=v.texcoord.xy*.5+_Tile.xy*.5; }
        void surf(Input i, inout SurfaceOutputGoods o)
        {
            half4 t=tex2D(_MainTex,i.at); half film=saturate(t.b*1.3), rim=smoothstep(.04,.30,t.b)*(1-smoothstep(.30,.75,t.b));
            half3 n=slope(t.rg,1-_Dry*.8); o.Normal=n; o.CoatNormal=WorldNormalVector(i,n); o.Albedo=lerp(_Juice.rgb*.62,half3(.95,.42,.08),t.a); o.Smoothness=.3; o.Coat=1-_Dry; o.Gloss=.88;
            o.Through=_Juice.rgb*.4; o.Thick=.1; o.Occlusion=1; o.Metallic=0; o.Emission=0; o.Alpha=film*lerp(.70+.25*t.a,.22+.3*rim+.35*t.a,_Dry)*(1-_Fade);
        }
        ENDCG
    }
}
