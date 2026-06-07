using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Optional runtime debug overlay — attach to any GameObject to display the
/// current state of CanvasScalingSystem in a small on-screen panel.
/// Wire up the Text fields in the Inspector, or leave them null to skip.
/// </summary>
public class CanvasScalingDebugOverlay : MonoBehaviour
{
    [Header("Reference")]
    [SerializeField] private CanvasScalingSystem scalingSystem;

    [Header("Display Texts (optional)")]
    [SerializeField] private Text txtResolution;
    [SerializeField] private Text txtSnapped;
    [SerializeField] private Text txtOrientation;
    [SerializeField] private Text txtUIScale;
    [SerializeField] private Text txtScreenSize;

    [Header("Orientation Buttons (optional)")]
    [SerializeField] private Button btnAuto;
    [SerializeField] private Button btnLandscape;
    [SerializeField] private Button btnPortrait;

    private void Awake()
    {
        if (scalingSystem == null)
            scalingSystem = FindObjectOfType<CanvasScalingSystem>();

        if (scalingSystem == null)
        {
            Debug.LogWarning("[CanvasScalingDebugOverlay] No CanvasScalingSystem found.");
            return;
        }

        // Subscribe to callbacks
        scalingSystem.OnResolutionChanged.AddListener(OnResolutionChanged);
        scalingSystem.OnSnappedResolutionChanged.AddListener(OnSnappedChanged);
        scalingSystem.OnOrientationChanged.AddListener(OnOrientationChanged);
        scalingSystem.OnUIScaleChanged.AddListener(OnUIScaleChanged);
        scalingSystem.OnAwakeUIScaleLoaded.AddListener(OnUIScaleChanged);

        // Wire orientation buttons
        btnAuto?.onClick.AddListener(()      => scalingSystem.SetOrientationMode(CanvasScalingSystem.OrientationMode.Auto));
        btnLandscape?.onClick.AddListener(() => scalingSystem.SetOrientationMode(CanvasScalingSystem.OrientationMode.LandscapeOnly));
        btnPortrait?.onClick.AddListener(()  => scalingSystem.SetOrientationMode(CanvasScalingSystem.OrientationMode.PortraitOnly));

        // Initial refresh
        RefreshAll();
    }

    private void OnDestroy()
    {
        if (scalingSystem == null) return;
        scalingSystem.OnResolutionChanged.RemoveListener(OnResolutionChanged);
        scalingSystem.OnSnappedResolutionChanged.RemoveListener(OnSnappedChanged);
        scalingSystem.OnOrientationChanged.RemoveListener(OnOrientationChanged);
        scalingSystem.OnUIScaleChanged.RemoveListener(OnUIScaleChanged);
        scalingSystem.OnAwakeUIScaleLoaded.RemoveListener(OnUIScaleChanged);
    }

    // ─── Callbacks ───────────────────────────────────────────────

    private void OnResolutionChanged(Vector2 refSize)
    {
        if (txtResolution != null)
            txtResolution.text = $"Ref: {(int)refSize.x}×{(int)refSize.y}";
    }

    private void OnSnappedChanged(CanvasScalingSystem.SupportedResolution res)
    {
        if (txtSnapped != null)
            txtSnapped.text = $"Preset: {res}";
    }

    private void OnOrientationChanged(bool portrait)
    {
        if (txtOrientation != null)
            txtOrientation.text = $"Orientation: {(portrait ? "Portrait" : "Landscape")}";
    }

    private void OnUIScaleChanged(float value)
    {
        if (txtUIScale != null)
            txtUIScale.text = $"UI Scale: {value:F2}";
    }

    // ─── Polling ─────────────────────────────────────────────────

    private void Update()
    {
        if (txtScreenSize != null)
            txtScreenSize.text = $"Screen: {Screen.width}×{Screen.height}";
    }

    private void RefreshAll()
    {
        if (scalingSystem == null) return;
        OnResolutionChanged(scalingSystem.CurrentReferenceResolution);
        OnSnappedChanged(scalingSystem.CurrentSnappedResolution);
        OnOrientationChanged(scalingSystem.IsCurrentlyPortrait);
        OnUIScaleChanged(scalingSystem.CurrentUIScale);
    }
}
