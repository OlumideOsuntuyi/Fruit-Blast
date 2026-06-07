using System;

using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Manages canvas resolution snapping, orientation detection, UI size scaling,
/// and runtime orientation locking. Attach to the same GameObject as your CanvasScaler.
///
/// In the Editor, an optional Preview Override lets you simulate any resolution and
/// orientation without changing your actual device or Game View manually.
/// </summary>
[RequireComponent(typeof(CanvasScaler))]
public class CanvasScalingSystem : MonoBehaviour
{
    // ─────────────────────────────────────────────────────────────
    //  Enums & Structs
    // ─────────────────────────────────────────────────────────────

    public enum SupportedResolution { R720p, R1080p, R1440p, R2160p }
    public enum OrientationMode { Auto, LandscapeOnly, PortraitOnly }

    [Serializable]
    public struct ResolutionPreset
    {
        public SupportedResolution resolution;
        public Vector2 landscapeSize;   // e.g. 1920×1080
        public Vector2 portraitSize;    // e.g. 1080×1920

        public Vector2 GetSize(bool portrait) => portrait ? portraitSize : landscapeSize;
    }

    // ─────────────────────────────────────────────────────────────
    //  Inspector Fields
    // ─────────────────────────────────────────────────────────────

    [Header("Resolution Presets")]
    [SerializeField]
    private ResolutionPreset[] resolutionPresets = new ResolutionPreset[]
    {
        new ResolutionPreset { resolution = SupportedResolution.R720p,  landscapeSize = new Vector2(1280, 720),  portraitSize = new Vector2(720,  1280) },
        new ResolutionPreset { resolution = SupportedResolution.R1080p, landscapeSize = new Vector2(1920, 1080), portraitSize = new Vector2(1080, 1920) },
        new ResolutionPreset { resolution = SupportedResolution.R1440p, landscapeSize = new Vector2(2560, 1440), portraitSize = new Vector2(1440, 2560) },
        new ResolutionPreset { resolution = SupportedResolution.R2160p, landscapeSize = new Vector2(3840, 2160), portraitSize = new Vector2(2160, 3840) },
    };

    [Header("UI Size Slider")]
    [Tooltip("0 = match width  |  0.5 = balanced  |  1 = match height")]
    [SerializeField, Range(0f, 1f)] private float uiSizeMatchValue = 0.5f;
    [SerializeField] private Slider uiSizeSlider;

    [Header("Orientation")]
    [SerializeField] private OrientationMode orientationMode = OrientationMode.Auto;

    [Header("PlayerPrefs Keys")]
    [SerializeField] private string prefKeyUIScale = "UIScale";
    [SerializeField] private string prefKeyOrientation = "OrientationMode";

    [Header("Callbacks")]
    public UnityEvent<Vector2> OnResolutionChanged;
    public UnityEvent<bool> OnOrientationChanged;       // true = portrait
    public UnityEvent<SupportedResolution> OnSnappedResolutionChanged;
    public UnityEvent<float> OnUIScaleChanged;
    public UnityEvent<OrientationMode> OnOrientationModeChanged;
    /// <summary>Fired once on Awake — wire to your settings slider's SetValueWithoutNotify.</summary>
    public UnityEvent<float> OnAwakeUIScaleLoaded;

    /// <summary>
    /// Fires whenever the active preset index changes, including on Start.
    /// Value is the index into resolutionPresets[] of the currently active preset.
    /// </summary>
    public UnityEvent<int> OnCurrentSelectedPreset;

    /// <summary>
    /// Fires whenever auto-snap mode is entered or exited, including on Start.
    /// True  = auto-snapping (SelectBestResolution).
    /// False = manually pinned (SelectScalerResolutionFromPreset).
    /// </summary>
    public UnityEvent<bool> OnIsDefaultSelected;

