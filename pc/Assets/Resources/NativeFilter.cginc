// Shared original pre_alter math; input RGB is the imported byte-space texture.
   // Source: nexl_nxshader_pre_alter, bytecode 0x1530..0x1f68.
   float FilterPass(float b,float c,float a,int mode)
   {
    if(mode==2)return lerp(b,c,a);
    if(mode==3)return min(255,b+c*a);
    if(mode==5)return lerp(b,b*c/255,a);
    if(mode==8)return b<=3?0:min(255,b*255/max(255-c*a,0.000001));
    if(mode==14)return lerp(b,min(255,b+c),a);
    if(mode==17)return lerp(b,255-(255-c)*(255-b)/255,a);
    if(mode==18)return lerp(b,b<128?2*b*c/255:255-2*(255-b)*(1-c/255),a);
    return b;
   }
   float ChannelLevel(float value,float gamma,float low,float high)
   {return gamma==0?0:low*255+(high-low)*pow(max(0,value/255),1/gamma)*255;}
   float3 FilterNative(float3 rgb)
   {
    // ResourceStore exposes original gamma-encoded texels; the native pre_alter
    // shader cancels the original texture decoder's gamma before its byte-space math.
    float3 b=rgb*255;
    if(_NativeParameters.z==1)b=_FillColor.rgb*255;
    else
    {
     if(_NativeParameters.w!=0)b=dot(b,float3(54,183,19)/256);
     float3 levels=float3(ChannelLevel(b.r,_Gamma.r,_Low.r,_High.r),ChannelLevel(b.g,_Gamma.g,_Low.g,_High.g),ChannelLevel(b.b,_Gamma.b,_Low.b,_High.b));
     b=lerp(b,levels,saturate(_Gamma.a));
    }
    b=float3(FilterPass(b.r,_Pass1.r*255,_Pass1.a,(int)_PassModes.x),FilterPass(b.g,_Pass1.g*255,_Pass1.a,(int)_PassModes.x),FilterPass(b.b,_Pass1.b*255,_Pass1.a,(int)_PassModes.x));
    b=float3(FilterPass(b.r,_Pass2.r*255,_Pass2.a,(int)_PassModes.y),FilterPass(b.g,_Pass2.g*255,_Pass2.a,(int)_PassModes.y),FilterPass(b.b,_Pass2.b*255,_Pass2.a,(int)_PassModes.y));
    // Native uniform +0xa8 is the piecewise gain; +0xac adds a byte-space offset.
    float gain=_NativeParameters.x,t=gain*100-100;
    gain=gain<=1?(gain*200+55)/255:1+t/(127.5-t);
    b=clamp(b+(_NativeParameters.y-1)*255,0,255);
    return saturate(((b-127.5)*gain+127.5)/255);
   }
