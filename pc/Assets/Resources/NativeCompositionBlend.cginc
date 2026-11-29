// Original BNSH fragment equations (catalog26..42,20), used for both old-G
// snapshots and the deferred final backdrop. Frame queues choose the sampler.
float NativeCompositionChannel(float b,float s,float a,int mode)
{
 if(mode==26)return max(0,b+(s-1)*a);
 if(mode==27)return lerp(b,min(1,b+s),a);
 if(mode==28)return lerp(b,max(0,b+s-1),a);
 if(mode==29)return lerp(b,b*s,a);
 if(mode==30)return lerp(b,1-(1-b)*(1-s),a);
 if(mode==31)return lerp(b,b<.5?2*b*s:1-2*(1-b)*(1-s),a);
 if(mode==32||mode==42)return lerp(b,s<.5?2*b*s:1-2*(1-b)*(1-s),a);
 if(mode==33)return lerp(b,pow(max(b,0),s<.5?2-2*s:1/max(2*s,0.000001)),a);
 if(mode==34)return lerp(b,s>=1?1:min(1,b/(1-s)),a);
 if(mode==35)return b<=3.0/255?0:min(1,b/max(1-s*a,0.000001));
 if(mode==36)return lerp(b,s<=0?0:max(0,1-(1-b)/s),a);
 if(mode==37)return lerp(b,max(b,s),a);
 if(mode==38)return lerp(b,min(b,s),a);
 if(mode==39)return lerp(b,abs(b-s),a);
 if(mode==40)return abs(b-s*a);
 if(mode==41)return b+(s-2*b*s)*a;
 if(mode==20)return b<=1.0/255?0:min(1,b/max(1-s*a,0.000001));
 return lerp(b,s,a);
}
float3 NativeCompositionColor(float3 b,float3 s,float a,int mode)
{
 return float3(NativeCompositionChannel(b.r,s.r,a,mode),NativeCompositionChannel(b.g,s.g,a,mode),NativeCompositionChannel(b.b,s.b,a,mode));
}
