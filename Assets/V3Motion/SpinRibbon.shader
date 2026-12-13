Shader "V3/SpinRibbon" {
 Properties { _Motion ("Motion", 2D) = "black" {} _Phase ("Phase", Range(0,1)) = 0 }
 SubShader {
 Tags { "Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" }
 Pass {
 Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 CGPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 sampler2D _Motion;
 float _Phase;
 struct Out { float4 pos:SV_POSITION; float4 tint:COLOR; };
 Out vert(appdata_full v){
   float4 p=tex2Dlod(_Motion,float4(v.texcoord.x,(_Phase*84+.5)/85,0,0));
   Out o;
   o.pos=UnityObjectToClipPos(float4(p.xyz,1));
   o.tint=float4(v.color.rgb*float3(1.24,1.08,1.04),v.color.a*p.a);
   #ifndef UNITY_COLORSPACE_GAMMA
    o.tint.rgb=GammaToLinearSpace(o.tint.rgb);
   #endif
   return o;
 }
 float4 frag(Out i):SV_Target{return i.tint;}
 ENDCG
 }
 }
}
