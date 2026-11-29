Shader "Moonlit/NativeMenuBlur"
{
 Properties{_MainTex("Scene",2D)="black"{} _Axis("Direction",Vector)=(1,0,0,0)}
 SubShader{Cull Off ZWrite Off ZTest Always
 Pass{CGPROGRAM
 #pragma vertex vert_img
 #pragma fragment frag
 #include "UnityCG.cginc"
 sampler2D _MainTex;float4 _Axis;
 float4 frag(v2f_img i):SV_Target
 {
  float3 sum=0;
  [unroll]for(int k=-7;k<=7;k++){float2 p=i.uv+_Axis.xy*k;float w=exp(-float(k*k)/10.125)/sqrt(10.125*UNITY_PI);if(all(p>=0)&&all(p<=1))sum+=tex2D(_MainTex,p).rgb*w;}
  return float4(sum,1);
 }
 ENDCG}}
}
