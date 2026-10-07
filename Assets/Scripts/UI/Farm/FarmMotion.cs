using UnityEngine;

namespace FruitBlast.UI.Farm
{
    /// <summary>
    /// Clock and easing for UI motion. Everything runs on unscaled time (capped so a hitch doesn't
    /// teleport a panel), so menus keep animating over a paused board.
    /// </summary>
    public static class FarmMotion
    {
        public static float Delta => Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        public static float Now => Time.unscaledTime;

        public static float OutCubic(float t) { t = 1f - Mathf.Clamp01(t); return 1f - t * t * t; }
        public static float InCubic(float t) { t = Mathf.Clamp01(t); return t * t * t; }
        public static float InOutSine(float t) => 0.5f - 0.5f * Mathf.Cos(Mathf.PI * Mathf.Clamp01(t));

        /// <summary>Overshoots then settles: pop-ins and bouncy arrivals.</summary>
        public static float OutBack(float t, float overshoot = 1.70158f)
        {
            t = Mathf.Clamp01(t) - 1f;
            return 1f + (overshoot + 1f) * t * t * t + overshoot * t * t;
        }

        /// <summary>A springy wobble that ends at 1: star stamps and reward pops.</summary>
        public static float OutElastic(float t)
        {
            t = Mathf.Clamp01(t);
            if (t <= 0f || t >= 1f) return t;
            return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * (2f * Mathf.PI / 3f)) + 1f;
        }
    }

    /// <summary>
    /// A damped spring (semi-implicit Euler, two sub-steps). Frequency in Hz, damping ratio 0..1+:
    /// 0.45 is the bouncy "jelly" release the buttons use, 1 settles without overshoot.
    /// </summary>
    public struct UiSpring
    {
        public float value, velocity;

        public UiSpring(float start)
        {
            value = start;
            velocity = 0f;
        }

        public void Step(float target, float frequency, float damping, float dt)
        {
            float omega = 2f * Mathf.PI * frequency;
            float h = dt * 0.5f;
            for (int i = 0; i < 2; i++)
            {
                float accel = -2f * damping * omega * velocity - omega * omega * (value - target);
                velocity += accel * h;
                value += velocity * h;
            }
        }

        public void Snap(float v)
        {
            value = v;
            velocity = 0f;
        }

        public bool Settled(float target) => Mathf.Abs(value - target) < 0.0005f && Mathf.Abs(velocity) < 0.005f;
    }
}
