// The blue flame of spirit on the foam of «Огненный снег»: a thin body of light round the axis (GlassShape.Flame), licked upward by noise, blue at its foot,
// a little gold at the tips. It adds light only. uv.y: way run from the foot (m).
Shader "StarlightCabaret/CocktailFlame"
{
    Properties
    {
        _Burn ("How much it burns 0..1, seed, height (m)", Vector) = (1,0,.05,0)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+5" "IgnoreProjector"="True" }
        Cull Off ZWrite Off Blend One One
        CGINCLUDE
        #include "UnityCG.cginc"
        float4 _Burn;float _CocktailClock;float Now(){return _CocktailClock>0?_CocktailClock:_Time.y;}
        struct v2f { float4 pos:SV_POSITION;float3 obj:TEXCOORD0;float3 nrm:TEXCOORD1;float3 world:TEXCOORD2;float2 uv:TEXCOORD3; };
        v2f vert(appdata_base v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.obj=v.vertex.xyz;o.nrm=UnityObjectToWorldNormal(v.normal);o.world=mul(unity_ObjectToWorld,v.vertex).xyz;o.uv=v.texcoord.xy;return o;}
        float Hash3(float3 p){return frac(sin(dot(p,float3(127.1,311.7,74.7)))*43758.5453);}
        float Noise(float3 p){float3 i=floor(p),f=frac(p);f=f*f*(3-2*f);
            float a=lerp(lerp(Hash3(i),Hash3(i+float3(1,0,0)),f.x),lerp(Hash3(i+float3(0,1,0)),Hash3(i+float3(1,1,0)),f.x),f.y);
            float b=lerp(lerp(Hash3(i+float3(0,0,1)),Hash3(i+float3(1,0,1)),f.x),lerp(Hash3(i+float3(0,1,1)),Hash3(i+1),f.x),f.y);return lerp(a,b,f.z);}
        float4 Colour(v2f i,float3 lamp,float3 way,float ambient)
        {
            float t=Now();float3 V=normalize(_WorldSpaceCameraPos-i.world);float thin=abs(dot(normalize(i.nrm),V));float up=saturate(i.uv.y/_Burn.z);
            float3 q=float3(i.obj.x*85,i.obj.y*62-t*3.1,i.obj.z*85+_Burn.y);float lick=Noise(q)*.62+Noise(q*2.2+float3(0,-t*1.7,3))*.38;
            float body=saturate((lick-lerp(.22,.86,pow(up,.8)))*3.4)*smoothstep(.05,.55,thin)*smoothstep(0,.05,up);
            float3 c=lerp(float3(.05,.20,1),float3(.16,.42,1),up)*1.25;c=lerp(c,float3(1,.62,.20)*1.1,smoothstep(.50,.92,up)*.85);return float4(c*body*_Burn.x*ambient,1);
        }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            fixed4 frag(v2f i):SV_Target{return Colour(i,0,0,1);}
            ENDCG
        }
    }
}
