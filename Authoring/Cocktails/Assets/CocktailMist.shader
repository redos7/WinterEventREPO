// The mist of dry ice: thin sheets that begin on the drink, climb over the rim, fall down the outside and run out over the counter
// (glasses.py, mist). It is heavy: it falls in a few broad streams that wander round the glass, quickens on the way down and slows on the wood.
// uv.x: which sheet (0, .5, 1), uv.y: the way run so far (m).
Shader "StarlightCabaret/CocktailMist"
{
    Properties
    {
        _Tint ("Colour", Color) = (.86,.95,1,1)
        _Way ("Way to the rim, to the counter, to the end (m), how thick 0..1", Vector) = (.055,.14,.27,1)
        _Stand ("1 on the counter, 0 lifted", Float) = 1
        _Under ("Light from the drink below", Color) = (.05,.30,.24,1)
        _Ambient ("The room's ambient light", Color) = (.055,.045,.075,1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+4" "IgnoreProjector"="True" }
        Cull Off ZWrite Off
        CGINCLUDE
        #include "UnityCG.cginc"
        #include "Lighting.cginc"
        #include "AutoLight.cginc"
        float4 _Tint,_Way,_Under,_Ambient;float _Stand,_CocktailClock;float Now(){return _CocktailClock>0?_CocktailClock:_Time.y;}
        UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
        struct v2f { float4 pos:SV_POSITION;float3 obj:TEXCOORD0;float3 nrm:TEXCOORD1;float3 world:TEXCOORD2;float2 uv:TEXCOORD3;float4 screen:TEXCOORD4;UNITY_FOG_COORDS(5) };
        v2f vert(appdata_base v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.obj=v.vertex.xyz;o.nrm=UnityObjectToWorldNormal(v.normal);o.world=mul(unity_ObjectToWorld,v.vertex).xyz;o.uv=v.texcoord.xy;o.screen=ComputeScreenPos(o.pos);COMPUTE_EYEDEPTH(o.screen.z);UNITY_TRANSFER_FOG(o,o.pos);return o;}
        float Hash3(float3 p){return frac(sin(dot(p,float3(127.1,311.7,74.7)))*43758.5453);}
        float Noise(float3 p){float3 i=floor(p),f=frac(p);f=f*f*(3-2*f);
            float a=lerp(lerp(Hash3(i),Hash3(i+float3(1,0,0)),f.x),lerp(Hash3(i+float3(0,1,0)),Hash3(i+float3(1,1,0)),f.x),f.y);
            float b=lerp(lerp(Hash3(i+float3(0,0,1)),Hash3(i+float3(1,0,1)),f.x),lerp(Hash3(i+float3(0,1,1)),Hash3(i+1),f.x),f.y);return lerp(a,b,f.z);}
        float Thick(v2f i)
        {
            float t=Now(),v=i.uv.y,sheet=i.uv.x;float2 about=normalize(i.obj.xz+1e-6);
            float fall=saturate((v-_Way.x)/(_Way.y-_Way.x)),run=saturate((v-_Way.y)/(_Way.z-_Way.y));
            // It quickens as it falls and slows as it spreads: the pattern is carried so far.
            float gone=v-t*lerp(lerp(.016,.052,smoothstep(0,.35,fall)),.030,run);
            float3 q=float3(about*2.1,gone*21+sheet*7);float body=Noise(q+float3(0,0,t*.05))*.62+Noise(q*2.3+4)*.28+Noise(q*5.1+9)*.13;
            // The streams.
            float lane=Noise(float3(about*1.35+t*.035,2.5+sheet));float falls=smoothstep(.44,.72,lane+.14*body);
            float pool=smoothstep(.22,.62,body),down=smoothstep(.26,.72,body)*falls,out_=smoothstep(.30,.80,body+.18*(1-run))*lerp(falls,1,.55)*pow(1-run,1.4);
            float a=v<_Way.x?lerp(pool*.80,down,smoothstep(_Way.x*.72,_Way.x,v)):lerp(down,out_,smoothstep(0,.2,run))*lerp(1,_Stand,saturate(fall*1.6-.35));
            float lip=1-.72*exp(-pow((v-_Way.x*1.02)/.011,2));float before=1-.42*smoothstep(0,.06,fall)*(1-smoothstep(0,.25,run)); /* thinner before the glass: one sees the drink through it */ return a*lip*before*_Way.w*lerp(.60,.30,sheet);
        }
        float4 Colour(v2f i,float3 lamp,float3 way,float ambient)
        {
            float3 V=normalize(_WorldSpaceCameraPos-i.world),N=normalize(i.nrm);if(dot(N,V)<0)N=-N;float a=Thick(i);
            // No hard edges: thin where a sheet is seen from its side and where it meets something solid.
            a*=smoothstep(.08,.70,abs(dot(N,V)));float scene=LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture,UNITY_PROJ_COORD(i.screen)));a*=unity_OrthoParams.w>.5?1:saturate((scene-i.screen.z)/.006+.15);
            float wrap=.45+.55*saturate(dot(N,way)*.6+.4),behind=pow(saturate(dot(-V,way)),4);float near=saturate(1-i.uv.y/(_Way.x*1.3));
            float grey=dot(lamp,float3(.33,.45,.22));lamp=lerp(lamp,float3(grey,grey,grey),.72);float3 c=_Tint.rgb*(lamp*(wrap*.95+behind*.9)+_Ambient.rgb*ambient*3+.035*ambient)+_Under.rgb*near*ambient;return float4(c,saturate(a));
        }
        ENDCG
        Pass
        {
            Tags { "LightMode"="ForwardBase" } Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.0
            #pragma multi_compile_fog
            fixed4 frag(v2f i):SV_Target{float3 L=_WorldSpaceLightPos0.xyz;L=dot(L,L)>1e-4?normalize(L):float3(0,1,0);float4 c=Colour(i,_LightColor0.rgb,L,1);UNITY_APPLY_FOG(i.fogCoord,c);return c;}
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ForwardAdd" } Blend SrcAlpha One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.0
            #pragma multi_compile_fog
            #pragma multi_compile_fwdadd
            fixed4 frag(v2f i):SV_Target{float3 L=normalize(_WorldSpaceLightPos0.xyz-i.world*_WorldSpaceLightPos0.w);UNITY_LIGHT_ATTENUATION(a,0,i.world);float4 c=Colour(i,_LightColor0.rgb*a,L,0);UNITY_APPLY_FOG_COLOR(i.fogCoord,c,fixed4(0,0,0,0));return c;}
            ENDCG
        }
    }
}
