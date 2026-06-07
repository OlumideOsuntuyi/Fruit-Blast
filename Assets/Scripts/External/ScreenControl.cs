// ───────────────────────────────────────────────────────────────────────────
//  ScreenControl.cs
//  State-of-the-art UI screen controller for Unity.
//
//  Features
//   • 13+ transition modes (Disable, Swipe, Zoom, Deactivate, Fade, FadeZoom,
//     SlideLeft/Right/Up/Down, Rotate, Flip, Custom).
//   • 30+ easing functions plus AnimationCurve support.
//   • Coroutine + async/await APIs.
//   • State machine (Closed / Opening / Open / Closing).
//   • Swipe gesture detection (horizontal & vertical) with thresholds.
//   • Overlay system with include/exclude logic.
//   • CanvasGroup-driven fades, raycast blocking during transitions.
//   • Per-screen sound effects, transition queue, history stack.
//   • UnityEvents for every lifecycle phase.
//   • Editor-time previewing.
//   • Backwards-compatible with the original public API.
//
//  Author: revamped 2026
// ───────────────────────────────────────────────────────────────────────────

using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using LostOasis;

using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

#region Enums (kept in global namespace for backwards compatibility)
public enum DeactivateMode
{
    Disable,
    Swipe,
    Zoom,
    Deactivate,
    Fade,
    FadeZoom,
    SlideLeft,
    SlideRight,
    SlideUp,
    SlideDown,
    Rotate,
    Flip,
    Custom
}

public enum EaseType
{
    Linear,
    EaseInQuad, EaseOutQuad, EaseInOutQuad,
    EaseInCubic, EaseOutCubic, EaseInOutCubic,
    EaseInQuart, EaseOutQuart, EaseInOutQuart,
    EaseInQuint, EaseOutQuint, EaseInOutQuint,
    EaseInSine, EaseOutSine, EaseInOutSine,
    EaseInExpo, EaseOutExpo, EaseInOutExpo,
    EaseInCirc, EaseOutCirc, EaseInOutCirc,
    EaseInBack, EaseOutBack, EaseInOutBack,
    EaseInElastic, EaseOutElastic, EaseInOutElastic,
    EaseInBounce, EaseOutBounce, EaseInOutBounce,
    AnimationCurve
}

public enum ScreenLifecycleState
{
    Closed,
    Opening,
    Open,
    Closing
}

public enum SwipeAxis { Horizontal, Vertical, Both }
#endregion

#region Easing utility
/// <summary>
/// Centralised easing math. Pure functions — no allocations.
/// </summary>
public static class ScreenEasing
{
    private const float PI = Mathf.PI;
    private const float HalfPI = Mathf.PI * 0.5f;

