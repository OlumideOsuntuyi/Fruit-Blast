// LostOasis.TextEffector — LORandom.cs
// Stateless deterministic hashing so "random per character" is stable between frames,
// stable in the editor, and stable across builds. Same seed => same look, always.
using System.Runtime.CompilerServices;
using UnityEngine;

namespace LostOasis.TextEffector
{
    public static class LORandom
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint Hash(uint x)
        {
            x ^= 2747636419u;
            x *= 2654435769u;
            x ^= x >> 16;
            x *= 2654435769u;
            x ^= x >> 16;
            x *= 2654435769u;
            return x;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint Hash(int seed, int index) => Hash((uint)seed * 0x9E3779B9u ^ (uint)(index + 1) * 0x85EBCA6Bu);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint Hash(int seed, int index, int channel)
            => Hash((uint)seed * 0x9E3779B9u ^ (uint)(index + 1) * 0x85EBCA6Bu ^ (uint)(channel + 7) * 0xC2B2AE35u);

        /// <summary>0..1 deterministic value.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Value01(int seed, int index, int channel = 0)
            => (Hash(seed, index, channel) & 0xFFFFFF) / (float)0x1000000;

        /// <summary>-1..1 deterministic value.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Signed(int seed, int index, int channel = 0) => Value01(seed, index, channel) * 2f - 1f;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Range(int seed, int index, int channel, float min, float max)
            => Mathf.Lerp(min, max, Value01(seed, index, channel));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 InsideUnitCircle(int seed, int index, int channel = 0)
        {
            float a = Value01(seed, index, channel) * LOMath.Tau;
            float r = Mathf.Sqrt(Value01(seed, index, channel + 991));
            return new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool Chance(int seed, int index, int channel, float probability)
            => Value01(seed, index, channel) < probability;

        /// <summary>Deterministic pick from a list length.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Pick(int seed, int index, int channel, int count)
            => count <= 0 ? 0 : (int)(Hash(seed, index, channel) % (uint)count);
    }
}
