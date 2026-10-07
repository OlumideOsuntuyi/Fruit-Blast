using TMPro;

using UnityEngine;

namespace FruitBlast.UI.Farm
{
    /// <summary>
    /// Keeps a text inside its box with padding to spare. The size the text is given (at creation
    /// or later through <c>fontSize</c>) is its design size; when the words don't fit the box at that
    /// size, minus the padding, the text steps down until they do, never below
    /// <see cref="MinScale"/> of the design size. A box that may grow (speech notes) first grows
    /// toward <see cref="growTo"/> and only then shrinks its text.
    /// <para>Every text made by <see cref="FarmUi.Text"/> carries one, so all farm UI fits.</para>
    /// </summary>
    [AddComponentMenu("")]
    [RequireComponent(typeof(TextMeshProUGUI))]
    public sealed class FarmTextFit : MonoBehaviour
    {
        /// <summary>The smallest the text may get, as a fraction of its design size.</summary>
        public const float MinScale = 0.55f;
        const float MinPoints = 14f;

        /// <summary>Inner padding in canvas units; negative picks one from the design size.</summary>
        public float padX = -1f, padY = -1f;

        /// <summary>When set, this box grows in height (up to <see cref="growTo"/>) before the text shrinks.</summary>
        public RectTransform growBox;
        public float growFrom, growTo;

        TextMeshProUGUI t;
        float design = -1f, applied = -1f;
        string lastText;
        Vector2 lastSize;
        bool dirty = true;

        public static FarmTextFit For(TextMeshProUGUI text)
        {
            var fit = text.GetComponent<FarmTextFit>();
            return fit != null ? fit : text.gameObject.AddComponent<FarmTextFit>();
        }

        /// <summary>Lets <paramref name="box"/> grow from its current height up to <paramref name="maxHeight"/> to fit the text.</summary>
        public FarmTextFit Grow(RectTransform box, float maxHeight)
        {
            growBox = box;
            growFrom = box.sizeDelta.y;
            growTo = Mathf.Max(growFrom, maxHeight);
            dirty = true;
            return this;
        }

        void OnEnable()
        {
            t = GetComponent<TextMeshProUGUI>();
            dirty = true;
        }

        void OnRectTransformDimensionsChange() => dirty = true;

        void LateUpdate()
        {
            if (t == null) return;
            if (!Mathf.Approximately(t.fontSize, applied)) { design = t.fontSize; dirty = true; }
            if (!ReferenceEquals(t.text, lastText)) { lastText = t.text; dirty = true; }
            var size = t.rectTransform.rect.size;
            if (size != lastSize) { lastSize = size; dirty = true; }
            if (dirty) Fit();
        }

        /// <summary>Re-fits now (after changing the text from code that needs the final size this frame).</summary>
        public void Fit()
        {
            dirty = false;
            if (t == null) t = GetComponent<TextMeshProUGUI>();
            if (design <= 0f) design = t.fontSize;
            float px = padX >= 0f ? padX : Mathf.Clamp(design * 0.3f, 6f, 28f);
            float py = padY >= 0f ? padY : Mathf.Clamp(design * 0.12f, 2f, 12f);
            t.margin = new Vector4(px, py, px, py);
            t.enableAutoSizing = false;

            string text = t.text;
            var rect = t.rectTransform.rect;
            if (string.IsNullOrEmpty(text) || rect.width <= 1f || rect.height <= 1f)
            {
                Apply(design);
                return;
            }

            bool wraps = t.textWrappingMode != TextWrappingModes.NoWrap;
            float w = rect.width - 2f * px;
            float h = rect.height - 2f * py;

            if (growBox != null && wraps)
            {
                // grow the box (the text is stretched inside it) before giving up any type size
                var sd = growBox.sizeDelta;
                float hBase = h - (sd.y - growFrom);   // the text's height with the box at its design size
                float need = Preferred(text, design, w).y;
                float extra = Mathf.Clamp(need - hBase, 0f, growTo - growFrom);
                if (!Mathf.Approximately(sd.y, growFrom + extra)) growBox.sizeDelta = new Vector2(sd.x, growFrom + extra);
                h = hBase + extra;
            }

            float min = Mathf.Min(design, Mathf.Max(MinPoints, design * MinScale));
            float best = design;
            if (!Fits(text, design, w, h, wraps))
            {
                // binary search the largest size that fits
                float lo = min, hi = design;
                for (int i = 0; i < 8; i++)
                {
                    float mid = (lo + hi) * 0.5f;
                    if (Fits(text, mid, w, h, wraps)) lo = mid; else hi = mid;
                }
                best = Mathf.Floor(lo);
            }
            Apply(best);
            t.overflowMode = best <= min + 0.5f && !Fits(text, best, w, h, wraps) ? TextOverflowModes.Ellipsis : TextOverflowModes.Overflow;
        }

        void Apply(float size)
        {
            applied = size;
            t.fontSize = size;
        }

        Vector2 Preferred(string text, float size, float width)
        {
            // measured without margins: the padding is already taken off the width and height
            float keep = t.fontSize;
            var margin = t.margin;
            t.margin = Vector4.zero;
            t.fontSize = size;
            var v = t.GetPreferredValues(text, t.textWrappingMode == TextWrappingModes.NoWrap ? 0f : width, 0f);
            t.fontSize = keep;
            t.margin = margin;
            return v;
        }

        bool Fits(string text, float size, float w, float h, bool _)
        {
            var p = Preferred(text, size, w);
            return p.y <= h + 0.5f && p.x <= w + 0.5f;
        }
    }
}
