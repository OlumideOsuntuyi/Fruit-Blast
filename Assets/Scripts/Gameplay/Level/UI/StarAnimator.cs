using System.Collections;

using UnityEngine;

namespace FruitBlast.Effects
{
    /// <summary>
    /// Per-star animation controller.
    ///
    /// Animations
    /// ──────────────────────────────────────────────────
    ///  Fill-in   — Star scales from zero with an optional bounce curve.
    ///              Drives StarGraphic.fillAlpha so the empty state is truly invisible.
    ///  Glow burst — Flares the glow channel on fill, then decays.
    ///  Idle pulse — Continuous gentle scale oscillation while filled.
    ///  Idle rotation — Continuous slow spin while filled.
    ///
    /// Setup
    /// ──────────────────────────────────────────────────
    ///  Attach this component to the same GameObject as <see cref="StarGraphic"/>.
    ///  <see cref="Stars"/> calls <see cref="AnimateFill"/>, <see cref="SetEmpty"/>,
    ///  and <see cref="SetFilled"/> automatically.
    /// </summary>
    [RequireComponent(typeof(StarGraphic))]
    [AddComponentMenu("FruitBlast/Effects/Star Animator")]
    public class StarAnimator : MonoBehaviour
    {
        // ─────────────────────────────────────── Fill ────────────────────────────────────────

        [Header("Fill Animation")]

        [Tooltip("Animate this star when it becomes earned. Disable for instant reveal.")]
        public bool animateFill = true;

        [Tooltip("Total duration of the scale-in animation in seconds.")]
        [Min(0.05f)]
        public float fillDuration = 0.32f;

