Shader "Moonlit/NativeStraProbe"
{
 Properties { _MainTex("Native image fixture",2D)="white" {} }
 SubShader
 {
  Cull Off ZWrite Off ZTest Always
  Pass
  {
   Blend One Zero
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert_img
   #pragma fragment frag
   #include "UnityCG.cginc"
   #include "NativeStraUv.cginc"
   sampler2D _MainTex;
   float4 _NativeStraColor;
   float4 frag(v2f_img input):SV_Target
   {
    float4 value=tex2D(_MainTex,NativeStraSampleUv(input.uv))*_NativeStraColor;
    if(value.a<=0)discard;
    return value;
   }
   ENDCG
  }
 }
}
