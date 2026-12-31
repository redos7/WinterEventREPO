Shader "StarlightCabaret/Goods/Sugar"
{
    // Cast sugar on a stick. First everything behind it is dyed by the way through it (so one really sees through, and the thin
    // comb is brighter than the thick body); then its own light on top: bubbles at their true depth, light from behind that
    // gathers in the thin places, a hard gloss with fine scratches. Licking (_Worn 0..1) moves its corners to the smaller shape.
    Properties
    {
        _Relief ("Mould lines (RG), scratches (B), flow (A)", 2D) = "gray" {}
        _Dye ("What it swallows of red, green and blue on 1 cm", Vector) = (.12,2.9,5.2,0) _Glow ("Its own light", Color) = (1,.16,.03,1)
        _Worn ("Licked", Range(0,1)) = 0 _Wet ("Wet", Range(0,1)) = 0
    }
    CGINCLUDE
    #include "GoodsLight.cginc"
    float _Worn,_Wet; float4 _Dye; fixed4 _Glow; sampler2D _Relief;
    struct Corner { float4 vertex:POSITION; float3 normal:NORMAL; float4 tangent:TANGENT; float4 color:COLOR; float4 texcoord:TEXCOORD0; float4 one:TEXCOORD1; float4 two:TEXCOORD2; float4 three:TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID };
    // Each licked pose: how far the corner goes, and its new normal packed into one number.
    float3 opened(float w) { float2 e=float2(floor(w/2048),fmod(w,2048))/2047*2-1; float3 n=float3(e,1-abs(e.x)-abs(e.y)); if(n.z<0)n.xy=(1-abs(n.yx))*(n.xy>=0?1:-1); return normalize(n); }
    void licked(inout Corner v)
    {
        float t=saturate(_Worn)*3; float4 a=t<1?float4(0,0,0,-1):t<2?v.one:v.two, b=t<1?v.one:t<2?v.two:v.three; float k=t<1?t:t<2?t-1:t-2; k=saturate(k);
        v.vertex.xyz+=lerp(a.xyz,b.xyz,k); v.normal=normalize(lerp(a.w<0?v.normal:opened(a.w),opened(b.w),k));
        v.color.r=lerp(v.color.r,v.color.b,smoothstep(.2,1,_Worn)); v.color.a*=1-_Worn;
    }
    float wayThrough(float thick, half3 n, half3 v) { return thick*1.35/max(.30,abs(dot(n,v))*.85+.15); } // in centimetres
    ENDCG
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-20" "IgnoreProjector"="True" }
        Pass
        {
            // What is behind it, seen through it.
            Blend DstColor Zero ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            struct V { float4 clip:SV_POSITION; float3 n:TEXCOORD0; float3 eye:TEXCOORD1; float thick:TEXCOORD2; float2 uv:TEXCOORD3; UNITY_FOG_COORDS(4) };
            V vert(Corner v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); licked(v); o.clip=UnityObjectToClipPos(v.vertex); o.n=UnityObjectToWorldNormal(v.normal); o.eye=UnityWorldSpaceViewDir(mul(unity_ObjectToWorld,v.vertex).xyz);
                o.thick=v.color.r; o.uv=v.texcoord.xy; UNITY_TRANSFER_FOG(o,o.clip); return o;
            }
            fixed4 frag(V i):SV_Target
            {
                half3 n=normalize(i.n), v=normalize(i.eye); half flow=tex2D(_Relief,i.uv*1.3).a; float way=wayThrough(i.thick,n,v)*(.85+.3*flow);
                half f=.04+.96*pow(1-saturate(dot(n,v)),5); half3 left=exp(-_Dye.rgb*way)*(1-f)*(1-.22*saturate(way*.7));
                UNITY_APPLY_FOG_COLOR(i.fogCoord,left,fixed3(1,1,1)); return fixed4(left,1);
            }
            ENDCG
        }
        Blend One One ZWrite Off ZTest LEqual
        CGPROGRAM
        #pragma target 3.5
        #pragma surface surf Sugar decal:add vertex:vert fullforwardshadows noshadowmask nolightmap
        #pragma multi_compile_instancing
        struct SurfaceOutputSugar { fixed3 Albedo; fixed3 Normal; half3 Emission; half Specular; half Smoothness; half Occlusion; fixed Alpha; half Way; half3 Bubble; };
        struct Input { float2 at; float3 body; float3 inward; float4 color:COLOR; float3 worldNormal; INTERNAL_DATA };
        void vert(inout Corner v, out Input i)
        {
            UNITY_INITIALIZE_OUTPUT(Input,i); licked(v); i.at=v.texcoord.xy; i.body=v.vertex.xyz; i.inward=-ObjSpaceViewDir(v.vertex); v.tangent=float4(1,0,0,-1); v.tangent.xyz=normalize(v.tangent.xyz-v.normal*dot(v.tangent.xyz,v.normal));
        }
        half3 through(half way) { return exp(-_Dye.rgb*way); }
        inline half4 LightingSugar(SurfaceOutputSugar s, half3 v, UnityGI gi)
        {
            half3 l=gi.light.dir, c=gi.light.color; half nv=saturate(dot(s.Normal,v)), f=.04+.96*pow(1-nv,5); half4 o=0; o.a=1;
            // Light that entered behind and comes out here, gathered where the sugar is thin; and what the haze in it spreads.
            half3 bent=normalize(l+s.Normal*.30); half lens=pow(saturate(dot(v,-bent)),7), soft=pow(saturate(dot(s.Normal,l)*.5+.5),1.6);
            half3 dye=through(s.Way*.75); 
            o.rgb+=c*dye*(lens*2.3+saturate(-dot(s.Normal,l))*.42)+c*_Glow.rgb*through(s.Way*.35)*soft*.23;
            o.rgb+=c*coatLight(s.Normal,l,v,s.Smoothness)*f*9+c*s.Bubble*(.35+.65*saturate(dot(s.Normal,l)));
            #ifdef UNITY_LIGHT_FUNCTION_APPLY_INDIRECT
            o.rgb+=gi.indirect.specular*f*1.1+gi.indirect.diffuse*(_Glow.rgb*through(s.Way*.35)*.42+s.Bubble*.5);
            #endif
            return o;
        }
        inline void LightingSugar_GI(SurfaceOutputSugar s, UnityGIInput data, inout UnityGI gi)
        {
            Unity_GlossyEnvironmentData g=UnityGlossyEnvironmentSetup(s.Smoothness,data.worldViewDir,s.Normal,half3(.04,.04,.04)); gi=UnityGlobalIllumination(data,s.Occlusion,s.Normal,g);
        }
        /// Bubbles in it, at their own depth: the eye's ray goes on through the sugar and meets them there.
        half3 bubbles(float3 at, float3 way, float deep)
        {
            const float cell=.0041; half3 light=0; float3 p=at/cell, d=way; float far=deep*.01/cell, t=.12;
            [loop] for(int k=0;k<7;k++)
            {
                if(t>far)break; float3 q=floor(p+d*t); float3 h=hash3(q); float r=.055+.20*h.x*h.x*h.x;
                if(h.y>.42)
                {
                    float3 c=q+.28+.44*h; float along=dot(c-p,d); float off=length(p+d*along-c)/r;
                    if(off<1&&along>0) { half ring=smoothstep(.52,.93,off)*(1-smoothstep(.95,1,off)); half spark=smoothstep(.34,.0,length((p+d*along-c)/r-float3(-.32,.42,0))); light+=(ring*.55+spark*1.5)*exp(-_Dye.rgb*along*cell*62); }
                }
                t+=.62;
            }
            return light;
        }
        void surf(Input i, inout SurfaceOutputSugar o)
        {
            half4 r=tex2D(_Relief,i.at); half keep=saturate(1-_Worn*2.1), front=i.body.z<0?1:-1; half2 lines=(r.rg*2-1)*keep; half hair=tex2D(_Relief,i.at*2.3+.31).b*(1-_Wet*.85);
            half3 n=normalize(half3(lines.x*1.0+hair*.10,lines.y+hair*.06,1)); o.Normal=n; o.Albedo=0; o.Specular=0; o.Alpha=1; o.Occlusion=1;
            half way=wayThrough(i.color.r,half3(0,0,1),half3(0,.35,.94))*(.85+.3*r.a); o.Way=way; o.Smoothness=lerp(.86-.22*hair,.955,_Wet);
            float3 inward=normalize(i.inward);
            o.Bubble=bubbles(i.body,inward,way*1.1)*.55+through(way*.6)*i.color.a*.10; o.Emission=0;
        }
        ENDCG
    }
    FallBack Off
}
