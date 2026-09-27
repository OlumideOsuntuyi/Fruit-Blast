// LostOasis.TextEffector — LONoise.cs
// Cheap deterministic value noise. No allocations, no Unity Mathf.PerlinNoise dependency
// so results are identical on every platform and inside the editor.
using System.Runtime.CompilerServices;
using UnityEngine;

namespace LostOasis.TextEffector
{
    public static class LONoise
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static float Hash(int x)
        {
            uint n = (uint)x;
            n = (n << 13) ^ n;
            n = n * (n * n * 15731u + 789221u) + 1376312589u;
            return (n & 0x7fffffffu) / 1073741824.0f - 1.0f; // -1..1
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static float Hash2(int x, int y) => Hash(x + y * 57);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static float Hash3(int x, int y, int z) => Hash(x + y * 57 + z * 131);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static float Fade(float t) => t * t * (3f - 2f * t);

        /// <summary>1D value noise in the -1..1 range.</summary>
        public static float Value1(float x)
        {
            int xi = Mathf.FloorToInt(x);
            float xf = Fade(x - xi);
            return Mathf.Lerp(Hash(xi), Hash(xi + 1), xf);
        }

        /// <summary>2D value noise in the -1..1 range.</summary>
        public static float Value2(float x, float y)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float xf = Fade(x - xi), yf = Fade(y - yi);
            float a = Mathf.Lerp(Hash2(xi, yi), Hash2(xi + 1, yi), xf);
            float b = Mathf.Lerp(Hash2(xi, yi + 1), Hash2(xi + 1, yi + 1), xf);
            return Mathf.Lerp(a, b, yf);
        }

        /// <summary>3D value noise in the -1..1 range.</summary>
        public static float Value3(float x, float y, float z)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y), zi = Mathf.FloorToInt(z);
            float xf = Fade(x - xi), yf = Fade(y - yi), zf = Fade(z - zi);

            float a = Mathf.Lerp(Hash3(xi, yi, zi), Hash3(xi + 1, yi, zi), xf);
            float b = Mathf.Lerp(Hash3(xi, yi + 1, zi), Hash3(xi + 1, yi + 1, zi), xf);
            float c = Mathf.Lerp(Hash3(xi, yi, zi + 1), Hash3(xi + 1, yi, zi + 1), xf);
            float d = Mathf.Lerp(Hash3(xi, yi + 1, zi + 1), Hash3(xi + 1, yi + 1, zi + 1), xf);

            return Mathf.Lerp(Mathf.Lerp(a, b, yf), Mathf.Lerp(c, d, yf), zf);
        }

        /// <summary>Fractal brownian motion over Value2.</summary>
        public static float Fbm2(float x, float y, int octaves, float lacunarity = 2f, float gain = 0.5f)
        {
            float sum = 0f, amp = 1f, norm = 0f, fx = x, fy = y;
            if (octaves < 1) octaves = 1;
            for (int i = 0; i < octaves; i++)
            {
                sum += Value2(fx, fy) * amp;
                norm += amp;
                amp *= gain;
                fx *= lacunarity; fy *= lacunarity;
            }
            return norm > 0f ? sum / norm : 0f;
        }

        /// <summary>Fractal brownian motion over Value3.</summary>
        public static float Fbm3(float x, float y, float z, int octaves, float lacunarity = 2f, float gain = 0.5f)
        {
            float sum = 0f, amp = 1f, norm = 0f, fx = x, fy = y, fz = z;
            if (octaves < 1) octaves = 1;
            for (int i = 0; i < octaves; i++)
            {
                sum += Value3(fx, fy, fz) * amp;
                norm += amp;
                amp *= gain;
                fx *= lacunarity; fy *= lacunarity; fz *= lacunarity;
            }
            return norm > 0f ? sum / norm : 0f;
        }

        /// <summary>Curl-ish 2D flow field, useful for liquid/smoke style distortion.</summary>
        public static Vector2 Curl2(float x, float y, float eps = 0.35f)
        {
            float n1 = Value2(x, y + eps);
            float n2 = Value2(x, y - eps);
            float n3 = Value2(x + eps, y);
            float n4 = Value2(x - eps, y);
            return new Vector2((n1 - n2) / (2f * eps), -(n3 - n4) / (2f * eps));
        }
    }
}
