// ─────────────────────────────────────────────────────────────────────────────
//  CellSlotItemStateController
//  Drives all per-phase shader properties and icon animations for a CellSlotItem.
//
//  SETUP
//  ─────
//  1. Add this component to the same GameObject as CellSlotItem.
//  2. Assign the icon SpriteRenderer in the Inspector (or leave null — it will be
//     found automatically from children on Awake).
//  3. Assign the FruitBlast/CellSlotItem shader material to the icon.
//  4. CellSlotItem.Set(Slot) calls Refresh() at its end, so phase and sprite
//     changes (specials forming, targets, shuffles) always reach the shader.
//
//  DESIGN NOTES
//  ────────────
//  • All animation runs on the GPU via _Time — no per-frame CPU uploads.
//  • Properties are written once per phase/sprite change using MaterialPropertyBlock,
//    so tiles share the same Material instance. (A property block does stop Unity
//    batching the tiles together; see the FruitArt README for the batching notes.)
//  • The sway offset is randomised per-tile on Awake, making every tile on the
//    board sway independently (no synchronised "wave" effect).
//  • Bounds are expanded slightly for phases that use outline or UV-warp effects
//    so the sprite renderer doesn't cull the extra pixels.
//  • On bomb pop the icon is detached and handed to BombIconPop (a self-contained
//    component) so the explosion animation finishes even after CellSlotItem's own
//    GameObject is destroyed.
// ─────────────────────────────────────────────────────────────────────────────

using System.Collections;
using FruitBlast.Effects;
using UnityEngine;

namespace FruitBlast
{
    [RequireComponent(typeof(CellSlotItem))]
    [DisallowMultipleComponent]
    public sealed class CellSlotItemStateController : MonoBehaviour
    {
        // ── Inspector ────────────────────────────────────────────────────────────

        [Header("References")]
        [Tooltip("Icon SpriteRenderer. Auto-detected from children if left null.")]
        [SerializeField] private SpriteRenderer icon;

        [Header("Outline")]
        [SerializeField] private bool  outlineEnabled  = false;
        [SerializeField] private Color outlineColor    = Color.white;
        [Tooltip("Outline thickness in texels (pixels). 2–4 works well for most sprites.")]
        [SerializeField] [Range(1f, 8f)] private float outlineWidthPx = 3f;

        [Header("Stripes")]
        [Tooltip("Number of white stripe lines.")]
        [SerializeField] [Range(2, 20)]       private int   stripeCount = 6;
        [Tooltip("Stripe band width in UV space.")]
        [SerializeField] [Range(0.01f, 0.4f)] private float stripeWidth = 0.08f;
        [SerializeField] [Range(0f, 1f)]      private float stripeAlpha = 0.75f;

        [Header("Sway")]
        [Tooltip("Maximum horizontal displacement in local units.")]
        [SerializeField] [Range(0f, 0.06f)]   private float swayAmount  = 0.018f;
        [SerializeField] [Range(0f, 3f)]      private float swaySpeed   = 1.2f;

        [Header("Color Bomb")]
        [SerializeField] [Range(0f,  0.15f)]  private float wiggleStrength = 0.045f;
        [SerializeField] [Range(1f,  8f)]     private float wiggleSpeed    = 3.5f;
        [SerializeField] [Range(10f, 120f)]   private float glitterDensity = 45f;
        [SerializeField] [Range(0f,  0.3f)]   private float pulseAmount    = 0.09f;
        [SerializeField] [Range(0.5f, 5f)]    private float pulseSpeed     = 2.2f;

        [Header("Bomb Pop Explosion")]
        [Tooltip("Peak scale multiplier at the apex of the explosion.")]
        [SerializeField] [Range(1.2f, 3.5f)]  private float bombPopPeakScale = 2.1f;
        [Tooltip("Total duration of the expand-then-collapse animation in seconds.")]
        [SerializeField] [Range(0.08f, 0.5f)] private float bombPopDuration  = 0.22f;

