#ifndef FANCY_NOISE_LIB_INCLUDED
#define FANCY_NOISE_LIB_INCLUDED

// =============================================================
//  FancyEffects_NoiseLib.hlsl
//  Procedural noise & color utilities for URP fancy shaders
//  Compatible: Unity URP 12+, Android GLES 3.1+
// =============================================================

// ─────────────────────────────────────────────────────────────
// HASH FUNCTIONS
// ─────────────────────────────────────────────────────────────

float hash11(float n)
{
    return frac(sin(n) * 43758.5453123);
}

float hash12(float2 p)
{
    return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453123);
}

float2 hash22(float2 p)
{
    p = float2(dot(p, float2(127.1, 311.7)),
               dot(p, float2(269.5, 183.3)));
    return frac(sin(p) * 43758.5453123);
}

float3 hash33(float3 p)
{
    p = float3(dot(p, float3(127.1, 311.7, 74.7)),
               dot(p, float3(269.5, 183.3, 246.1)),
               dot(p, float3(113.5, 271.9, 124.6)));
    return frac(sin(p) * 43758.5453123);
}

float2 hash2Time(float2 p, float t)
{
    // Animated hash — cell position changes over time for sparks
    p = float2(dot(p, float2(127.1, 311.7)),
               dot(p, float2(269.5, 183.3)));
    return 0.5 + 0.5 * sin(t + 6.2831853 * frac(sin(p) * 43758.5453123));
}

// ─────────────────────────────────────────────────────────────
// VALUE NOISE
// ─────────────────────────────────────────────────────────────

float valueNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f); // Hermite smoothstep
    return lerp(lerp(hash12(i + float2(0,0)), hash12(i + float2(1,0)), u.x),
                lerp(hash12(i + float2(0,1)), hash12(i + float2(1,1)), u.x), u.y);
}

// ─────────────────────────────────────────────────────────────
// GRADIENT NOISE (Perlin-style, quintic smoothstep)
// ─────────────────────────────────────────────────────────────

float gradientNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0); // quintic

    float2 g00 = hash22(i + float2(0,0)) * 2.0 - 1.0;
    float2 g10 = hash22(i + float2(1,0)) * 2.0 - 1.0;
    float2 g01 = hash22(i + float2(0,1)) * 2.0 - 1.0;
    float2 g11 = hash22(i + float2(1,1)) * 2.0 - 1.0;

    float d00 = dot(g00, f - float2(0,0));
    float d10 = dot(g10, f - float2(1,0));
    float d01 = dot(g01, f - float2(0,1));
    float d11 = dot(g11, f - float2(1,1));

    return lerp(lerp(d00, d10, u.x), lerp(d01, d11, u.x), u.y);
}

// ─────────────────────────────────────────────────────────────
// SIMPLEX-STYLE 2D NOISE  (faster than Perlin)
// ─────────────────────────────────────────────────────────────

float simplexNoise(float2 v)
{
    const float4 C = float4(0.211324865405187,  // (3-sqrt(3))/6
                             0.366025403784439,  // (sqrt(3)-1)/2
                            -0.577350269189626,  // -1+2*C.x
                             0.024390243902439); // 1/41
    float2 i  = floor(v + dot(v, C.yy));
    float2 x0 = v - i + dot(i, C.xx);
    float2 i1 = (x0.x > x0.y) ? float2(1,0) : float2(0,1);
    float4 x12 = x0.xyxy + C.xxzz;
    x12.xy -= i1;
    i = frac(i);
    float3 p  = float3(hash12(i + float2(0,0)),
                       hash12(i + i1),
                       hash12(i + float2(1,1)));
    float3 m  = max(0.5 - float3(dot(x0,x0), dot(x12.xy,x12.xy), dot(x12.zw,x12.zw)), 0.0);
    m = m*m; m = m*m;
    float3 x  = 2.0 * p - 1.0;
    float3 h  = abs(x) - 0.5;
    float3 a0 = x - floor(x + 0.5);
    m *= 1.79284291400159 - 0.85373472095314 * (a0*a0 + h*h);
    float3 g = float3(a0.x * x0.x + h.x * x0.y,
                      a0.y * x12.x + h.y * x12.y,
                      a0.z * x12.z + h.z * x12.w);
    return 130.0 * dot(m, g);
}

// ─────────────────────────────────────────────────────────────
// FBM — Fractal Brownian Motion
// ─────────────────────────────────────────────────────────────

float fbm(float2 p, int octaves, float lacunarity, float persistence)
{
    float val = 0.0, amp = 0.5, freq = 1.0, maxVal = 0.0;
    [unroll(6)]
    for (int i = 0; i < 6; i++)
    {
        if (i >= octaves) break;
        val    += amp * gradientNoise(p * freq);
        maxVal += amp;
        freq   *= lacunarity;
        amp    *= persistence;
    }
    return val / (maxVal + 1e-5);
}

// Ridge noise variant — creates sharp ridges
float ridgedFBM(float2 p, int octaves, float lacunarity, float persistence)
{
    float val = 0.0, amp = 0.5, freq = 1.0, maxVal = 0.0;
    [unroll(6)]
    for (int i = 0; i < 6; i++)
    {
        if (i >= octaves) break;
        float n = abs(gradientNoise(p * freq));
        n = 1.0 - n;
        n *= n;
        val    += amp * n;
        maxVal += amp;
        freq   *= lacunarity;
        amp    *= persistence;
    }
    return val / (maxVal + 1e-5);
}

