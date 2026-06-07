using System;
using System.Collections.Generic;

using TLab.UI.SDF;

using TMPro;

using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

[ExecuteInEditMode]
public class ProgressBar : MonoBehaviour
{
    // ─── Enums ───────────────────────────────────────────────────────────────

    public enum FillDirection
    {
        LeftToRight,
        RightToLeft,
        BottomToTop,
        TopToBottom
    }

    // ─── Public fields ────────────────────────────────────────────────────────

    public float range { get; private set; }

    [Header("Target")]
    public Graphic bubble;

    [Header("Fill Settings")]
    public FillDirection fillDirection = FillDirection.LeftToRight;
    public Gradient color;

    [Header("Value Range")]
    public float min;
    public float max;
    public float currentValue;

    [Header("Label")]
    public TMP_Text label;
    public bool useLabel;

    [Header("Smoothing")]
    public float blendSpeed;
    public bool doSmoothLerp;

    [Header("Events")]
    [Tooltip("Fired once when the bar reaches exactly zero (currentValue <= min).")]
    public UnityEvent onZero;
    [Tooltip("Fired once when the bar rises above zero after having been zero.")]
    public UnityEvent onNotZero;

    // ─── Private fields ───────────────────────────────────────────────────────

    private float previousValue;
    private float newrange;
    private bool wasZero;

    // ─── Unity lifecycle ──────────────────────────────────────────────────────

    private void Awake()
    {
        previousValue = -1;
    }

    private void Update()
    {
        bool valueChanged = previousValue != currentValue;
        bool lerpInProgress = doSmoothLerp && range != newrange;

        if (!valueChanged && !lerpInProgress) return;

        previousValue = currentValue;
        newrange = Mathf.InverseLerp(min, max, currentValue);
        range = doSmoothLerp
            ? Mathf.Lerp(range, newrange, Time.deltaTime * blendSpeed)
            : newrange;

        if (bubble)
            ApplyToBubble(range);

        if (useLabel && label)
            label.text = $"{Mathf.Round(range * 100)}%";

        // ── Edge-triggered zero / not-zero callbacks ──────────────────────────
        bool isZero = currentValue <= min;
        if (isZero && !wasZero)
        {
            wasZero = true;
            onZero?.Invoke();
        }
        else if (!isZero && wasZero)
        {
            wasZero = false;
            onNotZero?.Invoke();
        }
    }

    public void SetMinMax(float min, float max)
    {
        this.min = min;
        this.max = max;
    }

    // ─── Helpers ──────────────────────────────────────────────────────────────

    private void ApplyToBubble(float t)
    {
        bubble.color = color.Evaluate(t);          // tint on all types

        if (bubble is Image img)
            ApplyImageFill(img, t);
        else if (bubble is SDFCircle circle)
            ApplySDFCircleFill(circle, t);
        else if (bubble is SDFQuad quad)
            ApplySDFQuadFill(quad, t);
        else if (bubble is SDFArc arc)
            ApplySDFArcFill(arc, t);
    }

    // ── Image ─────────────────────────────────────────────────────────────────

    private void ApplyImageFill(Image img, float t)
    {
        img.type = Image.Type.Filled;

        switch (fillDirection)
        {
            case FillDirection.LeftToRight:
                img.fillMethod = Image.FillMethod.Horizontal;
                img.fillOrigin = (int)Image.OriginHorizontal.Left;
                break;

            case FillDirection.RightToLeft:
                img.fillMethod = Image.FillMethod.Horizontal;
                img.fillOrigin = (int)Image.OriginHorizontal.Right;
                break;

            case FillDirection.BottomToTop:
                img.fillMethod = Image.FillMethod.Vertical;
                img.fillOrigin = (int)Image.OriginVertical.Bottom;
                break;

            case FillDirection.TopToBottom:
                img.fillMethod = Image.FillMethod.Vertical;
                img.fillOrigin = (int)Image.OriginVertical.Top;
                break;
        }

        img.fillAmount = t;
    }

    // ── SDFCircle ─────────────────────────────────────────────────────────────

    private void ApplySDFCircleFill(SDFCircle circle, float t)
    {
        // SDFCircle doesn't have a directional fill model —
        // drive fillAmount if exposed, otherwise fall through silently.
        circle.fillColor = color.Evaluate(t);
#if UNITY_EDITOR
        // Future: map t → radius scale or arc angle if the SDF API exposes it.
#endif
    }

    // ── SDFQuad ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Resizes the SDFQuad's RectTransform by adjusting anchors from the
    /// chosen direction, keeping offsetMin/Max at zero so it stays pixel-perfect.
    /// </summary>
    private void ApplySDFQuadFill(SDFQuad quad, float t)
    {
        //quad.fillColor = color.Evaluate(t);

        var rect = quad.rectTransform;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        switch (fillDirection)
        {
            // grow right  →  left edge fixed at 0, right edge moves
            case FillDirection.LeftToRight:
                rect.anchorMin = new Vector2(0f, 0f);
                rect.anchorMax = new Vector2(t, 1f);
                rect.pivot = new Vector2(0f, 0.5f);
                break;

            // grow left   →  right edge fixed at 1, left edge moves
            case FillDirection.RightToLeft:
                rect.anchorMin = new Vector2(1f - t, 0f);
                rect.anchorMax = new Vector2(1f, 1f);
                rect.pivot = new Vector2(1f, 0.5f);
                break;

            // grow up     →  bottom edge fixed at 0, top edge moves
            case FillDirection.BottomToTop:
                rect.anchorMin = new Vector2(0f, 0f);
                rect.anchorMax = new Vector2(1f, t);
                rect.pivot = new Vector2(0.5f, 0f);
                break;

            // grow down   →  top edge fixed at 1, bottom edge moves
            case FillDirection.TopToBottom:
                rect.anchorMin = new Vector2(0f, 1f - t);
                rect.anchorMax = new Vector2(1f, 1f);
                rect.pivot = new Vector2(0.5f, 1f);
                break;
        }
    }

    // ── SDFArc ────────────────────────────────────────────────────────────────

    private void ApplySDFArcFill(SDFArc arc, float t)
    {
        arc.fillAmount = t;
        arc.fillColor = color.Evaluate(t);
    }

    // ─── Public API ───────────────────────────────────────────────────────────

    /// <summary>Sets currentValue directly, clamped to [min, max].</summary>
    public void Set(float value)
    {
        currentValue = Mathf.Clamp(value, min, max);
    }

    /// <summary>Snap the bar back to zero without waiting for the next Update.</summary>
    public void Zero()
    {
        currentValue = min;
        previousValue = float.MinValue;   // force next Update to re-evaluate
        newrange = -1f;
        wasZero = false;            // reset so onZero fires on next Update
    }
}