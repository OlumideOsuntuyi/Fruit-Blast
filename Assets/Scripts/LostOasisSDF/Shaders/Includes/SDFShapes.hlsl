#ifndef LOSTOASIS_SDF_SHAPES_INCLUDED
#define LOSTOASIS_SDF_SHAPES_INCLUDED

#include "SDFCommon.hlsl"

// ---------------------------------------------------------------------------
// Field normalisation.
//
// Several of the shapes below (arched ribbons, tapered rects, twisted stars)
// are *implicit functions*, not true distance fields: |grad| drifts away from
// 1 where the boundary is steep. Dividing by the local gradient length turns
// any smooth implicit function into a first-order-correct distance field, so
// outline width, bevel width, shadow spread and corner rounding stay metrically
// correct everywhere.
//
// ~10 ALU. Compiled in only when the shape needs it (_FIELD_NORMALIZE).
// ---------------------------------------------------------------------------
float lo_normalize_field(float2 p, float d)
{
    float2 dpdx = ddx(p), dpdy = ddy(p);
    float2 gs   = float2(ddx(d), ddy(d));

    float a = dpdx.x, b = dpdx.y, c = dpdy.x, e = dpdy.y;
    float det = a * e - b * c;
    float inv = 1.0 / (abs(det) < LO_EPS ? (det >= 0.0 ? LO_EPS : -LO_EPS) : det);

    float2 gl = float2(( e * gs.x - c * gs.y) * inv,
                       (-b * gs.x + a * gs.y) * inv);

    return d / max(length(gl), LO_EPS);
}

// ===========================================================================
// RECTANGLE
// ===========================================================================
// Per-corner treatment. Order for every float4 below is:
//   x = TopRight, y = TopLeft, z = BottomLeft, w = BottomRight
//
// All four treatments are written so that an amount of 0 is an exact no-op,
// which means they can be combined freely (a rounded chamfer, a scooped step,
// ...) and the ones you do not use can be stripped with a keyword.
// ---------------------------------------------------------------------------
struct LORectParams
{
    float2 halfSize;
    float4 round;     // convex circular radius
    float4 chamfer;   // straight 45 degree cut, measured along the edge
    float4 stepCut;   // concave square bite (L-shaped step)
    float4 scoop;     // concave circular bite
    float2 skew;      // x: horizontal shear (parallelogram), y: vertical shear
    float2 taper;     // x: width change top vs bottom, y: height change L vs R
};

float lo_sd_rect(float2 p, LORectParams P)
{
    float2 h = max(P.halfSize, LO_EPS);

    // --- shear / taper -----------------------------------------------------
    #if defined(_RECT_SKEW_ON)
        p.x -= P.skew.x * (p.y / h.y);
        p.y -= P.skew.y * (p.x / h.x);
        float tx = 1.0 + P.taper.x * (p.y / h.y);
        float ty = 1.0 + P.taper.y * (p.x / h.x);
        p.x /= max(tx, 0.05);
        p.y /= max(ty, 0.05);
    #endif

    float r = 0.0;
    #if defined(_CORNER_ROUND_ON)
        r = min(lo_pick_corner(p, P.round), min(h.x, h.y));
    #endif

    float2 q = abs(p) - h + r;
    float d = min(max(q.x, q.y), 0.0) + length(max(q, 0.0)) - r;

    // q relative to the sharp corner, for the concave/straight treatments
    float2 qs = abs(p) - h;

    #if defined(_CORNER_CHAMFER_ON)
    {
        float c = lo_pick_corner(p, P.chamfer);
        d = max(d, (qs.x + qs.y + c) * 0.70710678);
    }
    #endif

    #if defined(_CORNER_STEP_ON)
    {
        float s = lo_pick_corner(p, P.stepCut);
        d = max(d, s - max(abs(qs.x), abs(qs.y)));
    }
    #endif

    #if defined(_CORNER_SCOOP_ON)
    {
        float s = lo_pick_corner(p, P.scoop);
        d = max(d, s - length(qs));
    }
    #endif

    return d;
}

// ===========================================================================
// STAR  (Inigo Quilez' generalised star, extended)
// ===========================================================================
// n = point count, m in [2,n] controls how deep the notches cut.
// The C# side solves m from an authored inner-radius ratio in closed form:
//   innerRatio(m) = cos(pi/n) - sin(pi/n) * cot(pi/m)
//   m = pi / atan2( sin(pi/n), cos(pi/n) - ratio )
// ---------------------------------------------------------------------------
struct LOStarParams
{
    float2 halfSize;
    float  points;      // n
    float  m;           // notch depth parameter, [2, n]
    float  rotation;    // radians
    float  tipRound;    // rounding applied at the tips
    float  innerRound;  // rounding applied at the inner corners
    float  twist;       // swirl, radians per unit radius
    float  jitter;      // per-point radius randomisation 0..1
    float  seed;
};

