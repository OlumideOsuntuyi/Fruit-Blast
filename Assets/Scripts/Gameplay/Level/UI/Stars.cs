using UnityEngine;

namespace FruitBlast.Effects
{
    /// <summary>
    /// Arrangement options for N stars.
    /// </summary>
    public enum StarLayout
    {
        /// <summary>All stars at the same height in a straight row.</summary>
        Horizontal,

        /// <summary>
        /// Centre star sits highest; stars drop symmetrically toward the wings.
        /// The classic match-3 "podium" look.
        /// </summary>
        Symmetric,

        /// <summary>Stars trace a smooth upward arc peaking at the centre.</summary>
        Arc,

        /// <summary>
        /// Stars rise linearly toward the centre (triangular silhouette).
        /// </summary>
        Pyramid,

        /// <summary>Stars ascend diagonally from left to right.</summary>
        Diagonal,

        /// <summary>
        /// Stars fan radially from a pivot point below them, like an open hand.
        /// </summary>
        Fan,
    }

    /// <summary>
    /// N-star award display for match-3 level results.
    ///
    /// Features
    /// ──────────────────────────────────────────────────
    ///  • Supports any number of stars (set <see cref="stars"/> array length).
    ///  • Six layout presets with individual spacing, arc height, and drop controls.
    ///  • Centre star is always the grandest; size tapers symmetrically to the wings.
    ///  • Staggered animated fill-in, or instant snap.
    ///  • Empty stars shown in a desaturated colour; earned stars use their own palette.
    ///  • Layout previews live in the Editor (<c>[ExecuteAlways]</c>).
    ///
    /// Setup
    /// ──────────────────────────────────────────────────
    ///  1. Create a Panel/RectTransform as the Stars parent.
    ///  2. For each star, create a child RectTransform with
    ///        • <see cref="StarGraphic"/>    (handles rendering)
    ///        • <see cref="StarAnimator"/>   (optional — for animations)
    ///  3. Assign them to <see cref="stars"/> in order (left → right).
    ///  4. Call <see cref="Set(int, bool)"/> from your level-end logic.
    /// </summary>
    [ExecuteAlways]
    [AddComponentMenu("FruitBlast/Effects/Stars")]
    public class Stars : MonoBehaviour
    {
        // ─────────────────────────────────────── Stars array ─────────────────────────────────

        [Header("Stars")]

        [Tooltip("StarGraphic components in left-to-right order. " +
                 "Each must live on its own RectTransform child.")]
        public StarGraphic[] stars = new StarGraphic[3];

        // ─────────────────────────────────────── Layout ───────────────────────────────────────

        [Header("Layout")]

        public StarLayout layout = StarLayout.Symmetric;

        [Tooltip("Horizontal distance between star centre-points in canvas units.")]
        [Min(1f)]
        public float spacing = 90f;

        [Tooltip("How far side stars sit below the centre star (Symmetric / Pyramid / Arc).")]
        [Min(0f)]
        public float sideDropAmount = 24f;

        [Tooltip("Peak height of the arc above the baseline (Arc layout only).")]
        [Min(0f)]
        public float arcHeight = 28f;

        [Tooltip("Total angular spread in degrees for the Fan layout.")]
        [Range(10f, 160f)]
        public float fanSpreadDeg = 60f;

        // ─────────────────────────────────────── Sizing ───────────────────────────────────────

        [Header("Sizing")]

        [Tooltip("Base square size (width = height) of each star in canvas units.")]
        [Min(10f)]
        public float baseStarSize = 80f;

        [Tooltip("Size multiplier applied to the centre star. " +
                 "Wing stars taper linearly to 1× toward the edges.")]
        [Range(1f, 2.5f)]
        public float centerSizeMultiplier = 1.35f;

        // ─────────────────────────────────────── Animation ────────────────────────────────────

        [Header("Animation")]

        [Tooltip("Seconds before the first star begins filling in.")]
        [Min(0f)]
        public float initialDelay = 0.10f;

        [Tooltip("Additional delay between consecutive star fill-ins.")]
        [Min(0f)]
        public float staggerDelay = 0.22f;

        // ─────────────────────────────────────── Empty-state colours ──────────────────────────

        [Header("Empty Star Colours")]