    // ─────────────────────────────────────────────────────────────
    //  Editor Preview Override  (compiled out in builds)
    // ─────────────────────────────────────────────────────────────

#if UNITY_EDITOR
    // Written by CanvasScalingSystemEditor; read by runtime resolve helpers.
    [NonSerialized] public bool EditorPreviewEnabled = false;
    [NonSerialized] public int EditorPreviewWidth = 1920;
    [NonSerialized] public int EditorPreviewHeight = 1080;
    [NonSerialized] public bool EditorPreviewPortrait = false;
#endif

    // ─────────────────────────────────────────────────────────────
    //  Private State
    // ─────────────────────────────────────────────────────────────

    private CanvasScaler _scaler;
    private Vector2 _lastScreenSize;
    private bool _lastPortrait;
    private SupportedResolution _currentSnappedResolution;

    /// <summary>
    /// -1  = auto (snap to nearest).
    /// ≥ 0 = manually pinned preset index into resolutionPresets[].
    /// </summary>
    private int _manualPresetIndex = -1;
    private bool _isDefaultSelected = true;   // true while in auto-snap mode

    // ─────────────────────────────────────────────────────────────
    //  Unity Lifecycle
    // ─────────────────────────────────────────────────────────────

    private void Awake()
    {
        _scaler = GetComponent<CanvasScaler>();
        _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;

        LoadPrefs();

        _lastScreenSize = new Vector2(Screen.width, Screen.height);
        _lastPortrait = ResolveIsPortrait();

        ApplyOrientationLock(orientationMode);
        RefreshScaler(forceRefresh: true);

        OnAwakeUIScaleLoaded?.Invoke(uiSizeMatchValue);

        // Broadcast initial preset selection state so GUI can initialise correctly.
        BroadcastSelectionState();

        HookSlider();
    }

    private void OnDestroy() => UnhookSlider();

