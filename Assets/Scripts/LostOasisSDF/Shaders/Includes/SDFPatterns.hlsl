#ifndef LOSTOASIS_SDF_PATTERNS_INCLUDED
#define LOSTOASIS_SDF_PATTERNS_INCLUDED

#include "SDFCommon.hlsl"

// ===========================================================================
// PROCEDURAL PATTERNS
// ===========================================================================
// One pattern is compiled in at a time via a local shader_feature, so a
// material that uses stripes never pays for the noise code and vice versa.
// Every pattern returns a 0..1 scalar; the colouring and blending happen once,
// afterwards, in lo_pattern_apply().
// ---------------------------------------------------------------------------
struct LOPatternParams
{
    float4 colorA;
    float4 colorB;
    float2 scale;
    float  angle;        // radians
    float  contrast;
    float  softness;
    float  strength;
    float  blendMode;    // 0 mix | 1 multiply | 2 add | 3 overlay | 4 screen
    float2 scroll;
    float  warp;
    float  octaves;
    float  thickness;    // stripe / grid line width, dot radius, ring width
    float  time;
    float  seed;
    float2 px;           // local pixel position (pixel-space patterns such as gingham)
};

float2 lo_pattern_uv(float2 uvN, LOPatternParams T)
{
#if defined(_PATTERN_GINGHAM)
    // pixel space: scale.x is the size of one check in pixels, so the weave never stretches
    float2 uv = lo_rot(T.px, -T.angle) / max(T.scale.x, 1.0) + T.scroll * T.time;
#else
    float2 uv = lo_rot(uvN, -T.angle) * T.scale + T.scroll * T.time;
#endif

    #if defined(_PATTERN_WARP_ON)
        if (T.warp > 0.0)
        {
            float2 w = float2(lo_vnoise(uv * 0.7 + T.seed),
                              lo_vnoise(uv * 0.7 + 19.3 + T.seed)) - 0.5;
            uv += w * T.warp;
        }
    #endif

    return uv;
}

// contrast + softness shaping, shared by every pattern
float lo_pattern_shape(float v, LOPatternParams T)
{
    float s = max(T.softness, 1e-3);
    v = (v - 0.5) * max(T.contrast, LO_EPS) + 0.5;
    return smoothstep(0.5 - s, 0.5 + s, v);
}

float lo_pattern_raw(float2 uv, float2 uvN, LOPatternParams T)
{
#if defined(_PATTERN_NOISE)
    return lo_fbm(uv, (int)max(T.octaves, 1.0));

#elif defined(_PATTERN_STRIPES)
    float f = abs(frac(uv.x) - 0.5) * 2.0;     // 0 at stripe centre, 1 at gap centre
    return 1.0 - saturate(f / max(T.thickness, LO_EPS));

#elif defined(_PATTERN_DOTS)
    float2 c = frac(uv) - 0.5;
    // offset every other row for a proper polka layout
    float row = floor(uv.y);
    c.x = frac(uv.x + fmod(abs(row), 2.0) * 0.5) - 0.5;
    return 1.0 - saturate(length(c) / max(T.thickness, LO_EPS));

#elif defined(_PATTERN_CHECKER)
    float2 g = floor(uv);
    return fmod(abs(g.x + g.y), 2.0);

#elif defined(_PATTERN_GRID)
    float2 g = abs(frac(uv) - 0.5);
    float  l = 1.0 - saturate(min(g.x, g.y) / max(T.thickness, LO_EPS));
    return l;

#elif defined(_PATTERN_RAYS)
    float a = atan2(uvN.y, uvN.x);
    return 0.5 + 0.5 * sin(a * max(T.scale.x, 1.0) + T.time * T.scroll.x * LO_TAU);

#elif defined(_PATTERN_RINGS)
    float r = length(uvN) * T.scale.x - T.time * T.scroll.x;
    float f = abs(frac(r) - 0.5) * 2.0;
    return 1.0 - saturate(f / max(T.thickness, LO_EPS));

#elif defined(_PATTERN_GINGHAM)
    // Yarn-dyed weave: coloured bands across and down. Where one band crosses white the
    // colour is at half strength, where two cross it is full: three tones, not a checker.
    float2 tri = abs(frac(uv + 0.25) - 0.5);          // 0..0.5, band where < 0.25
    float2 aa  = max(fwidth(uv), 1e-4);
    float2 band = saturate((0.25 - tri) / aa + 0.5);
    return (band.x + band.y) * 0.5;

#elif defined(_PATTERN_SPARKLE)
    // animated twinkling cells - cheap "glitter" over a fill
    float2 cell = floor(uv);
    float2 f    = frac(uv) - 0.5;
    float  h    = lo_hash21(cell + T.seed);
    float  tw   = 0.5 + 0.5 * sin(T.time * (1.0 + h * 3.0) + h * LO_TAU);
    float  star = 1.0 - saturate((abs(f.x) * abs(f.y) * 12.0) / max(T.thickness, LO_EPS));
    return saturate(star * tw * step(0.55, h) * 2.0);

#else
    return 0.0;
#endif
}

// Applies the pattern to a colour. Returns the modified colour.
float4 lo_pattern_apply(float4 base, float2 uvN, LOPatternParams T)
{
#if defined(_PATTERN_ANY)
    float2 uv = lo_pattern_uv(uvN, T);
    #if defined(_PATTERN_GINGHAM)
    float  v  = lo_pattern_raw(uv, uvN, T);           // keep the three tones
    #else
    float  v  = lo_pattern_shape(lo_pattern_raw(uv, uvN, T), T);
    #endif

    float4 pc = lerp(T.colorA, T.colorB, v);
    float  k  = T.strength * pc.a;

    float3 outRgb;
    UNITY_BRANCH
    if (T.blendMode < 0.5)       outRgb = lerp(base.rgb, pc.rgb, k);
    else if (T.blendMode < 1.5)  outRgb = lerp(base.rgb, base.rgb * pc.rgb, k);
    else if (T.blendMode < 2.5)  outRgb = base.rgb + pc.rgb * k;
    else if (T.blendMode < 3.5)  outRgb = lerp(base.rgb, lo_blend_overlay(base.rgb, pc.rgb), k);
    else                         outRgb = lerp(base.rgb, lo_blend_screen(base.rgb, pc.rgb), k);

    return float4(outRgb, base.a);
#else
    return base;
#endif
}

// Pattern used as a scalar modulation (for driving highlight intensity,
// bevel strength or alpha instead of colour).
float lo_pattern_scalar(float2 uvN, LOPatternParams T)
{
#if defined(_PATTERN_ANY)
    return lo_pattern_shape(lo_pattern_raw(lo_pattern_uv(uvN, T), uvN, T), T);
#else
    return 1.0;
#endif
}

#endif // LOSTOASIS_SDF_PATTERNS_INCLUDED
