// ================================================================
//  FancyEffectsController.cs
//  Runtime controller for FancyLineRendererURP & FancyTrailRendererURP
//
//  Attach to any GameObject with a LineRenderer or TrailRenderer.
//  Controls:
//   - Global intensity / pulse bursts
//   - Color presets with smooth transitions
//   - Beat-sync (call TriggerBeat() from game logic)
//   - Match-3 specific events: match found, chain, power-up
//   - Per-frame property animation for "always alive" effects
// ================================================================

using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Renderer))]
public class FancyEffectsController : MonoBehaviour
{
    // ─────────────────────────────────────────────────────────
    //  Inspector Config
    // ─────────────────────────────────────────────────────────
    [Header("Renderer Reference")]
    [Tooltip("Auto-detected from LineRenderer/TrailRenderer on this object")]
    public Renderer targetRenderer;

    [Header("Color Presets")]
    public ColorPreset[] presets = new ColorPreset[]
    {
        new ColorPreset("Electric Blue",  new Color(0.2f, 0.6f, 1.0f),  new Color(0.0f, 0.3f, 0.9f),  new Color(0.9f, 1.0f, 0.3f)),
        new ColorPreset("Plasma Purple",  new Color(0.8f, 0.2f, 1.0f),  new Color(0.4f, 0.0f, 0.7f),  new Color(1.0f, 0.6f, 1.0f)),
        new ColorPreset("Solar Flare",    new Color(1.0f, 0.6f, 0.1f),  new Color(0.8f, 0.2f, 0.0f),  new Color(1.0f, 1.0f, 0.5f)),
        new ColorPreset("Acid Green",     new Color(0.1f, 1.0f, 0.3f),  new Color(0.0f, 0.4f, 0.1f),  new Color(0.8f, 1.0f, 0.2f)),
        new ColorPreset("Crimson Pulse",  new Color(1.0f, 0.1f, 0.2f),  new Color(0.6f, 0.0f, 0.1f),  new Color(1.0f, 0.8f, 0.2f)),
        new ColorPreset("Ice Crystal",    new Color(0.7f, 0.95f,1.0f),  new Color(0.2f, 0.5f, 0.9f),  new Color(1.0f, 1.0f, 1.0f)),
    };

    [Header("Active Preset")]
    [Range(0, 5)]
    public int activePreset = 0;
    [Range(0.1f, 5f)]
    public float colorTransitionSpeed = 2f;

    [Header("Idle Animation")]
    [Range(0f, 5f)]  public float idlePulseSpeed    = 2.0f;
    [Range(0f, 1f)]  public float idlePulseAmount   = 0.25f;
    [Range(0f, 5f)]  public float idleHueShiftSpeed = 0.6f;
    [Range(0f, 1f)]  public float idleHueShiftRange = 0.18f;
    [Range(0f, 5f)]  public float idleBrightness    = 1.0f;

    [Header("Beat / Event Burst")]
    [Range(1f, 10f)] public float burstBrightness   = 4.0f;
    [Range(0f, 2f)]  public float burstDuration      = 0.4f;
    [Range(0f, 10f)] public float burstBoltIntensity = 8.0f;
    [Range(0f, 5f)]  public float burstGlowIntensity = 6.0f;

    [Header("Match 3 Events")]
    [Range(1f, 10f)] public float matchBrightness   = 3.5f;
    [Range(1f, 20f)] public float chainMultiplier    = 1.5f;  // grows with combo
    [Range(0f, 3f)]  public float powerUpDuration    = 1.2f;

    [Header("Performance")]
    [Tooltip("Update material every N frames (1=every frame, 2=every other, etc.)")]
    [Range(1, 4)]
    public int updateEveryNFrames = 1;

    // ─────────────────────────────────────────────────────────
    //  Private State
    // ─────────────────────────────────────────────────────────
    private Material _mat;
    private int      _frameCount;
    private float    _burstTimer;
    private float    _matchTimer;
    private int      _comboCount;
    private bool     _isPowerUp;
    private float    _powerUpTimer;

    // Smoothed targets
    private Color  _curGlowInner, _curGlowOuter, _curBoltColor;
    private float  _curBrightness;
    private float  _curBoltIntensity;
    private float  _curGlowIntensity;

