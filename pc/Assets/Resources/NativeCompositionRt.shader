Shader "Moonlit/NativeCompositionRt"
{
 Properties
 {
  [PerRendererData] _MainTex("Source",2D)="white"{}
  [HideInInspector] _ArtworkMagnification ("Artwork magnification",Float)=0
  [HideInInspector] _ArtworkUseCoverage ("Use original artwork coverage",Float)=0
  [HideInInspector] _ArtworkSource ("Original artwork",2D)="white"{}
  _AuxTex("Second sampler",2D)="white"{}
  _SrcBlend("RGB source",Float)=5 _DstBlend("RGB destination",Float)=10
  _SrcBlendAlpha("Alpha source",Float)=1 _DstBlendAlpha("Alpha destination",Float)=1
  _AlphaOp("Alpha operation",Float)=0
 }
 SubShader
 {
  Tags{"Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True"}
  Cull Off ZWrite Off ZTest Always
  Pass
  {
   Blend [_SrcBlend] [_DstBlend], [_SrcBlendAlpha] [_DstBlendAlpha]
   BlendOp Add, [_AlphaOp]
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   #include "NativeCompositionBlend.cginc"
   #include "NativeStoryEffects.cginc"
   #include "NativeStraUv.cginc"
   #include "NativeArtworkSampling.cginc"
   sampler2D _MainTex,_AuxTex;
   float4x4 _RtProjection;
   float4 _JobColor,_NativeScissor;
   float _DirectRt,_Mode,_ScissorEnabled;
   struct Input{float4 vertex:POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;};
   struct Output{float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;float2 pixel:TEXCOORD1;};
   Output vert(Input v){Output o;o.vertex=_DirectRt!=0?mul(_RtProjection,v.vertex):UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=_DirectRt!=0?_JobColor:v.color;o.pixel=float2(v.vertex.x,1080-v.vertex.y);return o;}
   float4 frag(Output i):SV_Target
   {
    float4 source=SampleNativeArtwork(_MainTex,NativeStraSampleUv(i.uv));
    if(_ScissorEnabled!=0){float2 delta=i.pixel-_NativeScissor.xy;clip(delta);clip(_NativeScissor.zw-delta-.00001);}
    if(_Mode==60)return float4(NativeNoiseRgb(i.pixel),1);
    if(_Mode==4)return float4(source.rgb,source.a*NativeTopMaskWeight(i.uv));
    if(_Mode==2)return float4(source.rgb*i.color.rgb,1);
    if(_Mode==20||_Mode==45||(_Mode>=26&&_Mode<=42))
    {
     // Every read-before-write of G uses a distinct snapshot.
     float4 oldGroup=tex2D(_AuxTex,i.uv);
     float opacity=source.a*i.color.a;
     // Original27/29/31..42/45 preserve the complete old sample when
     // opacity is zero. Shader45 additionally uses the old sample alpha.
     if(opacity<=0&&(_Mode==27||_Mode==29||(_Mode>=31&&_Mode<=42)||_Mode==45))return oldGroup;
     float3 rgb=source.rgb*i.color.rgb;
     if(_Mode==42)rgb=min(1,rgb/max(source.a,0.000001));
     if(_Mode==45)return float4(oldGroup.rgb*oldGroup.a*(1-opacity)+rgb*opacity,1);
     return float4(NativeCompositionColor(oldGroup.rgb,rgb,opacity,(int)_Mode),1);
    }
    float alpha=source.a*i.color.a;
    if(_Mode==16)return float4(source.rgb*i.color.rgb,alpha*tex2D(_AuxTex,i.uv).a);
    clip(alpha-0.000001);
    return float4(source.rgb*i.color.rgb,alpha);
   }
   ENDCG
  }
 }
}