        [Tooltip("Scale curve over normalised fill time. " +
                 "Try an overshoot curve (e.g., key at t=0.8→1.1, t=1→1) for a bounce feel.")]
        public AnimationCurve fillScaleCurve = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 3f),
            new Keyframe(0.7f, 1.15f),
            new Keyframe(1f, 1f, -1f, 0f));

        // ─────────────────────────────────────── Glow burst ──────────────────────────────────

        [Header("Glow Burst (triggers on fill)")]

        [Tooltip("Flash the glow when the star is earned. Requires showGlow on StarGraphic.")]
        public bool glowBurstOnFill = true;

        [Min(0.05f)]
        public float glowBurstDuration = 0.55f;

        [Tooltip("Glow multiplier curve over normalised burst time. " +
                 "Typically 0→peak→0 (fire-and-fade).")]
        public AnimationCurve glowBurstCurve = new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.15f, 1f),
            new Keyframe(1f, 0f));

        // ─────────────────────────────────────── Idle pulse ──────────────────────────────────

        [Header("Idle Pulse")]

        [Tooltip("Continuously pulse the scale while filled.")]
        public bool idlePulse = true;

        [Tooltip("Pulse oscillation frequency in cycles per second.")]
        [Min(0.01f)]
        public float pulseFrequency = 0.85f;

        [Tooltip("Scale amplitude of the pulse (±fraction of base scale).")]
        [Range(0f, 0.25f)]
        public float pulseAmplitude = 0.06f;

        [Tooltip("Per-star phase offset (seconds) so stars don't all pulse in sync.")]
        public float pulsePhaseOffset = 0f;

        // ─────────────────────────────────────── Idle rotation ───────────────────────────────

        [Header("Idle Rotation")]

        [Tooltip("Slowly spin the star while filled.")]
        public bool idleRotation = false;

        [Tooltip("Rotation speed in degrees per second (positive = counter-clockwise).")]
        public float rotationSpeed = 18f;

        [Tooltip("Randomise the spin direction per star at Awake.")]
        public bool randomiseDirection = true;

        // ─────────────────────────────────────── Internals ───────────────────────────────────

        [SerializeField] private StarGraphic _star;
        private Vector3 _baseScale;
        private Coroutine _fillRoutine;
        private Coroutine _pulseRoutine;
        private Coroutine _glowRoutine;
        private bool _isFilled;
        private float _rotDir;
        private float _pulseTime;

        // ─────────────────────────────────────── Lifecycle ───────────────────────────────────

        private void Awake()
        {
            if (_star) return;

            _star = GetComponent<StarGraphic>();
            _baseScale = transform.localScale;
            _rotDir = (randomiseDirection && Random.value < 0.5f) ? -1f : 1f;
            _pulseTime = pulsePhaseOffset;
        }

        private void OnEnable()
        {
            if(!_star)
            {
                Awake();
            }
            if (idlePulse)
                _pulseRoutine = StartCoroutine(PulseRoutine());
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            _pulseRoutine = _glowRoutine = _fillRoutine = null;
            // Restore baseline so the star isn't left mid-animation
            transform.localScale = _baseScale;
        }

        private void Update()
        {
            if (_isFilled && idleRotation)
                transform.Rotate(0f, 0f, rotationSpeed * _rotDir * Time.deltaTime);
        }

        // ─────────────────────────────────────── Public API ──────────────────────────────────

        /// <summary>
        /// Animate this star into its earned state after an optional delay.
        /// </summary>
        /// <param name="delay">Seconds to wait before the animation starts.</param>
        public void AnimateFill(float delay = 0f)
        {
            if (_fillRoutine != null) StopCoroutine(_fillRoutine);
            _fillRoutine = Gameplay.Instance.StartCoroutine(FillRoutine(delay));
        }

        /// <summary>
        /// Instantly place this star in its empty (unearned) state.
        /// No animation plays; call this before showing the results screen.
        /// </summary>
        public void SetEmpty()
        {
            StopAllActiveRoutines();
            _isFilled = false;

            transform.localScale = Vector3.zero;
            _star.fillAlpha = 0f;
            _star.glowAlpha = 0f;
            _star.shadowAlpha = 0f;
            _star.Refresh();

            // Restart pulse so it's ready when the star later fills in
            if (idlePulse && isActiveAndEnabled)
                _pulseRoutine = Gameplay.Instance.StartCoroutine(PulseRoutine());
        }

        /// <summary>
        /// Instantly place this star in its filled (earned) state.
        /// No animation plays.
        /// </summary>
        public void SetFilled()
        {
            StopAllActiveRoutines();
            _isFilled = true;

            transform.localScale = _baseScale;
            _star.fillAlpha = 1f;
            _star.glowAlpha = 1f;
            _star.shadowAlpha = 1f;
            _star.Refresh();

            if (idlePulse && isActiveAndEnabled)
                _pulseRoutine = Gameplay.Instance.StartCoroutine(PulseRoutine());
        }

        // ─────────────────────────────────────── Coroutines ──────────────────────────────────

        private IEnumerator FillRoutine(float delay)
        {
            if (delay > 0f)
                yield return new WaitForSeconds(delay);

            _isFilled = true;

            if (glowBurstOnFill && _star.showGlow)
            {
                if (_glowRoutine != null) StopCoroutine(_glowRoutine);
                _glowRoutine = Gameplay.Instance.StartCoroutine(GlowBurstRoutine());
            }

            if (!animateFill)
            {
                // Instant snap
                transform.localScale = _baseScale;
                _star.fillAlpha = 1f;
                _star.shadowAlpha = 1f;
                _star.Refresh();
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < fillDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / fillDuration);
                float scale = fillScaleCurve.Evaluate(t);

                // Apply scale — idle pulse adjusts on top of this once done
                transform.localScale = _baseScale * scale;
                _star.fillAlpha = Mathf.Min(t * 3f, 1f); // alpha reaches 1 at t ≈ 0.33
                _star.shadowAlpha = _star.fillAlpha;
                _star.Refresh();

                yield return null;
            }

            // Land exactly on final values
            transform.localScale = _baseScale;
            _star.fillAlpha = 1f;
            _star.shadowAlpha = 1f;
            _star.Refresh();
        }

        private IEnumerator GlowBurstRoutine()
        {
            float elapsed = 0f;
            while (elapsed < glowBurstDuration)
            {
                elapsed += Time.deltaTime;
                _star.glowAlpha = glowBurstCurve.Evaluate(elapsed / glowBurstDuration);
                _star.Refresh();
                yield return null;
            }

            _star.glowAlpha = 0f;
            _star.Refresh();
            _glowRoutine = null;
        }

        private IEnumerator PulseRoutine()
        {
            while (true)
            {
                _pulseTime += Time.deltaTime;

                if (_isFilled)
                {
                    float pulse = 1f + Mathf.Sin(_pulseTime * pulseFrequency * Mathf.PI * 2f)
                                     * pulseAmplitude;
                    transform.localScale = _baseScale * pulse;
                }

                yield return null;
            }
        }

        // ─────────────────────────────────────── Helpers ─────────────────────────────────────

        private void StopAllActiveRoutines()
        {
            if (_fillRoutine != null) { StopCoroutine(_fillRoutine); _fillRoutine = null; }
            if (_glowRoutine != null) { StopCoroutine(_glowRoutine); _glowRoutine = null; }
            if (_pulseRoutine != null) { StopCoroutine(_pulseRoutine); _pulseRoutine = null; }
        }
    }
}