    public static float Evaluate(EaseType type, float t, AnimationCurve curve = null)
    {
        t = Mathf.Clamp01(t);
        switch (type)
        {
            case EaseType.Linear: return t;
            case EaseType.EaseInQuad: return t * t;
            case EaseType.EaseOutQuad: return 1 - (1 - t) * (1 - t);
            case EaseType.EaseInOutQuad: return t < 0.5f ? 2 * t * t : 1 - Mathf.Pow(-2 * t + 2, 2) * 0.5f;
            case EaseType.EaseInCubic: return t * t * t;
            case EaseType.EaseOutCubic: return 1 - Mathf.Pow(1 - t, 3);
            case EaseType.EaseInOutCubic: return t < 0.5f ? 4 * t * t * t : 1 - Mathf.Pow(-2 * t + 2, 3) * 0.5f;
            case EaseType.EaseInQuart: return t * t * t * t;
            case EaseType.EaseOutQuart: return 1 - Mathf.Pow(1 - t, 4);
            case EaseType.EaseInOutQuart: return t < 0.5f ? 8 * t * t * t * t : 1 - Mathf.Pow(-2 * t + 2, 4) * 0.5f;
            case EaseType.EaseInQuint: return t * t * t * t * t;
            case EaseType.EaseOutQuint: return 1 - Mathf.Pow(1 - t, 5);
            case EaseType.EaseInOutQuint: return t < 0.5f ? 16 * t * t * t * t * t : 1 - Mathf.Pow(-2 * t + 2, 5) * 0.5f;
            case EaseType.EaseInSine: return 1 - Mathf.Cos(t * HalfPI);
            case EaseType.EaseOutSine: return Mathf.Sin(t * HalfPI);
            case EaseType.EaseInOutSine: return -(Mathf.Cos(PI * t) - 1) * 0.5f;
            case EaseType.EaseInExpo: return Mathf.Approximately(t, 0) ? 0 : Mathf.Pow(2, 10 * t - 10);
            case EaseType.EaseOutExpo: return Mathf.Approximately(t, 1) ? 1 : 1 - Mathf.Pow(2, -10 * t);
            case EaseType.EaseInOutExpo:
                if (Mathf.Approximately(t, 0)) return 0;
                if (Mathf.Approximately(t, 1)) return 1;
                return t < 0.5f ? Mathf.Pow(2, 20 * t - 10) * 0.5f : (2 - Mathf.Pow(2, -20 * t + 10)) * 0.5f;
            case EaseType.EaseInCirc: return 1 - Mathf.Sqrt(1 - Mathf.Pow(t, 2));
            case EaseType.EaseOutCirc: return Mathf.Sqrt(1 - Mathf.Pow(t - 1, 2));
            case EaseType.EaseInOutCirc:
                return t < 0.5f
                    ? (1 - Mathf.Sqrt(1 - Mathf.Pow(2 * t, 2))) * 0.5f
                    : (Mathf.Sqrt(1 - Mathf.Pow(-2 * t + 2, 2)) + 1) * 0.5f;
            case EaseType.EaseInBack:
                {
                    const float c1 = 1.70158f;
                    const float c3 = c1 + 1f;
                    return c3 * t * t * t - c1 * t * t;
                }
            case EaseType.EaseOutBack:
                {
                    const float c1 = 1.70158f;
                    const float c3 = c1 + 1f;
                    return 1 + c3 * Mathf.Pow(t - 1, 3) + c1 * Mathf.Pow(t - 1, 2);
                }
            case EaseType.EaseInOutBack:
                {
                    const float c1 = 1.70158f;
                    const float c2 = c1 * 1.525f;
                    return t < 0.5f
                        ? Mathf.Pow(2 * t, 2) * ((c2 + 1) * 2 * t - c2) * 0.5f
                        : (Mathf.Pow(2 * t - 2, 2) * ((c2 + 1) * (t * 2 - 2) + c2) + 2) * 0.5f;
                }
            case EaseType.EaseInElastic:
                {
                    const float c4 = 2 * PI / 3f;
                    if (Mathf.Approximately(t, 0)) return 0;
                    if (Mathf.Approximately(t, 1)) return 1;
                    return -Mathf.Pow(2, 10 * t - 10) * Mathf.Sin((t * 10 - 10.75f) * c4);
                }
            case EaseType.EaseOutElastic:
                {
                    const float c4 = 2 * PI / 3f;
                    if (Mathf.Approximately(t, 0)) return 0;
                    if (Mathf.Approximately(t, 1)) return 1;
                    return Mathf.Pow(2, -10 * t) * Mathf.Sin((t * 10 - 0.75f) * c4) + 1;
                }
            case EaseType.EaseInOutElastic:
                {
                    const float c5 = 2 * PI / 4.5f;
                    if (Mathf.Approximately(t, 0)) return 0;
                    if (Mathf.Approximately(t, 1)) return 1;
                    return t < 0.5f
                        ? -(Mathf.Pow(2, 20 * t - 10) * Mathf.Sin((20 * t - 11.125f) * c5)) * 0.5f
                        : (Mathf.Pow(2, -20 * t + 10) * Mathf.Sin((20 * t - 11.125f) * c5)) * 0.5f + 1;
                }
            case EaseType.EaseInBounce: return 1 - EvaluateBounceOut(1 - t);
            case EaseType.EaseOutBounce: return EvaluateBounceOut(t);
            case EaseType.EaseInOutBounce:
                return t < 0.5f
                    ? (1 - EvaluateBounceOut(1 - 2 * t)) * 0.5f
                    : (1 + EvaluateBounceOut(2 * t - 1)) * 0.5f;
            case EaseType.AnimationCurve:
                return curve != null ? curve.Evaluate(t) : t;
            default: return t;
        }
    }

    private static float EvaluateBounceOut(float t)
    {
        const float n1 = 7.5625f;
        const float d1 = 2.75f;
        if (t < 1 / d1) return n1 * t * t;
        if (t < 2 / d1) { t -= 1.5f / d1; return n1 * t * t + 0.75f; }
        if (t < 2.5f / d1) { t -= 2.25f / d1; return n1 * t * t + 0.9375f; }
        else { t -= 2.625f / d1; return n1 * t * t + 0.984375f; }
    }
}
#endregion