float lo_sd_star(float2 p, LOStarParams P)
{
    float R = min(P.halfSize.x, P.halfSize.y);
    float lipschitz = 1.0;

    #if defined(_STAR_TWIST_ON)
        float rl = length(p) / max(R, LO_EPS);
        p = lo_rot(p, P.twist * rl);
        lipschitz = 1.0 + abs(P.twist);
    #endif

    p = lo_rot(p, -P.rotation);

    float n  = max(P.points, 3.0);
    float mm = clamp(P.m, 2.0, n);

    float an = LO_PI / n;
    float en = LO_PI / mm;
    float2 acs = float2(cos(an), sin(an));
    float2 ecs = float2(cos(en), sin(en));

    float ang = atan2(p.x, p.y);
    float sector = floor(ang / (2.0 * an));
    float bn = ang - (2.0 * an) * sector - an;

    float len = length(p);

    #if defined(_STAR_JITTER_ON)
        // per-point radius variation; sectors are mirrored internally so this
        // stays continuous inside a sector and only steps at sector borders,
        // which is exactly the "hand-drawn / irregular sparkle" look.
        R *= 1.0 + P.jitter * (lo_hash11(sector * 13.37 + P.seed) - 0.5);
    #endif

    float2 q = len * float2(cos(bn), abs(sin(bn)));
    q -= R * acs;
    q += ecs * clamp(-dot(q, ecs), 0.0, R * acs.y / max(ecs.y, LO_EPS));

    float d = length(q) * sign(q.x);
    d /= lipschitz;

    // Separate tip / inner-corner rounding: tips live far from the centre,
    // inner corners live near it, so blend the two radii by normalised radius.
    float innerRatio = acs.x - acs.y * (ecs.x / max(ecs.y, LO_EPS));
    float w = smoothstep(innerRatio * R, R, len);
    d -= lerp(P.innerRound, P.tipRound, w);

    return d;
}

// ===========================================================================
// TITLE BAR / RIBBON
// ===========================================================================
// The bar is built from an arched body plus an optional pair of end pieces.
// Every curve in it is a superellipse profile so a single "sharpness" slider
// slides continuously from a straight chamfer, through a circular arc, to a
// square shoulder.
// ---------------------------------------------------------------------------
struct LORibbonParams
{
    float2 halfSize;

    // main body arc
    float  arcTop;        // signed: + bulges out, - dishes in
    float  arcBottom;
    float  arcSharpTop;   // 0..1 -> chamfer .. circle .. square
    float  arcSharpBottom;
    float  arcBias;       // shifts the apex of the arc left/right, -1..1

    float  bodyRound;     // corner rounding of the body

    // end pieces
    float  edgeWidth;     // how far the tails stick out past the body
    float  edgeHeight;    // tail half-height as a fraction of body half-height
    float  edgeOffset;    // vertical offset of the tails
    float  edgeArc;       // notch depth (+) or bulge (-) on the outer edge
    float  edgeArcSharp;  // 0..1
    float  edgeRound;     // corner rounding of the tails
    float  edgeSlant;     // shear of the tail, gives the "hanging" ribbon look

    float  foldSize;      // folded-banner: size of the shaded fold
};

// half-height of the body at horizontal position t (t in -1..1)
float lo_ribbon_topline(float t, LORibbonParams P)
{
    float tb = clamp((t - P.arcBias) / max(1.0 - abs(P.arcBias), 0.15), -1.0, 1.0);
    return P.halfSize.y + P.arcTop * lo_arc_profile(tb, lo_arc_k(P.arcSharpTop));
}

float lo_ribbon_botline(float t, LORibbonParams P)
{
    float tb = clamp((t + P.arcBias) / max(1.0 - abs(P.arcBias), 0.15), -1.0, 1.0);
    return P.halfSize.y + P.arcBottom * lo_arc_profile(tb, lo_arc_k(P.arcSharpBottom));
}

// The body: an axis aligned bar whose top and bottom edges are independent
// superellipse arcs.
float lo_ribbon_body(float2 p, LORibbonParams P, float inset)
{
    float bw = max(P.halfSize.x - inset, LO_EPS);
    float t  = clamp(p.x / bw, -1.0, 1.0);

    float hTop = lo_ribbon_topline(t, P) - inset;
    float hBot = lo_ribbon_botline(t, P) - inset;

    float dTop = p.y - hTop;
    float dBot = -p.y - hBot;
    float dX   = abs(p.x) - bw;

    return max(max(dTop, dBot), dX);
}

