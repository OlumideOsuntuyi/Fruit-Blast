using System;
using UnityEngine;

namespace LostOasis.SDF
{
    /// <summary>
    /// One corner of an <see cref="SDFRectangle"/>. Every corner is independent,
    /// so a card can be rounded at the top and chamfered at the bottom, or a tab
    /// can have one square corner and three soft ones.
    /// </summary>
    [Serializable]
    public struct SDFCorner
    {
        public SDFCornerType type;

        [Tooltip("Radius for Round/Scoop, cut length along the edge for Chamfer/Step.")]
        public float size;

        [Tooltip("RoundedChamfer only: how much of the size goes into the fillet.")]
        [Range(0f, 1f)] public float blend;

        public static SDFCorner Round(float r) =>
            new SDFCorner { type = SDFCornerType.Round, size = r, blend = 0.5f };
    }

    /// <summary>
    /// Rounded / chamfered / stepped / scooped rectangle with independent corner
    /// treatments, plus shear and taper for parallelograms and trapezoids.
    ///
    /// Each corner treatment is a separate shader_feature, so a rectangle that
    /// only rounds its corners never compiles the chamfer, step or scoop code.
    /// </summary>
    [AddComponentMenu("UI/Lost Oasis/SDF Rectangle", 12)]
    public class SDFRectangle : SDFGraphic
    {
        [SerializeField] bool m_UniformCorners = true;
        [SerializeField] SDFCorner m_Uniform = SDFCorner.Round(24f);

        [SerializeField] SDFCorner m_TopLeft     = SDFCorner.Round(24f);
        [SerializeField] SDFCorner m_TopRight    = SDFCorner.Round(24f);
        [SerializeField] SDFCorner m_BottomRight = SDFCorner.Round(24f);
        [SerializeField] SDFCorner m_BottomLeft  = SDFCorner.Round(24f);

        [Header("Shear")]
        [Tooltip("x: horizontal shear driven by y (parallelogram). y: vertical shear driven by x.")]
        [SerializeField] Vector2 m_Skew;

        [Tooltip("x: width difference between top and bottom (trapezoid). y: height difference between left and right.")]
        [SerializeField] Vector2 m_Taper;

        // -------------------------------------------------------------------
        public bool uniformCorners { get => m_UniformCorners; set { m_UniformCorners = value; SetAllDirty(); } }
        public SDFCorner uniformCorner { get => m_Uniform; set { m_Uniform = value; SetAllDirty(); } }
        public SDFCorner topLeft     { get => m_TopLeft;     set { m_TopLeft = value; SetAllDirty(); } }
        public SDFCorner topRight    { get => m_TopRight;    set { m_TopRight = value; SetAllDirty(); } }
        public SDFCorner bottomRight { get => m_BottomRight; set { m_BottomRight = value; SetAllDirty(); } }
        public SDFCorner bottomLeft  { get => m_BottomLeft;  set { m_BottomLeft = value; SetAllDirty(); } }
        public Vector2 skew  { get => m_Skew;  set { m_Skew = value; SetAllDirty(); } }
        public Vector2 taper { get => m_Taper; set { m_Taper = value; SetAllDirty(); } }

        public void SetCornerRadius(float r)
        {
            m_UniformCorners = true;
            m_Uniform = SDFCorner.Round(r);
            SetAllDirty();
        }

        protected override SDFShapeType ShapeType => SDFShapeType.Rectangle;

        // Shear and taper turn the box into an implicit function, so the field
        // needs renormalising for outline / bevel widths to stay correct.
        protected override bool NeedsFieldNormalize =>
            m_Skew != Vector2.zero || m_Taper != Vector2.zero;

        SDFCorner C(int i)
        {
            if (m_UniformCorners) return m_Uniform;
            switch (i)
            {
                case 0: return m_TopRight;
                case 1: return m_TopLeft;
                case 2: return m_BottomLeft;
                default: return m_BottomRight;
            }
        }

