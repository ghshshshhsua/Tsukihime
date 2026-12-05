#ifndef MOONLIT_NATIVE_ARTWORK_SAMPLING
#define MOONLIT_NATIVE_ARTWORK_SAMPLING

// Adapted from AMD FidelityFX FSR 1 EASU (MIT).
// Copyright (c) 2021 Advanced Micro Devices, Inc. All rights reserved.
// See LICENSE-FidelityFX-FSR.txt for the license.

float4 _MainTex_TexelSize;
float _ArtworkMagnification;
float _ArtworkUseCoverage;
sampler2D _ArtworkSource;

float3 ReadArtworkTexel(sampler2D artwork, float2 center, float2 offset)
{
    return tex2Dlod(artwork, float4((center + offset) / _MainTex_TexelSize.zw, 0, 0)).rgb;
}

float ArtworkLuma(float3 rgb)
{
    return dot(rgb, float3(.25, .5, .25));
}

float3 EdgeGradient(float middle, float left, float right, float top, float bottom)
{
    float2 before = middle - float2(left, top);
    float2 after = float2(right, bottom) - middle;
    float2 delta = before + after;
    float2 contrast = saturate(abs(delta) / max(max(abs(before), abs(after)), 1e-5));
    return float3(delta, dot(contrast, contrast));
}

void AddArtworkTap(float3 color, float2 delta, float2 normal, float2 axes, float window,
                   inout float3 totalColor, inout float totalWeight)
{
    float2 tangent = float2(-normal.y, normal.x);
    float2 projected = float2(dot(delta, normal), dot(delta, tangent)) * axes;
    float distanceSquared = min(dot(projected, projected), 1 / window);
    float baseWeight = 1 - .4 * distanceSquared;
    float windowWeight = 1 - window * distanceSquared;
    float weight = (1.5625 * baseWeight * baseWeight - .5625) * windowWeight * windowWeight;
    totalColor += color * weight;
    totalWeight += weight;
}

float4 SampleNativeArtwork(sampler2D artwork, float2 uv)
{
    float4 baseSample = tex2D(artwork, uv);
    if (_ArtworkUseCoverage != 0)
    {
        // Keep the original silhouette when a high-resolution color texture
        // becomes available, including when a new facial expression is drawn.
        float4 original = tex2D(_ArtworkSource, uv);
        return float4(lerp(original.rgb, baseSample.rgb, smoothstep(.85, 1, original.a)), original.a);
    }
    if (_ArtworkMagnification == 0 || _NativeStraEnabled != 0) return baseSample;

    float2 texel = uv * _MainTex_TexelSize.zw;
    float density = max(length(ddx(texel)), length(ddy(texel)));
    float blendAmount = 1 - smoothstep(.28, .46, density);
    if (blendAmount == 0 || baseSample.a < .95) return baseSample;

    float2 grid = floor(texel - .5) + .5;
    float2 fraction = texel - grid;
    //     b c
    //   e f g h
    //   i j k l
    //     n o
    float3 b = ReadArtworkTexel(artwork, grid, float2(0,-1));
    float3 c = ReadArtworkTexel(artwork, grid, float2(1,-1));
    float3 e = ReadArtworkTexel(artwork, grid, float2(-1,0));
    float3 f = ReadArtworkTexel(artwork, grid, float2(0,0));
    float3 g = ReadArtworkTexel(artwork, grid, float2(1,0));
    float3 h = ReadArtworkTexel(artwork, grid, float2(2,0));
    float3 i = ReadArtworkTexel(artwork, grid, float2(-1,1));
    float3 j = ReadArtworkTexel(artwork, grid, float2(0,1));
    float3 k = ReadArtworkTexel(artwork, grid, float2(1,1));
    float3 l = ReadArtworkTexel(artwork, grid, float2(2,1));
    float3 n = ReadArtworkTexel(artwork, grid, float2(0,2));
    float3 o = ReadArtworkTexel(artwork, grid, float2(1,2));

    float3 topLeft = EdgeGradient(ArtworkLuma(f), ArtworkLuma(e), ArtworkLuma(g), ArtworkLuma(b), ArtworkLuma(j));
    float3 topRight = EdgeGradient(ArtworkLuma(g), ArtworkLuma(f), ArtworkLuma(h), ArtworkLuma(c), ArtworkLuma(k));
    float3 bottomLeft = EdgeGradient(ArtworkLuma(j), ArtworkLuma(i), ArtworkLuma(k), ArtworkLuma(f), ArtworkLuma(n));
    float3 bottomRight = EdgeGradient(ArtworkLuma(k), ArtworkLuma(j), ArtworkLuma(l), ArtworkLuma(g), ArtworkLuma(o));
    float3 direction = lerp(lerp(topLeft,topRight,fraction.x), lerp(bottomLeft,bottomRight,fraction.x), fraction.y);
    float magnitude = length(direction.xy);
    float2 normal = magnitude < .005 ? float2(1,0) : direction.xy / magnitude;
    float confidence = .5 * direction.z;
    confidence *= confidence;
    float diagonalStretch = 1 / max(abs(normal.x),abs(normal.y));
    float2 axes = lerp(float2(1,1), float2(diagonalStretch,.5), confidence);
    float window = lerp(.5, .21, confidence);

    float3 totalColor = 0;
    float totalWeight = 0;
    AddArtworkTap(b,float2(0,-1)-fraction,normal,axes,window,totalColor,totalWeight);
    AddArtworkTap(c,float2(1,-1)-fraction,normal,axes,window,totalColor,totalWeight);
    AddArtworkTap(e,float2(-1,0)-fraction,normal,axes,window,totalColor,totalWeight);
    AddArtworkTap(f,-fraction,normal,axes,window,totalColor,totalWeight);
    AddArtworkTap(g,float2(1,0)-fraction,normal,axes,window,totalColor,totalWeight);
    AddArtworkTap(h,float2(2,0)-fraction,normal,axes,window,totalColor,totalWeight);
    AddArtworkTap(i,float2(-1,1)-fraction,normal,axes,window,totalColor,totalWeight);
    AddArtworkTap(j,float2(0,1)-fraction,normal,axes,window,totalColor,totalWeight);
    AddArtworkTap(k,float2(1,1)-fraction,normal,axes,window,totalColor,totalWeight);
    AddArtworkTap(l,float2(2,1)-fraction,normal,axes,window,totalColor,totalWeight);
    AddArtworkTap(n,float2(0,2)-fraction,normal,axes,window,totalColor,totalWeight);
    AddArtworkTap(o,float2(1,2)-fraction,normal,axes,window,totalColor,totalWeight);

    // A directional window can overshoot steep edges. Bound its RGB and
    // retain bilinear alpha so transparent silhouettes keep their coverage.
    float3 localMin = min(min(f,g), min(j,k));
    float3 localMax = max(max(f,g), max(j,k));
    float3 resolved = clamp(totalColor / max(totalWeight,.001), localMin, localMax);
    baseSample.rgb = lerp(baseSample.rgb, resolved, blendAmount * smoothstep(.95, 1, baseSample.a));
    return baseSample;
}

#endif
