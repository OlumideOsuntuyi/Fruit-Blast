using UnityEngine;

namespace LostOasis.SDF
{
    /// <summary>
    /// Arched title bar / ribbon / banner.
    ///
    /// The body is a bar whose top and bottom edges are independent superellipse
    /// arcs. One "sharpness" slider per arc slides continuously from a straight
    /// chamfered cut, through a true circular arc, to a square shoulder - so the
    /// same component covers a gently domed plaque, a hard-angled banner and
    /// everything between.
    ///
    /// The end pieces have their own arc, direction, offset and sharpness, which
    /// is what turns the plaque into a classic swallow-tail ribbon.
    /// </summary>
    [AddComponentMenu("UI/Lost Oasis/SDF Title Bar", 11)]
    public class SDFTitleBar : SDFGraphic
    {
        // NOTE: must not be called m_Pattern - Unity flattens serialized field names
        // across the whole inheritance chain, and SDFGraphic already has m_Pattern
        // for the procedural pattern block.
        [SerializeField] SDFRibbonPattern m_RibbonPattern = SDFRibbonPattern.Plaque;

        [Header("Main Arc")]
        [SerializeField, Tooltip("Positive bulges the top edge outwards, negative dishes it inwards.")]
        float m_ArcTop = 10f;

        [SerializeField, Tooltip("Positive bulges the bottom edge outwards, negative dishes it inwards.")]
        float m_ArcBottom = 10f;

        [SerializeField, Range(0f, 1f), Tooltip("0 = straight chamfer, 0.5 = circular arc, 1 = square shoulder.")]
        float m_ArcSharpnessTop = 0.5f;

        [SerializeField, Range(0f, 1f)]
        float m_ArcSharpnessBottom = 0.5f;

        [SerializeField, Range(-1f, 1f), Tooltip("Slides the apex of the arc left or right. Non-zero gives an asymmetric, hand-drawn banner.")]
        float m_ArcBias;

        [SerializeField, Min(0f)] float m_BodyRound = 12f;

        [Header("Edge Ribbon")]
        [SerializeField, Min(0f), Tooltip("How far the tails reach past the body. On Scroll this is the roll radius.")]
        float m_EdgeWidth = 28f;

        [SerializeField, Range(0f, 2f), Tooltip("Tail half-height as a fraction of the body half-height.")]
        float m_EdgeHeight = 0.85f;

        [SerializeField, Tooltip("Vertical offset of the tails. Negative drops them below the body for a hanging ribbon.")]
        float m_EdgeOffset;

        [SerializeField, Tooltip("Positive notches the outer edge inwards (swallow tail), negative bulges it outwards.")]
        float m_EdgeArc = 18f;

        [SerializeField, Range(0f, 1f), Tooltip("0 = straight V notch, 0.5 = circular scoop, 1 = square shoulder.")]
        float m_EdgeArcSharpness;

        [SerializeField, Min(0f)] float m_EdgeRound = 3f;

        [SerializeField, Tooltip("Shears the tail so it hangs at an angle.")]
        float m_EdgeSlant;

        [SerializeField, Min(0f), Tooltip("FoldedBanner only: width of the shaded fold under each end.")]
        float m_FoldSize = 14f;

        [Header("Part Shading")]
        [SerializeField, Tooltip("Multiplied into the tails / folds / rolls so they read as behind the body.")]
        Color m_PartTint = new Color(0.62f, 0.62f, 0.68f, 1f);

        [SerializeField, Range(0f, 1f)] float m_PartDarken = 0.85f;