    private void Update()
    {
#if UNITY_EDITOR
        if (EditorPreviewEnabled)
        {
            // Virtual screen — keep scaler in sync without the change-detection path.
            RefreshScaler(forceRefresh: false);
            return;
        }
#endif
        var currentSize = new Vector2(Screen.width, Screen.height);
        bool currentPortrait = ResolveIsPortrait();

        bool sizeChanged = currentSize != _lastScreenSize;
        bool orientationChanged = currentPortrait != _lastPortrait;

        if (sizeChanged || orientationChanged)
        {
            _lastScreenSize = currentSize;

            if (orientationChanged)
            {
                _lastPortrait = currentPortrait;
                OnOrientationChanged?.Invoke(currentPortrait);
            }

            RefreshScaler(forceRefresh: false);
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  Core Refresh
    // ─────────────────────────────────────────────────────────────

    private void RefreshScaler(bool forceRefresh)
    {
        int w = ResolveScreenWidth();
        int h = ResolveScreenHeight();
        bool portrait = ResolveIsPortrait();

        // Manual pin takes priority; otherwise snap to nearest.
        ResolutionPreset best = (_manualPresetIndex >= 0 && _manualPresetIndex < resolutionPresets.Length)
            ? resolutionPresets[_manualPresetIndex]
            : FindNearestPreset(w, h);

        bool resolutionChanged = forceRefresh || best.resolution != _currentSnappedResolution;

        _currentSnappedResolution = best.resolution;
        Vector2 refSize = best.GetSize(portrait);
        _scaler.referenceResolution = refSize;
        _scaler.matchWidthOrHeight = uiSizeMatchValue;

        if (resolutionChanged)
        {
            OnSnappedResolutionChanged?.Invoke(_currentSnappedResolution);
            OnResolutionChanged?.Invoke(refSize);
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  Screen Resolution Helpers  (device vs. editor override)
    // ─────────────────────────────────────────────────────────────

    private int ResolveScreenWidth()
    {
#if UNITY_EDITOR
        if (EditorPreviewEnabled)
            return EditorPreviewPortrait ? EditorPreviewHeight : EditorPreviewWidth;
#endif
        return Screen.width;
    }

    private int ResolveScreenHeight()
    {
#if UNITY_EDITOR
        if (EditorPreviewEnabled)
            return EditorPreviewPortrait ? EditorPreviewWidth : EditorPreviewHeight;
#endif
        return Screen.height;
    }

    private bool ResolveIsPortrait()
    {
#if UNITY_EDITOR
        if (EditorPreviewEnabled) return EditorPreviewPortrait;
#endif
        return Screen.height > Screen.width;
    }

    // ─────────────────────────────────────────────────────────────
    //  Nearest Preset Logic
    // ─────────────────────────────────────────────────────────────

    private ResolutionPreset FindNearestPreset(int screenW, int screenH)
        => resolutionPresets[FindNearestPresetIndex(screenW, screenH)];

    private int FindNearestPresetIndex(int screenW, int screenH)
    {
        int longEdge = Mathf.Max(screenW, screenH);
        int bestIndex = 0;
        int bestDiff = int.MaxValue;

        for (int i = 0; i < resolutionPresets.Length; i++)
        {
            int presetLong = (int)Mathf.Max(resolutionPresets[i].landscapeSize.x, resolutionPresets[i].landscapeSize.y);
            int diff = Mathf.Abs(longEdge - presetLong);
            if (diff < bestDiff) { bestDiff = diff; bestIndex = i; }
        }

        return bestIndex;
    }

    // ─────────────────────────────────────────────────────────────
    //  UI Size Slider
    // ─────────────────────────────────────────────────────────────

    private void HookSlider()
    {
        if (uiSizeSlider == null) return;
        uiSizeSlider.minValue = 0f;
        uiSizeSlider.maxValue = 1f;
        uiSizeSlider.value = uiSizeMatchValue;
        uiSizeSlider.onValueChanged.AddListener(OnSliderChanged);
    }

    private void UnhookSlider()
    {
        if (uiSizeSlider == null) return;
        uiSizeSlider.onValueChanged.RemoveListener(OnSliderChanged);
    }

    private void OnSliderChanged(float value) => SetUIScale(value);

    /// <summary>Set UI scale (0–1). Syncs slider, saves PlayerPrefs, fires callback.</summary>
    public void SetUIScale(float value)
    {
        value = Mathf.Clamp01(value);
        uiSizeMatchValue = value;
        _scaler.matchWidthOrHeight = value;

        if (uiSizeSlider != null && !Mathf.Approximately(uiSizeSlider.value, value))
            uiSizeSlider.SetValueWithoutNotify(value);

        PlayerPrefs.SetFloat(prefKeyUIScale, value);
        PlayerPrefs.Save();
        OnUIScaleChanged?.Invoke(value);
    }

    // ─────────────────────────────────────────────────────────────
    //  Orientation
    // ─────────────────────────────────────────────────────────────

    /// <summary>Change orientation mode at runtime. Saves to PlayerPrefs.</summary>
    public void SetOrientationMode(OrientationMode mode)
    {
        orientationMode = mode;
        ApplyOrientationLock(mode);
        PlayerPrefs.SetInt(prefKeyOrientation, (int)mode);
        PlayerPrefs.Save();
        OnOrientationModeChanged?.Invoke(mode);
        RefreshScaler(forceRefresh: true);
    }

    /// <summary>Int overload — useful for UI dropdowns.</summary>
    public void SetOrientationMode(int modeIndex) => SetOrientationMode((OrientationMode)modeIndex);

    private void ApplyOrientationLock(OrientationMode mode)
    {
        switch (mode)
        {
            case OrientationMode.LandscapeOnly:
                Screen.orientation = ScreenOrientation.LandscapeLeft;
                break;
            case OrientationMode.PortraitOnly:
                Screen.orientation = ScreenOrientation.Portrait;
                break;
            default:
                Screen.orientation = ScreenOrientation.AutoRotation;
                Screen.autorotateToLandscapeLeft = true;
                Screen.autorotateToLandscapeRight = true;
                Screen.autorotateToPortrait = true;
                Screen.autorotateToPortraitUpsideDown = false;
                break;
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  Preset Selection
    // ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Manually pin the canvas scaler to a specific preset by its index in
    /// resolutionPresets[].  Disables auto-snapping until SelectBestResolution()
    /// is called.  Fires OnCurrentSelectedPreset and OnIsDefaultSelected.
    /// </summary>
    public void SelectScalerResolutionFromPreset(int index)
    {
        if (index < 0 || index >= resolutionPresets.Length)
        {
            Debug.LogWarning($"[CanvasScalingSystem] SelectScalerResolutionFromPreset: index {index} is out of range.");
            return;
        }

        bool wasDefault = _isDefaultSelected;
        int previousIndex = CurrentPresetIndex;

        _manualPresetIndex = index;
        _isDefaultSelected = false;

        RefreshScaler(forceRefresh: true);

        // Broadcast if anything changed (always true when coming from auto mode)
        if (wasDefault || previousIndex != index)
            BroadcastSelectionState();
    }

    /// <summary>
    /// Return to automatic resolution snapping (nearest preset to device resolution).
    /// Fires OnCurrentSelectedPreset and OnIsDefaultSelected.
    /// </summary>
    public void SelectBestResolution()
    {
        bool wasDefault = _isDefaultSelected;
        int previousIndex = CurrentPresetIndex;

        _manualPresetIndex = -1;
        _isDefaultSelected = true;

        RefreshScaler(forceRefresh: true);

        if (!wasDefault || previousIndex != CurrentPresetIndex)
            BroadcastSelectionState();
    }

    /// <summary>
    /// Fire both selection events with the current state.
    /// Called on Awake and after any selection change.
    /// </summary>
    private void BroadcastSelectionState()
    {
        OnIsDefaultSelected?.Invoke(_isDefaultSelected);
        OnCurrentSelectedPreset?.Invoke(CurrentPresetIndex);
    }

    // ─────────────────────────────────────────────────────────────
    //  Editor Bridge
    // ─────────────────────────────────────────────────────────────

#if UNITY_EDITOR
    /// <summary>Called by the custom editor whenever preview settings change.</summary>
    public void Editor_ForceRefresh() => RefreshScaler(forceRefresh: true);
#endif

    // ─────────────────────────────────────────────────────────────
    //  Persistence
    // ─────────────────────────────────────────────────────────────

    private void LoadPrefs()
    {
        uiSizeMatchValue = PlayerPrefs.GetFloat(prefKeyUIScale, 0.5f);
        orientationMode = (OrientationMode)PlayerPrefs.GetInt(prefKeyOrientation, (int)OrientationMode.Auto);
    }

    // ─────────────────────────────────────────────────────────────
    //  Public Query API
    // ─────────────────────────────────────────────────────────────

    public SupportedResolution CurrentSnappedResolution => _currentSnappedResolution;
    public OrientationMode CurrentOrientationMode => orientationMode;
    public bool IsCurrentlyPortrait => ResolveIsPortrait();
    public float CurrentUIScale => uiSizeMatchValue;
    public Vector2 CurrentReferenceResolution => _scaler != null ? _scaler.referenceResolution : Vector2.zero;

    /// <summary>
    /// Index of the currently active preset in resolutionPresets[].
    /// In auto mode this reflects whichever preset was last snapped to.
    /// </summary>
    public int CurrentPresetIndex => _manualPresetIndex >= 0 ? _manualPresetIndex : FindNearestPresetIndex(ResolveScreenWidth(), ResolveScreenHeight());

    /// <summary>True when running in auto-snap mode (SelectBestResolution).</summary>
    public bool IsDefaultSelected => _isDefaultSelected;

    /// <summary>Exposed so the editor can read preset labels/sizes.</summary>
    public ResolutionPreset[] ResolutionPresets => resolutionPresets;
}