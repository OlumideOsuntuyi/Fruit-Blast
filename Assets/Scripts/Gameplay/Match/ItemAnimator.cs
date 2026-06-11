using System.Collections;

using UnityEngine;

namespace FruitBlast
{
    /// <summary>
    /// Self-contained, allocation-light pop animations for <see cref="CellSlotItem"/> tiles.
    /// Each routine animates a target <see cref="Transform"/> to completion; the caller
    /// is responsible for destroying the GameObject afterwards. All curves and strengths
    /// are passed in so the same routines work for any tile size.
    /// </summary>
    public static class ItemAnimator
    {
        /// <summary>Duration used by the legacy <see cref="ItemPopAnimation.Fall"/> animation.</summary>
        public const float FALL_DURATION = 2f;
        /// <summary>How far the legacy fall slides the tile, in world units.</summary>
        public const float FALL_DISTANCE = 2000f;

        /// <summary>
        /// Plays the requested animation on <paramref name="target"/>.
        /// </summary>
        /// <param name="type">Which visual style to play.</param>
        /// <param name="target">Transform to animate (usually the tile root).</param>
        /// <param name="duration">Length in seconds (ignored by <see cref="ItemPopAnimation.Fall"/>).</param>
        /// <param name="curve">Optional easing/scale curve; sensible defaults are used when null.</param>
        /// <param name="shakeStrength">Peak jitter amplitude (world units) for the shake animation.</param>
        public static IEnumerator Play(ItemPopAnimation type, Transform target, float duration,
                                       AnimationCurve curve = null, float shakeStrength = 0.15f)
        {
            switch (type)
            {
                case ItemPopAnimation.CurveZoom: return CurveZoom(target, duration, curve);
                case ItemPopAnimation.Shake: return Shake(target, duration, curve, shakeStrength);
                case ItemPopAnimation.Stretch: return Stretch(target, duration, curve);
                case ItemPopAnimation.Stack: return Stack(target, duration, curve);
                case ItemPopAnimation.Fall: return Fall(target);
                default: return Shrink(target, duration, curve);
            }
        }

        /// <summary>Eases scale to zero.</summary>
        public static IEnumerator Shrink(Transform t, float duration, AnimationCurve curve)
        {
            Vector3 start = t.localScale;
            float time = 0f;
            while (time < duration)
            {
                time += Time.deltaTime;
                float k = Eval(curve, time / duration);
                t.localScale = Vector3.LerpUnclamped(start, Vector3.zero, k);
                yield return null;
            }
            t.localScale = Vector3.zero;
        }

        /// <summary>Pops larger then vanishes. With a curve, the curve drives the scale multiplier (1 → 0).</summary>
        public static IEnumerator CurveZoom(Transform t, float duration, AnimationCurve curve)
        {
            Vector3 start = t.localScale;
            float time = 0f;
            while (time < duration)
            {
                time += Time.deltaTime;
                float k = Mathf.Clamp01(time / duration);
                float s = curve != null
                    ? curve.Evaluate(k)
                    : (k < 0.3f ? Mathf.Lerp(1f, 1.35f, k / 0.3f)
                                : Mathf.Lerp(1.35f, 0f, (k - 0.3f) / 0.7f));
                t.localScale = start * s;
                yield return null;
            }
            t.localScale = Vector3.zero;
        }

        /// <summary>Jitters with decaying amplitude while shrinking to zero.</summary>
        public static IEnumerator Shake(Transform t, float duration, AnimationCurve curve, float strength)
        {
            Vector3 startScale = t.localScale;
            Vector3 anchor = t.localPosition;
            float time = 0f;
            while (time < duration)
            {
                time += Time.deltaTime;
                float k = Mathf.Clamp01(time / duration);
                float amp = Mathf.Lerp(strength, 0f, k);
                Vector2 offset = Random.insideUnitCircle * amp;
                t.localPosition = anchor + new Vector3(offset.x, offset.y, 0f);
                t.localScale = Vector3.LerpUnclamped(startScale, Vector3.zero, Eval(curve, k));
                yield return null;
            }
            t.localPosition = anchor;
            t.localScale = Vector3.zero;
        }

        /// <summary>Stretches tall-and-thin, then collapses to nothing.</summary>
        public static IEnumerator Stretch(Transform t, float duration, AnimationCurve curve)
        {
            Vector3 start = t.localScale;
            float time = 0f;
            while (time < duration)
            {
                time += Time.deltaTime;
                float k = Mathf.Clamp01(time / duration);
                if (k < 0.5f)
                {
                    float p = k / 0.5f;
                    t.localScale = new Vector3(start.x * Mathf.Lerp(1f, 0.5f, p),
                                               start.y * Mathf.Lerp(1f, 1.6f, p),
                                               start.z);
                }
                else
                {
                    float p = Eval(curve, (k - 0.5f) / 0.5f);
                    t.localScale = Vector3.LerpUnclamped(
                        new Vector3(start.x * 0.5f, start.y * 1.6f, start.z), Vector3.zero, p);
                }
                yield return null;
            }
            t.localScale = Vector3.zero;
        }

        /// <summary>Squashes downward (a "stacked" press) then disappears.</summary>
        public static IEnumerator Stack(Transform t, float duration, AnimationCurve curve)
        {
            Vector3 start = t.localScale;
            float time = 0f;
            while (time < duration)
            {
                time += Time.deltaTime;
                float k = Mathf.Clamp01(time / duration);
                if (k < 0.45f)
                {
                    float p = k / 0.45f;
                    t.localScale = new Vector3(start.x * Mathf.Lerp(1f, 1.4f, p),
                                               start.y * Mathf.Lerp(1f, 0.45f, p),
                                               start.z);
                }
                else
                {
                    float p = Eval(curve, (k - 0.45f) / 0.55f);
                    t.localScale = Vector3.LerpUnclamped(
                        new Vector3(start.x * 1.4f, start.y * 0.45f, start.z), Vector3.zero, p);
                }
                yield return null;
            }
            t.localScale = Vector3.zero;
        }

        /// <summary>Legacy behaviour: slide far off-screen so the board reads as cleared, then settle.</summary>
        public static IEnumerator Fall(Transform t)
        {
            Vector3 startPos = t.position;
            Vector3 endPos = startPos + Vector3.down * FALL_DISTANCE;
            float time = 0f;
            while (time < FALL_DURATION)
            {
                time += Time.deltaTime;
                t.position = Vector3.Slerp(startPos, endPos, time / FALL_DURATION);
                yield return null;
            }
        }

        /// <summary>Evaluates an optional curve, falling back to a smooth ease-in-out.</summary>
        static float Eval(AnimationCurve curve, float k)
        {
            k = Mathf.Clamp01(k);
            return curve != null ? curve.Evaluate(k) : Mathf.SmoothStep(0f, 1f, k);
        }
    }
}
