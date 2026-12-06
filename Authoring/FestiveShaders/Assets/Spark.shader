Shader "StarlightCabaret/Spark"
{
    Properties
    {
        [HideInInspector] _MainTex ("Fallback mask", 2D) = "white" {}
        _Form ("0 = flying spark, 1 = hot core, 2 = short trail", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+8" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest LEqual
        Blend One One
        ColorMask RGB
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            half _Form;
            struct Vertex { float4 vertex:POSITION; fixed4 color:COLOR; float4 uv:TEXCOORD0; };
            struct Pixel { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR0; half heat:TEXCOORD1; };
            Pixel vert(Vertex v)
            {
                Pixel o;
                float3 view=UnityObjectToViewPos(v.vertex);
                // The centre of this billboard lies inside the 9 mm coating. Draw its luminous
                // face at the near surface of the wire, still depth-tested against the scene.
                if(_Form>.5h && _Form<1.5h) view.z+=.012;
                o.pos=mul(UNITY_MATRIX_P,float4(view,1));
                o.uv=v.uv.xy*2.0-1.0;
                // AgePercent follows UV in the particle stream. Trail vertices carry their
                // parent's colour and alpha from Shuriken instead.
                half age=_Form>1.5h?0:saturate(v.uv.z);
                o.color=v.color;
                o.heat=1.0h-smoothstep(.08h,.94h,age);
                return o;
            }
            half4 frag(Pixel i):SV_Target
            {
                float2 p=i.uv; float r2=dot(p,p);
                half3 whiteHot=half3(1,.94,.76), gold=half3(1,.58,.19), copper=half3(.95,.21,.035);
                half3 rgb;
                if(_Form>1.5h)
                {
                    // Stretch-mode trail UVs follow the strand in X and its width in Y.
                    float w=abs(p.y);
                    rgb=lerp(gold,whiteHot,exp2(-12*w*w))*(1-smoothstep(.24,1.0,w));
                }
                else if(_Form>.5h)
                {
                    float2 a=abs(p);
                    float rim=saturate(1-r2);
                    float glow=exp2(-5.2*r2)*rim;
                    float axial=min(a.x,a.y), diagonal=abs(a.x-a.y)*.7071;
                    float spokes=(exp2(-100*axial)+.52*exp2(-135*diagonal))*exp2(-3.4*r2)*rim;
                    float nucleus=exp2(-83*r2);
                    rgb=copper*(.44*glow)+gold*(.62*spokes)+whiteHot*(3.2*nucleus+1.2*exp2(-32*r2));
                }
                else
                {
                    // The particle billboard is stretched along its own velocity by the renderer.
                    // A narrow hot filament and a softer amber envelope stay visible without bloom.
                    float rim=saturate(1-r2);
                    float wire=exp2(-9*r2)*rim, veil=exp2(-2.9*r2)*rim;
                    rgb=lerp(copper,gold,i.heat)*(.81*veil)+lerp(gold,whiteHot,i.heat)*(2.05*wire);
                }
                return half4(rgb*i.color.rgb*i.color.a,0);
            }
            ENDCG
        }
    }
}
