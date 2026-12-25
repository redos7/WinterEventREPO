// What one looks through, or what only shines: premultiplied, so alpha 0 only adds. Its far half first, then the near half.
Shader "StarlightCabaret/HostSuitClear"
{
    Properties { _Art ("Art", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="AlphaTest+40" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        CGINCLUDE
        #pragma target 4.0
        #pragma multi_compile_fog
        #include "UnityCG.cginc"
        #include "HostCommon.cginc"
        #include "Wings.cginc"
        #include "Gowns.cginc"
        struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; fixed4 color : COLOR; float4 uv0 : TEXCOORD0; float4 uv1 : TEXCOORD1; float4 uv2 : TEXCOORD2; float4 uv3 : TEXCOORD3; };
        struct v2f { float4 pos : SV_POSITION; nointerpolation float4 mat : TEXCOORD0; float4 at : TEXCOORD1; float3 spot : TEXCOORD2; float3 normal : TEXCOORD3; float3 world : TEXCOORD4; fixed4 color : COLOR; UNITY_FOG_COORDS(5) };
        v2f vert(appdata v)
        {
            v2f o; float3 p = v.vertex.xyz, n = v.normal; o.spot = p; if (v.uv1.w > 13.5 && v.uv1.w < 14.5) n.x = v.uv0.y;
            if (v.uv1.w < 9.5) Move(p, n, v.uv1, v.uv2, v.uv3); else if (v.uv1.w < 19.5) WingMove(p, n, v.uv1, v.uv2, v.uv3); else GownMove(p, n, v.uv1, v.uv2, v.uv3);
            o.pos = UnityObjectToClipPos(float4(p, 1)); o.mat = v.uv0; o.at = v.uv3; o.normal = UnityObjectToWorldNormal(v.normal); o.world = mul(unity_ObjectToWorld, float4(p, 1)).xyz; o.color = v.color;
            UNITY_TRANSFER_FOG(o, o.pos); return o;
        }
        float4 Shade(v2f i, bool far)
        {
            Look k; k.metal = i.mat.x; k.smooth = i.mat.y; k.ao = i.color.a; k.rank = i.mat.w; k.at = i.at; k.spot = i.spot; k.base = GammaToLinearSpace(i.color.rgb); k.emit = 0;
            k.we = normalize(_WorldSpaceCameraPos - i.world); float3 N = normalize(i.normal); k.side = dot(N, k.we) < 0 ? -1 : 1; k.N = N * k.side;
            k.amb = Ambient(); k.nv = saturate(dot(k.N, k.we)); k.rim = 1 - k.nv; k.px = max(max(fwidth(i.at.x), fwidth(i.at.y)), 1e-4);
            k.lamp = .30 + .70 * saturate(dot(k.N, normalize(k.we + float3(.35, .75, 0)))); k.sky = Room(reflect(-k.we, k.N));
            int kind = (int)(i.mat.z + .5); float4 c = kind >= 50 ? GownClear(kind, k, far) : WingClear(kind, k, far);
            UNITY_APPLY_FOG_COLOR(i.fogCoord, c.rgb, unity_FogColor.rgb * c.a);
            return c;
        }
        ENDCG
        Pass
        {
            Cull Front
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(v2f i) : SV_Target { return Shade(i, true); }
            ENDCG
        }
        Pass
        {
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(v2f i) : SV_Target { return Shade(i, false); }
            ENDCG
        }
    }
    Fallback Off
}
