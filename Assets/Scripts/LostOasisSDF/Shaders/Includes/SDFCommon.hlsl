#ifndef LOSTOASIS_SDF_COMMON_INCLUDED
#define LOSTOASIS_SDF_COMMON_INCLUDED

// ---------------------------------------------------------------------------
// Lost Oasis SDF - shared math
// Everything here is written for mobile: no loops with dynamic bounds, no
// texture fetches, no transcendentals in the common path unless a feature that
// needs them is compiled in.
// ---------------------------------------------------------------------------

#define LO_PI      3.14159265359
#define LO_TAU     6.28318530718
#define LO_EPS     1e-5

// --- tiny helpers ----------------------------------------------------------

float  lo_sat(float x)  { return saturate(x); }
float2 lo_sat2(float2 x){ return saturate(x); }

float2 lo_rot(float2 p, float a)
{
    float s, c;
    sincos(a, s, c);
    return float2(p.x * c - p.y * s, p.x * s + p.y * c);
}

// cheap rotation when you already have sin/cos
float2 lo_rot_sc(float2 p, float2 sc)
{
    return float2(p.x * sc.y - p.y * sc.x, p.x * sc.x + p.y * sc.y);
}

// Anti-aliased coverage from a signed distance (negative == inside).
// `fw` is the distance-field footprint of one pixel.
float lo_cov(float d, float fw)
{
    return saturate(0.5 - d / max(fw, LO_EPS));
}

// Soft coverage with an explicit softness (in field units) on top of the AA
// footprint. Used by outline / shadow / highlights.
float lo_cov_soft(float d, float fw, float softness)
{
    float w = max(fw + softness * 2.0, LO_EPS);
    return saturate(0.5 - d / w);
}

// Screen-space footprint of the field. |grad d| == 1 for a true SDF, so
// fwidth(d) is exactly "field units per pixel".
float lo_fwidth(float d)
{
    return max(fwidth(d), LO_EPS);
}

// ---------------------------------------------------------------------------
// Local-space gradient of the field.
//
// ddx/ddy give us the gradient in *screen* space. For bevel lighting and for
// the cheap shadow approximation we want it back in shape-local space, so the
// light angle and the shadow offset behave the way an artist expects when the
// element is rotated or non-uniformly scaled.
//
//   grad_screen(d) = J^T * grad_local(d)      with J = [dp/dx  dp/dy]
//   => grad_local  = (J^T)^-1 * grad_screen
//
// 2x2 inverse: ~8 ALU. Cheap enough, and only compiled in when bevel/shadow
// or highlight-shading is enabled.
// ---------------------------------------------------------------------------
float2 lo_local_gradient(float2 p, float d)
{
    float2 dpdx = ddx(p);
    float2 dpdy = ddy(p);
    float2 gs   = float2(ddx(d), ddy(d));

    // J^T = [[dpdx.x, dpdx.y],[dpdy.x, dpdy.y]]
    float a = dpdx.x, b = dpdx.y;
    float c = dpdy.x, e = dpdy.y;
    float det = a * e - b * c;
    float inv = 1.0 / (abs(det) < LO_EPS ? (det >= 0.0 ? LO_EPS : -LO_EPS) : det);

    float2 gl;
    gl.x = ( e * gs.x - c * gs.y) * inv;
    gl.y = (-b * gs.x + a * gs.y) * inv;

    return normalize(gl + float2(LO_EPS, LO_EPS));
}

// ---------------------------------------------------------------------------
// Superellipse profile. This is the single knob behind every "arc sharpness"
// slider in the package.
//
//   f(t) = (1 - |t|^k)^(1/k)      t in [-1,1]
//
//   k -> 1     : straight line     (chamfer / bevelled cut)
//   k == 2     : circular arc
//   k -> large : square shoulder   (nearly flat then a hard drop)
//
// `sharp` is the authored 0..1 slider, remapped to a usable k range.
// ---------------------------------------------------------------------------
float lo_arc_k(float sharp)
{
    // 0 -> 1.0 (chamfer), 0.5 -> 2.0 (circle), 1 -> 8.0 (square shoulder)
    return sharp < 0.5 ? lerp(1.0, 2.0, sharp * 2.0)
                       : lerp(2.0, 8.0, (sharp - 0.5) * 2.0);
}

float lo_arc_profile(float t, float k)
{
    float at = saturate(abs(t));
    // pow() is the expensive bit; specialise the two common cases.
    if (k <= 1.001) return 1.0 - at;                  // chamfer
    if (abs(k - 2.0) < 0.001) return sqrt(saturate(1.0 - at * at)); // circle
    return pow(saturate(1.0 - pow(at, k)), rcp(k));
}

