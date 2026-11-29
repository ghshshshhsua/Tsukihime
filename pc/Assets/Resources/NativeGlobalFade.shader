Shader "Moonlit/NativeGlobalFade"
{
 Properties { _MainTex("Source",2D)="black" {} _BaseTex("Original display",2D)="black" {} }
 SubShader
 {
  Cull Off ZWrite Off ZTest Always Blend Off
  CGINCLUDE
  #include "UnityCG.cginc"
  sampler2D _MainTex,_BaseTex;
  float4 _RedShift,_GreenShift,_BlueShift,_RedColor,_GreenColor,_BlueColor;float _OriginalAlpha;
  float3 Shifted(float2 uv,float2 shift)
  {
   float2 p=uv-shift;
   // Each original channel pass first draws its unshifted full-screen quad,
   // then replaces the covered part with a shifted quad; uncovered edges retain
   // the unshifted channel, rather than sampling outside or creating black bars.
   if(any(p<0)||any(p>1))p=uv;
   return tex2D(_MainTex,p).rgb;
  }
  float4 separate(v2f_img i):SV_Target
  {
   return float4(saturate(Shifted(i.uv,_RedShift.xy)*_RedColor.rgb+Shifted(i.uv,_GreenShift.xy)*_GreenColor.rgb+Shifted(i.uv,_BlueShift.xy)*_BlueColor.rgb),1);
  }
  float4 composite(v2f_img i):SV_Target
  {
   float3 b=tex2D(_BaseTex,i.uv).rgb,s=tex2D(_MainTex,i.uv).rgb;
   float3 overlay=lerp(2*b*s,1-2*(1-b)*(1-s),step(.5,b));
   return float4(saturate(lerp(b,overlay,_OriginalAlpha)),1);
  }
  ENDCG
  Pass { CGPROGRAM
   #pragma vertex vert_img
   #pragma fragment separate
   ENDCG }
  Pass { CGPROGRAM
   #pragma vertex vert_img
   #pragma fragment composite
   ENDCG }
 }
}
