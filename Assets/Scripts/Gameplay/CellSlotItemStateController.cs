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
//  • Nothing is written per tile: the shader reads the phase from the sprite's atlas
//    column and an idle seed from the tile's board position (see the header of
//    CellSlotItemShader), so every tile shares the material with no property block
//    and the board batches. The style values (stripes, sway, colour bomb) live on the
//    shared material "Cell Item Icon".
//  • The optional outline is the one per-tile extra: it uses a property block, which
//    takes only that tile out of the batch.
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

        // Stripe, sway and colour-bomb styling live on the shared "Cell Item Icon" material,
        // so every tile batches. Edit them there.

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
        static readonly int SID_OutlineEnabled = Shader.PropertyToID("_OutlineEnabled");
        static readonly int SID_OutlineColor   = Shader.PropertyToID("_OutlineColor");
        static readonly int SID_OutlineWidth   = Shader.PropertyToID("_OutlineWidth");

        // ── Runtime ──────────────────────────────────────────────────────────────
        CellSlotItem         item;
        MaterialPropertyBlock mpb;

        // Tracks last-pushed phase / sprite so we only re-upload when something changes
        MatchItem.Phase       lastPhase = (MatchItem.Phase)(-1);
        Sprite                lastSprite;

        // The scale CellSlotItem set on the icon BEFORE we apply our expansion
        Vector3               iconBaseLocalScale = Vector3.one;



        // ── Lifecycle ─────────────────────────────────────────────────────────────

        void Awake()
        {
            item       = GetComponent<CellSlotItem>();
            mpb        = new MaterialPropertyBlock();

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

            // Bounds and outline only change with the phase or sprite (a shuffle can swap the
            // sprite without changing the phase, so the sprite is tracked too)
            if (phase == lastPhase && icon.sprite == lastSprite) return;
            lastPhase = phase;
            lastSprite = icon.sprite;

            PushOutline();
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

        void PushOutline()
        {
            if (!outlineEnabled)
            {
                if (icon.HasPropertyBlock()) icon.SetPropertyBlock(null);
                return;
            }
            icon.GetPropertyBlock(mpb);
            mpb.SetFloat(SID_OutlineEnabled, 1f);
            mpb.SetColor(SID_OutlineColor,   outlineColor);
            mpb.SetFloat(SID_OutlineWidth,   outlineWidthPx);
            icon.SetPropertyBlock(mpb);
        }

        /// <summary>A pooled tile is about to show a new piece: forget cached state and pick a new seed.</summary>
        public void ResetForReuse()
        {
            lastPhase = (MatchItem.Phase)(-1);
            lastSprite = null;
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
