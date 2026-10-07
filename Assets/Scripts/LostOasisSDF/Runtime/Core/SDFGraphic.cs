using UnityEngine;
using UnityEngine.UI;

namespace LostOasis.SDF
{
    /// <summary>
    /// Base for every Lost Oasis SDF widget.
    ///
    /// Design notes that matter for mobile:
    ///
    ///  * One shared material per distinct *look*. Size, animation phase and the
    ///    active blend all travel in the vertex stream, so a hundred identically
    ///    styled widgets of different sizes are still one draw call.
    ///  * The mesh is four vertices. Always.
    ///  * Idle animation is evaluated from the shader clock, so it costs nothing
    ///    on the CPU and never dirties the canvas.
    ///  * Every effect is behind a local shader_feature, so a plain rounded rect
    ///    really does compile down to a rounded box distance and one smoothstep.
    ///
    /// NOTE ON FIELD NAMES: Unity flattens serialized field names across the whole
    /// inheritance chain, so a base field called m_Pattern and a derived field
    /// called m_Pattern are the *same slot* and Unity refuses to serialise either.
    /// Every serialized field on this base therefore carries an m_Sdf prefix, and
    /// derived shapes must never use one. Do not remove the prefixes.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    [RequireComponent(typeof(CanvasRenderer))]
    public abstract class SDFGraphic : MaskableGraphic, ICanvasRaycastFilter
    {
        // -------------------------------------------------------------------
        [SerializeField] Sprite m_SdfSprite;

        [SerializeField, Range(0f, 1f)] float m_SdfOpacity = 1f;

        [SerializeField, Range(0.25f, 4f), Tooltip("Width of the analytic antialias band in pixels. 1 is crisp, 1.5 is friendlier on low DPI.")]
        float m_SdfAntiAliasWidth = 1.15f;

        [SerializeField, Tooltip("Uniformly grows (+) or shrinks (-) the silhouette. One subtract in the shader.")]
        float m_SdfExpand;

        [SerializeField, Tooltip("Restricts raycasts to the actual SDF shape instead of the bounding rect.")]
        bool m_SdfShapeRaycast = true;

        [SerializeField] SDFFillSettings      m_SdfFill       = SDFFillSettings.Default;
        [SerializeField] SDFGradientSettings  m_SdfGradient   = SDFGradientSettings.Default;
        [SerializeField] SDFOutlineSettings   m_SdfOutline    = SDFOutlineSettings.Default;
        [SerializeField] SDFBevelSettings     m_SdfBevel      = SDFBevelSettings.Default;
        [SerializeField] SDFShadowSettings    m_SdfShadow     = SDFShadowSettings.Default;
        [SerializeField] SDFHighlightSettings m_SdfHighlights = SDFHighlightSettings.Default;
        [SerializeField] SDFPatternSettings   m_SdfPattern    = SDFPatternSettings.Default;
        [SerializeField] SDFAnimationSettings m_SdfAnimation  = SDFAnimationSettings.Default;
        [SerializeField] SDFWobbleSettings    m_SdfWobble     = SDFWobbleSettings.Default;
        [SerializeField] SDFStitchSettings    m_SdfStitch     = SDFStitchSettings.Default;
        [SerializeField] SDFPrintSettings     m_SdfPrint      = SDFPrintSettings.Default;

        // -------------------------------------------------------------------
        static readonly SDFPropertyWriter s_Writer = new SDFPropertyWriter();

        [System.NonSerialized] Material m_Resolved;
        [System.NonSerialized] long     m_ResolvedHash;
        [System.NonSerialized] bool     m_MaterialDirty = true;
        [System.NonSerialized] bool     m_ChannelsPending;
        [System.NonSerialized] float    m_ActiveWeight;
        [System.NonSerialized] float    m_ActiveTarget;
        [System.NonSerialized] float    m_Phase = -1f;
        [System.NonSerialized] Vector2  m_LastShapeHalf;

        // -------------------------------------------------------------------
        // Public API
        // -------------------------------------------------------------------
        public SDFFillSettings      Fill       { get => m_SdfFill;       set { m_SdfFill = value; SetAllDirty(); } }
        public SDFGradientSettings  Gradient   { get => m_SdfGradient;   set { m_SdfGradient = value; SetAllDirty(); } }
        public SDFOutlineSettings   Outline    { get => m_SdfOutline;    set { m_SdfOutline = value; SetAllDirty(); } }
        public SDFBevelSettings     Bevel      { get => m_SdfBevel;      set { m_SdfBevel = value; SetAllDirty(); } }
        public SDFShadowSettings    Shadow     { get => m_SdfShadow;     set { m_SdfShadow = value; SetAllDirty(); } }
        public SDFHighlightSettings Highlights { get => m_SdfHighlights; set { m_SdfHighlights = value; SetAllDirty(); } }
        public SDFPatternSettings   Pattern    { get => m_SdfPattern;    set { m_SdfPattern = value; SetAllDirty(); } }
        public SDFAnimationSettings Animation  { get => m_SdfAnimation;  set { m_SdfAnimation = value; SetAllDirty(); } }
        public SDFWobbleSettings    Wobble     { get => m_SdfWobble;     set { m_SdfWobble = value; SetAllDirty(); } }
        public SDFStitchSettings    Stitch     { get => m_SdfStitch;     set { m_SdfStitch = value; SetAllDirty(); } }
        public SDFPrintSettings     Print      { get => m_SdfPrint;      set { m_SdfPrint = value; SetAllDirty(); } }

