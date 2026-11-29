Shader "Moonlit/NativeTitleParticle"
{
 Properties
 {
  [PerRendererData] _MainTex("Original particle atlas",2D)="white" {}
  _Color("Tint",Color)=(1,1,1,1)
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
  Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
  Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
  Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
  // Original mesh descriptors 0x907e0/0x90e80: fixed state 0, shader 54.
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
   struct Input { float4 vertex:POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR; };
   struct Varying { float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;float4 local:TEXCOORD1; };
   sampler2D _MainTex;fixed4 _Color,_TextureSampleAdd;float4 _ClipRect;
   Varying vert(Input v){Varying o;o.local=v.vertex;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color*_Color;return o;}
   fixed4 frag(Varying i):SV_Target
   {
    // Original default_mesh BNSH multiplies texture, uniform tint and
    // interpolated per-vertex RGBA (including the per-particle opacity).
    fixed4 color=(tex2D(_MainTex,i.uv)+_TextureSampleAdd)*i.color;
    #ifdef UNITY_UI_CLIP_RECT
    color.a*=UnityGet2DClipping(i.local.xy,_ClipRect);
    #endif
    #ifdef UNITY_UI_ALPHACLIP
    clip(color.a-.001);
    #endif
    return color;
   }
   ENDCG
  }
 }
}