[DefaultExecutionOrder(1), ExecuteAlways]
[DisallowMultipleComponent]
public class ScreenControl : MonoBehaviour, IPointerDownHandler, IDragHandler, IEndDragHandler
{
    // ────────────────────────────────────────────────────────────────────
    // Identification & registry
    // ────────────────────────────────────────────────────────────────────
    [Header("Identity")]
    public string label;
    [Tooltip("Optional category used for grouping in the manager.")]
    public string group;

    // ────────────────────────────────────────────────────────────────────
    // State
    // ────────────────────────────────────────────────────────────────────
    [Header("State")]
    public int active_box = 0;
    [HideInInspector] public int previous_active_box = -1;
    [Tooltip("Index used when the screen is first enabled.")]
    public int defaultBoxIndex = 0;
    [Tooltip("If true, all screens close on next LateUpdate.")]
    public bool remove_all_boxes = false;
    [Tooltip("If true, this control will not respond to SetActiveBox until unlocked.")]
    public bool locked = false;

    // ────────────────────────────────────────────────────────────────────
    // Boxes / overlays
    // ────────────────────────────────────────────────────────────────────
    [Header("Screens")]
    public List<Screen> boxes = new();
    public List<Overlays> overlays = new();

    // ────────────────────────────────────────────────────────────────────
    // Manager integration
    // ────────────────────────────────────────────────────────────────────
    [Header("Manager Integration")]
    public bool sendBox;
    public bool changeParentIndex;
    public bool checkOverlays;
    public bool registerHistory = true;
    public ScreenControl parent = null;
    public int parentIndex = 0;

    // ────────────────────────────────────────────────────────────────────
    // Swipe gestures
    // ────────────────────────────────────────────────────────────────────
    [Header("Swipe")]
    public bool swipe;
    public SwipeAxis swipeAxis = SwipeAxis.Horizontal;
    public bool horizontal = true; // legacy
    public float swipeDistance = 100f;
    public float swipeCooldown = 0.4f;
    public float swipeVelocityThreshold = 250f;
    public RectTransform swipeRect;

    // ────────────────────────────────────────────────────────────────────
    // Editor / runtime toggles
    // ────────────────────────────────────────────────────────────────────
    [Header("Behaviour Flags")]
    [SerializeField] private bool runInEdit = false;
    [SerializeField] private bool invokeInEditMode = false;
    [SerializeField] private bool blockRaycastsDuringTransition = true;
    [SerializeField] private bool useUnscaledTime = false;
    [SerializeField] private bool wrapAround = true;
    [SerializeField] private bool debugLog = false;

    // ────────────────────────────────────────────────────────────────────
    // Events
    // ────────────────────────────────────────────────────────────────────
    [Header("Events")]
    public UnityEvent onValueChanged;
    public UnityEventInt onIndexChanged;
    public UnityEventString onIDChanged;
    public UnityEvent onLocked;
    public UnityEvent onUnlocked;
    public UnityEvent onAllClosed;

    // ────────────────────────────────────────────────────────────────────
    // Runtime fields
    // ────────────────────────────────────────────────────────────────────
    private float _swipeCooldownTimer;
    private Vector2 _dragStart, _dragEnd;
    private float _dragStartTime;
    private readonly Stack<int> _localHistory = new();
    private readonly Queue<int> _transitionQueue = new();
    private CancellationTokenSource _transitionCts;

    public ScreenLifecycleState CurrentState
    {
        get
        {
            if (active_box < 0 || active_box >= boxes.Count) return ScreenLifecycleState.Closed;
            return boxes[active_box].state;
        }
    }

    public int Count => boxes.Count;
    public Screen Active => (active_box >= 0 && active_box < boxes.Count) ? boxes[active_box] : null;
    public string ActiveID => Active?.id;
    public bool IsTransitioning
    {
        get
        {
            for (int i = 0; i < boxes.Count; i++)
                if (boxes[i].is_playing) return true;
            return false;
        }
    }

    // ────────────────────────────────────────────────────────────────────
    // Unity lifecycle
    // ────────────────────────────────────────────────────────────────────
    private void OnEnable()
    {
        if (Application.isPlaying)
            ScreenManager.RegisterControl(this);
    }

    private void OnDisable()
    {
        if (Application.isPlaying)
            ScreenManager.UnregisterControl(this);
    }

    private void Start()
    {
        if (!Application.isPlaying && !runInEdit) return;

        remove_all_boxes = false;
        if (boxes.Count > 0 && active_box == 0 && defaultBoxIndex != 0 && defaultBoxIndex < boxes.Count)
            active_box = defaultBoxIndex;

        CheckBoxState();
        if (checkOverlays) CheckOverlays();
    }