        public Color emptyGradientA  = new Color(0.38f, 0.38f, 0.38f, 1f);
        public Color emptyGradientB  = new Color(0.22f, 0.22f, 0.22f, 1f);
        public Color emptyOutline    = new Color(0.28f, 0.28f, 0.28f, 1f);
        public Color emptyShadow     = new Color(0f,    0f,    0f,    0.25f);

        // ─────────────────────────────────────── Private state ────────────────────────────────

        // Saved earned-state colours so we can restore them after greying out
        private Color[]         _earnedGradA;
        private Color[]         _earnedGradB;
        private Color[]         _earnedOutline;
        private Color[]         _earnedShadow;
        private StarAnimator[]  _animators;
        private RectTransform[] _rects;
        private bool            _initialised;

        // ─────────────────────────────────────── Lifecycle ────────────────────────────────────

        private void Awake()
        {
            Initialise();

            if (Application.isPlaying)
            {
                ApplyLayout();
                Set(0, animate: false);
            }
        }

        private void OnValidate()
        {
            // Live layout preview while tweaking in the Inspector
            if (stars == null) return;
            Initialise();
            ApplyLayout();
        }

        // ─────────────────────────────────────── Public API ───────────────────────────────────

        /// <summary>
        /// Display <paramref name="starCount"/> earned stars (0 = all empty).
        /// Stars beyond <paramref name="starCount"/> are shown in the empty colour scheme.
        /// </summary>
        /// <param name="starCount">Number of earned stars (clamped to array length).</param>
        /// <param name="animate">
        ///   When true, each earned star plays its fill-in animation with a stagger.
        ///   When false, stars snap immediately to their target state.
        /// </param>
        public void Set(int starCount, bool animate = true)
        {
            Initialise(); // safe to call repeatedly

            int earned = Mathf.Clamp(starCount, 0, stars.Length);

            for (int i = 0; i < stars.Length; i++)
            {
                if (stars[i] == null) continue;

                bool isEarned = i < earned;
                ApplyColourState(i, isEarned);

                StarAnimator anim = _animators[i];
                if (anim == null) continue;

                if (!isEarned)
                {
                    anim.SetEmpty();
                }
                else if (animate)
                {
                    anim.AnimateFill(initialDelay + i * staggerDelay);
                }
                else
                {
                    anim.SetFilled();
                }
            }
        }

        /// <summary>
        /// Recompute star positions and sizes.
        /// Called automatically by <see cref="OnValidate"/> and <see cref="Awake"/>;
        /// call manually if you change layout properties at runtime.
        /// </summary>
        public void ApplyLayout()
        {
            if (stars == null || stars.Length == 0) return;

            int       n    = stars.Length;
            Vector2[] pos  = ComputePositions(n);
            float[]   size = ComputeSizeMultipliers(n);

            for (int i = 0; i < n; i++)
            {
                if (stars[i] == null) continue;

                RectTransform rt = GetRect(i);
                if (rt == null) continue;

                rt.anchoredPosition = pos[i];

                float s = baseStarSize * size[i];
                rt.sizeDelta = new Vector2(s, s);
            }
        }

        // ─────────────────────────────────────── Layout maths ─────────────────────────────────

        private Vector2[] ComputePositions(int n)
        {
            Vector2[] positions = new Vector2[n];

            if (layout == StarLayout.Fan)
            {
                // Stars arranged radially from an invisible pivot below the group centre.
                // This gives a "spread hand" silhouette without needing RectTransform rotation.
                float halfSpread = fanSpreadDeg * 0.5f * Mathf.Deg2Rad;
                float radius     = n > 1 ? spacing * (n - 1) * 0.48f : spacing;

                for (int i = 0; i < n; i++)
                {
                    float t     = n > 1 ? (float)i / (n - 1) : 0.5f;
                    float angle = Mathf.Lerp(-halfSpread, halfSpread, t);
                    // Pivot is below the group; rotate each star up and outward
                    positions[i] = new Vector2(
                        Mathf.Sin(angle) * radius,
                        Mathf.Cos(angle) * radius - radius);   // subtract radius so group is centred
                }
                return positions;
            }

            // For all other layouts: evenly spaced X, computed Y
            float totalWidth = (n - 1) * spacing;
            float startX     = -totalWidth * 0.5f;

            for (int i = 0; i < n; i++)
                positions[i] = new Vector2(startX + i * spacing, ComputeY(i, n));

            return positions;
        }

