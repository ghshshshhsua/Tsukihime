Shader "Moonlit/NativeDissolve"
{
 Properties { [PerRendererData] _MainTex("Current",2D)="black" {} _Previous("Previous",2D)="black" {} _Rule("Original rule",2D)="white" {} _Masked("Masked",Float)=0 _Mix("Mix",Range(0,1))=1 }
 SubShader
 {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
  Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode] Blend SrcAlpha OneMinusSrcAlpha
  Pass
  {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   struct appdata { float4 vertex:POSITION;float2 uv:TEXCOORD0;float4 color:COLOR; };
   struct v2f { float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;float4 color:COLOR; };
   sampler2D _MainTex,_Previous,_Rule;float _Mix,_Masked;
   v2f vert(appdata v){v2f o;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color;return o;}
   fixed4 frag(v2f i):SV_Target
   {
    float currentWeight=_Mix;
    if(_Masked>.5)
    {
     // Original shader4, upload[12..15]=(progress,128,1,0):
     // old framebuffer opacity is smoothstep((511*p-192)/255,
     // (511*p-64)/255, RULE.r). Source 47dd0 -> a48c0.
     float center=511*_Mix-128;
     float t=saturate((tex2D(_Rule,i.uv).r*255-center+64)/128);
     currentWeight=1-t*t*(3-2*t);
    }
    return lerp(tex2D(_Previous,i.uv),tex2D(_MainTex,i.uv),currentWeight)*i.color;
   }
   ENDCG
  }
 }
}
