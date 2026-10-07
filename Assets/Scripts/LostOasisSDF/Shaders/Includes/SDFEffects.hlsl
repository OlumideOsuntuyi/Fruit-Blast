#ifndef LOSTOASIS_SDF_EFFECTS_INCLUDED
#define LOSTOASIS_SDF_EFFECTS_INCLUDED

#include "SDFCommon.hlsl"

// ===========================================================================
// GRADATION
// ===========================================================================
// Modes: 0 none | 1 linear | 2 radial | 3 along-SDF | 4 angular | 5 diamond
// The along-SDF mode is the interesting one: it follows the contour of the
// shape, which is what gives ribbons and buttons that "moulded" look for free.
// ---------------------------------------------------------------------------
struct LOGradientParams
{
    float4 colorA;
    float4 colorB;
    float4 colorMid;
    float  useMid;
    float  mode;
    float  angle;      // radians
    float  offset;
    float  scale;
    float  midPoint;
    float  dither;
    float  power;
};

float lo_gradient_t(float2 uvN, float d, float2 halfSize, LOGradientParams G)
{
    float t;

    UNITY_BRANCH
    if (G.mode < 1.5)                                   // linear
    {
        float2 dir = float2(cos(G.angle), sin(G.angle));
        t = dot(uvN, dir) * 0.5 + 0.5;
    }
    else if (G.mode < 2.5)                              // radial
    {
        t = length(uvN);
    }
    else if (G.mode < 3.5)                              // along the field
    {
        float ref = max(min(halfSize.x, halfSize.y), LO_EPS);
        t = saturate(-d / ref);
        t = 1.0 - t;
    }
    else if (G.mode < 4.5)                              // angular / conic
    {
        t = frac((atan2(uvN.y, uvN.x) - G.angle) / LO_TAU + 1.0);
    }
    else                                                // diamond
    {
        t = abs(uvN.x) + abs(uvN.y);
    }

    t = saturate((t - G.offset) * G.scale);
    return pow(t, max(G.power, LO_EPS));
}

float4 lo_gradient_eval(float t, LOGradientParams G)
{
    #if defined(_GRADIENT_TRICOLOR)
        float m = saturate(G.midPoint);
        float4 lo = lerp(G.colorA,   G.colorMid, saturate(t / max(m, LO_EPS)));
        float4 hi = lerp(G.colorMid, G.colorB,   saturate((t - m) / max(1.0 - m, LO_EPS)));
        return lerp(lo, hi, step(m, t));
    #else
        return lerp(G.colorA, G.colorB, t);
    #endif
}

// ===========================================================================
// OUTLINE
// ===========================================================================
// align: 0 inner | 1 centre | 2 outer
float lo_outline_mask(float d, float width, float align, float softness, float fw)
{
    float hw = max(width, 0.0) * 0.5;
    float c  = (align < 0.5) ? hw : ((align < 1.5) ? 0.0 : -hw);
    float db = abs(d + c) - hw;
    return lo_cov_soft(db, fw, softness);
}

// how far the silhouette grows because of the outline (used for the alpha)
float lo_outline_grow(float width, float align)
{
    return (align < 0.5) ? 0.0 : ((align < 1.5) ? width * 0.5 : width);
}

// ===========================================================================
// BEVEL
// ===========================================================================
// A fake normal is reconstructed from the field gradient. The height profile
// is authored with one exponent so the same slider goes from a soft pillow to
// a hard chisel.
// profile: 0 round | 1 linear | 2 chisel | 3 pillow
// ---------------------------------------------------------------------------
struct LOBevelParams
{
    float  width;
    float  strength;
    float  profile;
    float  invert;
    float  lightAngle;   // radians, screen/shape space
    float  lightElev;    // radians
    float4 highlightCol;
    float4 shadowCol;
    float  specPower;
    float  specIntensity;
};

// returns rgb light contribution, `mask` is the bevel band coverage
float3 lo_bevel_shade(float d, float2 gradLocal, LOBevelParams B, out float mask)
{
    float w = max(B.width, LO_EPS);
    float t = saturate(-d / w);           // 0 at the edge, 1 fully inside

    // slope of the height profile
    float s;
    UNITY_BRANCH
    if (B.profile < 0.5)        s = sqrt(saturate(1.0 - t * t));     // round
    else if (B.profile < 1.5)   s = 1.0 - t;                         // linear
    else if (B.profile < 2.5)   s = pow(saturate(1.0 - t), 3.0);     // chisel
    else                        s = (1.0 - t) * (1.0 - t) * (3.0 - 2.0 * t) * 0.5 + (1.0 - t) * 0.5; // pillow

    s *= lerp(1.0, -1.0, saturate(B.invert));

    float3 n = normalize(float3(-gradLocal * s * B.strength, 1.0));

    float ce = cos(B.lightElev);
    float3 L = float3(cos(B.lightAngle) * ce, sin(B.lightAngle) * ce, sin(B.lightElev));

    float ndl = dot(n, L) * 0.5 + 0.5;

    float3 col = lerp(B.shadowCol.rgb, B.highlightCol.rgb, saturate(ndl));

    // Blinn-Phong with a fixed view direction (0,0,1)
    float3 H  = normalize(L + float3(0, 0, 1));
    float  sp = pow(saturate(dot(n, H)), max(B.specPower, 1.0)) * B.specIntensity;
    col += sp;

    mask = saturate(1.0 - t) * step(d, 0.0);
    return col;
}

