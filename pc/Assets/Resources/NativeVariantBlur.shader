Shader "Moonlit/NativeVariantBlur"
{
 Properties{_MainTex("Source",2D)="black"{} }
 SubShader{
 Cull Off ZWrite Off ZTest Always
 CGINCLUDE
 #include "UnityCG.cginc"
 sampler2D _MainTex;float4 _Mapping,_Axis;float _Sigma;
 float4 sampleInside(float2 uv){return (any(uv<0)||any(uv>1))?float4(0,0,0,0):tex2D(_MainTex,uv);}
 float4 pad(v2f_img i):SV_Target{float4 c=sampleInside(i.uv*_Mapping.xy+_Mapping.zw);return float4(c.rgb*c.a,c.a);}
 float4 blur(v2f_img i):SV_Target{
   if(_Sigma<.001)return tex2D(_MainTex,i.uv);
   float4 sum=0;float weight=0;int radius=(int)ceil(_Sigma*3);
   [loop]for(int k=-radius;k<=radius;k++){float w=exp(-float(k*k)/(2*_Sigma*_Sigma));sum+=sampleInside(i.uv+_Axis.xy*k)*w;weight+=w;}
   return sum/weight;
 }
 float4 finish(v2f_img i):SV_Target{float4 c=tex2D(_MainTex,i.uv);return float4(c.a>0.00001?c.rgb/c.a:float3(0,0,0),c.a);}
 ENDCG
 Pass{CGPROGRAM
 #pragma target 3.0
 #pragma vertex vert_img
 #pragma fragment pad
 ENDCG}
 Pass{CGPROGRAM
 #pragma target 3.0
 #pragma vertex vert_img
 #pragma fragment blur
 ENDCG}
 Pass{CGPROGRAM
 #pragma target 3.0
 #pragma vertex vert_img
 #pragma fragment finish
 ENDCG}
 }
}
