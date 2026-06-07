using System.Collections.Generic;

using TMPro;

using UnityEngine;
using UnityEngine.UI;

namespace LostOasis
{
    [ExecuteInEditMode]
    public class MultiBubbleProgressBar : MonoBehaviour
    {
        // The current normalised display range [0, 1], driven by currentValue.
        // Read-only externally; set currentValue to drive the bar.
        public float range { get; private set; }

        [Header("Bubbles")]
        public Transform parent;
        public List<Graphic> bubbles;

        [Header("Appearance")]
        public Gradient color;
        public Color inactiveColor;
        public bool useSingleColor;

        [Header("Value")]
        public float min;
        public float max;
        public float currentValue;

        [Header("Smoothing")]
        public bool doSmoothLerp;
        public float blendSpeed;

        [Header("Label")]
        public bool useLabel;
        public TMP_Text label;

        // ── Private state ─────────────────────────────────────────────────

        [SerializeField] private float _previousValue;
        private bool _isLerping;

        // ── Unity messages ────────────────────────────────────────────────

        private void Awake()
        {
            _previousValue = float.NegativeInfinity;   // force a Refresh on first Update

            if (parent != null && (bubbles == null || bubbles.Count == 0))
                bubbles = new List<Graphic>(parent.GetComponentsInChildren<Graphic>());
        }

        private void Update()
        {
            // Refresh when the value changes OR while a smooth lerp is still converging.
            bool valueChanged = !Mathf.Approximately(_previousValue, currentValue);
            if ((valueChanged || _isLerping) && bubbles != null && bubbles.Count > 0)
                Refresh();
        }

        // ── Public API ────────────────────────────────────────────────────

        /// <summary>Sets currentValue from a Slider's OnValueChanged event.</summary>
        public void AcceptSlider(Slider slider) => currentValue = slider.value;

        /// <summary>Sets the bar to a normalised value [0, 1].</summary>
        public void SetNormalized(float normalized) =>
            currentValue = Mathf.Lerp(min, max, Mathf.Clamp01(normalized));

        /// <summary>Sets the bar to a discrete bubble index.</summary>
        public void SetIndex(int index)
        {
            if (bubbles == null || bubbles.Count == 0) return;
            SetNormalized((float)index / bubbles.Count);
        }

        // ── Core refresh ──────────────────────────────────────────────────

        public void Refresh()
        {
            _previousValue = currentValue;

            float targetRange = Mathf.InverseLerp(min, max, currentValue);

            if (doSmoothLerp)
            {
                range = Mathf.Lerp(range, targetRange, Time.deltaTime * blendSpeed);
                _isLerping = !Mathf.Approximately(range, targetRange);
            }
            else
            {
                range = targetRange;
                _isLerping = false;
            }

            float ratio = 1f / bubbles.Count;
            Color singleColor = color.Evaluate(range);

            for (int i = 0; i < bubbles.Count; i++)
            {
                float lowerBound = (i + .5f) * ratio;
                float upperBound = (i + 1.5f) * ratio;
                float slotRange = Mathf.InverseLerp(lowerBound, upperBound, range);

                bubbles[i].color = slotRange > 0f
                    ? (useSingleColor ? singleColor : color.Evaluate(Mathf.Min(upperBound, range)))
                    : inactiveColor;
            }

            if (useLabel && label != null)
                label.text = $"{Mathf.Round(range * 100f)}%";
        }
    }
}