        /// <summary>
        /// Per-graphic seed for the hand-cut wobble and tiled textures, so neighbours differ while
        /// sharing one material. Negative (the default) derives a stable seed from the instance.
        /// </summary>
        public float EdgeSeed { get => m_EdgeSeed; set { m_EdgeSeed = value; SetVerticesDirty(); } }
        [System.NonSerialized] float m_EdgeSeed = -1f;

        public Sprite sprite  { get => m_SdfSprite;  set { m_SdfSprite = value; SetAllDirty(); } }
        public float  Opacity { get => m_SdfOpacity; set { m_SdfOpacity = Mathf.Clamp01(value); SetMaterialDirty(); } }
        public float  Expand  { get => m_SdfExpand;  set { m_SdfExpand = value; SetAllDirty(); } }

        public override Texture mainTexture =>
            m_SdfSprite != null ? m_SdfSprite.texture : (Texture)Texture2D.whiteTexture;

        /// <summary>0 = fully idle, 1 = fully active. Written into the mesh, never into the material.</summary>
        public float ActiveWeight => m_ActiveWeight;

        /// <summary>
        /// Switch between the idle and active animation channels. Costs one
        /// vertex rebuild per frame while blending, then nothing.
        /// </summary>
        public void SetAnimationActive(bool active, bool instant = false)
        {
            m_ActiveTarget = active ? 1f : 0f;

            if (instant || m_SdfAnimation.blendDuration <= 0f || !Application.isPlaying)
            {
                m_ActiveWeight = m_ActiveTarget;
                SDFAnimationDriver.Unregister(this);
                SetVerticesDirty();
                return;
            }

            SDFAnimationDriver.Register(this);
        }

        /// <summary>Called by the driver. Returns false when the blend is finished.</summary>
        internal bool TickActiveBlend(float dt)
        {
            float speed = 1f / Mathf.Max(0.0001f, m_SdfAnimation.blendDuration);
            float next  = Mathf.MoveTowards(m_ActiveWeight, m_ActiveTarget, dt * speed);

            if (Mathf.Abs(next - m_ActiveWeight) > 1e-4f)
            {
                m_ActiveWeight = next;
                SetVerticesDirty();
                return true;
            }

            m_ActiveWeight = m_ActiveTarget;
            SetVerticesDirty();
            return false;
        }

        // -------------------------------------------------------------------
        // Shape contract
        // -------------------------------------------------------------------
        protected abstract SDFShapeType ShapeType { get; }

        /// <summary>Write shape-specific material properties and keywords.</summary>
        protected abstract void WriteShape(SDFPropertyWriter w);

        /// <summary>
        /// How far the silhouette reaches beyond its nominal half size. The
        /// half size is shrunk by this so the whole widget still fits inside its
        /// RectTransform - what you lay out is what you see.
        /// </summary>
        protected virtual Vector2 ShapeOverhang => Vector2.zero;

        /// <summary>True when the shape is an implicit function rather than a true distance field.</summary>
        protected virtual bool NeedsFieldNormalize => false;

        /// <summary>Coarse CPU distance for shape-accurate raycasting. Negative is inside.</summary>
        protected virtual float EvaluateDistanceCPU(Vector2 p, Vector2 half) =>
            SDFMathCPU.RoundedBox(p, half, 0f);

        // -------------------------------------------------------------------
        // Material
        //
        // The resolved material is served through the virtual `material` getter
        // rather than written into Graphic's serialized m_Material field. That
        // keeps the shared cache material out of the scene/prefab data (it would
        // otherwise dirty the scene on every rebuild) and leaves m_Material free
        // to act as an explicit per-instance override if you ever assign one.
        // -------------------------------------------------------------------
        public override Material material
        {
            get
            {
                if (m_Material != null) return m_Material;      // explicit override wins
                EnsureResolved();
                return m_Resolved != null ? m_Resolved : base.material;
            }
            set => base.material = value;
        }