        [Header("Bounds Expansion")]
        [Tooltip("Scale multiplier added on top of the icon's authored size when outline "
               + "or colorbomb effects would otherwise exceed the sprite mesh boundary.")]
        [SerializeField] [Range(1f, 1.4f)]    private float boundsExpansion  = 1.1f;

        // ── Shader property IDs (cached once at class load) ──────────────────────
        static readonly int SID_Phase          = Shader.PropertyToID("_Phase");
        static readonly int SID_StripeCount    = Shader.PropertyToID("_StripeCount");
        static readonly int SID_StripeWidth    = Shader.PropertyToID("_StripeWidth");
        static readonly int SID_StripeAlpha    = Shader.PropertyToID("_StripeAlpha");
        static readonly int SID_WiggleStrength = Shader.PropertyToID("_WiggleStrength");
        static readonly int SID_WiggleSpeed    = Shader.PropertyToID("_WiggleSpeed");
        static readonly int SID_GlitterDensity = Shader.PropertyToID("_GlitterDensity");
        static readonly int SID_PulseAmount    = Shader.PropertyToID("_PulseAmount");
        static readonly int SID_PulseSpeed     = Shader.PropertyToID("_PulseSpeed");
        static readonly int SID_OutlineEnabled = Shader.PropertyToID("_OutlineEnabled");
        static readonly int SID_OutlineColor   = Shader.PropertyToID("_OutlineColor");
        static readonly int SID_OutlineWidth   = Shader.PropertyToID("_OutlineWidth");
        static readonly int SID_SwayAmount     = Shader.PropertyToID("_SwayAmount");
        static readonly int SID_SwaySpeed      = Shader.PropertyToID("_SwaySpeed");
        static readonly int SID_SwayOffset     = Shader.PropertyToID("_SwayOffset");
        static readonly int SID_SpriteUV       = Shader.PropertyToID("_SpriteUV");

        // ── Runtime ──────────────────────────────────────────────────────────────
        CellSlotItem         item;
        MaterialPropertyBlock mpb;

        // Tracks last-pushed phase / sprite so we only re-upload when something changes
        MatchItem.Phase       lastPhase = (MatchItem.Phase)(-1);
        Sprite                lastSprite;

        // The scale CellSlotItem set on the icon BEFORE we apply our expansion
        Vector3               iconBaseLocalScale = Vector3.one;

        // Per-tile random sway seed; randomised in Awake so each tile is unique
        float                 swayOffset;

        // ── Lifecycle ─────────────────────────────────────────────────────────────

        void Awake()
        {
            item       = GetComponent<CellSlotItem>();
            mpb        = new MaterialPropertyBlock();
            swayOffset = Random.Range(0f, 100f);

            // Auto-find icon if not wired up in the Inspector
            if (icon == null)
                icon = item.GetComponentInChildren<SpriteRenderer>();

            if (icon != null)
                iconBaseLocalScale = icon.transform.localScale;
        }

        void Start()
        {
            item.Popped += HandlePopped;
            Refresh();    // push initial state in case Set() was already called
        }

        void OnDestroy()
        {
            if (item != null)
                item.Popped -= HandlePopped;
        }

        // ── Public API ────────────────────────────────────────────────────────────

        /// <summary>
        /// Re-reads the live slot's phase and uploads all shader properties.
        /// Call this at the end of <c>CellSlotItem.Set()</c>.
        /// </summary>
        public void Refresh()
        {
            if (item?.slot == null) return;
            Refresh(item.slot.phase);
        }

        /// <summary>Force-refresh with an explicit phase (e.g. for preview / editor tools).</summary>
        public void Refresh(MatchItem.Phase phase)
        {
            if (icon == null) return;

            // Snapshot the scale that CellSlotItem just wrote via ApplyScale()
            // so our bounds expansion is layered on top of it, not instead of it.
            iconBaseLocalScale = icon.transform.localScale;

            // Only re-push if something actually changed (a shuffle can swap the sprite
            // without changing the phase, so the sprite is tracked too)
            bool outlineChanged = false;    // set to true if you cache outline state too
            if (phase == lastPhase && icon.sprite == lastSprite && !outlineChanged) return;
            lastPhase = phase;
            lastSprite = icon.sprite;

            PushShaderProperties(phase);
            UpdateBounds(phase);
        }