    // ─────────────────────────────────────────────────────────
    //  Shader Property IDs (cached for performance)
    // ─────────────────────────────────────────────────────────
    static readonly int _ID_GlowInner       = Shader.PropertyToID("_GlowInner");
    static readonly int _ID_GlowOuter       = Shader.PropertyToID("_GlowOuter");
    static readonly int _ID_GlowIntensity   = Shader.PropertyToID("_GlowIntensity");
    static readonly int _ID_GlowPulseSpeed  = Shader.PropertyToID("_GlowPulseSpeed");
    static readonly int _ID_GlowPulseAmount = Shader.PropertyToID("_GlowPulseAmount");
    static readonly int _ID_BoltColor       = Shader.PropertyToID("_BoltColor");
    static readonly int _ID_BoltIntensity   = Shader.PropertyToID("_BoltIntensity");
    static readonly int _ID_BoltSpeed       = Shader.PropertyToID("_BoltSpeed");
    static readonly int _ID_SparkIntensity  = Shader.PropertyToID("_SparkIntensity");
    static readonly int _ID_HueShiftSpeed   = Shader.PropertyToID("_HueShiftSpeed");
    static readonly int _ID_HueShiftAmount  = Shader.PropertyToID("_HueShiftAmount");
    static readonly int _ID_OverallBright   = Shader.PropertyToID("_OverallBrightness");
    static readonly int _ID_CoreColor       = Shader.PropertyToID("_CoreColor");
    static readonly int _ID_CoreIntensity   = Shader.PropertyToID("_CoreIntensity");
    // Trail-specific
    static readonly int _ID_NebulaColor     = Shader.PropertyToID("_NebulaColor");
    static readonly int _ID_NebulaIntensity = Shader.PropertyToID("_NebulaIntensity");
    static readonly int _ID_EmberColor      = Shader.PropertyToID("_EmberColor");
    static readonly int _ID_EmberIntensity  = Shader.PropertyToID("_EmberIntensity");
    static readonly int _ID_SheenColor      = Shader.PropertyToID("_SheenColor");
    static readonly int _ID_WakeIntensity   = Shader.PropertyToID("_WakeIntensity");

    // ═════════════════════════════════════════════════════════
    //  LIFECYCLE
    // ═════════════════════════════════════════════════════════
    void Awake()
    {
        if (targetRenderer == null)
            targetRenderer = GetComponent<Renderer>();

        if (targetRenderer != null)
            _mat = targetRenderer.material;  // creates instance copy

        if (_mat == null)
            Debug.LogError($"[FancyEffects] No Renderer or Material found on {name}");

        ApplyPresetImmediate(activePreset);
        _curBrightness    = idleBrightness;
        _curGlowIntensity = presets[activePreset].glowIntensity;
        _curBoltIntensity = presets[activePreset].boltIntensity;
    }

    void Update()
    {
        if (_mat == null) return;

        _frameCount++;
        if (_frameCount % updateEveryNFrames != 0) return;

        float dt = Time.deltaTime * updateEveryNFrames;

        UpdateColorTransition(dt);
        UpdateBurstState(dt);
        UpdateMatchState(dt);
        UpdatePowerUpState(dt);
        PushToMaterial();
    }

    // ═════════════════════════════════════════════════════════
    //  PUBLIC API — call from Match-3 game logic
    // ═════════════════════════════════════════════════════════

    /// <summary>Call when a match is found (3-in-a-row etc.)</summary>
    public void OnMatchFound(int comboCount = 1)
    {
        _comboCount = comboCount;
        _matchTimer = burstDuration * (1f + comboCount * 0.1f);
        TriggerBeat();
    }

    /// <summary>Call on combo chain — amplifies with combo count</summary>
    public void OnChain(int chainLength)
    {
        _comboCount = chainLength;
        _matchTimer = burstDuration * 1.5f;
        float chainBoost = Mathf.Min(chainLength * chainMultiplier, 8f);
        _burstTimer   = burstDuration * 1.2f;
    }

    /// <summary>Activate power-up visual burst (rainbow, max glow)</summary>
    public void OnPowerUp()
    {
        _isPowerUp    = true;
        _powerUpTimer = powerUpDuration;
        _burstTimer   = powerUpDuration;
    }

    /// <summary>Generic beat trigger — brief intensity spike</summary>
    public void TriggerBeat()
    {
        _burstTimer = burstDuration;
    }

    /// <summary>Switch to a color preset (smooth transition)</summary>
    public void SwitchPreset(int index)
    {
        activePreset = Mathf.Clamp(index, 0, presets.Length - 1);
    }

    /// <summary>Switch to a random preset</summary>
    public void RandomPreset()
    {
        SwitchPreset(Random.Range(0, presets.Length));
    }

    // ═════════════════════════════════════════════════════════
    //  INTERNAL UPDATE LOGIC
    // ═════════════════════════════════════════════════════════
    void UpdateColorTransition(float dt)
    {
        var p = presets[Mathf.Clamp(activePreset, 0, presets.Length - 1)];
        float speed = colorTransitionSpeed * dt;
        _curGlowInner = Color.Lerp(_curGlowInner, p.glowInner, speed);
        _curGlowOuter = Color.Lerp(_curGlowOuter, p.glowOuter, speed);
        _curBoltColor = Color.Lerp(_curBoltColor, p.boltColor, speed);
    }