        public override void SetMaterialDirty()
        {
            m_MaterialDirty = true;
            base.SetMaterialDirty();
        }

        public override void SetAllDirty()
        {
            m_MaterialDirty = true;
            base.SetAllDirty();
        }

        protected override void UpdateMaterial()
        {
            EnsureResolved();
            base.UpdateMaterial();
        }

        void EnsureResolved()
        {
            if (!m_MaterialDirty && m_Resolved != null) return;
            m_MaterialDirty = false;
            ResolveMaterial();
        }

        void ResolveMaterial()
        {
            var w = s_Writer;
            w.Begin();

            w.KeywordSet(SDFShaderIDs.ShapeKeywords, (int)ShapeType);
            w.Float(SDFShaderIDs.Opacity, m_SdfOpacity);
            w.Float(SDFShaderIDs.AAWidth, m_SdfAntiAliasWidth);
            w.Float(SDFShaderIDs.ShapeExpand, m_SdfExpand);
            w.Keyword(NeedsFieldNormalize, SDFShaderIDs.KW_FieldNorm);

            WriteShape(w);

            m_SdfFill.WriteTo(w);
            m_SdfGradient.WriteTo(w);
            m_SdfOutline.WriteTo(w);
            m_SdfBevel.WriteTo(w);
            m_SdfShadow.WriteTo(w);
            m_SdfHighlights.WriteTo(w);
            m_SdfPattern.WriteTo(w);
            m_SdfAnimation.WriteTo(w);
            m_SdfWobble.WriteTo(w);
            m_SdfStitch.WriteTo(w);
            m_SdfPrint.WriteTo(w, m_SdfOutline.enabled && m_SdfOutline.width > 0f);

            long h = w.Hash;
            if (h == m_ResolvedHash && m_Resolved != null)
                return;

            var mat = SDFMaterialCache.Resolve(h, w);
            if (mat == null) return;          // shader missing - fall back to UI/Default

            m_Resolved     = mat;
            m_ResolvedHash = h;
        }

        // -------------------------------------------------------------------
        // Lifecycle
        // -------------------------------------------------------------------
        protected override void OnEnable()
        {
            base.OnEnable();
            m_MaterialDirty = true;
            EnsureCanvasChannels();
            SetAllDirty();
        }

        protected override void OnDisable()
        {
            SDFAnimationDriver.Unregister(this);
            base.OnDisable();
        }

        protected override void OnCanvasHierarchyChanged()
        {
            base.OnCanvasHierarchyChanged();
            EnsureCanvasChannels();
        }

        protected override void OnTransformParentChanged()
        {
            base.OnTransformParentChanged();
            EnsureCanvasChannels();
        }

        // -------------------------------------------------------------------
        // Canvas shader channels
        //
        // TexCoord1 carries the half size, TexCoord2 the animation phase and the
        // active blend. Without them the shader is handed a zero size and draws a
        // sub-pixel nothing, which looks exactly like a broken component.
        //
        // The catch: assigning Canvas.additionalShaderChannels re-dirties EVERY
        // graphic on that canvas. Doing that from inside the canvas rebuild loop
        // is what produces
        //     "Trying to add <x> for graphic rebuild while we are already inside
        //      a graphic rebuild loop."
        // for every graphic in the scene, yours and everyone else's. So the write
        // is hard-guarded and deferred to the next safe moment.
        // -------------------------------------------------------------------
        public const AdditionalCanvasShaderChannels RequiredChannels =
            AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2;

        static bool Needs(Canvas c) =>
            c != null && (c.additionalShaderChannels & RequiredChannels) != RequiredChannels;

        public void EnsureCanvasChannels()
        {
            var c = canvas;
            if (c == null) return;

            var root = c.rootCanvas;
            if (!Needs(c) && !(root != null && root != c && Needs(root)))
            {
                m_ChannelsPending = false;
                return;
            }

            if (CanvasUpdateRegistry.IsRebuildingGraphics() ||
                CanvasUpdateRegistry.IsRebuildingLayout())
            {
                if (!m_ChannelsPending)
                {
                    m_ChannelsPending = true;
                    SDFAnimationDriver.RequestCanvasFix(this);
                }
                return;
            }

            Apply(c);
            if (root != null && root != c) Apply(root);
            m_ChannelsPending = false;
        }

        static void Apply(Canvas c)
        {
            if (!Needs(c)) return;

            c.additionalShaderChannels |= RequiredChannels;
#if UNITY_EDITOR
            if (!Application.isPlaying) UnityEditor.EditorUtility.SetDirty(c);
#endif
        }

        /// <summary>True when the canvas is set up to feed this shader.</summary>
        public bool HasRequiredChannels
        {
            get
            {
                var c = canvas;
                if (c == null) return true;
                var root = c.rootCanvas;
                return !Needs(c) && !(root != null && root != c && Needs(root));
            }
        }

