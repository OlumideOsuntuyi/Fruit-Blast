// LostOasis.TextEffector — LOMath.cs
// Allocation-free math helpers: easing, remap, homography, matrix helpers.
using System.Runtime.CompilerServices;
using UnityEngine;

namespace LostOasis.TextEffector
{
    /// <summary>Easing curves used by animated modules. Kept as an enum so it is inspector friendly.</summary>
    public enum LOEase
    {
        Linear, SineIn, SineOut, SineInOut,
        QuadIn, QuadOut, QuadInOut,
        CubicIn, CubicOut, CubicInOut,
        QuartIn, QuartOut, QuartInOut,
        ExpoIn, ExpoOut, ExpoInOut,
        BackIn, BackOut, BackInOut,
        ElasticOut, BounceOut, Smoothstep
    }

    /// <summary>How a value is spread across the characters of a string.</summary>
    public enum LOSpread
    {
        /// <summary>Left to right by visible character index.</summary>
        CharacterIndex,
        /// <summary>Right to left.</summary>
        ReverseIndex,
        /// <summary>Outward from the middle character.</summary>
        FromCenter,
        /// <summary>Inward towards the middle character.</summary>
        ToCenter,
        /// <summary>Horizontal position of the character in the text bounds.</summary>
        PositionX,
        /// <summary>Vertical position of the character in the text bounds.</summary>
        PositionY,
        /// <summary>Distance from the centre of the text bounds.</summary>
        Radial,
        /// <summary>Per line.</summary>
        LineIndex,
        /// <summary>Per word.</summary>
        WordIndex,
        /// <summary>Deterministic pseudo random per character.</summary>
        Random
    }