// One tail, evaluated in mirrored space (px = abs(p.x)) so both ends cost a
// single evaluation. `outMask` is 1 inside the tail region so the shading
// stage can darken or tint it.
float lo_ribbon_tail(float2 p, LORibbonParams P, float inset, out float outMask)
{
    float bw = P.halfSize.x;
    float th = max(P.halfSize.y * P.edgeHeight - inset, LO_EPS);
    float tw = max(P.edgeWidth, LO_EPS);

    float2 q = float2(abs(p.x) - bw, p.y - P.edgeOffset);
    q.x -= P.edgeSlant * (q.y / th);

    float dY = abs(q.y) - th;

    // outer edge: notched (edgeArc > 0) or bulged (edgeArc < 0)
    float tv   = clamp(q.y / th, -1.0, 1.0);
    float prof = lo_arc_profile(tv, lo_arc_k(P.edgeArcSharp));
    float xMax = tw - P.edgeArc * prof - inset;

    float dOut = q.x - xMax;
    float dIn  = -(q.x + bw * 2.0);          // left open, unioned with the body

    outMask = step(0.0, q.x);
    return max(max(dOut, dY), dIn);
}

float lo_sd_titlebar(float2 p, LORibbonParams P, out float partMask)
{
    partMask = 0.0;

    #if defined(_RIB_CLASSIC)
        float dBody = lo_ribbon_body(p, P, P.bodyRound) - P.bodyRound;
        float tm;
        float dTail = lo_ribbon_tail(p, P, P.edgeRound, tm) - P.edgeRound;
        partMask = tm * step(dTail, 0.0);
        return min(dBody, dTail);

    #elif defined(_RIB_FOLDED)
        // Body, plus tails that read as hanging behind it, plus a shaded fold
        // wedge tucked under each end.
        float dBody = lo_ribbon_body(p, P, P.bodyRound) - P.bodyRound;
        float tm;
        float dTail = lo_ribbon_tail(p, P, P.edgeRound, tm) - P.edgeRound;

        float2 fq = float2(abs(p.x) - (P.halfSize.x - P.foldSize), p.y);
        float dFold = max(max(fq.x, -fq.x - P.foldSize),
                          abs(fq.y) - P.halfSize.y * P.edgeHeight);

        partMask = saturate(step(dFold, 0.0) + tm * step(dTail, 0.0) * 0.65);
        return min(dBody, dTail);

    #elif defined(_RIB_PENNANT)
        // Body that tapers to a point over the last `edgeWidth` units.
        float bw = max(P.halfSize.x, LO_EPS);
        float t  = clamp(p.x / bw, -1.0, 1.0);
        float hT = lo_ribbon_topline(t, P) - P.bodyRound;
        float hB = lo_ribbon_botline(t, P) - P.bodyRound;

        float s = saturate((p.x - (bw - P.edgeWidth)) / max(P.edgeWidth, LO_EPS));
        float k = lo_arc_profile(s, lo_arc_k(P.edgeArcSharp));

        float d = max(max(p.y - hT * k, -p.y - hB * k), abs(p.x) - bw);
        partMask = 1.0 - k;
        return d - P.bodyRound;

    #elif defined(_RIB_CHEVRON)
        // Arrow bar: the right end points out, the left end is notched by the
        // same profile so chevrons tile seamlessly.
        float bw = max(P.halfSize.x, LO_EPS);
        float t  = clamp(p.x / bw, -1.0, 1.0);
        float hT = lo_ribbon_topline(t, P) - P.bodyRound;
        float hB = lo_ribbon_botline(t, P) - P.bodyRound;

        float tv   = clamp(p.y / max(P.halfSize.y, LO_EPS), -1.0, 1.0);
        float prof = lo_arc_profile(tv, lo_arc_k(P.edgeArcSharp));

        float dRight = p.x - (bw - P.bodyRound + P.edgeWidth * prof);
        float dLeft  = -p.x - (bw - P.bodyRound - P.edgeWidth * prof);
        float dY     = max(p.y - hT, -p.y - hB);

        partMask = prof;
        return max(max(dRight, dLeft), dY) - P.bodyRound;

    #elif defined(_RIB_SCROLL)
        // Body with rolled circular ends and a punched hole in each roll.
        float dBody = lo_ribbon_body(p, P, P.bodyRound) - P.bodyRound;
        float rr = max(P.edgeWidth, LO_EPS);
        float2 c = float2(P.halfSize.x, P.edgeOffset);
        float dc = length(float2(abs(p.x), p.y) - c);
        float dRoll = dc - rr;
        float dHole = dc - rr * max(P.edgeArc, 0.0);
        partMask = step(dRoll, 0.0);
        return max(min(dBody, dRoll), -dHole);

    #else   // Plaque (no ribbon keyword)
        return lo_ribbon_body(p, P, P.bodyRound) - P.bodyRound;
    #endif
}

#endif // LOSTOASIS_SDF_SHAPES_INCLUDED