// ===========================================================================
// SHADOW  (drop + inner)
// ===========================================================================
struct LOShadowParams
{
    float4 color;
    float4 innerColor;
    float2 offset;
    float  blur;
    float  spread;
    float  innerBlur;
    float  innerSpread;
};

// Cheap drop shadow: first order Taylor expansion of the field.
//   d(p - o) ~= d(p) - dot(grad d, o)
// Exact for the flat parts of any shape, and within a pixel of exact for the
// offsets people actually use. Zero extra shape evaluations.
float lo_shadow_field_approx(float d, float2 gradLocal, float2 offset)
{
    return d - dot(gradLocal, offset);
}

// ===========================================================================
// SPECULAR HIGHLIGHTS
// ===========================================================================
// Fake "glass" highlights painted on top of the fill. Everything lives in
// normalised shape space (-1..1) so a highlight set survives a resize.
//
// mode: 0 ovals | 1 rectangle | 2 both
// ---------------------------------------------------------------------------
struct LOHighlightParams
{
    float  amount;      // oval count, 0..4 (fractional fades the last one in)
    float  size;
    float  spread;
    float  softness;
    float  intensity;
    float4 tint;
    float  seed;
    float  rotJitter;
    float  aspect;      // oval elongation
    float4 rectRect;    // cx, cy, halfW, halfH  in normalised space
    float  rectRot;
    float  rectRound;
    float  animSpeed;
    float  animAmp;
    float  time;
};

float lo_hl_oval(float2 uvN, float2 c, float2 rad, float rot, float soft)
{
    float2 q = lo_rot(uvN - c, -rot) / max(rad, LO_EPS);
    float dd = length(q) - 1.0;
    // convert back to something roughly metric, then soften
    float sc = min(rad.x, rad.y);
    return saturate(-dd * sc / max(soft, LO_EPS));
}

float lo_hl_rect(float2 uvN, float4 r, float rot, float round, float soft)
{
    float2 q = lo_rot(uvN - r.xy, -rot);
    float2 h = max(r.zw - round, LO_EPS);
    float2 a = abs(q) - h;
    float dd = min(max(a.x, a.y), 0.0) + length(max(a, 0.0)) - round;
    return saturate(-dd / max(soft, LO_EPS));
}

float lo_highlight_mask(float2 uvN, LOHighlightParams H)
{
    float m = 0.0;

    #if defined(_HL_RECT) || defined(_HL_BOTH)
    {
        float wob = sin(H.time * H.animSpeed) * H.animAmp;
        float4 rr = H.rectRect;
        rr.x += wob * 0.25;
        rr.z *= 1.0 + wob * 0.15;
        m = max(m, lo_hl_rect(uvN, rr, H.rectRot, H.rectRound, H.softness));
    }
    #endif

    #if defined(_HL_OVALS) || defined(_HL_BOTH)
    {
        [unroll]
        for (int i = 0; i < 4; i++)
        {
            float fi = (float)i;
            float w  = saturate(H.amount - fi);     // fractional count fades in
            if (w <= 0.0) continue;

            float2 rnd  = lo_hash22(float2(fi * 7.13 + H.seed, H.seed * 3.77));
            float2 rnd2 = lo_hash22(float2(H.seed * 1.91, fi * 4.41 + H.seed));

            float2 c  = (rnd * 2.0 - 1.0) * H.spread;
            float  rt = (rnd2.x * 2.0 - 1.0) * LO_PI * H.rotJitter;
            float  sz = H.size * lerp(0.55, 1.0, rnd2.y);

            // drift + breathe
            float ph = H.time * H.animSpeed + fi * 1.7;
            c  += float2(sin(ph), cos(ph * 0.83)) * H.animAmp * 0.15;
            sz *= 1.0 + sin(ph * 1.31) * H.animAmp * 0.25;

            float2 rad = float2(sz * H.aspect, sz);
            m = max(m, lo_hl_oval(uvN, c, rad, rt, H.softness) * w);
        }
    }
    #endif

    return m * H.intensity;
}

#endif // LOSTOASIS_SDF_EFFECTS_INCLUDED