        /// <summary>Enable or disable the outline at runtime.</summary>
        /// <param name="enabled">Turn outline on or off.</param>
        /// <param name="color">Optional new outline colour.</param>
        /// <param name="widthPx">Optional new outline width in texels.</param>
        public void SetOutline(bool enabled, Color? color = null, float? widthPx = null)
        {
            outlineEnabled = enabled;
            if (color.HasValue)   outlineColor   = color.Value;
            if (widthPx.HasValue) outlineWidthPx = widthPx.Value;
            lastPhase = (MatchItem.Phase)(-1);   // force full re-push
            Refresh();
        }

        // ── Shader upload ─────────────────────────────────────────────────────────

        void PushShaderProperties(MatchItem.Phase phase)
        {
            icon.GetPropertyBlock(mpb);

            mpb.SetFloat(SID_Phase,          PhaseIndex(phase));
            mpb.SetFloat(SID_StripeCount,    stripeCount);
            mpb.SetFloat(SID_StripeWidth,    stripeWidth);
            mpb.SetFloat(SID_StripeAlpha,    stripeAlpha);
            mpb.SetFloat(SID_WiggleStrength, wiggleStrength);
            mpb.SetFloat(SID_WiggleSpeed,    wiggleSpeed);
            mpb.SetFloat(SID_GlitterDensity, glitterDensity);
            mpb.SetFloat(SID_PulseAmount,    pulseAmount);
            mpb.SetFloat(SID_PulseSpeed,     pulseSpeed);
            mpb.SetFloat(SID_OutlineEnabled, outlineEnabled ? 1f : 0f);
            mpb.SetColor(SID_OutlineColor,   outlineColor);
            mpb.SetFloat(SID_OutlineWidth,   outlineWidthPx);
            mpb.SetFloat(SID_SwayAmount,     swayAmount);
            mpb.SetFloat(SID_SwaySpeed,      swaySpeed);
            mpb.SetFloat(SID_SwayOffset,     swayOffset);
            mpb.SetVector(SID_SpriteUV,      SpriteUVRect(icon.sprite));

            icon.SetPropertyBlock(mpb);
        }

        /// <summary>
        /// (uvMin.x, uvMin.y, 1/uvSize.x, 1/uvSize.y) of the sprite inside its texture, so the
        /// shader can work in 0..1 coordinates local to this tile's art.
        /// </summary>
        static Vector4 SpriteUVRect(Sprite sp)
        {
            if (sp == null || sp.texture == null) return Vector4.zero;
            if (!sp.packed || sp.packingMode == SpritePackingMode.Rectangle)
            {
                Rect r = sp.textureRect;
                float w = sp.texture.width, h = sp.texture.height;
                return new Vector4(r.x / w, r.y / h, w / Mathf.Max(1f, r.width), h / Mathf.Max(1f, r.height));
            }
            // tightly packed atlas sprite: fall back to the bounds of its mesh UVs
            var uv = sp.uv;
            Vector2 min = uv[0], max = uv[0];
            for (int i = 1; i < uv.Length; i++) { min = Vector2.Min(min, uv[i]); max = Vector2.Max(max, uv[i]); }
            Vector2 size = Vector2.Max(max - min, new Vector2(1e-5f, 1e-5f));
            return new Vector4(min.x, min.y, 1f / size.x, 1f / size.y);
        }