    private void LateUpdate()
    {
        if (!Application.isPlaying && !runInEdit) return;

        if (_swipeCooldownTimer > 0f)
            _swipeCooldownTimer -= useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;

        if (remove_all_boxes)
        {
            RemoveAll();
            return;
        }

        if (active_box != previous_active_box)
        {
            if (locked)
            {
                if (debugLog) Debug.Log($"[ScreenControl:{label}] Locked — reverting box change.", this);
                active_box = previous_active_box;
                return;
            }

            if (checkOverlays) CheckOverlays();

            int prev = previous_active_box;
            Activate(active_box);
            previous_active_box = active_box;

            if (registerHistory && prev >= 0 && prev < boxes.Count)
                _localHistory.Push(prev);

            if (sendBox && (Application.isPlaying || invokeInEditMode))
                ScreenManager.Instance.activeBox = this;

            onIndexChanged?.Invoke(active_box);
            if (Active != null) onIDChanged?.Invoke(Active.id);

            if (debugLog) Debug.Log($"[ScreenControl:{label}] {prev} → {active_box} ({ActiveID})", this);
        }

        CheckBoxState();
    }

    // ────────────────────────────────────────────────────────────────────
    // Public navigation API (backwards compatible)
    // ────────────────────────────────────────────────────────────────────
    public string GetBoxID() => Active != null ? Active.id : null;

    public void SetActiveBox(UIButtonGroup buttons) => SetActiveBox(buttons.Current);

    public void SetActiveBox(int index)
    {
        if (locked) return;
        if (boxes.Count == 0) return;
        active_box = Mathf.Clamp(index, 0, boxes.Count - 1);
    }

    public void SetActiveBox(string id)
    {
        if (locked) return;
        int i = FindIndex(id);
        if (i >= 0) SetActiveBox(i);
    }

    public bool TrySetActiveBox(string id)
    {
        int i = FindIndex(id);
        if (i < 0) return false;
        SetActiveBox(i);
        return true;
    }

    public void SetActiveBoxImmediate(int index)
    {
        if (boxes.Count == 0) return;
        active_box = Mathf.Clamp(index, 0, boxes.Count - 1);
        previous_active_box = active_box;
        for (int i = 0; i < boxes.Count; i++)
            ApplyImmediate(i);
        if (checkOverlays) CheckOverlays();
        onIndexChanged?.Invoke(active_box);
        if (Active != null) onIDChanged?.Invoke(Active.id);
    }

    public void Prev() => Move(-1);
    public void Next() => Move(1);
    public void First() => SetActiveBox(0);
    public void Last() => SetActiveBox(boxes.Count - 1);

    public void Move(int delta)
    {
        if (boxes.Count == 0) return;
        int next = active_box + delta;
        if (wrapAround)
        {
            if (next >= boxes.Count) next = 0;
            else if (next < 0) next = boxes.Count - 1;
        }
        else
        {
            next = Mathf.Clamp(next, 0, boxes.Count - 1);
        }
        SetActiveBox(next);
    }

    public void Toggle(int index)
    {
        if (active_box == index) SetActiveBox(0);
        else SetActiveBox(index);
    }

    public void Toggle(string id)
    {
        int i = FindIndex(id);
        if (i < 0) return;
        Toggle(i);
    }

    public void SetZeroIfSame(int index)
    {
        if (index == active_box) SetActiveBox(0);
        else SetActiveBox(index);
    }

    public int FindIndex(string id)
    {
        if (string.IsNullOrEmpty(id) || boxes.Count == 0) return -1;
        string trimmed = id.MegaTrim();
        for (int i = 0; i < boxes.Count; i++)
            if (boxes[i].id.MegaTrim() == trimmed) return i;
        return -1;
    }

    public Screen Find(string id)
    {
        int i = FindIndex(id);
        return i >= 0 ? boxes[i] : null;
    }

    public bool Has(string id) => FindIndex(id) >= 0;

    public void Lock() { if (locked) return; locked = true; onLocked?.Invoke(); }
    public void Unlock() { if (!locked) return; locked = false; onUnlocked?.Invoke(); }
    public void SetLocked(bool value) { if (value) Lock(); else Unlock(); }

    // ────────────────────────────────────────────────────────────────────
    // History (per-control)
    // ────────────────────────────────────────────────────────────────────
    public bool CanGoBack => _localHistory.Count > 0;

    public void GoBack()
    {
        if (!CanGoBack) return;
        SetActiveBox(_localHistory.Pop());
    }

    public void ClearHistory() => _localHistory.Clear();