        // -------------------------------------------------------------------
        // Mesh
        // -------------------------------------------------------------------
        float TotalPadding =>
            m_SdfAntiAliasWidth + 2f + Mathf.Max(0f, m_SdfExpand) +
            m_SdfOutline.Grow + m_SdfShadow.Padding + m_SdfWobble.Padding + m_SdfPrint.Padding;

        float StablePhase()
        {
            if (m_Phase >= 0f) return m_Phase;
            uint id = unchecked((uint)GetEntityId().GetHashCode());
            id ^= id >> 16; id *= 0x7FEB352Du;
            id ^= id >> 15; id *= 0x846CA68Bu;
            id ^= id >> 16;
            m_Phase = (id & 0xFFFFFF) / (float)0xFFFFFF;
            return m_Phase;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            // Self-healing check. This is inside the rebuild loop, so
            // EnsureCanvasChannels will defer rather than dirty anything here.
            EnsureCanvasChannels();

            vh.Clear();

            Rect r = GetPixelAdjustedRect();
            Vector2 half = r.size * 0.5f;
            Vector2 center = r.center;

            Vector2 shapeHalf = Vector2.Max(half - ShapeOverhang, new Vector2(0.01f, 0.01f));
            m_LastShapeHalf = shapeHalf;

            float pad = TotalPadding;
            Vector2 e = half + new Vector2(pad, pad);

            Color32 c32 = color;
            Vector2 anim = new Vector2(m_SdfAnimation.randomizePhase ? StablePhase() : 0f, m_ActiveWeight);
            float seed = m_EdgeSeed >= 0f ? m_EdgeSeed : StablePhase() * 97f;

            AddVert(vh, center + new Vector2(-e.x, -e.y), new Vector2(-e.x, -e.y), shapeHalf, anim, seed, c32);
            AddVert(vh, center + new Vector2(-e.x,  e.y), new Vector2(-e.x,  e.y), shapeHalf, anim, seed, c32);
            AddVert(vh, center + new Vector2( e.x,  e.y), new Vector2( e.x,  e.y), shapeHalf, anim, seed, c32);
            AddVert(vh, center + new Vector2( e.x, -e.y), new Vector2( e.x, -e.y), shapeHalf, anim, seed, c32);

            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(2, 3, 0);
        }

        static void AddVert(VertexHelper vh, Vector2 pos, Vector2 local, Vector2 half, Vector2 anim, float seed, Color32 c)
        {
            var v = UIVertex.simpleVert;
            v.position = new Vector3(pos.x, pos.y, 0f);
            v.color    = c;
            v.uv0      = new Vector4(local.x, local.y, 0f, 0f);
            v.uv1      = new Vector4(half.x, half.y, seed, 0f);
            v.uv2      = new Vector4(anim.x, anim.y, 0f, 0f);
            vh.AddVert(v);
        }

        // -------------------------------------------------------------------
        // Raycasting against the actual shape
        // -------------------------------------------------------------------
        // MaskableGraphic does not declare this - ICanvasRaycastFilter is implemented
        // directly, the same way Image does it. RectMask2D does its own filtering on
        // its own GameObject, so there is nothing to chain to here.
        public virtual bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
        {
            if (!m_SdfShapeRaycast) return true;

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    rectTransform, screenPoint, eventCamera, out var local))
                return false;

            Rect r = rectTransform.rect;
            Vector2 p = local - r.center;
            Vector2 shapeHalf = m_LastShapeHalf.sqrMagnitude > 0f
                ? m_LastShapeHalf
                : Vector2.Max(r.size * 0.5f - ShapeOverhang, new Vector2(0.01f, 0.01f));

            float d = EvaluateDistanceCPU(p, shapeHalf) - m_SdfExpand - m_SdfOutline.Grow;
            return d <= 0f;
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            m_Phase = -1f;
            EnsureCanvasChannels();
            SetAllDirty();
        }

        protected override void Reset()
        {
            base.Reset();
            m_SdfFill = SDFFillSettings.Default;
            m_SdfGradient = SDFGradientSettings.Default;
            m_SdfOutline = SDFOutlineSettings.Default;
            m_SdfBevel = SDFBevelSettings.Default;
            m_SdfShadow = SDFShadowSettings.Default;
            m_SdfHighlights = SDFHighlightSettings.Default;
            m_SdfPattern = SDFPatternSettings.Default;
            m_SdfAnimation = SDFAnimationSettings.Default;
            m_SdfWobble = SDFWobbleSettings.Default;
            m_SdfStitch = SDFStitchSettings.Default;
            m_SdfPrint = SDFPrintSettings.Default;
            SetAllDirty();
        }
#endif
    }
}
