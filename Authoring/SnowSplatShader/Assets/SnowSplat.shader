// The splat a thrown snowball leaves (2.34.67, Mod/SnowSplats.cs): the estate's snow (Authoring/SnowShaders/Assets/Snow.shader:
// the same wrapped moonlight, cold shade and warm pools) as a decal that can thin out. A particle shader took neither the
// moon nor its shadows: brown on moonlit snow, bright in the shade. Drawn with what is solid (queue 2490), so the shadows on
// what it lies on lie on it as well; blended over it, writing no depth. The mesh is fitted to the surface by the mod.
// The estate's lying snow takes the same light whatever way it faces (measured in game: as bright on a wall turned from the
// moon as on the ground), from how Snow.shader asks for its normal. So where the splat lies level it asks in the very same
// way, or it would be a dark blot on the bright snow; on a wall or a thing's side it is lit by the way it truly faces.
Shader "StarlightCabaret/SnowSplat"
{
    Properties
    {
        _Color ("Snow (alpha: how much of it is left)", Color) = (.4,.5,.62,1)
        [NoScaleOffset] _MainTex ("Where it lies (alpha)", 2D) = "white" {}
        _Glossiness ("Smoothness", Range(0,1)) = .18
        _Shade ("Cold in shade", Color) = (.80,.92,1.18,1)
        _Wrap ("Light soaking in", Range(0,1)) = .45
        _Rim ("Crest rim", Range(0,2)) = .7
        _EmissionColor ("Sky glow (keeps the shade from going black)", Color) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="AlphaTest+40" "IgnoreProjector"="True" "ForceNoShadowCasting"="True" }
        LOD 200
        ZWrite Off
        Offset -1,-1
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Snow vertex:vert decal:blend fullforwardshadows exclude_path:deferred exclude_path:prepass nolightmap nometa
        #include "UnityPBSLighting.cginc"

        sampler2D _MainTex; fixed4 _Color, _Shade; half4 _EmissionColor; half _Glossiness, _Wrap, _Rim;
        float4 _SnowLights[8], _SnowLightColor[8];

        struct Input { float2 uv_MainTex; float3 worldPos; float3 worldNormal; float3 viewDir; float3 facing; float left; INTERNAL_DATA };
        struct SurfaceOutputSnow { fixed3 Albedo; float3 Normal; half3 Emission; half Smoothness; half Occlusion; fixed Alpha; float3 Lit; half Level; };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input,o); o.facing=UnityObjectToWorldNormal(v.normal); o.left=v.color.a;
        }

        void surf(Input i, inout SurfaceOutputSnow o)
        {
            half lies=tex2D(_MainTex,i.uv_MainTex).a;
            o.Albedo=_Color.rgb; o.Smoothness=_Glossiness; o.Occlusion=1;
            // it melts from its thin edges in, and thins out as it does
            half gone=(1-_Color.a)*.6;
            o.Alpha=smoothstep(gone,gone+.4,lies)*pow(_Color.a,.8)*i.left;
            o.Emission=_EmissionColor.rgb;
            float3 N=normalize(i.facing), snow=normalize(WorldNormalVector(i,float3(0,0,1)));
            o.Level=smoothstep(.6,.9,N.y);
            N=normalize(lerp(N,snow+(N-float3(0,1,0))*.5,o.Level)); o.Lit=N;
            half3 warm=0;
            [unroll] for (int k=0;k<4;k++)
            {
                float3 d=_SnowLights[k].xyz-i.worldPos; float far=length(d);
                half f=saturate(1-far/max(_SnowLights[k].w,.001)); f=f*(.35+.65*f);
                warm+=_SnowLightColor[k].rgb*(_SnowLightColor[k].w*f*saturate(dot(N,d/max(far,.001))*.6+.4));
            }
            o.Emission+=saturate(_Color.rgb*1.6)*warm*1.5;
        }

        half4 LightingSnow(SurfaceOutputSnow s, half3 viewDir, UnityGI gi)
        {
            SurfaceOutputStandard st=(SurfaceOutputStandard)0;
            st.Albedo=s.Albedo; st.Normal=normalize(s.Lit); st.Metallic=0; st.Smoothness=s.Smoothness; st.Occlusion=1; st.Alpha=1;
            half4 c=LightingStandard(st,viewDir,gi);
            half nl=dot(st.Normal,gi.light.dir), wrap=saturate((nl+_Wrap)/(1+_Wrap))-saturate(nl);
            c.rgb+=s.Albedo*gi.light.color*wrap*half3(.55,.78,1.15)*.9;
            half rim=pow(1-saturate(dot(st.Normal,viewDir)),4)*_Rim*.35*s.Level;
            c.rgb+=rim*(gi.light.color*.25*saturate(nl+.3)+gi.indirect.diffuse*.55)*s.Albedo*2;
            c.a=s.Alpha;
            return c;
        }
        void LightingSnow_GI(SurfaceOutputSnow s, UnityGIInput data, inout UnityGI gi)
        {
            Unity_GlossyEnvironmentData g=UnityGlossyEnvironmentSetup(s.Smoothness,data.worldViewDir,s.Lit,half3(.04,.04,.04));
            gi=UnityGlobalIllumination(data,1,s.Lit,g);
            gi.indirect.diffuse*=_Shade.rgb;
        }
        ENDCG
    }
}
