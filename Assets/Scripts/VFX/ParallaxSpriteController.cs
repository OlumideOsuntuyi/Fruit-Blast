// =============================================================================
//  ParallaxSpriteController  v2
//  Runtime driver for the FruitBlast/ParallaxSprite shader.
//
//  Attach to any GameObject that carries a SpriteRenderer using that material.
//  All methods work on a per-instance material copy so sprites are independent.
//
//  Quick-start
//  -----------
//  1. Assign the FruitBlast/ParallaxSprite material to your SpriteRenderer.
//  2. Attach this component.
//  3. Call effect methods directly or wire them into GameEvents (see bottom).
//
//  Effect reference
//  ----------------
//    SetWave / SetWaveParams            — undulating UV parallax
//    SetShimmer / SetShimmerParams      — sweeping highlight band
//    SetGlow / SetGlowParams            — outline glow with pulse
//    SetGlowRainbow                     — rainbow-cycling glow colour
//    SetGlowElectric                    — lightning-flicker glow intensity
//    SetBlur / SetBlurRadius            — 9-tap soft blur
//    SetShake / SetShakeStrength        — jittery UV shake
//    SetPulse / SetPulseParams          — brightness heartbeat
//    SetDissolve / SetDissolveAmount    — noise-clip dissolve
//    SetCrosshatch / SetCrosshatchParams— cartoon ink hatching  (NEW v2)
//    SetCRT / SetCRTParams              — CRT TV retro filter    (NEW v2)
//    SetPixelate                        — chunky pixel art       (NEW v2)
//    SetHSV                             — hue/saturation/brightness
//    ResetEffects                       — disable everything
// =============================================================================