        // -------------------------------------------------------------------
        public SDFRibbonPattern pattern { get => m_RibbonPattern; set { m_RibbonPattern = value; SetAllDirty(); } }
        public float arcTop { get => m_ArcTop; set { m_ArcTop = value; SetAllDirty(); } }
        public float arcBottom { get => m_ArcBottom; set { m_ArcBottom = value; SetAllDirty(); } }
        public float arcSharpnessTop { get => m_ArcSharpnessTop; set { m_ArcSharpnessTop = Mathf.Clamp01(value); SetAllDirty(); } }
        public float arcSharpnessBottom { get => m_ArcSharpnessBottom; set { m_ArcSharpnessBottom = Mathf.Clamp01(value); SetAllDirty(); } }
        public float arcBias { get => m_ArcBias; set { m_ArcBias = Mathf.Clamp(value, -1f, 1f); SetAllDirty(); } }
        public float bodyRound { get => m_BodyRound; set { m_BodyRound = Mathf.Max(0f, value); SetAllDirty(); } }
        public float edgeWidth { get => m_EdgeWidth; set { m_EdgeWidth = Mathf.Max(0f, value); SetAllDirty(); } }
        public float edgeHeight { get => m_EdgeHeight; set { m_EdgeHeight = value; SetAllDirty(); } }
        public float edgeOffset { get => m_EdgeOffset; set { m_EdgeOffset = value; SetAllDirty(); } }
        public float edgeArc { get => m_EdgeArc; set { m_EdgeArc = value; SetAllDirty(); } }
        public float edgeArcSharpness { get => m_EdgeArcSharpness; set { m_EdgeArcSharpness = Mathf.Clamp01(value); SetAllDirty(); } }
        public float edgeRound { get => m_EdgeRound; set { m_EdgeRound = Mathf.Max(0f, value); SetAllDirty(); } }
        public float edgeSlant { get => m_EdgeSlant; set { m_EdgeSlant = value; SetAllDirty(); } }

        protected override SDFShapeType ShapeType => SDFShapeType.TitleBar;

        // The arched body is an implicit function, not a metric distance field,
        // so this is always on for the title bar. It is what keeps outline and
        // bevel widths constant along a steeply curved arc.
        protected override bool NeedsFieldNormalize => true;

        bool HasTails =>
            m_RibbonPattern == SDFRibbonPattern.ClassicRibbon ||
            m_RibbonPattern == SDFRibbonPattern.FoldedBanner ||
            m_RibbonPattern == SDFRibbonPattern.Scroll;

        protected override Vector2 ShapeOverhang
        {
            get
            {
                float x = 0f;
                switch (m_RibbonPattern)
                {
                    case SDFRibbonPattern.ClassicRibbon:
                    case SDFRibbonPattern.FoldedBanner:
                    case SDFRibbonPattern.Chevron:
                        x = Mathf.Max(0f, m_EdgeWidth);
                        break;
                    case SDFRibbonPattern.Scroll:
                        x = Mathf.Max(0f, m_EdgeWidth);
                        break;
                }

                float y = Mathf.Max(Mathf.Max(0f, m_ArcTop), Mathf.Max(0f, m_ArcBottom));

                if (HasTails)
                {
                    float tailReach = Mathf.Abs(m_EdgeOffset) +
                                      Mathf.Max(0f, m_EdgeHeight - 1f) * Mathf.Abs(m_EdgeHeight);
                    y = Mathf.Max(y, tailReach);
                }

                return new Vector2(x, y);
            }
        }

        protected override void WriteShape(SDFPropertyWriter w)
        {
            w.KeywordSet(SDFShaderIDs.RibbonKeywords, (int)m_RibbonPattern);

            w.Float(SDFShaderIDs.ArcTop, m_ArcTop);
            w.Float(SDFShaderIDs.ArcBottom, m_ArcBottom);
            w.Float(SDFShaderIDs.ArcSharpTop, m_ArcSharpnessTop);
            w.Float(SDFShaderIDs.ArcSharpBottom, m_ArcSharpnessBottom);
            w.Float(SDFShaderIDs.ArcBias, m_ArcBias);
            w.Float(SDFShaderIDs.BodyRound, m_BodyRound);

            if (m_RibbonPattern != SDFRibbonPattern.Plaque)
            {
                w.Float(SDFShaderIDs.EdgeWidth, m_EdgeWidth);
                w.Float(SDFShaderIDs.EdgeHeight, m_EdgeHeight);
                w.Float(SDFShaderIDs.EdgeOffset, m_EdgeOffset);
                w.Float(SDFShaderIDs.EdgeArc, m_EdgeArc);
                w.Float(SDFShaderIDs.EdgeArcSharp, m_EdgeArcSharpness);
                w.Float(SDFShaderIDs.EdgeRound, m_EdgeRound);
                w.Float(SDFShaderIDs.EdgeSlant, m_EdgeSlant);
                w.Float(SDFShaderIDs.FoldSize, m_FoldSize);

                bool tinted = m_PartDarken > 0f && m_RibbonPattern != SDFRibbonPattern.Plaque;
                w.Keyword(tinted, SDFShaderIDs.KW_PartTint);
                if (tinted)
                {
                    w.Color(SDFShaderIDs.PartTint, m_PartTint);
                    w.Float(SDFShaderIDs.PartDarken, m_PartDarken);
                }
            }
        }

