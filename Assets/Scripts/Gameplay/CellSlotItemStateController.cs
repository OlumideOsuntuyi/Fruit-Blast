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
//  4. Add ONE line at the very end of CellSlotItem.Set(Slot):
//
//       GetComponent<CellSlotItemStateController>()?.Refresh();
//
//     That's the only required change to CellSlotItem.
//
//  DESIGN NOTES
//  ────────────
//  • All animation runs on the GPU via _Time — no per-frame CPU uploads.
//  • Properties are written once per phase change using MaterialPropertyBlock,
//    so tiles share the same Material instance (zero extra draw calls / batching).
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

        // ── Runtime ──────────────────────────────────────────────────────────────
        CellSlotItem         item;
        MaterialPropertyBlock mpb;

        // Tracks last-pushed phase so we only re-upload when something changes
        MatchItem.Phase       lastPhase = (MatchItem.Phase)(-1);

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

            // Only re-push if something actually changed
            bool outlineChanged = false;    // set to true if you cache outline state too
            if (phase == lastPhase && !outlineChanged) return;
            lastPhase = phase;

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

            icon.SetPropertyBlock(mpb);
        }

        /// <summary>
        /// Maps <see cref="MatchItem.Phase"/> to the integer the shader expects.
        /// Phases after <c>colorbomb</c> (target, locked, breakable_*) map to 0
        /// (normal) — the shader ignores them as requested.
        /// </summary>
        static float PhaseIndex(MatchItem.Phase p) => p switch
        {
            MatchItem.Phase.normal            => 0f,
            MatchItem.Phase.horizontalStriped => 1f,
            MatchItem.Phase.verticalStriped   => 2f,
            MatchItem.Phase.bomb              => 3f,
            MatchItem.Phase.search            => 4f,
            MatchItem.Phase.colorbomb         => 5f,
            _                                 => 0f   // target / locked / breakable_x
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
            // var anim = icon.gameObject.AddComponent<BombIconPop>();
            //anim.Play(bombPopPeakScale, bombPopDuration);
            Destroy(gameObject, .5f);

            // Null the reference so UpdateBounds / Refresh don't touch the detached icon.
            icon = null;
        }
    }

    // ─────────────────────────────────────────────────────────────────────────────
    //  BombIconPop  (internal — lives in the same file / assembly)
    //
    //  Self-contained explosion animation for a detached icon sprite.
    //  Added dynamically by CellSlotItemStateController; destroys the entire
    //  icon GameObject when the animation completes.
    // ─────────────────────────────────────────────────────────────────────────────

    [DisallowMultipleComponent]
    internal sealed class BombIconPop : MonoBehaviour
    {
        /// <summary>Start the explosion. Call once immediately after AddComponent.</summary>
        /// <param name="peakScale">Scale multiplier at the apex (e.g. 2.1).</param>
        /// <param name="duration">Total animation duration in seconds.</param>
        public void Play(float peakScale, float duration)
            => StartCoroutine(Animate(peakScale, duration));

        IEnumerator Animate(float peakScale, float duration)
        {
            Vector3 startScale = Vector3.ClampMagnitude(transform.localScale, 1);

            // ── Phase 1: Explode outward (30 % of duration) ─────────────────
            float expandDur = duration * 0.30f;
            float t = 0f;
            while (t < expandDur)
            {
                t += Time.deltaTime;
                float n = t / Mathf.Max(expandDur, float.Epsilon);
                // Fast ease-out: punchy start, settles at peak
                float s = 1f + (peakScale - 1f) * (1f - Mathf.Pow(1f - n, 2.2f));
                transform.localScale = startScale * s;
                yield return null;
            }

            // ── Phase 2: Collapse inward (70 % of duration) ──────────────────
            float collapseDur = duration * 0.70f;
            Vector3 peakScaleVec = startScale * peakScale;
            t = 0f;
            while (t < collapseDur)
            {
                t += Time.deltaTime;
                float n = t / collapseDur;
                // Power-law decay — quick initial shrink, brief linger near zero
                float s = Mathf.Pow(1f - n, 0.65f);
                transform.localScale = peakScaleVec * Mathf.Max(s, 0f);
                yield return null;
            }

            // Destroy the icon's entire GameObject (SpriteRenderer + this component)
            Destroy(gameObject);
        }
    }
}
