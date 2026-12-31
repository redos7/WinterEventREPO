Shader "StarlightCabaret/Goods/Paper"
{
    // Paper with a print: the bag of chestnuts, warm from inside, and the slip out of the cookie, which unrolls. Light shines
    // through both, the more where there is fat in it.
    Properties
    {
        _MainTex ("Print, fat (A dark)", 2D) = "white" {} _Fibre ("Fibres (RG), shade (B), cockle (A)", 2D) = "gray" {} _Tint ("Tint", Color) = (1,1,1,1)
        _Glow ("Warm inside", Color) = (0,0,0,0) _Ember ("Where the warmth is", Float) = .3
        [Toggle] _Slip ("A slip", Float) = 0 _Open ("Unrolled", Range(0,1)) = 1 _Sway ("In the draught", Float) = 0 _Crease ("Folded once", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        CGPROGRAM
        #pragma target 3.5
        #pragma surface surf Goods fullforwardshadows vertex:vert addshadow
        #include "GoodsLight.cginc"
        sampler2D _MainTex,_Fibre; fixed4 _Tint; half4 _Glow; float _Ember,_Slip,_Open,_Sway,_Crease;
        struct Input { float2 at; float4 color:COLOR; float3 worldNormal; float side:VFACE; INTERNAL_DATA };
        void vert(inout appdata_full v, out Input i)
        {
            UNITY_INITIALIZE_OUTPUT(Input,i); i.at=v.texcoord.xy;
            if(_Slip>.5)
            {
                // From the middle out: flat as far as it is open, and beyond that rolled up tightly towards the reader's side.
                float s=(v.texcoord.x-.5)*2, side=s<0?-1:1, along=abs(s)*.075, flat_=.075*saturate(_Open*1.12), rest=max(0,along-flat_);
                float r=.0042+.010*_Open, a=rest/r; float2 roll=float2(sin(a),1-cos(a))*r*(1-.18*saturate(a/6.28));
                // Even open it keeps a memory of the roll, and of the fold in the middle.
                float bow=(1-_Open)*.004+.0055*pow(abs(s),2.2)*(.35+.65*(1-_Open)), sway=sin(_Time.y*2.1+s*2.4)*.0016*_Sway*abs(s);
                float x=min(along,flat_)+roll.x, z=roll.y+bow+sway-.0016*_Crease*exp(-abs(s)*22);
                v.vertex.x=side*x; v.vertex.z=-z; float3 across=float3(0,1,0), way=normalize(float3(side*cos(a),0,-sin(a)-.011*pow(abs(s),1.2)*13*(.35+.65*(1-_Open))));
                v.normal=normalize(cross(way,across))*(side); v.normal*=v.normal.z>0&&a<1.5?-1:1; 
            }
            v.tangent=float4(normalize(cross(v.normal,float3(.01,1,.02))),-1);
        }
        void surf(Input i, inout SurfaceOutputGoods o)
        {
            half front=i.side>0?1:0, outer=_Slip>.5?front:i.color.a; half4 print=tex2D(_MainTex,i.at), f=tex2D(_Fibre,i.at*(_Slip>.5?float2(3,.6):float2(6,3)));
            half4 cockle=tex2D(_Fibre,i.at*(_Slip>.5?float2(1,.2):float2(1.4,.8)));
            half3 bare=_Slip>.5?half3(.93,.90,.82):half3(.60,.41,.23); half fat=1-print.a;
            o.Albedo=lerp(bare*(.9+.16*f.b),print.rgb*(.88+.2*f.b),outer)*_Tint.rgb*(_Slip>.5?1.10:1); if(_Slip>.5)o.Albedo=lerp(o.Albedo,o.Albedo*print.rgb,(1-outer)*.12);
            half3 n=slope(lerp(f.rg,cockle.rg,.45),_Slip>.5?.42:.85); n.z*=i.side>0||_Slip<.5?1:-1; o.Normal=n; o.CoatNormal=WorldNormalVector(i,n);
            o.Smoothness=.16+.30*fat; o.Coat=fat*.4; o.Gloss=.55; o.Occlusion=_Slip>.5?1:lerp(i.color.g*i.color.g,1,i.color.a);
            half dark=dot(print.rgb,half3(.35,.45,.2)); o.Through=(_Slip>.5?half3(.95,.85,.62):half3(.95,.56,.24))*lerp(.55,1,dark); o.Thick=lerp(.34,.14,fat)+.12*i.color.b; o.Metallic=0; o.Alpha=1;
            // The warmth of what is inside shows through the wall where the nuts lie.
            half v=i.at.y, lies=exp(-pow((v-_Ember-.22)/.26,2)); half breath=.86+.14*sin(_Time.y*1.7+i.at.x*9);
            o.Emission=roomThrough(WorldNormalVector(i,n),o.Through,o.Thick)*o.Albedo+_Glow.rgb*_Glow.a*breath*lies*(i.color.a>.5?print.rgb*print.rgb*(1.5+1.6*fat)*(1-.4*i.color.b):half3(1.2,1.0,.85))*(_Slip>.5?0:1);
        }
        ENDCG
    }
    FallBack "Diffuse"
}