    public static class LOMath
    {
        public const float Tau = 6.28318530718f;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Repeat01(float t) => t - Mathf.Floor(t);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Remap(float v, float a, float b, float c, float d)
        {
            if (Mathf.Approximately(b, a)) return c;
            return c + (d - c) * ((v - a) / (b - a));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Remap01(float v, float a, float b)
        {
            if (Mathf.Approximately(b, a)) return 0f;
            return Mathf.Clamp01((v - a) / (b - a));
        }

        /// <summary>Triangle wave in the 0..1 range.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Triangle01(float t)
        {
            t = Repeat01(t);
            return t < 0.5f ? t * 2f : 2f - t * 2f;
        }

        /// <summary>Symmetric pulse: 0 at the edges, 1 in the middle, eased.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Bell(float t)
        {
            t = Mathf.Clamp01(t);
            return Mathf.Sin(t * Mathf.PI);
        }

        public static float Ease(float t, LOEase e)
        {
            t = Mathf.Clamp01(t);
            switch (e)
            {
                case LOEase.Linear: return t;
                case LOEase.SineIn: return 1f - Mathf.Cos(t * Mathf.PI * 0.5f);
                case LOEase.SineOut: return Mathf.Sin(t * Mathf.PI * 0.5f);
                case LOEase.SineInOut: return -(Mathf.Cos(Mathf.PI * t) - 1f) * 0.5f;
                case LOEase.QuadIn: return t * t;
                case LOEase.QuadOut: return 1f - (1f - t) * (1f - t);
                case LOEase.QuadInOut: return t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) * 0.5f;
                case LOEase.CubicIn: return t * t * t;
                case LOEase.CubicOut: return 1f - Mathf.Pow(1f - t, 3f);
                case LOEase.CubicInOut: return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
                case LOEase.QuartIn: return t * t * t * t;
                case LOEase.QuartOut: return 1f - Mathf.Pow(1f - t, 4f);
                case LOEase.QuartInOut: return t < 0.5f ? 8f * t * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 4f) * 0.5f;
                case LOEase.ExpoIn: return t <= 0f ? 0f : Mathf.Pow(2f, 10f * t - 10f);
                case LOEase.ExpoOut: return t >= 1f ? 1f : 1f - Mathf.Pow(2f, -10f * t);
                case LOEase.ExpoInOut:
                    if (t <= 0f) return 0f;
                    if (t >= 1f) return 1f;
                    return t < 0.5f ? Mathf.Pow(2f, 20f * t - 10f) * 0.5f : (2f - Mathf.Pow(2f, -20f * t + 10f)) * 0.5f;
                case LOEase.BackIn: return 2.70158f * t * t * t - 1.70158f * t * t;
                case LOEase.BackOut:
                {
                    float f = t - 1f;
                    return 1f + 2.70158f * f * f * f + 1.70158f * f * f;
                }
                case LOEase.BackInOut:
                {
                    const float c2 = 1.70158f * 1.525f;
                    return t < 0.5f
                        ? (Mathf.Pow(2f * t, 2f) * ((c2 + 1f) * 2f * t - c2)) * 0.5f
                        : (Mathf.Pow(2f * t - 2f, 2f) * ((c2 + 1f) * (t * 2f - 2f) + c2) + 2f) * 0.5f;
                }
                case LOEase.ElasticOut:
                {
                    if (t <= 0f) return 0f;
                    if (t >= 1f) return 1f;
                    const float c4 = Tau / 3f;
                    return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * c4) + 1f;
                }
                case LOEase.BounceOut:
                {
                    const float n1 = 7.5625f, d1 = 2.75f;
                    if (t < 1f / d1) return n1 * t * t;
                    if (t < 2f / d1) { t -= 1.5f / d1; return n1 * t * t + 0.75f; }
                    if (t < 2.5f / d1) { t -= 2.25f / d1; return n1 * t * t + 0.9375f; }
                    t -= 2.625f / d1; return n1 * t * t + 0.984375f;
                }
                case LOEase.Smoothstep: return t * t * (3f - 2f * t);
                default: return t;
            }
        }

        /// <summary>Rotation + scale + skew around a pivot, in 2D, without building a full matrix.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 TransformAround(Vector3 p, Vector3 pivot, float degrees, Vector2 scale, Vector2 skew)
        {
            float x = p.x - pivot.x;
            float y = p.y - pivot.y;

            // skew first so rotation feels natural on top of it
            if (skew.x != 0f || skew.y != 0f)
            {
                float sx = x + y * skew.x;
                float sy = y + x * skew.y;
                x = sx; y = sy;
            }

            x *= scale.x; y *= scale.y;

            if (degrees != 0f)
            {
                float r = degrees * Mathf.Deg2Rad;
                float c = Mathf.Cos(r), s = Mathf.Sin(r);
                float rx = x * c - y * s;
                float ry = x * s + y * c;
                x = rx; y = ry;
            }

            p.x = x + pivot.x;
            p.y = y + pivot.y;
            return p;
        }

        /// <summary>
        /// Solves the 3x3 homography that maps the unit square (0,0)-(1,1) onto four destination corners.
        /// Order: bottom-left, bottom-right, top-right, top-left. Returns false for degenerate quads.
        /// </summary>
        public static bool UnitSquareHomography(Vector2 bl, Vector2 br, Vector2 tr, Vector2 tl, out Matrix4x4 h)
        {
            h = Matrix4x4.identity;

            // Classic projective mapping (Heckbert). Source corners are (0,0)(1,0)(1,1)(0,1).
            float dx1 = br.x - tr.x;
            float dx2 = tl.x - tr.x;
            float dx3 = bl.x - br.x + tr.x - tl.x;
            float dy1 = br.y - tr.y;
            float dy2 = tl.y - tr.y;
            float dy3 = bl.y - br.y + tr.y - tl.y;

            float a, b, c, d, e, f, g, i;

            if (Mathf.Abs(dx3) < 1e-7f && Mathf.Abs(dy3) < 1e-7f)
            {
                // affine
                a = br.x - bl.x;
                b = tr.x - br.x;
                c = bl.x;
                d = br.y - bl.y;
                e = tr.y - br.y;
                f = bl.y;
                g = 0f; i = 0f;
            }
            else
            {
                float den = dx1 * dy2 - dx2 * dy1;
                if (Mathf.Abs(den) < 1e-9f) return false;
                g = (dx3 * dy2 - dx2 * dy3) / den;
                i = (dx1 * dy3 - dx3 * dy1) / den;
                a = br.x - bl.x + g * br.x;
                b = tl.x - bl.x + i * tl.x;
                c = bl.x;
                d = br.y - bl.y + g * br.y;
                e = tl.y - bl.y + i * tl.y;
                f = bl.y;
            }

            h.m00 = a; h.m01 = b; h.m03 = c;
            h.m10 = d; h.m11 = e; h.m13 = f;
            h.m30 = g; h.m31 = i; h.m33 = 1f;
            h.m22 = 1f;
            return true;
        }

        /// <summary>Applies a homography stored in a Matrix4x4 to a normalised (u,v) point.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 ApplyHomography(in Matrix4x4 h, float u, float v, out float w)
        {
            w = h.m30 * u + h.m31 * v + h.m33;
            if (Mathf.Abs(w) < 1e-6f) w = 1e-6f;
            float x = (h.m00 * u + h.m01 * v + h.m03) / w;
            float y = (h.m10 * u + h.m11 * v + h.m13) / w;
            return new Vector2(x, y);
        }

        /// <summary>Cubic bezier evaluation.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 Bezier(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float mt = 1f - t;
            float a = mt * mt * mt, b = 3f * mt * mt * t, c = 3f * mt * t * t, d = t * t * t;
            return new Vector2(a * p0.x + b * p1.x + c * p2.x + d * p3.x,
                               a * p0.y + b * p1.y + c * p2.y + d * p3.y);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 BezierTangent(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float mt = 1f - t;
            float a = 3f * mt * mt, b = 6f * mt * t, c = 3f * t * t;
            return new Vector2(a * (p1.x - p0.x) + b * (p2.x - p1.x) + c * (p3.x - p2.x),
                               a * (p1.y - p0.y) + b * (p2.y - p1.y) + c * (p3.y - p2.y));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 AngleToDir(float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(r), Mathf.Sin(r));
        }
    }
}
