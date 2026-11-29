Shader "Moonlit/NativeFont"
{
 Properties
 {
  [PerRendererData] _MainTex("Original40px font cache",2D)="white" {}
  _Color("Tint",Color)=(1,1,1,1)
  _Outline("Original packed outline mask",Float)=0
  _OutlineColor("Original packed outline color",Color)=(0,0,0,1)
  _StencilComp("Stencil comparison",Float)=8
  _Stencil("Stencil ID",Float)=0
  _StencilOp("Stencil operation",Float)=0
  _StencilWriteMask("Stencil write mask",Float)=255
  _StencilReadMask("Stencil read mask",Float)=255
  _ColorMask("Color mask",Float)=15
  [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip("Use alpha clip",Float)=0
 }
 SubShader
 {
  Tags {"Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane"}
  Stencil {Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask]}
  Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
  // Original font draw c6b20/d42d8 selects fixed0: RGB source-alpha, alpha additive.
  Blend SrcAlpha OneMinusSrcAlpha, One One
  ColorMask [_ColorMask]
  Pass
  {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
   #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
   #include "UnityCG.cginc"
   #include "UnityUI.cginc"
   struct Input{float4 vertex:POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
   struct Varying{float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;float4 local:TEXCOORD1;};
   sampler2D _MainTex;fixed4 _Color;fixed4 _OutlineColor;float _Outline;float4 _ClipRect;
   Varying vert(Input v){Varying o;o.local=v.vertex;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color*_Color;return o;}
   float4 frag(Varying i):SV_Target
   {
    float m=tex2D(_MainTex,i.uv).a;float4 c=i.color;
    // Original embedded font BNSH adca f8..adcb30, constant adcd00.
    // The cache mask encodes black outline and white foreground in one byte.
    if(_Outline>.5){bool edge=m<.5400000214576721;c.rgb*=lerp(_OutlineColor.rgb,float3(1,1,1),edge?0:2*m-1);c.a*=edge?2*m:1;}
    else c.a*=m;
    #ifdef UNITY_UI_CLIP_RECT
    c.a*=UnityGet2DClipping(i.local.xy,_ClipRect);
    #endif
    #ifdef UNITY_UI_ALPHACLIP
    clip(c.a-.001);
    #endif
    return c;
   }
   ENDCG
  }
 }
}
