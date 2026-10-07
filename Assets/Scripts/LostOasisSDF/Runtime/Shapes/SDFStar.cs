using UnityEngine;

namespace LostOasis.SDF
{
    /// <summary>
    /// N-pointed star built on the generalised star field.
    ///
    /// The inner radius is authored as a ratio and converted to the field's
    /// notch parameter in closed form on the CPU, so the shader never pays for
    /// the solve. Tip rounding and inner-corner rounding are independent, which
    /// is what separates a soft cartoon star from a sharp sparkle.
    /// </summary>
    [AddComponentMenu("UI/Lost Oasis/SDF Star", 13)]
    public class SDFStar : SDFGraphic
    {
        [SerializeField, Range(3, 24)] int m_Points = 5;

        [SerializeField, Range(0f, 1f), Tooltip("Inner radius as a fraction of the outer radius. The usable maximum is cos(pi/points); the inspector shows it.")]
        float m_InnerRadius = 0.45f;

        [SerializeField, Tooltip("Degrees. A 5 point star usually wants 0; a 4 point sparkle often wants 45.")]
        float m_Rotation;

        [SerializeField, Min(0f), Tooltip("Fillet on the outer tips.")]
        float m_TipRound = 4f;

        [SerializeField, Min(0f), Tooltip("Fillet in the inner notches.")]
        float m_InnerRound = 2f;

        [Header("Distortion")]
        [SerializeField, Range(-2f, 2f), Tooltip("Swirls the star. Costs one extra rotation plus a Lipschitz correction.")]
        float m_Twist;

        [SerializeField, Range(0f, 1f), Tooltip("Randomises each point's length for a hand-drawn / irregular sparkle.")]
        float m_Jitter;

        [SerializeField] int m_Seed;

        // -------------------------------------------------------------------
        public int points { get => m_Points; set { m_Points = Mathf.Clamp(value, 3, 24); SetAllDirty(); } }
        public float innerRadius { get => m_InnerRadius; set { m_InnerRadius = Mathf.Clamp01(value); SetAllDirty(); } }
        public float rotation { get => m_Rotation; set { m_Rotation = value; SetAllDirty(); } }
        public float tipRound { get => m_TipRound; set { m_TipRound = Mathf.Max(0f, value); SetAllDirty(); } }
        public float innerRound { get => m_InnerRound; set { m_InnerRound = Mathf.Max(0f, value); SetAllDirty(); } }
        public float twist { get => m_Twist; set { m_Twist = value; SetAllDirty(); } }
        public float jitter { get => m_Jitter; set { m_Jitter = Mathf.Clamp01(value); SetAllDirty(); } }

        /// <summary>Largest inner radius ratio this point count can express.</summary>
        public float MaxInnerRadius => Mathf.Cos(Mathf.PI / Mathf.Max(3, m_Points));

        public float NotchParameter => SDFMathCPU.StarMFromInnerRatio(m_Points, m_InnerRadius * MaxInnerRadius);

        protected override SDFShapeType ShapeType => SDFShapeType.Star;

        // Twisting bends the field; the Lipschitz divide in the shader gets it
        // close, and renormalising finishes the job for outline / bevel widths.
        protected override bool NeedsFieldNormalize => Mathf.Abs(m_Twist) > 0.001f;

        protected override void WriteShape(SDFPropertyWriter w)
        {
            w.Float(SDFShaderIDs.StarPoints, m_Points);
            w.Float(SDFShaderIDs.StarM, NotchParameter);
            w.Float(SDFShaderIDs.StarRotation, m_Rotation * Mathf.Deg2Rad);
            w.Float(SDFShaderIDs.StarTipRound, m_TipRound);
            w.Float(SDFShaderIDs.StarInnerRound, m_InnerRound);

            bool twisted = Mathf.Abs(m_Twist) > 0.001f;
            w.Keyword(twisted, SDFShaderIDs.KW_StarTwist);
            if (twisted) w.Float(SDFShaderIDs.StarTwist, m_Twist);

            bool jittered = m_Jitter > 0.001f;
            w.Keyword(jittered, SDFShaderIDs.KW_StarJitter);
            if (jittered)
            {
                w.Float(SDFShaderIDs.StarJitter, m_Jitter);
                w.Float(SDFShaderIDs.StarSeed, m_Seed);
            }
        }

        protected override float EvaluateDistanceCPU(Vector2 p, Vector2 half)
        {
            float radius = Mathf.Min(half.x, half.y);
            float d = SDFMathCPU.Star(p, radius, m_Points, NotchParameter, m_Rotation * Mathf.Deg2Rad);
            return d - Mathf.Max(m_TipRound, m_InnerRound) * 0.5f;
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            m_Points = Mathf.Clamp(m_Points, 3, 24);
            m_InnerRadius = Mathf.Clamp01(m_InnerRadius);
            base.OnValidate();
        }
#endif
    }
}