using System.Collections;
using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class ParallaxSpriteController : MonoBehaviour
{
    // ── Shader keyword strings ───────────────────────────────────────────────
    const string KW_SHIMMER        = "_SHIMMER_ON";
    const string KW_GLOW           = "_GLOW_ON";
    const string KW_GLOW_RAINBOW   = "_GLOW_RAINBOW_ON";
    const string KW_GLOW_ELECTRIC  = "_GLOW_ELECTRIC_ON";
    const string KW_BLUR           = "_BLUR_ON";
    const string KW_SHAKE          = "_SHAKE_ON";
    const string KW_WAVE           = "_WAVE_ON";
    const string KW_PULSE          = "_PULSE_ON";
    const string KW_DISSOLVE       = "_DISSOLVE_ON";
    const string KW_CROSSHATCH     = "_CROSSHATCH_ON";
    const string KW_CRT            = "_CRT_ON";
    const string KW_PIXEL          = "_PIXEL_ON";

    // ── Cached property IDs (one allocation at class load) ───────────────────
    static readonly int PID_HueShift              = Shader.PropertyToID("_HueShift");
    static readonly int PID_Saturation            = Shader.PropertyToID("_Saturation");
    static readonly int PID_Brightness            = Shader.PropertyToID("_Brightness");
    static readonly int PID_ShimmerColor          = Shader.PropertyToID("_ShimmerColor");
    static readonly int PID_ShimmerSpeed          = Shader.PropertyToID("_ShimmerSpeed");
    static readonly int PID_ShimmerWidth          = Shader.PropertyToID("_ShimmerWidth");
    static readonly int PID_ShimmerIntensity      = Shader.PropertyToID("_ShimmerIntensity");
    static readonly int PID_GlowColor             = Shader.PropertyToID("_GlowColor");
    static readonly int PID_GlowSize              = Shader.PropertyToID("_GlowSize");
    static readonly int PID_GlowIntensity         = Shader.PropertyToID("_GlowIntensity");
    static readonly int PID_GlowPulseSpeed        = Shader.PropertyToID("_GlowPulseSpeed");
    static readonly int PID_GlowRainbowSpeed      = Shader.PropertyToID("_GlowRainbowSpeed");
    static readonly int PID_GlowElectricSpeed     = Shader.PropertyToID("_GlowElectricSpeed");
    static readonly int PID_GlowElectricIntensity = Shader.PropertyToID("_GlowElectricIntensity");
    static readonly int PID_BlurSize              = Shader.PropertyToID("_BlurSize");
    static readonly int PID_ShakeSpeed            = Shader.PropertyToID("_ShakeSpeed");
    static readonly int PID_ShakeStrength         = Shader.PropertyToID("_ShakeStrength");
    static readonly int PID_WaveSpeed             = Shader.PropertyToID("_WaveSpeed");
    static readonly int PID_WaveAmplitude         = Shader.PropertyToID("_WaveAmplitude");
    static readonly int PID_WaveFrequency         = Shader.PropertyToID("_WaveFrequency");
    static readonly int PID_WaveVertical          = Shader.PropertyToID("_WaveVertical");
    static readonly int PID_PulseSpeed            = Shader.PropertyToID("_PulseSpeed");
    static readonly int PID_PulseMin              = Shader.PropertyToID("_PulseMin");
    static readonly int PID_PulseMax              = Shader.PropertyToID("_PulseMax");
    static readonly int PID_DissolveAmount        = Shader.PropertyToID("_DissolveAmount");
    static readonly int PID_DissolveEdge          = Shader.PropertyToID("_DissolveEdge");
    static readonly int PID_CrosshatchColor       = Shader.PropertyToID("_CrosshatchColor");
    static readonly int PID_CrosshatchScale       = Shader.PropertyToID("_CrosshatchScale");
    static readonly int PID_CrosshatchThreshold   = Shader.PropertyToID("_CrosshatchThreshold");
    static readonly int PID_CrosshatchSoftness    = Shader.PropertyToID("_CrosshatchSoftness");
    static readonly int PID_CRTScanlines          = Shader.PropertyToID("_CRTScanlines");
    static readonly int PID_CRTScanlineStrength   = Shader.PropertyToID("_CRTScanlineStrength");
    static readonly int PID_CRTCurvature          = Shader.PropertyToID("_CRTCurvature");
    static readonly int PID_CRTAberration         = Shader.PropertyToID("_CRTAberration");
    static readonly int PID_CRTFlicker            = Shader.PropertyToID("_CRTFlicker");
    static readonly int PID_CRTVignette           = Shader.PropertyToID("_CRTVignette");
    static readonly int PID_PixelSize             = Shader.PropertyToID("_PixelSize");

    // ── Inspector defaults ───────────────────────────────────────────────────
    [Header("Wave – parallax layer defaults")]
    [SerializeField] float waveAmplitude = 0.008f;
    [SerializeField] float waveSpeed     = 1.2f;
    [SerializeField] float waveFrequency = 4f;
    [SerializeField] bool  waveOnStart   = true;

    [Header("Glow – default colours")]
    [SerializeField] Color winGlowColor   = new Color(1f, 0.85f, 0.2f, 1f);
    [SerializeField] Color comboGlowColor = new Color(0.4f, 0.8f, 1f,  1f);

    // ── Runtime references ───────────────────────────────────────────────────
    SpriteRenderer _sr;
    Material       _mat;    // per-instance copy — safe to modify independently

    // ── Lifecycle ────────────────────────────────────────────────────────────
    void Awake()
    {
        _sr  = GetComponent<SpriteRenderer>();
        // renderer.material auto-creates an instanced copy unique to this renderer.
        _mat = _sr.material;
    }

    void Start()
    {
        if (waveOnStart)
        {
            SetWaveParams(waveAmplitude, waveSpeed, waveFrequency);
            SetWave(true);
        }
    }

    void OnDestroy()
    {
        // Explicitly destroy the instanced material to avoid GPU memory leaks.
        if (_mat != null) Destroy(_mat);
    }

    // ==========================================================================
    //  FEATURE TOGGLES  (instant, no animation)
    // ==========================================================================

    // ── HSV ───────────────────────────────────────────────────────────────────
    /// <summary>
    /// Adjusts HSV.  <paramref name="hueShift"/> 0-1 = full colour wheel rotation
    /// (0 = unchanged).  <paramref name="saturation"/> 1 = unchanged, 0 = greyscale.
    /// </summary>
    public void SetHSV(float hueShift = 0f, float saturation = 1f, float brightness = 1f)
    {
        _mat.SetFloat(PID_HueShift,   hueShift);
        _mat.SetFloat(PID_Saturation, saturation);
        _mat.SetFloat(PID_Brightness, brightness);
    }

    // ── Shimmer ───────────────────────────────────────────────────────────────
    public void SetShimmer(bool on) => SetKeyword(KW_SHIMMER, on);

    public void SetShimmerParams(float intensity, float speed,
                                 Color? colour = null, float width = -1f)
    {
        _mat.SetFloat(PID_ShimmerIntensity, intensity);
        _mat.SetFloat(PID_ShimmerSpeed,     speed);
        if (colour.HasValue) _mat.SetColor(PID_ShimmerColor, colour.Value);
        if (width  >= 0f)    _mat.SetFloat(PID_ShimmerWidth, width);
    }

    // ── Glow (base) ───────────────────────────────────────────────────────────
    public void SetGlow(bool on) => SetKeyword(KW_GLOW, on);

    public void SetGlowParams(float intensity, float size,
                               Color? colour = null, float pulseSpeed = -1f)
    {
        _mat.SetFloat(PID_GlowIntensity, intensity);
        _mat.SetFloat(PID_GlowSize,      size);
        if (colour.HasValue)   _mat.SetColor(PID_GlowColor,      colour.Value);
        if (pulseSpeed >= 0f)  _mat.SetFloat(PID_GlowPulseSpeed, pulseSpeed);
    }

    // ── Glow: Rainbow sub-mode ────────────────────────────────────────────────
    /// <summary>
    /// Cycles the outline glow colour through the full hue wheel.
    /// <paramref name="speed"/> controls revolutions per second (0.5 = one full
    /// cycle every 2 s).  Requires SetGlow(true) to be active.
    /// </summary>
    public void SetGlowRainbow(bool on, float speed = 0.5f)
    {
        _mat.SetFloat(PID_GlowRainbowSpeed, speed);
        SetKeyword(KW_GLOW_RAINBOW, on);
    }

    // ── Glow: Electric sub-mode ───────────────────────────────────────────────
    /// <summary>
    /// Replaces the standard glow pulse with a rapid pseudo-random flicker,
    /// giving a lightning / electrical-arc look.  Requires SetGlow(true).
    /// <paramref name="speed"/> is the noise update rate (higher = faster flicker).
    /// <paramref name="intensity"/> scales the flicker amplitude.
    /// </summary>
    public void SetGlowElectric(bool on, float speed = 20f, float intensity = 1.5f)
    {
        _mat.SetFloat(PID_GlowElectricSpeed,     speed);
        _mat.SetFloat(PID_GlowElectricIntensity, intensity);
        SetKeyword(KW_GLOW_ELECTRIC, on);
    }

    // ── Blur ──────────────────────────────────────────────────────────────────
    public void SetBlur(bool on)            => SetKeyword(KW_BLUR, on);
    public void SetBlurRadius(float radius) => _mat.SetFloat(PID_BlurSize, radius);

    // ── Shake ─────────────────────────────────────────────────────────────────
    public void SetShake(bool on)               => SetKeyword(KW_SHAKE, on);
    public void SetShakeStrength(float strength) => _mat.SetFloat(PID_ShakeStrength, strength);

    // ── Wave ──────────────────────────────────────────────────────────────────
    public void SetWave(bool on) => SetKeyword(KW_WAVE, on);

    /// <param name="vertical">false = horizontal wave, true = vertical wave</param>
    public void SetWaveParams(float amplitude, float speed,
                               float frequency = -1f, bool? vertical = null)
    {
        _mat.SetFloat(PID_WaveAmplitude, amplitude);
        _mat.SetFloat(PID_WaveSpeed,     speed);
        if (frequency >= 0f)   _mat.SetFloat(PID_WaveFrequency, frequency);
        if (vertical.HasValue) _mat.SetFloat(PID_WaveVertical,  vertical.Value ? 1f : 0f);
    }

    // ── Pulse ─────────────────────────────────────────────────────────────────
    public void SetPulse(bool on) => SetKeyword(KW_PULSE, on);

    public void SetPulseParams(float speed, float minBrightness = 0.6f,
                                float maxBrightness = 1.4f)
    {
        _mat.SetFloat(PID_PulseSpeed, speed);
        _mat.SetFloat(PID_PulseMin,   minBrightness);
        _mat.SetFloat(PID_PulseMax,   maxBrightness);
    }

    // ── Dissolve ──────────────────────────────────────────────────────────────
    public void SetDissolve(bool on) => SetKeyword(KW_DISSOLVE, on);

    public void SetDissolveAmount(float amount)
    {
        SetDissolve(true);
        _mat.SetFloat(PID_DissolveAmount, Mathf.Clamp01(amount));
    }

    // ── Crosshatch ────────────────────────────────────────────────────────────
    /// <summary>
    /// Enables the cartoon crosshatch ink-shading overlay.
    /// Lines appear progressively on mid-tone and dark pixels.
    /// </summary>
    public void SetCrosshatch(bool on) => SetKeyword(KW_CROSSHATCH, on);

    /// <summary>
    /// <paramref name="threshold"/> 0-1: luminance level below which hatching
    /// begins (0.65 = starts on darker mid-tones).
    /// <paramref name="scale"/> controls spacing between ink lines in pixels.
    /// <paramref name="softness"/> blends the transition from hatched to clear.
    /// </summary>
    public void SetCrosshatchParams(float threshold = 0.65f, float scale = 8f,
                                    float softness = 0.1f, Color? inkColour = null)
    {
        _mat.SetFloat(PID_CrosshatchThreshold, threshold);
        _mat.SetFloat(PID_CrosshatchScale,     scale);
        _mat.SetFloat(PID_CrosshatchSoftness,  softness);
        if (inkColour.HasValue) _mat.SetColor(PID_CrosshatchColor, inkColour.Value);
    }

    // ── CRT TV Filter ─────────────────────────────────────────────────────────
    /// <summary>
    /// Enables the CRT TV post-process (scanlines, barrel curvature, chromatic
    /// aberration, brightness flicker, and vignette).
    /// </summary>
    public void SetCRT(bool on) => SetKeyword(KW_CRT, on);

    /// <summary>
    /// Adjusts CRT parameters.  Passing -1 for any float leaves it unchanged.
    /// <paramref name="scanlines"/> controls line density (120 is a good default).
    /// <paramref name="scanlineStrength"/> darkens the scan bands (0-1).
    /// <paramref name="curvature"/> barrel-warps the screen (0 = flat).
    /// <paramref name="aberration"/> pixel offset for RGB channel split.
    /// <paramref name="flicker"/> random per-frame brightness noise amplitude.
    /// <paramref name="vignette"/> edge darkening radius.
    /// </summary>
    public void SetCRTParams(float scanlines = -1f, float scanlineStrength = -1f,
                              float curvature = -1f, float aberration = -1f,
                              float flicker   = -1f, float vignette    = -1f)
    {
        if (scanlines        >= 0f) _mat.SetFloat(PID_CRTScanlines,        scanlines);
        if (scanlineStrength >= 0f) _mat.SetFloat(PID_CRTScanlineStrength, scanlineStrength);
        if (curvature        >= 0f) _mat.SetFloat(PID_CRTCurvature,        curvature);
        if (aberration       >= 0f) _mat.SetFloat(PID_CRTAberration,       aberration);
        if (flicker          >= 0f) _mat.SetFloat(PID_CRTFlicker,          flicker);
        if (vignette         >= 0f) _mat.SetFloat(PID_CRTVignette,         vignette);
    }

    // ── Pixelate ──────────────────────────────────────────────────────────────
    /// <summary>
    /// Quantises the sprite to a coarse pixel grid.
    /// <paramref name="pixelSize"/> = 4 gives roughly 8-bit retro blocks.
    /// </summary>
    public void SetPixelate(bool on, float pixelSize = 4f)
    {
        _mat.SetFloat(PID_PixelSize, pixelSize);
        SetKeyword(KW_PIXEL, on);
    }

    // ── Reset all effects ─────────────────────────────────────────────────────
    public void ResetEffects()
    {
        SetKeyword(KW_SHIMMER,       false);
        SetKeyword(KW_GLOW,          false);
        SetKeyword(KW_GLOW_RAINBOW,  false);
        SetKeyword(KW_GLOW_ELECTRIC, false);
        SetKeyword(KW_BLUR,          false);
        SetKeyword(KW_SHAKE,         false);
        SetKeyword(KW_WAVE,          false);
        SetKeyword(KW_PULSE,         false);
        SetKeyword(KW_DISSOLVE,      false);
        SetKeyword(KW_CROSSHATCH,    false);
        SetKeyword(KW_CRT,           false);
        SetKeyword(KW_PIXEL,         false);
        SetHSV(0f, 1f, 1f);
    }

    // ==========================================================================
    //  ANIMATED COROUTINES
    //  Each returns a Coroutine handle so callers can StopCoroutine() if needed.
    // ==========================================================================

    // ── Brief UV shake ────────────────────────────────────────────────────────
    /// <summary>Shakes the UV for the given duration, then stops automatically.</summary>
    public Coroutine ShakeFor(float duration, float strength = 0.006f)
        => StartCoroutine(CoShake(duration, strength));

    IEnumerator CoShake(float duration, float strength)
    {
        _mat.SetFloat(PID_ShakeStrength, strength);
        SetShake(true);
        yield return new WaitForSeconds(duration);
        SetShake(false);
    }

    // ── Single shimmer sweep ──────────────────────────────────────────────────
    /// <summary>
    /// Fires one shimmer band across the sprite over <paramref name="duration"/>.
    /// Speed is auto-calculated so the band crosses exactly once.
    /// </summary>
    public Coroutine FlashShimmer(float duration, float intensity = 1.8f,
                                   Color? colour = null)
        => StartCoroutine(CoFlashShimmer(duration, intensity, colour));

    IEnumerator CoFlashShimmer(float duration, float intensity, Color? colour)
    {
        _mat.SetFloat(PID_ShimmerIntensity, intensity);
        _mat.SetFloat(PID_ShimmerSpeed,     1.0f / Mathf.Max(duration, 0.01f));
        if (colour.HasValue) _mat.SetColor(PID_ShimmerColor, colour.Value);
        SetShimmer(true);
        yield return new WaitForSeconds(duration);
        SetShimmer(false);
    }

    // ── Hue lerp ──────────────────────────────────────────────────────────────
    /// <summary>Smoothly transitions the hue shift to a target value.</summary>
    public Coroutine LerpHue(float targetHue, float duration)
        => StartCoroutine(CoLerpHue(targetHue, duration));

    IEnumerator CoLerpHue(float targetHue, float duration)
    {
        float start   = _mat.GetFloat(PID_HueShift);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            _mat.SetFloat(PID_HueShift, Mathf.Lerp(start, targetHue, elapsed / duration));
            yield return null;
        }
        _mat.SetFloat(PID_HueShift, targetHue);
    }

    // ── Blur in/out ───────────────────────────────────────────────────────────
    /// <summary>Smoothly brings blur from 0 to <paramref name="targetRadius"/>.</summary>
    public Coroutine BlurIn(float targetRadius, float duration)
        => StartCoroutine(CoLerpBlur(0f, targetRadius, duration));

    /// <summary>Smoothly removes blur over the given duration.</summary>
    public Coroutine BlurOut(float duration)
        => StartCoroutine(CoLerpBlur(_mat.GetFloat(PID_BlurSize), 0f, duration));

    IEnumerator CoLerpBlur(float from, float to, float duration)
    {
        SetBlur(true);
        _mat.SetFloat(PID_BlurSize, from);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            _mat.SetFloat(PID_BlurSize, Mathf.Lerp(from, to, elapsed / duration));
            yield return null;
        }
        _mat.SetFloat(PID_BlurSize, to);
        if (to <= 0f) SetBlur(false);
    }

    // ── Dissolve out (and optionally destroy) ─────────────────────────────────
    /// <summary>Dissolves the sprite away over <paramref name="duration"/> seconds.</summary>
    public Coroutine DissolveOut(float duration, bool destroyWhenDone = false)
        => StartCoroutine(CoDissolve(0f, 1f, duration, destroyWhenDone));

    /// <summary>Dissolves the sprite in (from fully dissolved to fully visible).</summary>
    public Coroutine DissolveIn(float duration)
        => StartCoroutine(CoDissolve(1f, 0f, duration, false));

    IEnumerator CoDissolve(float from, float to, float duration, bool destroy)
    {
        SetDissolve(true);
        _mat.SetFloat(PID_DissolveAmount, from);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            _mat.SetFloat(PID_DissolveAmount, Mathf.Lerp(from, to, elapsed / duration));
            yield return null;
        }
        _mat.SetFloat(PID_DissolveAmount, to);
        if (to <= 0f) SetDissolve(false);
        if (destroy)  Destroy(gameObject);
    }

    // ── CRT transition in/out ─────────────────────────────────────────────────
    /// <summary>
    /// Smoothly ramps the CRT scanline strength and vignette from 0 to their
    /// configured values over <paramref name="duration"/> seconds.
    /// </summary>
    public Coroutine CRTFadeIn(float duration, float targetScanlineStrength = 0.35f,
                                float targetVignette = 0.35f)
        => StartCoroutine(CoCRTFade(0f, targetScanlineStrength,
                                    0f, targetVignette, duration, false));

    /// <summary>Fades CRT scanlines and vignette to zero and disables the filter.</summary>
    public Coroutine CRTFadeOut(float duration)
    {
        float fromSL = _mat.GetFloat(PID_CRTScanlineStrength);
        float fromVG = _mat.GetFloat(PID_CRTVignette);
        return StartCoroutine(CoCRTFade(fromSL, 0f, fromVG, 0f, duration, true));
    }

    IEnumerator CoCRTFade(float slFrom, float slTo,
                           float vgFrom, float vgTo,
                           float duration, bool disableWhenDone)
    {
        SetCRT(true);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float f = elapsed / duration;
            _mat.SetFloat(PID_CRTScanlineStrength, Mathf.Lerp(slFrom, slTo, f));
            _mat.SetFloat(PID_CRTVignette,         Mathf.Lerp(vgFrom, vgTo, f));
            yield return null;
        }
        _mat.SetFloat(PID_CRTScanlineStrength, slTo);
        _mat.SetFloat(PID_CRTVignette, vgTo);
        if (disableWhenDone) SetCRT(false);
    }

    // ── Crosshatch transition ─────────────────────────────────────────────────
    /// <summary>
    /// Smoothly lowers the crosshatch threshold from 1 (fully hatched) to
    /// <paramref name="finalThreshold"/> over <paramref name="duration"/> seconds.
    /// Good for a reveal or "ink wipe" entry animation.
    /// </summary>
    public Coroutine CrosshatchReveal(float duration, float finalThreshold = 0.65f)
        => StartCoroutine(CoCrosshatchReveal(duration, finalThreshold));

    IEnumerator CoCrosshatchReveal(float duration, float finalThreshold)
    {
        SetCrosshatch(true);
        _mat.SetFloat(PID_CrosshatchThreshold, 1f);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            _mat.SetFloat(PID_CrosshatchThreshold,
                          Mathf.Lerp(1f, finalThreshold, elapsed / duration));
            yield return null;
        }
        _mat.SetFloat(PID_CrosshatchThreshold, finalThreshold);
    }

    // ── Combo shake (scales with multiplier) ─────────────────────────────────
    /// <summary>
    /// Shakes proportional to the combo count.
    /// Gentle at 2×, intense at 6×+.  Safe to call every combo step.
    /// </summary>
    public Coroutine ComboShake(int comboCount, float baseDuration = 0.28f)
    {
        float t        = Mathf.InverseLerp(2f, 6f, comboCount);
        float strength = Mathf.Lerp(0.003f, 0.018f, t);
        float duration = baseDuration + comboCount * 0.035f;
        return ShakeFor(duration, strength);
    }

    // ==========================================================================
    //  PRESET SEQUENCES  (combine multiple effects for game moments)
    // ==========================================================================

    // ── Level start ──────────────────────────────────────────────────────────
    /// <summary>
    /// Gentle shimmer flash + wave on.  Call once when a level begins.
    /// Wire to: GameEvents.OnLevelStarted += _ => controller.OnLevelStarted();
    /// </summary>
    public void OnLevelStarted()
    {
        SetWaveParams(waveAmplitude, waveSpeed, waveFrequency);
        SetWave(true);
        FlashShimmer(0.8f, 2.0f, Color.white);
    }

    // ── Win ───────────────────────────────────────────────────────────────────
    /// <summary>
    /// Shimmer + warm glow pulse for ~1.5 s, then settles to gentle wave.
    /// Wire to: GameEvents.OnGameOver += info => { if (info.won) controller.OnWin(); }
    /// </summary>
    public Coroutine OnWin() => StartCoroutine(CoWin());

    IEnumerator CoWin()
    {
        SetShimmerParams(2.5f, 2.5f, Color.white, 0.12f);
        SetShimmer(true);
        SetGlowParams(3f, 5f, winGlowColor, 4f);
        SetGlow(true);
        SetPulseParams(3f, 0.85f, 1.5f);
        SetPulse(true);

        yield return new WaitForSeconds(1.5f);

        SetShimmer(false);
        SetGlow(false);
        SetPulse(false);

        SetWaveParams(waveAmplitude, waveSpeed, waveFrequency);
        SetWave(true);
    }

    // ── Lose ──────────────────────────────────────────────────────────────────
    /// <summary>
    /// Desaturates, dims, and blurs the background over ~1 s.
    /// Wire to: GameEvents.OnGameOver += info => { if (!info.won) controller.OnLose(); }
    /// </summary>
    public Coroutine OnLose(float duration = 1.0f) => StartCoroutine(CoLose(duration));

    IEnumerator CoLose(float duration)
    {
        SetWave(false);
        SetBlur(true);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float f = elapsed / duration;
            _mat.SetFloat(PID_Saturation, Mathf.Lerp(1f, 0.1f, f));
            _mat.SetFloat(PID_Brightness, Mathf.Lerp(1f, 0.4f, f));
            _mat.SetFloat(PID_BlurSize,   Mathf.Lerp(0f, 4.0f, f));
            yield return null;
        }
    }

    // ── Freedom mode: glow pulse on locked specials backdrop ─────────────────
    /// <summary>
    /// Activates a pulsing glow timed to a release colour.
    /// Call when Freedom mode releases a special piece.
    /// </summary>
    public Coroutine FreedomReleasePulse(Color releaseColour, float duration = 0.5f)
        => StartCoroutine(CoFreedomPulse(releaseColour, duration));

    IEnumerator CoFreedomPulse(Color releaseColour, float duration)
    {
        SetGlowParams(4f, 6f, releaseColour, 8f);
        SetGlow(true);
        yield return new WaitForSeconds(duration);
        SetGlow(false);
    }

    // ── Liquid mode: wave intensifies as fill grows ───────────────────────────
    /// <summary>
    /// Scales wave amplitude with the liquid fill percentage (0-1).
    /// Call every time LiquidSystem reports a new fill amount.
    /// </summary>
    public void OnLiquidFillChanged(float fillRatio)
    {
        float amp = Mathf.Lerp(0.004f, waveAmplitude * 2.5f, fillRatio);
        float spd = Mathf.Lerp(waveSpeed, waveSpeed * 1.8f,  fillRatio);
        _mat.SetFloat(PID_WaveAmplitude, amp);
        _mat.SetFloat(PID_WaveSpeed,     spd);
    }

    // ── Retro mode: apply a full retro aesthetic instantly ───────────────────
    /// <summary>
    /// Convenience preset to apply a full retro look in one call.
    /// <paramref name="style"/> can be "crt", "crosshatch", "pixel", or "all".
    /// </summary>
    public void ApplyRetroPreset(string style = "crt")
    {
        switch (style.ToLower())
        {
            case "crt":
                SetCRTParams(120f, 0.35f, 0.12f, 2f, 0.03f, 0.35f);
                SetCRT(true);
                break;
            case "crosshatch":
                SetCrosshatchParams(0.65f, 8f, 0.1f, new Color(0.08f, 0.04f, 0f, 1f));
                SetCrosshatch(true);
                break;
            case "pixel":
                SetPixelate(true, 4f);
                break;
            case "all":
                SetCRTParams(100f, 0.25f, 0.10f, 1.5f, 0.02f, 0.25f);
                SetCRT(true);
                SetCrosshatchParams(0.65f, 10f, 0.12f);
                SetCrosshatch(true);
                SetPixelate(true, 3f);
                break;
        }
    }

    // ==========================================================================
    //  GAMEEVENT WIRING EXAMPLE
    // ==========================================================================
    //
    //    void OnEnable()
    //    {
    //        GameEvents.OnLevelStarted += HandleLevelStarted;
    //        GameEvents.OnGameOver     += HandleGameOver;
    //        Match.AnyPopped           += HandlePop;
    //    }
    //
    //    void OnDisable()
    //    {
    //        GameEvents.OnLevelStarted -= HandleLevelStarted;
    //        GameEvents.OnGameOver     -= HandleGameOver;
    //        Match.AnyPopped           -= HandlePop;
    //    }
    //
    //    void HandleLevelStarted(GameData _) => _ctrl.OnLevelStarted();
    //
    //    void HandleGameOver(GameOverInfo info)
    //    {
    //        if (info.won) _ctrl.OnWin();
    //        else          _ctrl.OnLose();
    //    }
    //
    //    void HandlePop(PopContext ctx)
    //    {
    //        if (ctx.combo >= 2) _ctrl.ComboShake(ctx.combo);
    //    }

    // ==========================================================================
    //  INTERNAL
    // ==========================================================================
    void SetKeyword(string kw, bool on)
    {
        if (on) _mat.EnableKeyword(kw);
        else    _mat.DisableKeyword(kw);
    }
}