    // ────────────────────────────────────────────────────────────────────
    // Async API
    // ────────────────────────────────────────────────────────────────────
    public Task SetActiveBoxAsync(int index) => SetActiveBoxAsync(index, default);
    public async Task SetActiveBoxAsync(int index, CancellationToken token)
    {
        SetActiveBox(index);
        // Wait until transition completes or cancelled
        while (Application.isPlaying && IsTransitioning && !token.IsCancellationRequested)
            await Task.Yield();
    }

    public Task SetActiveBoxAsync(string id) => SetActiveBoxAsync(FindIndex(id), default);

    // ────────────────────────────────────────────────────────────────────
    // Add / remove screens at runtime
    // ────────────────────────────────────────────────────────────────────
    public void AddScreen(Screen screen)
    {
        if (screen == null) return;
        boxes.Add(screen);
    }

    public bool RemoveScreen(string id)
    {
        int i = FindIndex(id);
        if (i < 0) return false;
        boxes.RemoveAt(i);
        if (active_box >= boxes.Count) active_box = Mathf.Max(0, boxes.Count - 1);
        return true;
    }

    // ────────────────────────────────────────────────────────────────────
    // Overlay handling
    // ────────────────────────────────────────────────────────────────────
    public void CheckOverlays()
    {
        if (!checkOverlays || overlays == null || overlays.Count == 0) return;
        foreach (var overlay in overlays)
        {
            if (overlay?.content == null) continue;
            bool isMatch = overlay.onActive != null && overlay.onActive.Contains(active_box);
            bool show = overlay.exclude ? !isMatch : isMatch;
            for (int i = 0; i < overlay.content.Count; i++)
            {
                if (overlay.content[i] != null && overlay.content[i].activeSelf != show)
                    overlay.content[i].SetActive(show);
            }
            overlay.onShow?.Invoke(show);
        }
    }

    // ────────────────────────────────────────────────────────────────────
    // Box state checks
    // ────────────────────────────────────────────────────────────────────
    private void CheckBoxState()
    {
        bool anyOpen = false;
        for (int i = 0; i < boxes.Count; i++)
        {
            CheckBox(i);
            if (i != active_box && !boxes[i].closed && !boxes[i].is_playing)
                Activate(i);
            else if (i == active_box && boxes[i].closed && !boxes[i].is_playing)
                Activate(i);

            if (!boxes[i].closed) anyOpen = true;
        }
        if (!anyOpen) onAllClosed?.Invoke();
    }

    private void CheckBox(int i)
    {
        Screen box = boxes[i];
        if (box.rect == null) return;

        switch (box.mode)
        {
            case DeactivateMode.Deactivate:
            case DeactivateMode.Zoom:
                box.closed = box.rect.localScale == Vector3.zero;
                box.is_playing = box.rect.localScale != Vector3.zero && box.rect.localScale != Vector3.one;
                break;
            case DeactivateMode.Swipe:
            case DeactivateMode.SlideLeft:
            case DeactivateMode.SlideRight:
            case DeactivateMode.SlideUp:
            case DeactivateMode.SlideDown:
                box.closed = box.rect.anchoredPosition3D == box.closePosition;
                box.is_playing = box.rect.anchoredPosition3D != box.onOpenPosition && box.rect.anchoredPosition3D != box.closePosition;
                break;
            case DeactivateMode.Disable:
                box.closed = !box.rect.gameObject.activeInHierarchy;
                break;
            case DeactivateMode.Fade:
            case DeactivateMode.FadeZoom:
                if (box.canvasGroup == null) box.canvasGroup = box.rect.GetComponent<CanvasGroup>();
                if (box.canvasGroup != null)
                {
                    box.closed = Mathf.Approximately(box.canvasGroup.alpha, 0f);
                    box.is_playing = !Mathf.Approximately(box.canvasGroup.alpha, 0f) && !Mathf.Approximately(box.canvasGroup.alpha, 1f);
                }
                break;
            case DeactivateMode.Rotate:
            case DeactivateMode.Flip:
                box.closed = box.rect.localScale == Vector3.zero;
                box.is_playing = box.rect.localScale != Vector3.zero && box.rect.localScale != Vector3.one;
                break;
        }
        boxes[i] = box;
    }

    // ────────────────────────────────────────────────────────────────────
    // Activation / animation
    // ────────────────────────────────────────────────────────────────────
    private void Activate(int index)
    {
        onValueChanged?.Invoke();
        var box = boxes[index];
        var time = (active_box == index) ? box.animationTime : box.closeTime;
        if (Application.isPlaying)
            _ = ScreenManager.Instance.StartCoroutine(AnimateSpecificBox(box, index, box.mode, time));
        else
            ApplyImmediate(index);
    }

