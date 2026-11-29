sampler2D _TopRule,_NoiseTex;
float _TopMaskEnabled,_TopMaskMode,_TopMaskAlpha,_NoiseEnabled;
float4 _NoiseParameters;
float NativeTopMaskWeight(float2 uv)
{
 if(_TopMaskMode==1||_TopMaskMode==3)uv.x=1-uv.x;
 if(_TopMaskMode==2||_TopMaskMode==3)uv.y=1-uv.y;
 float value=tex2D(_TopRule,uv).r;
 float t=saturate((value*255-(511*_TopMaskAlpha-128)+64)/128);
 return 1-t*t*(3-2*t);
}
float3 NativeNoiseRgb(float2 pixel)
{
 // Original b1c00's actual CPU quad and embedded vertex program place
 // UV0 at (2*offsetX,1080-2*offsetY) in top-origin raster coordinates.
 // Convert screen top-origin to the texture's bottom-origin before scaling.
 float2 uv=(float2(pixel.x,1080-pixel.y)*.5-_NoiseParameters.xy)/float2(1152,648);
 if(_NoiseParameters.z==2||_NoiseParameters.z==3)uv.x=1-uv.x;
 if(_NoiseParameters.z==1||_NoiseParameters.z==3)uv.y=1-uv.y;
 return tex2D(_NoiseTex,uv).rgb;
}
