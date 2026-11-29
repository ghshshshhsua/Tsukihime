// Original nexl_nxshader_haze.bnsh shader15, TEXS at0x1218.
// Maxwell IPA33 is used by BOTH waves. Native V starts at the image top;
// Unity image UV.y starts at its bottom. No sampler/wrap policy is invented here.
float4 _NativeStraX,_NativeStraY;
float _NativeStraEnabled;
float2 NativeStraSampleUv(float2 unityUv)
{
    if(_NativeStraEnabled==0)return unityUv;
    float nativeV=1-unityUv.y;
    float dx=_NativeStraX.x==0?0:sin(6.2831854820251465*(frac(nativeV*_NativeStraX.z)+frac(_NativeStraX.w)))*_NativeStraX.y/_NativeStraX.x;
    float dy=_NativeStraY.x==0?0:cos(6.2831854820251465*(frac(nativeV*_NativeStraY.z)+frac(_NativeStraY.w)))*_NativeStraY.y/_NativeStraY.x;
    return unityUv+float2(dx,-dy);
}