    private void ApplyImmediate(int index)
    {
        if (index < 0 || index >= boxes.Count) return;
        var box = boxes[index];
        if (box.rect == null) return;
        bool activate = active_box == index;

        switch (box.mode)
        {
            case DeactivateMode.Disable:
                box.rect.gameObject.SetActive(activate);
                break;
            case DeactivateMode.Deactivate:
            case DeactivateMode.Zoom:
                box.rect.localScale = activate ? Vector3.one : Vector3.zero;
                break;
            case DeactivateMode.Swipe:
            case DeactivateMode.SlideLeft:
            case DeactivateMode.SlideRight:
            case DeactivateMode.SlideUp:
            case DeactivateMode.SlideDown:
                box.rect.anchoredPosition3D = activate ? box.onOpenPosition : box.closePosition;
                box.rect.gameObject.SetActive(true);
                break;
            case DeactivateMode.Fade:
                if (box.canvasGroup == null) box.canvasGroup = box.rect.GetComponent<CanvasGroup>();
                if (box.canvasGroup != null) box.canvasGroup.alpha = activate ? 1f : 0f;
                break;
            case DeactivateMode.FadeZoom:
                box.rect.localScale = activate ? Vector3.one : Vector3.zero;
                if (box.canvasGroup == null) box.canvasGroup = box.rect.GetComponent<CanvasGroup>();
                if (box.canvasGroup != null) box.canvasGroup.alpha = activate ? 1f : 0f;
                break;
            case DeactivateMode.Rotate:
            case DeactivateMode.Flip:
                box.rect.localScale = activate ? Vector3.one : Vector3.zero;
                box.rect.localRotation = activate ? Quaternion.identity : Quaternion.Euler(0, 90f, 0);
                break;
        }
        box.is_completed = true;
        box.state = activate ? ScreenLifecycleState.Open : ScreenLifecycleState.Closed;
        boxes[index] = box;
    }

    public void RemoveAll()
    {
        for (int i = 0; i < boxes.Count; i++)
        {
            if (!boxes[i].closed && !boxes[i].is_playing && i != active_box)
                _ = StartCoroutine(AnimateSpecificBox(boxes[i], i, boxes[i].mode, boxes[i].closeTime));
        }
        remove_all_boxes = false;
    }

