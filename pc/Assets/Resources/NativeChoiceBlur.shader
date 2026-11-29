Shader "Moonlit/NativeChoiceBlur"
{
 Properties{_MainTex("Original RT5",2D)="black"{} _Axis("Direction",Vector)=(1,0,0,0)}
 SubShader{Cull Off ZWrite Off ZTest Always
 Pass{CGPROGRAM
 #pragma vertex vert_img
 #pragma fragment frag
 #include "UnityCG.cginc"
 sampler2D _MainTex;float4 _MainTex_TexelSize;float4 _Axis;
 float4 frag(v2f_img i):SV_Target
 {
  float4 sum=0;
  // Original a0a90(2,0,-2):13 Gaussian taps, sigma2, RT5 offsets1.5px.
  [unroll]for(int k=-6;k<=6;k++){float w=exp(-(k*k)/8.0)/sqrt(8.0*UNITY_PI);sum+=tex2D(_MainTex,i.uv+_Axis.xy*_MainTex_TexelSize.xy*(k*1.5))*w;}
  return sum;
 }
 ENDCG}}
}