        private float ComputeY(int i, int n)
        {
            // Normalised distance from the centre index (0 = centre, 1 = outermost wing)
            float halfN     = (n - 1) * 0.5f;
            float distFrac  = halfN > 0f ? Mathf.Abs(i - halfN) / halfN : 0f;

            switch (layout)
            {
                case StarLayout.Symmetric:
                    // Centre up, wings drop proportionally
                    return -distFrac * sideDropAmount;

                case StarLayout.Arc:
                    // Parabolic: 0 at edges, arcHeight at centre
                    float t = n > 1 ? (float)i / (n - 1) : 0.5f;
                    return arcHeight * Mathf.Sin(t * Mathf.PI);   // sin(0)=0, sin(π/2)=1, sin(π)=0

                case StarLayout.Pyramid:
                    // Linear rise toward centre
                    return (1f - distFrac) * sideDropAmount;

                case StarLayout.Diagonal:
                    // Simple left-low → right-high ramp
                    float dt = n > 1 ? (float)i / (n - 1) : 0.5f;
                    return Mathf.Lerp(-sideDropAmount * 0.5f, sideDropAmount * 0.5f, dt);

                default: // Horizontal
                    return 0f;
            }
        }

        private float[] ComputeSizeMultipliers(int n)
        {
            float[] m     = new float[n];
            float halfN   = (n - 1) * 0.5f;

            for (int i = 0; i < n; i++)
            {
                // distFrac: 0 at centre, 1 at outermost wing
                float distFrac = halfN > 0f ? Mathf.Abs(i - halfN) / halfN : 0f;
                m[i] = Mathf.Lerp(centerSizeMultiplier, 1f, distFrac);
            }
            return m;
        }

        // ─────────────────────────────────────── Colour state ─────────────────────────────────

        private void ApplyColourState(int i, bool earned)
        {
            StarGraphic sg = stars[i];
            if (sg == null) return;

            if (earned)
            {
                sg.gradientColorA = _earnedGradA[i];
                sg.gradientColorB = _earnedGradB[i];
                sg.outlineColor   = _earnedOutline[i];
                sg.shadowColor    = _earnedShadow[i];
            }
            else
            {
                sg.gradientColorA = emptyGradientA;
                sg.gradientColorB = emptyGradientB;
                sg.outlineColor   = emptyOutline;
                sg.shadowColor    = emptyShadow;
            }

            sg.Refresh();
        }

        // ─────────────────────────────────────── Helpers ──────────────────────────────────────

        /// <summary>
        /// Safe one-time initialisation that caches refs and saves the per-star earned colours.
        /// Idempotent — safe to call from both Awake and OnValidate.
        /// </summary>
        private void Initialise()
        {
            if (stars == null) return;

            int n = stars.Length;

            bool needsAlloc = !_initialised
                || _rects      == null || _rects.Length      != n
                || _animators  == null || _animators.Length  != n
                || _earnedGradA == null || _earnedGradA.Length != n;

            if (!needsAlloc) return;

            _rects         = new RectTransform[n];
            _animators     = new StarAnimator[n];
            _earnedGradA   = new Color[n];
            _earnedGradB   = new Color[n];
            _earnedOutline = new Color[n];
            _earnedShadow  = new Color[n];

            for (int i = 0; i < n; i++)
            {
                if (stars[i] == null) continue;

                _rects[i]         = stars[i].GetComponent<RectTransform>();
                _animators[i]     = stars[i].GetComponent<StarAnimator>();
                _earnedGradA[i]   = stars[i].gradientColorA;
                _earnedGradB[i]   = stars[i].gradientColorB;
                _earnedOutline[i] = stars[i].outlineColor;
                _earnedShadow[i]  = stars[i].shadowColor;
            }

            _initialised = true;
        }

        private RectTransform GetRect(int i)
        {
            if (_rects == null || i >= _rects.Length || _rects[i] == null)
                return stars[i]?.GetComponent<RectTransform>();

            return _rects[i];
        }
    }
}