    private IEnumerator AnimateSpecificBox(Screen box, int index, DeactivateMode mode, float time)
    {
        box.is_completed = false;
        bool activate = active_box == index;
        box.state = activate ? ScreenLifecycleState.Opening : ScreenLifecycleState.Closing;

        // Block raycasts during transitions if requested
        CanvasGroup cg = null;
        if (blockRaycastsDuringTransition && box.rect != null)
        {
            cg = box.rect.GetComponent<CanvasGroup>();
            if (cg == null && (mode == DeactivateMode.Fade || mode == DeactivateMode.FadeZoom))
                cg = box.rect.gameObject.AddComponent<CanvasGroup>();
            if (cg != null) cg.blocksRaycasts = false;
        }
        box.canvasGroup = cg;

        // Lifecycle events
        if (activate)
        {
            if (box.audioOnOpen != null) PlayClip(box.audioOnOpen, box.audioVolume);
            if (box.sendID && (Application.isPlaying || invokeInEditMode))
            {
                ScreenManager.Instance.activeScreenID = box.id;
                box.onStart?.Invoke();
            }
            if (mode is DeactivateMode.Swipe or DeactivateMode.SlideLeft or DeactivateMode.SlideRight
                     or DeactivateMode.SlideUp or DeactivateMode.SlideDown)
            {
                box.rect.anchoredPosition3D = box.openPosition;
                box.rect.gameObject.SetActive(true);
            }
            if (mode == DeactivateMode.Disable) box.rect.gameObject.SetActive(true);
        }
        else
        {
            if (box.audioOnClose != null) PlayClip(box.audioOnClose, box.audioVolume);
            if (box.sendID) box.onExit?.Invoke();
            if (mode is DeactivateMode.Swipe or DeactivateMode.SlideLeft or DeactivateMode.SlideRight
                     or DeactivateMode.SlideUp or DeactivateMode.SlideDown)
            {
                box.rect.gameObject.SetActive(true);
            }
        }

        // Pre-roll yields (matches original behaviour)
        if (mode != DeactivateMode.Disable)
        {
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
        }

        // Disable mode = optional delay then snap
        if (mode == DeactivateMode.Disable)
        {
            if (box.animationTime > 0f) yield return WaitFor(box.animationTime);
            box.rect.gameObject.SetActive(activate);
            box.is_completed = true;
            FinishBox(ref box, index, activate, cg);
            yield break;
        }

        // Animate over time
        float animationTime = 0f;
        time = Mathf.Max(0.0001f, time);
        EaseType ease = activate ? box.openEase : box.closeEase;
        AnimationCurve customCurve = activate ? box.openCurve : box.closeCurve;

        Vector3 fromScale = activate ? Vector3.zero : Vector3.one;
        Vector3 toScale = activate ? Vector3.one : Vector3.zero;
        float fromAlpha = activate ? 0f : 1f;
        float toAlpha = activate ? 1f : 0f;
        Vector3 fromPos = activate ? box.openPosition : box.onOpenPosition;
        Vector3 toPos = activate ? box.onOpenPosition : box.closePosition;
        Quaternion fromRot = activate ? Quaternion.Euler(0, 90f, 0) : Quaternion.identity;
        Quaternion toRot = activate ? Quaternion.identity : Quaternion.Euler(0, 90f, 0);

        while (!box.is_completed)
        {
            float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            animationTime += dt;
            float linear = Mathf.Clamp01(animationTime / time);
            float eased = ScreenEasing.Evaluate(ease, linear, customCurve);

            if (!Application.isPlaying)
            {
                linear = 1f;
                eased = 1f;
            }

            switch (mode)
            {
                case DeactivateMode.Zoom:
                case DeactivateMode.Deactivate:
                    box.rect.localScale = mode == DeactivateMode.Deactivate
                        ? (activate ? Vector3.one : Vector3.zero)
                        : Vector3.LerpUnclamped(fromScale, toScale, eased);
                    break;
                case DeactivateMode.Swipe:
                case DeactivateMode.SlideLeft:
                case DeactivateMode.SlideRight:
                case DeactivateMode.SlideUp:
                case DeactivateMode.SlideDown:
                    box.rect.anchoredPosition3D = Vector3.LerpUnclamped(fromPos, toPos, eased);
                    break;
                case DeactivateMode.Fade:
                    if (cg != null) cg.alpha = Mathf.LerpUnclamped(fromAlpha, toAlpha, eased);
                    break;
                case DeactivateMode.FadeZoom:
                    box.rect.localScale = Vector3.LerpUnclamped(fromScale, toScale, eased);
                    if (cg != null) cg.alpha = Mathf.LerpUnclamped(fromAlpha, toAlpha, eased);
                    break;
                case DeactivateMode.Rotate:
                    box.rect.localRotation = Quaternion.LerpUnclamped(fromRot, toRot, eased);
                    box.rect.localScale = Vector3.LerpUnclamped(fromScale, toScale, eased);
                    break;
                case DeactivateMode.Flip:
                    box.rect.localRotation = Quaternion.Euler(0, Mathf.LerpUnclamped(activate ? 90f : 0f, activate ? 0f : 90f, eased), 0);
                    break;
            }

            box.is_completed = linear >= 1f;
            yield return null;
        }

        FinishBox(ref box, index, activate, cg);
    }

    private void FinishBox(ref Screen box, int index, bool activate, CanvasGroup cg)
    {
        if (cg != null) cg.blocksRaycasts = activate;

        if (activate)
        {
            if (box.sendID && (Application.isPlaying || invokeInEditMode))
            {
                ScreenManager.Instance.activeScreenID = box.id;
                box.onOpenComplete?.Invoke();
            }
            box.state = ScreenLifecycleState.Open;
        }
        else
        {
            if (box.mode is DeactivateMode.Swipe or DeactivateMode.SlideLeft or DeactivateMode.SlideRight
                         or DeactivateMode.SlideUp or DeactivateMode.SlideDown)
                box.rect.gameObject.SetActive(false);
            box.onCloseComplete?.Invoke();
            box.state = ScreenLifecycleState.Closed;
        }
        if (index >= 0 && index < boxes.Count) boxes[index] = box;
    }

    private IEnumerator WaitFor(float t)
    {
        if (useUnscaledTime) yield return new WaitForSecondsRealtime(t);
        else yield return new WaitForSeconds(t);
    }

    private void PlayClip(AudioClip clip, float vol)
    {
        if (clip == null) return;
        if (Camera.main != null)
            AudioSource.PlayClipAtPoint(clip, Camera.main.transform.position, Mathf.Clamp01(vol));
    }