        /// <summary>
        /// Maps <see cref="MatchItem.Phase"/> to the integer the shader expects.
        /// Target and locked get their own looks (6, 7); breakable_* map to 0 (normal).
        /// </summary>
        static float PhaseIndex(MatchItem.Phase p) => p switch
        {
            MatchItem.Phase.normal            => 0f,
            MatchItem.Phase.horizontalStriped => 1f,
            MatchItem.Phase.verticalStriped   => 2f,
            MatchItem.Phase.bomb              => 3f,
            MatchItem.Phase.search            => 4f,
            MatchItem.Phase.colorbomb         => 5f,
            MatchItem.Phase.target            => 6f,
            MatchItem.Phase.locked            => 7f,
            _                                 => 0f   // breakable_x
        };

        // ── Bounds expansion ──────────────────────────────────────────────────────

        /// <summary>
        /// Scales the icon up slightly so outline samples and colorbomb UV warp
        /// don't get clipped at the sprite mesh boundary.
        /// </summary>
        void UpdateBounds(MatchItem.Phase phase)
        {
            if (icon == null) return;

            bool needsExpansion = outlineEnabled
                               || phase == MatchItem.Phase.colorbomb;

            float factor = needsExpansion ? boundsExpansion : 1f;
            icon.transform.localScale = iconBaseLocalScale * factor;
        }

        // ── Bomb pop explosion ────────────────────────────────────────────────────

        void HandlePopped(PopContext ctx)
        {
            if (ctx.phase != MatchItem.Phase.bomb) return;
            if (icon == null) return;

            // Capture world-space transform before detaching.
            Vector3 worldPos   = icon.transform.position;
            Vector3 worldScale = icon.transform.lossyScale;

            // Detach the icon so it survives CellSlotItem's Destroy call.
            icon.transform.SetParent(null, worldPositionStays: true);
            icon.transform.localScale = worldScale;

            // Render above everything else during the explosion.
            icon.sortingOrder += 20;

            // Hand off the animation to BombIconPop — it lives on the icon GameObject
            // and is fully self-contained, so it keeps running after this component
            // (and its parent) are destroyed.
            var anim = icon.gameObject.AddComponent<BombIconPop>();
            anim.Play(bombPopPeakScale, bombPopDuration);
            //Destroy(icon, .5f);

            // Null the reference so UpdateBounds / Refresh don't touch the detached icon.
            icon = null;
        }
    }

    [DisallowMultipleComponent]
    internal sealed class BombIconPop : MonoBehaviour
    {
        public void Play(float peakScale, float duration)
            => StartCoroutine(Animate(peakScale, duration));

        IEnumerator Animate(float peakScale, float duration)
        {
            // Read scale directly — ClampMagnitude treats scale as a vector magnitude
            // which is semantically wrong and can silently squash non-uniform scales.
            Vector3 startScale = transform.localScale;

            // ── Phase 1: Explode outward (30 % of duration) ──────────────────────
            float expandDur = duration * 0.30f;
            float t = 0f;
            while (t < expandDur)
            {
                t += Time.deltaTime;
                // Clamp01 prevents n > 1 on the overshoot frame.
                // Without this, (1 - n) goes negative and Mathf.Pow returns NaN
                // for fractional exponents, poisoning the scale vector.
                float n = Mathf.Clamp01(t / Mathf.Max(expandDur, float.Epsilon));
                float s = 1f + (peakScale - 1f) * (1f - Mathf.Pow(1f - n, 2.2f));
                transform.localScale = startScale * s;
                yield return null;
            }

            // ── Phase 2: Collapse inward (70 % of duration) ──────────────────────
            float collapseDur = duration * 0.70f;
            Vector3 peakScaleVec = startScale * peakScale;
            t = 0f;
            while (t < collapseDur)
            {
                t += Time.deltaTime;
                // Same Clamp01 fix — fractional Pow of a negative base is NaN in C#.
                float n = Mathf.Clamp01(t / Mathf.Max(collapseDur, float.Epsilon));
                float s = Mathf.Pow(1f - n, 0.65f);
                transform.localScale = peakScaleVec * s;
                yield return null;
            }

            Destroy(gameObject);
        }
    }

}
