Shader "Moonlit/NativeCompositionPrepare"
{
 Properties { _MainTex("Original source",2D)="white"{} }
 SubShader { Cull Off ZWrite Off ZTest Always
 Pass { Blend One Zero
 CGPROGRAM
 #pragma target 3.0
 #pragma vertex vert_img
 #pragma fragment frag
 #include "UnityCG.cginc"
 sampler2D _MainTex;
 float4 _Gamma,_Low,_High,_Pass1,_Pass2,_PassModes,_NativeParameters,_FillColor;
 #include "NativeFilter.cginc"
 float4 frag(v2f_img i):SV_Target
 {
  float4 source=tex2D(_MainTex,i.uv);
  // a3180: pre_alter/fixed4 to a cleared source-sized UNORM target.
  // pre_alter preserves RGB even when source alpha is zero.
  return float4(FilterNative(source.rgb),source.a);
 }
 ENDCG
 }}
}

