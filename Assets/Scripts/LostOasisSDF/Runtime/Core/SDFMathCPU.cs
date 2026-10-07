using UnityEngine;

namespace LostOasis.SDF
{
    /// <summary>
    /// CPU mirrors of the cheap parts of the HLSL field, used for shape-accurate
    /// raycasting and for editor gizmos. These are deliberately simplified: a
    /// pointer test does not need bevel-accurate precision, it needs to be right
    /// about "inside or not".
    /// </summary>
    public static class SDFMathCPU
    {
        public static float RoundedBox(Vector2 p, Vector2 half, float radius)
        {
            radius = Mathf.Min(radius, Mathf.Min(half.x, half.y));
            float qx = Mathf.Abs(p.x) - half.x + radius;
            float qy = Mathf.Abs(p.y) - half.y + radius;
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            return Mathf.Min(Mathf.Max(qx, qy), 0f) + outside - radius;
        }

        /// <summary>Per-corner radius. Order: x=TR y=TL z=BL w=BR.</summary>
        public static float RoundedBox(Vector2 p, Vector2 half, Vector4 radii)
        {
            float r = PickCorner(p, radii);
            return RoundedBox(p, half, r);
        }

        public static float PickCorner(Vector2 p, Vector4 v)
        {
            float tx = p.x >= 0f ? 1f : 0f;
            float ty = p.y >= 0f ? 1f : 0f;
            float top = Mathf.Lerp(v.y, v.x, tx);
            float bot = Mathf.Lerp(v.z, v.w, tx);
            return Mathf.Lerp(bot, top, ty);
        }

        /// <summary>Inigo Quilez' generalised star. n points, m in [2,n].</summary>
        public static float Star(Vector2 p, float radius, float n, float m, float rotation)
        {
            n = Mathf.Max(3f, n);
            m = Mathf.Clamp(m, 2f, n);

            float cs = Mathf.Cos(-rotation), sn = Mathf.Sin(-rotation);
            p = new Vector2(p.x * cs - p.y * sn, p.x * sn + p.y * cs);

            float an = Mathf.PI / n;
            float en = Mathf.PI / m;
            Vector2 acs = new Vector2(Mathf.Cos(an), Mathf.Sin(an));
            Vector2 ecs = new Vector2(Mathf.Cos(en), Mathf.Sin(en));

            float ang = Mathf.Atan2(p.x, p.y);
            float bn = Mathf.Repeat(ang, 2f * an) - an;
            float len = p.magnitude;

            Vector2 q = len * new Vector2(Mathf.Cos(bn), Mathf.Abs(Mathf.Sin(bn)));
            q -= radius * acs;
            q += ecs * Mathf.Clamp(-Vector2.Dot(q, ecs), 0f, radius * acs.y / Mathf.Max(ecs.y, 1e-5f));

            return q.magnitude * Mathf.Sign(q.x);
        }

        /// <summary>
        /// Closed-form solve for the star's m parameter from an authored inner
        /// radius ratio.  innerRatio(m) = cos(pi/n) - sin(pi/n) * cot(pi/m)
        /// </summary>
        public static float StarMFromInnerRatio(float n, float innerRatio)
        {
            n = Mathf.Max(3f, n);
            float an = Mathf.PI / n;
            float maxRatio = Mathf.Cos(an);
            innerRatio = Mathf.Clamp(innerRatio, 0f, maxRatio - 1e-4f);

            float m = Mathf.PI / Mathf.Atan2(Mathf.Sin(an), maxRatio - innerRatio);
            return Mathf.Clamp(m, 2f, n);
        }

        /// <summary>The inverse, for showing the resulting ratio in the inspector.</summary>
        public static float StarInnerRatioFromM(float n, float m)
        {
            n = Mathf.Max(3f, n);
            m = Mathf.Clamp(m, 2f, n);
            float an = Mathf.PI / n;
            float en = Mathf.PI / m;
            return Mathf.Cos(an) - Mathf.Sin(an) * (Mathf.Cos(en) / Mathf.Max(Mathf.Sin(en), 1e-5f));
        }

        /// <summary>Superellipse arc profile. Matches lo_arc_profile in HLSL.</summary>
        public static float ArcK(float sharp) =>
            sharp < 0.5f ? Mathf.Lerp(1f, 2f, sharp * 2f) : Mathf.Lerp(2f, 8f, (sharp - 0.5f) * 2f);

        public static float ArcProfile(float t, float k)
        {
            float at = Mathf.Clamp01(Mathf.Abs(t));
            if (k <= 1.001f) return 1f - at;
            if (Mathf.Abs(k - 2f) < 0.001f) return Mathf.Sqrt(Mathf.Clamp01(1f - at * at));
            return Mathf.Pow(Mathf.Clamp01(1f - Mathf.Pow(at, k)), 1f / k);
        }
    }
}