        protected override float EvaluateDistanceCPU(Vector2 p, Vector2 half)
        {
            // Body only: good enough for a pointer test, and the tails are always
            // inside the widget's rect anyway.
            float bw = Mathf.Max(half.x - m_BodyRound, 0.01f);
            float t = Mathf.Clamp(p.x / bw, -1f, 1f);

            float hTop = half.y - m_BodyRound +
                         m_ArcTop * SDFMathCPU.ArcProfile(t, SDFMathCPU.ArcK(m_ArcSharpnessTop));
            float hBot = half.y - m_BodyRound +
                         m_ArcBottom * SDFMathCPU.ArcProfile(t, SDFMathCPU.ArcK(m_ArcSharpnessBottom));

            float d = Mathf.Max(Mathf.Max(p.y - hTop, -p.y - hBot), Mathf.Abs(p.x) - bw);
            d -= m_BodyRound;

            if (HasTails || m_RibbonPattern == SDFRibbonPattern.Chevron)
            {
                float tailH = half.y * m_EdgeHeight;
                float qx = Mathf.Abs(p.x) - half.x;
                float qy = p.y - m_EdgeOffset;
                float dTail = Mathf.Max(qx - Mathf.Max(m_EdgeWidth - m_EdgeArc, 0f), Mathf.Abs(qy) - tailH);
                d = Mathf.Min(d, dTail);
            }

            return d;
        }

        // -------------------------------------------------------------------
        // Presets
        // -------------------------------------------------------------------
        /// <summary>The arched red plaque from a classic level-up popup.</summary>
        public void ApplyLevelUpPlaquePreset()
        {
            m_RibbonPattern = SDFRibbonPattern.Plaque;
            m_ArcTop = 6f; m_ArcBottom = 14f;
            m_ArcSharpnessTop = 0.55f; m_ArcSharpnessBottom = 0.5f;
            m_ArcBias = 0f;
            m_BodyRound = 14f;

            var fill = Fill; fill.color = new Color(0.87f, 0.16f, 0.19f, 1f); Fill = fill;

            var grad = Gradient;
            grad.mode = SDFGradientMode.Linear;
            grad.angle = 90f;
            grad.colorA = new Color(1f, 0.42f, 0.36f, 1f);
            grad.colorB = new Color(0.72f, 0.08f, 0.14f, 1f);
            Gradient = grad;

            var outline = Outline;
            outline.enabled = true;
            outline.color = new Color(1f, 1f, 1f, 1f);
            outline.width = 5f;
            outline.align = SDFOutlineAlign.Outer;
            Outline = outline;

            var bevel = Bevel;
            bevel.enabled = true;
            bevel.width = 9f; bevel.strength = 1.1f; bevel.opacity = 0.55f;
            bevel.profile = SDFBevelProfile.Round;
            Bevel = bevel;

            var shadow = Shadow;
            shadow.drop = true; shadow.offset = new Vector2(0f, -5f);
            shadow.blur = 7f; shadow.color = new Color(0f, 0f, 0f, 0.35f);
            Shadow = shadow;

            var hl = Highlights;
            hl.mode = SDFHighlightMode.Rectangle;
            hl.rect = new Vector4(0f, 0.48f, 0.78f, 0.14f);
            hl.softness = 0.3f; hl.intensity = 0.35f;
            Highlights = hl;

            SetAllDirty();
        }

        /// <summary>Body plus swallow-tail ends, tails dropped below the body.</summary>
        public void ApplyClassicRibbonPreset()
        {
            m_RibbonPattern = SDFRibbonPattern.ClassicRibbon;
            m_ArcTop = 4f; m_ArcBottom = 4f;
            m_ArcSharpnessTop = 0.5f; m_ArcSharpnessBottom = 0.5f;
            m_BodyRound = 6f;
            m_EdgeWidth = 34f; m_EdgeHeight = 0.8f;
            m_EdgeOffset = -10f;
            m_EdgeArc = 20f; m_EdgeArcSharpness = 0f;
            m_EdgeRound = 2f; m_EdgeSlant = 0f;
            m_PartDarken = 0.9f;
            SetAllDirty();
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            m_ArcSharpnessTop = Mathf.Clamp01(m_ArcSharpnessTop);
            m_ArcSharpnessBottom = Mathf.Clamp01(m_ArcSharpnessBottom);
            m_ArcBias = Mathf.Clamp(m_ArcBias, -1f, 1f);
            base.OnValidate();
        }
#endif
    }
}