        /// <summary>Packs the four corners into the shader's (TR, TL, BL, BR) vectors.</summary>
        void BuildCornerVectors(out Vector4 round, out Vector4 chamfer, out Vector4 stepCut, out Vector4 scoop)
        {
            round = chamfer = stepCut = scoop = Vector4.zero;

            for (int i = 0; i < 4; i++)
            {
                var c = C(i);
                float s = Mathf.Max(0f, c.size);
                switch (c.type)
                {
                    case SDFCornerType.Round:   round[i] = s; break;
                    case SDFCornerType.Chamfer: chamfer[i] = s; break;
                    case SDFCornerType.Step:    stepCut[i] = s; break;
                    case SDFCornerType.Scoop:   scoop[i] = s; break;
                    case SDFCornerType.RoundedChamfer:
                        // A chamfer whose ends are filleted. The fillet is the
                        // round term, the flat is what is left of the cut.
                        round[i]   = s * c.blend;
                        chamfer[i] = s;
                        break;
                }
            }
        }

        protected override void WriteShape(SDFPropertyWriter w)
        {
            BuildCornerVectors(out var round, out var chamfer, out var stepCut, out var scoop);

            bool anyRound   = round.sqrMagnitude   > 0f;
            bool anyChamfer = chamfer.sqrMagnitude > 0f;
            bool anyStep    = stepCut.sqrMagnitude > 0f;
            bool anyScoop   = scoop.sqrMagnitude   > 0f;

            w.Keyword(anyRound,   SDFShaderIDs.KW_CornerRound);
            w.Keyword(anyChamfer, SDFShaderIDs.KW_CornerChamfer);
            w.Keyword(anyStep,    SDFShaderIDs.KW_CornerStep);
            w.Keyword(anyScoop,   SDFShaderIDs.KW_CornerScoop);

            if (anyRound)   w.Vector(SDFShaderIDs.CornerRound, round);
            if (anyChamfer) w.Vector(SDFShaderIDs.CornerChamfer, chamfer);
            if (anyStep)    w.Vector(SDFShaderIDs.CornerStep, stepCut);
            if (anyScoop)   w.Vector(SDFShaderIDs.CornerScoop, scoop);

            bool skewed = m_Skew != Vector2.zero || m_Taper != Vector2.zero;
            w.Keyword(skewed, SDFShaderIDs.KW_RectSkew);
            if (skewed)
            {
                w.Vector(SDFShaderIDs.RectSkew, m_Skew);
                w.Vector(SDFShaderIDs.RectTaper, m_Taper);
            }
        }

        protected override Vector2 ShapeOverhang =>
            new Vector2(Mathf.Abs(m_Skew.x), Mathf.Abs(m_Skew.y));

        protected override float EvaluateDistanceCPU(Vector2 p, Vector2 half)
        {
            BuildCornerVectors(out var round, out var chamfer, out var stepCut, out var scoop);

            if (m_Skew != Vector2.zero)
            {
                p.x -= m_Skew.x * (p.y / Mathf.Max(half.y, 1e-3f));
                p.y -= m_Skew.y * (p.x / Mathf.Max(half.x, 1e-3f));
            }

            float r = SDFMathCPU.PickCorner(p, round);
            float d = SDFMathCPU.RoundedBox(p, half, r);

            float qx = Mathf.Abs(p.x) - half.x;
            float qy = Mathf.Abs(p.y) - half.y;

            float c = SDFMathCPU.PickCorner(p, chamfer);
            if (c > 0f) d = Mathf.Max(d, (qx + qy + c) * 0.70710678f);

            float s = SDFMathCPU.PickCorner(p, stepCut);
            if (s > 0f) d = Mathf.Max(d, s - Mathf.Max(Mathf.Abs(qx), Mathf.Abs(qy)));

            float k = SDFMathCPU.PickCorner(p, scoop);
            if (k > 0f) d = Mathf.Max(d, k - new Vector2(qx, qy).magnitude);

            return d;
        }
    }
}