    void UpdateBurstState(float dt)
    {
        if (_burstTimer > 0)
        {
            _burstTimer -= dt;
            float t = Mathf.Clamp01(_burstTimer / burstDuration);
            float curve = t * t;  // ease-out

            _curBrightness    = Mathf.Lerp(idleBrightness,    burstBrightness,   curve);
            _curBoltIntensity = Mathf.Lerp(presets[activePreset].boltIntensity, burstBoltIntensity, curve);
            _curGlowIntensity = Mathf.Lerp(presets[activePreset].glowIntensity, burstGlowIntensity, curve);
        }
        else
        {
            float speed = dt * 3f;
            _curBrightness    = Mathf.Lerp(_curBrightness,    idleBrightness,    speed);
            _curBoltIntensity = Mathf.Lerp(_curBoltIntensity, presets[activePreset].boltIntensity, speed);
            _curGlowIntensity = Mathf.Lerp(_curGlowIntensity, presets[activePreset].glowIntensity, speed);
        }
    }

    void UpdateMatchState(float dt)
    {
        if (_matchTimer > 0)
            _matchTimer -= dt;
    }

    void UpdatePowerUpState(float dt)
    {
        if (!_isPowerUp) return;
        _powerUpTimer -= dt;
        if (_powerUpTimer <= 0)
            _isPowerUp = false;
    }

    void PushToMaterial()
    {
        if (_mat == null) return;

        // Colors
        _mat.SetColor(_ID_GlowInner, _curGlowInner);
        _mat.SetColor(_ID_GlowOuter, _curGlowOuter);
        _mat.SetColor(_ID_BoltColor, _curBoltColor);

        // During power-up: rainbow fast hue shift
        if (_isPowerUp)
        {
            _mat.SetFloat(_ID_HueShiftSpeed,  10f);
            _mat.SetFloat(_ID_HueShiftAmount, 0.8f);
            _mat.SetFloat(_ID_GlowPulseSpeed, 15f);
            _mat.SetFloat(_ID_GlowPulseAmount, 0.6f);
        }
        else
        {
            _mat.SetFloat(_ID_HueShiftSpeed,  idleHueShiftSpeed);
            _mat.SetFloat(_ID_HueShiftAmount, idleHueShiftRange);
            _mat.SetFloat(_ID_GlowPulseSpeed, idlePulseSpeed);
            _mat.SetFloat(_ID_GlowPulseAmount, idlePulseAmount);
        }

        // Combo-boosted bolt speed
        float boltSpeed = Mathf.Lerp(8f, 25f, Mathf.Clamp01(_comboCount / 8f));
        _mat.SetFloat(_ID_BoltSpeed, boltSpeed);

        // Intensities
        _mat.SetFloat(_ID_OverallBright,   _curBrightness);
        _mat.SetFloat(_ID_BoltIntensity,   _curBoltIntensity);
        _mat.SetFloat(_ID_GlowIntensity,   _curGlowIntensity);

        // Trail-specific (safe to set even on line shader — no-op if prop absent)
        _mat.SetColor(_ID_NebulaColor, _curGlowInner * 0.5f);
        _mat.SetFloat(_ID_NebulaIntensity, _curGlowIntensity * 0.6f);
        _mat.SetColor(_ID_EmberColor, _curBoltColor);
        _mat.SetFloat(_ID_EmberIntensity, _curBoltIntensity * 0.7f);
        _mat.SetColor(_ID_SheenColor, Color.Lerp(_curGlowInner, Color.white, 0.5f));
        _mat.SetFloat(_ID_WakeIntensity, _curGlowIntensity * 0.5f);
    }

    void ApplyPresetImmediate(int index)
    {
        var p = presets[Mathf.Clamp(index, 0, presets.Length - 1)];
        _curGlowInner     = p.glowInner;
        _curGlowOuter     = p.glowOuter;
        _curBoltColor     = p.boltColor;
        _curGlowIntensity = p.glowIntensity;
        _curBoltIntensity = p.boltIntensity;
    }

    void OnDestroy()
    {
        // Destroy material instance to avoid leaks
        if (_mat != null) Destroy(_mat);
    }

    // ─────────────────────────────────────────────────────────
    //  EDITOR HELPERS
    // ─────────────────────────────────────────────────────────
#if UNITY_EDITOR
    [ContextMenu("Test: Trigger Beat")]
    void DebugBeat() => TriggerBeat();

    [ContextMenu("Test: Match Found")]
    void DebugMatch() => OnMatchFound(3);

    [ContextMenu("Test: Power Up")]
    void DebugPowerUp() => OnPowerUp();

    [ContextMenu("Test: Random Preset")]
    void DebugRandomPreset() => RandomPreset();
#endif
}

// ─────────────────────────────────────────────────────────────
//  Data Types
// ─────────────────────────────────────────────────────────────
[System.Serializable]
public class ColorPreset
{
    public string name;
    [ColorUsage(true, true)] public Color glowInner;
    [ColorUsage(true, true)] public Color glowOuter;
    [ColorUsage(true, true)] public Color boltColor;
    [Range(0, 8)]  public float glowIntensity = 2.5f;
    [Range(0, 15)] public float boltIntensity = 5.0f;

    public ColorPreset(string n, Color inner, Color outer, Color bolt)
    {
        name = n; glowInner = inner; glowOuter = outer; boltColor = bolt;
    }
}