// ---------------------------------------------------------------------------
// Quadrant / edge selection.
// A point is in exactly one quadrant, so picking a per-corner value with two
// lerps is branch-free and exact.
// order: x = (+x,+y) TR, y = (-x,+y) TL, z = (-x,-y) BL, w = (+x,-y) BR
// ---------------------------------------------------------------------------
float lo_pick_corner(float2 p, float4 v)
{
    float2 t = step(0.0, p);              // (x>=0, y>=0)
    float top = lerp(v.y, v.x, t.x);      // +y row
    float bot = lerp(v.z, v.w, t.x);      // -y row
    return lerp(bot, top, t.y);
}

// ---------------------------------------------------------------------------
// Boolean ops (exact + smooth)
// ---------------------------------------------------------------------------
float lo_union(float a, float b)      { return min(a, b); }
float lo_intersect(float a, float b)  { return max(a, b); }
float lo_subtract(float a, float b)   { return max(a, -b); }

float lo_smin(float a, float b, float k)
{
    if (k <= LO_EPS) return min(a, b);
    float h = saturate(0.5 + 0.5 * (b - a) / k);
    return lerp(b, a, h) - k * h * (1.0 - h);
}

float lo_smax(float a, float b, float k)
{
    if (k <= LO_EPS) return max(a, b);
    float h = saturate(0.5 - 0.5 * (b - a) / k);
    return lerp(b, a, h) + k * h * (1.0 - h);
}

// ---------------------------------------------------------------------------
// Hashes / noise. Integer-free, ALU only, no LUT texture.
// ---------------------------------------------------------------------------
float lo_hash11(float p)
{
    p = frac(p * 0.1031);
    p *= p + 33.33;
    p *= p + p;
    return frac(p);
}

float2 lo_hash22(float2 p)
{
    float3 p3 = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.xx + p3.yz) * p3.zy);
}

float lo_hash21(float2 p)
{
    float3 p3 = frac(p.xyx * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

// value noise, quintic smoothstep, 1 octave
float lo_vnoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);

    float a = lo_hash21(i + float2(0, 0));
    float b = lo_hash21(i + float2(1, 0));
    float c = lo_hash21(i + float2(0, 1));
    float d = lo_hash21(i + float2(1, 1));

    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

// fbm with a compile-time octave count so the loop always unrolls
float lo_fbm(float2 p, int octaves)
{
    float v = 0.0, amp = 0.5, tot = 0.0;
    [unroll]
    for (int i = 0; i < 3; i++)
    {
        float w = (i < octaves) ? amp : 0.0;   // no dynamic break: keeps the unroll clean
        v   += w * lo_vnoise(p);
        tot += w;
        p   *= 2.03;
        amp *= 0.5;
    }
    return v / max(tot, LO_EPS);
}

// ---------------------------------------------------------------------------
// Colour utilities
// ---------------------------------------------------------------------------
float lo_luma(float3 c) { return dot(c, float3(0.2126, 0.7152, 0.0722)); }

// cheap hue rotation in YIQ space - 2 sincos, no RGB<->HSV round trip
float3 lo_hue_shift(float3 c, float h)
{
    float s, co;
    sincos(h * LO_TAU, s, co);
    float3 k = float3(0.57735, 0.57735, 0.57735);
    return c * co + cross(k, c) * s + k * dot(k, c) * (1.0 - co);
}

// Ordered dither. Kills banding on wide gradients on 16-bit/low-precision
// mobile backbuffers for ~4 ALU. Applied only when _GradientDither is on.
float lo_dither(float2 sp)
{
    return frac(dot(sp, float2(0.0625, 0.125)) + lo_hash21(floor(sp)) * 0.25) - 0.5;
}

// premultiply-safe blend helpers used by the pattern stage
float3 lo_blend_overlay(float3 b, float3 s)
{
    return lerp(2.0 * b * s, 1.0 - 2.0 * (1.0 - b) * (1.0 - s), step(0.5, b));
}
float3 lo_blend_screen(float3 b, float3 s) { return 1.0 - (1.0 - b) * (1.0 - s); }

// ---------------------------------------------------------------------------
// uGUI rect clipping (URP-native re-implementation of UnityGet2DClipping so we
// don't have to pull in the CG-only UnityUI.cginc).
// ---------------------------------------------------------------------------
float lo_clip_rect(float2 position, float4 clipRect)
{
    float2 inside = step(clipRect.xy, position) * step(position, clipRect.zw);
    return inside.x * inside.y;
}

// Soft-edged variant. `soft` is in the same units as position (canvas units).
float lo_clip_rect_soft(float2 position, float4 clipRect, float2 soft)
{
    float2 s = max(soft, LO_EPS);
    float2 lo = saturate((position - clipRect.xy) / s);
    float2 hi = saturate((clipRect.zw - position) / s);
    return lo.x * lo.y * hi.x * hi.y;
}

#endif // LOSTOASIS_SDF_COMMON_INCLUDED