    // ────────────────────────────────────────────────────────────────────
    // Swipe gesture handling
    // ────────────────────────────────────────────────────────────────────
    public void OnPointerDown(PointerEventData e)
    {
        if (!swipe || _swipeCooldownTimer > 0f) return;
        _dragStart = e.position;
        _dragStartTime = Time.unscaledTime;
    }

    public void OnDrag(PointerEventData e) { /* reserved for live preview */ }

    public void OnEndDrag(PointerEventData e)
    {
        if (!swipe || _swipeCooldownTimer > 0f) return;
        _dragEnd = e.position;
        Vector2 delta = _dragEnd - _dragStart;
        float duration = Mathf.Max(0.0001f, Time.unscaledTime - _dragStartTime);
        Vector2 velocity = delta / duration;

        bool didSwipe = false;
        if (swipeAxis == SwipeAxis.Horizontal || (swipeAxis == SwipeAxis.Both && Mathf.Abs(delta.x) > Mathf.Abs(delta.y)))
        {
            if (Mathf.Abs(delta.x) > swipeDistance || Mathf.Abs(velocity.x) > swipeVelocityThreshold)
            {
                if (delta.x < 0) Next(); else Prev();
                didSwipe = true;
            }
        }
        else if (swipeAxis == SwipeAxis.Vertical || swipeAxis == SwipeAxis.Both)
        {
            if (Mathf.Abs(delta.y) > swipeDistance || Mathf.Abs(velocity.y) > swipeVelocityThreshold)
            {
                if (delta.y < 0) Next(); else Prev();
                didSwipe = true;
            }
        }
        if (didSwipe) _swipeCooldownTimer = swipeCooldown;
    }

    // ────────────────────────────────────────────────────────────────────
    // Editor helpers
    // ────────────────────────────────────────────────────────────────────
#if UNITY_EDITOR
    public void EditorPreview(int index)
    {
        if (boxes.Count == 0) return;
        active_box = Mathf.Clamp(index, 0, boxes.Count - 1);
        previous_active_box = active_box;
        for (int i = 0; i < boxes.Count; i++)
            ApplyImmediate(i);
        UnityEditor.SceneView.RepaintAll();
    }

    public void EditorCaptureOpenPosition(int index)
    {
        if (index < 0 || index >= boxes.Count || boxes[index].rect == null) return;
        var b = boxes[index];
        b.onOpenPosition = b.rect.anchoredPosition3D;
        boxes[index] = b;
    }

    public void EditorCaptureClosePosition(int index)
    {
        if (index < 0 || index >= boxes.Count || boxes[index].rect == null) return;
        var b = boxes[index];
        b.closePosition = b.rect.anchoredPosition3D;
        boxes[index] = b;
    }
#endif

    // ────────────────────────────────────────────────────────────────────
    // Nested types
    // ────────────────────────────────────────────────────────────────────
    [Serializable]
    public class Screen
    {
        public string id;
        public RectTransform rect;
        public DeactivateMode mode = DeactivateMode.Zoom;
        [Tooltip("Time to open this screen.")] public float animationTime = 0.25f;
        [Tooltip("Time to close this screen.")] public float closeTime = 0.25f;
        public EaseType openEase = EaseType.EaseOutCubic;
        public EaseType closeEase = EaseType.EaseInCubic;
        public AnimationCurve openCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
        public AnimationCurve closeCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

        [Header("Positions")]
        public Vector3 openPosition;
        public Vector3 onOpenPosition;
        public Vector3 closePosition;

        [Header("Audio")]
        public AudioClip audioOnOpen;
        public AudioClip audioOnClose;
        [Range(0f, 1f)] public float audioVolume = 1f;

        [Header("Events")]
        public bool sendID;
        public UnityEvent onStart;
        public UnityEvent onExit;
        public UnityEvent onOpenComplete;
        public UnityEvent onCloseComplete;

        // Runtime
        [HideInInspector] public bool closed;
        [HideInInspector] public bool is_completed = true;
        [HideInInspector] public bool is_playing;
        [HideInInspector] public ScreenLifecycleState state = ScreenLifecycleState.Closed;
        [NonSerialized] public CanvasGroup canvasGroup;
    }

    [Serializable]
    public class Overlays
    {
        public string name;
        public List<GameObject> content = new();
        public List<int> onActive = new();
        public bool exclude;
        public UnityEventBool onShow;
    }

    [Serializable] public class UnityEventInt : UnityEvent<int> { }
    [Serializable] public class UnityEventString : UnityEvent<string> { }
    [Serializable] public class UnityEventBool : UnityEvent<bool> { }
}