// ─────────────────────────────────────────────────────────────
// VORONOI NOISE
// ─────────────────────────────────────────────────────────────

// Returns (minDist, secondMinDist)
float2 voronoi(float2 p, float t)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float md = 8.0, md2 = 8.0;

    [unroll(9)]
    for (int y = -1; y <= 1; y++)
    {
        for (int x = -1; x <= 1; x++)
        {
            float2 nb  = float2(x, y);
            float2 rnd = hash2Time(i + nb, t);  // animated cell
            float2 d   = nb - f + rnd;
            float  dist = dot(d, d);
            if (dist < md)  { md2 = md; md = dist; }
            else if (dist < md2) { md2 = dist; }
        }
    }
    return float2(sqrt(md), sqrt(md2));
}

// Static voronoi (no animation), faster
float voronoiStatic(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float md = 8.0;

    [unroll(9)]
    for (int y = -1; y <= 1; y++)
    {
        for (int x = -1; x <= 1; x++)
        {
            float2 nb = float2(x, y);
            float2 h  = hash22(i + nb);
            float2 d  = nb - f + h;
            md = min(md, dot(d, d));
        }
    }
    return sqrt(md);
}

// ─────────────────────────────────────────────────────────────
// DOMAIN WARPING
// ─────────────────────────────────────────────────────────────

float2 domainWarp(float2 p, float scale, float speed, float intensity, int iters)
{
    float t = _Time.y * speed;
    [unroll(4)]
    for (int i = 0; i < 4; i++)
    {
        if (i >= iters) break;
        float fi = float(i);
        float wx = gradientNoise(p * scale + float2(t + fi * 1.7318, 0.0));
        float wy = gradientNoise(p * scale + float2(0.0, t + fi * 2.1735));
        p += float2(wx, wy) * intensity;
    }
    return p;
}

// Curl-based domain warp (rotational, more swirling)
float2 curlWarp(float2 p, float scale, float speed, float intensity)
{
    float t  = _Time.y * speed;
    float eps = 0.001;
    float n0 = gradientNoise(p * scale + float2(t, 0));
    float nx = gradientNoise(p * scale + float2(t, eps));
    float ny = gradientNoise(p * scale + float2(t + eps, 0));
    float2 curl = float2(nx - n0, -(ny - n0)) / eps;
    return p + curl * intensity * 0.1;
}

// ─────────────────────────────────────────────────────────────
// COLOR UTILITIES
// ─────────────────────────────────────────────────────────────

float3 rgb2hsv(float3 c)
{
    float4 K = float4(0.0, -1.0/3.0, 2.0/3.0, -1.0);
    float4 p = lerp(float4(c.bg, K.wz), float4(c.gb, K.xy), step(c.b, c.g));
    float4 q = lerp(float4(p.xyw, c.r), float4(c.r, p.yzx), step(p.x, c.r));
    float  d = q.x - min(q.w, q.y);
    return float3(abs(q.z + (q.w - q.y) / (6.0 * d + 1e-10)),
                  d / (q.x + 1e-10), q.x);
}

float3 hsv2rgb(float3 c)
{
    float4 K = float4(1.0, 2.0/3.0, 1.0/3.0, 3.0);
    float3 p = abs(frac(c.xxx + K.xyz) * 6.0 - K.www);
    return c.z * lerp(K.xxx, saturate(p - K.xxx), c.y);
}

float3 shiftHue(float3 col, float shift, float satMult, float valMult)
{
    float3 hsv = rgb2hsv(col);
    hsv.x = frac(hsv.x + shift);
    hsv.y = saturate(hsv.y * satMult);
    hsv.z = saturate(hsv.z * valMult);
    return hsv2rgb(hsv);
}

// Chromatic aberration split
float3 chromaticAberration(TEXTURE2D_PARAM(tex, smp), float2 uv, float amount)
{
    float2 dir = uv - 0.5;
    float  len = length(dir);
    float2 offs = normalize(dir + float2(0.001, 0.001)) * len * amount;
    float r = SAMPLE_TEXTURE2D(tex, smp, uv + offs).r;
    float g = SAMPLE_TEXTURE2D(tex, smp, uv).g;
    float b = SAMPLE_TEXTURE2D(tex, smp, uv - offs).b;
    return float3(r, g, b);
}

// Soft-light blend
float3 blendSoftLight(float3 base, float3 overlay)
{
    return base + overlay * (1.0 - base);
}

// ─────────────────────────────────────────────────────────────
// PULSE / WAVE HELPERS
// ─────────────────────────────────────────────────────────────

// Smooth pulse band traveling along U axis
float pulseBand(float u, float t, float speed, float width, float softness, float offset)
{
    float phase = frac(u - t * speed * 0.05 + offset);
    float dist  = abs(phase - 0.5) * 2.0;           // 0 at peak, 1 at edges
    return 1.0 - smoothstep(width - softness, width + softness, dist);
}

// Saw-wave pulse (sharper leading edge)
float sawPulse(float u, float t, float speed, float width, float offset)
{
    float phase = frac(u - t * speed * 0.05 + offset);
    return smoothstep(0.0, width, phase) * (1.0 - smoothstep(width, width * 1.3, phase));
}

// Breathing / radial pulse on normalized radius
float radialBreath(float radius, float t, float speed, float amount)
{
    float breath = 1.0 + sin(t * speed) * amount;
    return saturate(1.0 - radius * breath);
}

#endif // FANCY_NOISE_LIB_INCLUDED
