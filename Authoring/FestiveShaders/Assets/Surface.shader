Shader "StarlightCabaret/FestiveSurface"
{
    Properties
    {
        _Color ("Pigment", Color) = (1,1,1,1)
        _MainTex ("Printed colour", 2D) = "white" {}
        [Normal][NoScaleOffset] _BumpMap ("Surface relief", 2D) = "bump" {}
        [NoScaleOffset] _MetallicGlossMap ("Metal (R), polish (A)", 2D) = "white" {}
        _BumpScale ("Relief", Range(0,2)) = 1
        _Pearl ("Pearlescent ink", Range(0,1)) = 0
        _Sugar ("Sugar coating", Range(0,1)) = 0
        _Roast ("Caramelization", Range(0,1)) = 0
        _BurnFront ("Burn front (local Y metres)", Float) = .316
        _BurnLit ("Lit coating", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 250
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Standard fullforwardshadows vertex:vert addshadow
        #include "UnityStandardUtils.cginc"

        sampler2D _MainTex, _BumpMap, _MetallicGlossMap;
        fixed4 _Color;
        half _BumpScale, _Pearl, _Sugar, _Roast, _BurnLit;
        float _BurnFront;

        struct Input { float2 uv_MainTex; float3 modelPos; float3 viewDir; };
        void vert(inout appdata_full v, out Input i)
        {
            UNITY_INITIALIZE_OUTPUT(Input,i);
            i.modelPos=v.vertex.xyz;
        }

        void surf(Input i, inout SurfaceOutputStandard o)
        {
            fixed3 base=tex2D(_MainTex,i.uv_MainTex).rgb*_Color.rgb;
            half4 finish=tex2D(_MetallicGlossMap,i.uv_MainTex);
            half3 detail=UnpackScaleNormal(tex2D(_BumpMap,i.uv_MainTex),_BumpScale);
            half glancing=1-saturate(dot(normalize(i.viewDir),detail));
            half nacre=_Pearl*glancing*glancing;
            // Cold mica at the face of the ink gives way to lilac along a crease.
            base=lerp(base,base*half3(1.32,.92,1.24)+half3(.018,.009,.027),nacre);

            // A broad toasted belt, with variations attached to the sugar in local metres.
            float belt=saturate(1-abs((i.modelPos.y-.288)*17.5));
            float wave=.5+.5*sin(i.modelPos.x*41+i.modelPos.z*43+1.2*sin(i.modelPos.y*78));
            half heat=saturate(.07+.5*belt+.27*wave+.20*finish.g);
            half roast=_Roast*_Sugar;
            half caramel=smoothstep(.03,.92,roast*(.55+.62*heat));
            half crust=smoothstep(.40,.96,roast*heat);
            base*=lerp(half3(1,1,1),half3(.89,.61,.31),caramel);
            base*=lerp(half3(1,1,1),half3(.62,.44,.34),crust);

            o.Albedo=base;
            o.Normal=detail;
            o.Metallic=finish.r;
            o.Smoothness=saturate(finish.a+nacre*.14+crust*.13);
            o.Emission=0;
            if (_BurnLit>.5)
            {
                // The burn travels down the coated portion, leaving matte carbon above it.
                // Each grain enters the ember a little early or late. Only millimetres emit light.
                float ahead=i.modelPos.y-_BurnFront+(finish.g-.5)*.0028;
                half ash=smoothstep(.001,.009,ahead);
                half ember=1-smoothstep(.0011,.0065,abs(ahead));
                half core=(1-smoothstep(.0003,.0024,abs(ahead)))*(.37+.63*finish.g);
                o.Albedo=lerp(o.Albedo,o.Albedo*.22+half3(.015,.013,.012),ash);
                o.Metallic=lerp(o.Metallic,.015,ash);
                o.Smoothness=lerp(o.Smoothness,.105,ash);
                o.Emission=half3(.87,.17,.015)*ember+half3(.48,.33,.10)*core;
            }
            o.Occlusion=1;
            o.Alpha=1;
        }
        ENDCG
    }
    Fallback "Standard"
}
