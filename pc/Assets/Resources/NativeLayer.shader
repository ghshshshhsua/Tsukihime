Shader "Moonlit/NativeLayer"
{
 Properties
 {
  [PerRendererData] _MainTex ("Native image",2D)="white" {}
  [HideInInspector] _ArtworkMagnification ("Artwork magnification",Float)=0
  [HideInInspector] _ArtworkUseCoverage ("Use original artwork coverage",Float)=0
  [HideInInspector] _ArtworkSource ("Original artwork",2D)="white"{}
 }
 SubShader
 {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
  Cull Off ZWrite Off ZTest Always
  // Each native layer samples the buffer produced by every preceding layer.
  GrabPass { }
  Pass
  {
   Blend One Zero
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   #include "NativeStraUv.cginc"
   #include "NativeStoryEffects.cginc"
   #include "NativeArtworkSampling.cginc"
   sampler2D _MainTex,_GrabTexture,_CropMask,_CropSolidMask,_CropBorderMask,_CropBorderInverse;
   float4 _CropBorderRects[16],_CropBorderSources[16],_CropBorderColor;
   float _CropBorderKinds[16],_CropBorderCount,_CropBorderExtent;
   float4 _Gamma,_Low,_High,_Pass1,_Pass2,_PassModes,_NativeParameters,_FillColor,_Crop,_CropFeather,_CropEdges,_CropRotation;
   float _BlendShader,_CropEnabled,_NativeCropAlphaEnabled;
   struct Input {float4 vertex:POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;};
   struct Varying {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;float4 grab:TEXCOORD1;float4 screen:TEXCOORD2;};
   Varying vert(Input v){Varying o;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color;o.grab=ComputeGrabScreenPos(o.vertex);o.screen=ComputeScreenPos(o.vertex);return o;}
   #include "NativeFilter.cginc"
   float BlendChannel(float b,float s,float a,float textureAlpha,int shader)
   {
    if(a<=0)return b;
    if(shader==26)return max(0,b+(s-1)*a); // original sub: source white leaves backdrop unchanged
    if(shader==27)return lerp(b,min(1,b+s),a); // ps_add
    if(shader==28)return lerp(b,max(0,b+s-1),a); // ps_sub is linear burn
    if(shader==29)return lerp(b,b*s,a);
    if(shader==30)return lerp(b,1-(1-b)*(1-s),a);
    if(shader==31)return lerp(b,b<.5?2*b*s:1-2*(1-b)*(1-s),a);
    if(shader==32||shader==42)return lerp(b,s<.5?2*b*s:1-2*(1-b)*(1-s),a);
    if(shader==33)return lerp(b,pow(max(b,0),s<.5?2-2*s:1/max(2*s,0.000001)),a);
    if(shader==34)return lerp(b,s>=1?1:min(1,b/(1-s)),a);
    if(shader==35)return b<=3.0/255?0:min(1,b/max(1-s*a,0.000001)); // native dodge5 retains its black threshold
    if(shader==36)return lerp(b,s<=0?0:max(0,1-(1-b)/s),a);
    if(shader==37)return lerp(b,max(b,s),a);
    if(shader==38)return lerp(b,min(b,s),a);
    if(shader==39)return lerp(b,abs(b-s),a);
    if(shader==40)return abs(b-s*a);
    if(shader==41)return b+(s-2*b*s)*a;
    if(shader==20)return b<=1.0/255?0:min(1,b/max(1-s*a,0.000001));
    if(shader==18)return b+s*a;
    if(shader==19)return lerp(b,b*s*textureAlpha,a);
    return lerp(b,s,shader==2?1:a);
   }
   float CropSlice(float2 p,float2 center,float2 size,float4 source)
   {
    if(any(size<=0))return 0;
    float2 q=(p-center)/size+.5;
    if(any(q<0)||any(q>=1))return 0;
    float2 uv=(source.xy+q*source.zw)/_CropFeather.z;
    return tex2D(_CropMask,float2(uv.x,1-uv.y)).a;
   }
   float RotatedCropMask(float2 p)
   {
    float2 center=_Crop.xy+_Crop.zw*.5,delta=p-center;
    p=center+float2(delta.x*_CropRotation.x+delta.y*_CropRotation.y,-delta.x*_CropRotation.y+delta.y*_CropRotation.x);
    float edge=_CropFeather.x,e=_CropFeather.y;
    float2 inner=_Crop.zw-2*edge;
    // Rotated center is drawn from BORDER_PARTS resource 343, not a solid quad.
    float alpha=all(abs(p-center)<inner*.5)?tex2D(_CropSolidMask,float2(255.0/512,1-255.0/512)).a:0;
    if(edge<=0)return alpha;
    // Original rotated mode 0/7 adds half a native pixel to the corner scale.
    float outer=edge+(_CropRotation.w==0||_CropRotation.w==7?1:0);
    float2 lo=_Crop.xy+edge*.5,hi=_Crop.xy+_Crop.zw-edge*.5;
    float a=CropSlice(p,lo,outer,float4(0,0,e,e));alpha+=a*(1-alpha);
    a=CropSlice(p,float2(lo.x,hi.y),outer,float4(0,e,e,e));alpha+=a*(1-alpha);
    a=CropSlice(p,float2(hi.x,lo.y),outer,float4(e,0,e,e));alpha+=a*(1-alpha);
    a=CropSlice(p,hi,outer,float4(e,e,e,e));alpha+=a*(1-alpha);
    a=CropSlice(p,float2(center.x,lo.y),float2(inner.x,outer),float4(e-1,0,1,e));alpha+=a*(1-alpha);
    a=CropSlice(p,float2(center.x,hi.y),float2(inner.x,outer),float4(e-1,e,1,e));alpha+=a*(1-alpha);
    a=CropSlice(p,float2(lo.x,center.y),float2(outer,inner.y),float4(0,e-1,e,1));alpha+=a*(1-alpha);
    a=CropSlice(p,float2(hi.x,center.y),float2(outer,inner.y),float4(e,e-1,e,1));alpha+=a*(1-alpha);
    return alpha;
   }
   float4 ApplyNativeCropBorder(float2 screenP,float4 source)
   {
    // Native ordinary source RT is cleared to RGBA0 before the default
    // source shader discards alpha0. Hidden source RGB therefore does not survive.
    bool writeAlpha=_NativeCropAlphaEnabled!=0;
    if(writeAlpha&&source.a==0)source.rgb=0;
    float2 center=_Crop.xy+_Crop.zw*.5,delta=screenP-center;
    float2 p=center+float2(delta.x*_CropRotation.x+delta.y*_CropRotation.y,-delta.x*_CropRotation.y+delta.y*_CropRotation.x);
    [loop] for(int j=0;j<16;j++)
    {
     if(j>=_CropBorderCount)break;
     float4 r=_CropBorderRects[j],s=_CropBorderSources[j];float2 q=(p-r.xy)/max(r.zw,.000001);
     if(any(q<0)||any(q>=1))continue;
     float a=1;
     if(_CropBorderKinds[j]<2)
     {
      float2 uv=(s.xy+q*s.zw)/_CropBorderExtent;uv.y=1-uv.y;
      a=_CropBorderKinds[j]==0?tex2Dlod(_CropBorderMask,float4(uv,0,0)).a:tex2Dlod(_CropBorderInverse,float4(uv,0,0)).a;
     }
     source.rgb=lerp(source.rgb,_CropBorderColor.rgb,a);
     // Original fixed0 alpha factors are One + One after the source copy.
     if(writeAlpha)source.a=saturate(source.a+a);
    }
    return source;
   }
   float4 frag(Varying i):SV_Target
   {
    float4 artwork=SampleNativeArtwork(_MainTex,NativeStraSampleUv(i.uv));
    float3 backdrop=tex2Dproj(_GrabTexture,UNITY_PROJ_COORD(i.grab)).rgb;
    float mask=1;
    if(_CropEnabled!=0)
    {
     float2 p=float2(i.screen.x/i.screen.w*1920,(1-i.screen.y/i.screen.w)*1080);
     if(_CropRotation.z!=0)mask=RotatedCropMask(p);
     else {
     float2 left=p-_Crop.xy,right=_Crop.xy+_Crop.zw-p;
     if(any(left<0)||any(right<=0))return float4(backdrop,1);
     // Original 0x32e30: nine-slice BORDER_PARTS atlas; do not replace its alpha with a guessed ramp.
     float edge=_CropFeather.x,e=_CropFeather.y;
     bool2 nearLeft=left<_CropEdges.xy,nearRight=right<_CropEdges.zw;
     if(edge>0&&(any(nearLeft)||any(nearRight)))
     {
      float2 pixel=e-1+(left-_CropEdges.xy)/max(_Crop.zw-_CropEdges.xy-_CropEdges.zw,1);
      if(nearLeft.x)pixel.x=left.x/_CropEdges.x*e;else if(nearRight.x)pixel.x=2*e-right.x/_CropEdges.z*e;
      if(nearLeft.y)pixel.y=left.y/_CropEdges.y*e;else if(nearRight.y)pixel.y=2*e-right.y/_CropEdges.w*e;
      mask=tex2D(_CropMask,float2(pixel.x/_CropFeather.z,1-pixel.y/_CropFeather.z)).a;
     }
     }
    }
    // Expanded ordinary crop coverage must sample the cleared RT outside
    // the original image quad, rather than repeating texture Clamp edge texels.
    bool outsideSource=_NativeCropAlphaEnabled!=0&&(any(i.uv<0)||any(i.uv>=1));
    float4 source=outsideSource?float4(0,0,0,0):artwork;float preparedAlpha=source.a;
    float3 s=_NativeStraEnabled!=0?source.rgb:FilterNative(source.rgb);if(_NativeParameters.z!=1)s*=i.color.rgb;
    if(_CropEnabled!=0&&_CropBorderCount>0)
    {
     float4 prepared=ApplyNativeCropBorder(float2(i.screen.x/i.screen.w*1920,(1-i.screen.y/i.screen.w)*1080),float4(s,source.a));
     s=prepared.rgb;preparedAlpha=prepared.a;
    }
    if(_NoiseEnabled!=0)s=NativeNoiseRgb(float2(i.screen.x/i.screen.w*1920,(1-i.screen.y/i.screen.w)*1080));
    float opacity=_TopMaskEnabled!=0?NativeTopMaskWeight(i.screen.xy/i.screen.w):i.color.a;
    float a=preparedAlpha*opacity*mask;
    int mode=(int)_BlendShader;
    // Original noalpha ignores source/vertex opacity, but36520 first copies
    // the image through the default shader into a cleared P2. Alpha-zero
    // texels are discarded by that copy, leaving black RGB for noalpha.
    if(mode==2&&_CropEnabled==0)return float4(preparedAlpha==0?float3(0,0,0):saturate(s),1);
    if(mode==2&&(i.color.a<1||mask<1))mode=-1;
    // Original shader42 (hard-light variant) restores straight source RGB
    // before blending; its weight still uses the original source alpha.
    if(mode==42)s=min(1,s/max(preparedAlpha,0.000001));
    return float4(saturate(float3(BlendChannel(backdrop.r,s.r,a,source.a,mode),BlendChannel(backdrop.g,s.g,a,source.a,mode),BlendChannel(backdrop.b,s.b,a,source.a,mode))),1);
   }
   ENDCG
  }
 }
}

