// ============================================================
//  TrailPreset.cs
//  ScriptableObject – one preset for the TrailFX shader.
//  Create via  Assets → Create → Tower → Trail Preset
// ============================================================

using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tower
{
    // ── Trail slot flags ──────────────────────────────────────────────

    [Flags]
    public enum TrailTypeFlags
    {
        None   = 0,
        Normal = 1 << 0,
        Pass   = 1 << 1,
        Boost  = 1 << 2,
        All    = Normal | Pass | Boost,
    }

    // ─────────────────────────────────────────────────────────────────

    [CreateAssetMenu(
        fileName = "New Trail Preset",
        menuName = "Tower/Trail Preset",
        order    = 50)]
    public class TrailPreset : ScriptableObject
    {
        // ── Metadata ──────────────────────────────────────────────────
        [Header("Metadata")]
        public string displayName  = "New Preset";

        [TextArea(2, 4)]
        public string description  = "";

        [Tooltip("Shown in the preset picker list.")]
        public Sprite thumbnail;

        [Tooltip("Accent colour for list cell background / border in UI.")]
        public Color  previewColor = Color.white;

        // ── Unlock ────────────────────────────────────────────────────
        [Header("Unlock")]
        [Tooltip("If true, this preset is available from the start " +
                 "without calling UnlockPreset().")]
        public bool unlockedByDefault = false;

        [Tooltip("Cost shown in the UI. Deduct currency yourself before " +
                 "calling UnlockPreset() — the customizer does not manage economy.")]
        public int  unlockCost = 100;

        // ── Compatibility ─────────────────────────────────────────────
        [Header("Compatibility")]
        [Tooltip("Which trail slots this preset may be assigned to. " +
                 "Use 'All' for universal presets.")]
        public TrailTypeFlags allowedTrailTypes = TrailTypeFlags.All;

        // ── Transition ────────────────────────────────────────────────
        [Header("Transition")]
        [Tooltip("Duration in seconds to crossfade from the previous " +
                 "preset when this one is selected.")]
        public float transitionDuration = 0.25f;

        // ═════════════════════════════════════════════════════════════
        //  SHADER PROPERTIES  (mirrors TrailFX.shader)
        // ═════════════════════════════════════════════════════════════

        // ── Color Gradient ────────────────────────────────────────────
        [Header("Color Gradient")]
        [ColorUsage(showAlpha: true, hdr: true)]
        public Color colorHead = new(0.2f, 0.6f, 1.0f, 1.0f);

        [ColorUsage(showAlpha: true, hdr: true)]
        public Color colorMid  = new(0.5f, 0.2f, 1.0f, 0.9f);

        [ColorUsage(showAlpha: true, hdr: true)]
        public Color colorTail = new(0.0f, 0.1f, 0.4f, 0.0f);

        [Range(0f, 1f)]
        public float midPoint  = 0.45f;

        [Tooltip("Flip UV.x so the gradient runs in the opposite direction.")]
        public bool  flipAlong = false;

        // ── Textures ──────────────────────────────────────────────────
        [Header("Textures")]
        public Texture2D mainTex;
        public Texture2D noiseTex;
        public Vector2   mainTexTiling   = Vector2.one;
        public Vector2   mainTexOffset   = Vector2.zero;
        public Vector2   noiseTexTiling  = Vector2.one;
        public Vector2   noiseTexOffset  = Vector2.zero;

        // ── Emission ──────────────────────────────────────────────────
        [Header("Emission")]
        public float emissionStrength = 3.0f;
        public float hueShiftSpeed    = 0.0f;
        [Range(0f, 1f)]
        public float hueShiftAmount   = 0.4f;

        // ── Scroll / Pulse ────────────────────────────────────────────
        [Header("Scroll and Pulse")]
        public float scrollSpeed  = 1.5f;
        public float pulseSpeed   = 3.0f;
        [Range(0f, 1f)]
        public float pulseAmount  = 0.15f;
        public float waveSpeed    = 5.0f;
        [Range(0f, 1f)]
        public float waveStrength = 0.2f;
        public float waveFreq     = 6.0f;

        // ── Distortion ────────────────────────────────────────────────
        [Header("Distortion")]
        [Range(0f, 0.25f)]
        public float distortAmount = 0.04f;
        public float distortSpeed  = 2.5f;
        public float distortFreqA  = 6.0f;
        public float distortFreqB  = 4.0f;

        // ── Edge / Core Glow ──────────────────────────────────────────
        [Header("Edge and Core Glow")]
        public float coreGlow  = 2.5f;
        [Range(0f, 1f)]
        public float coreWidth = 0.35f;
        public float edgeGlow  = 1.5f;
        [Range(0.01f, 0.5f)]
        public float edgeWidth = 0.12f;

        // ── Sparkle ───────────────────────────────────────────────────
        [Header("Sparkle")]
        public float sparkleIntensity = 1.5f;
        public float sparkleDensity   = 60.0f;
        public float sparkleSpeed     = 6.0f;
        [Range(0f, 1f)]
        public float sparkleThreshold = 0.65f;

        // ── Speed Lines ───────────────────────────────────────────────
        [Header("Speed Lines")]
        public float lineIntensity = 0.6f;
        public float lineCount     = 12.0f;
        [Range(1f, 32f)]
        public float lineSharpness = 8.0f;
        public float lineSpeed     = 3.0f;

        // ── Noise Erosion ─────────────────────────────────────────────
        [Header("Noise Erosion")]
        [Range(0f, 1f)]
        public float noiseStrength = 0.3f;
        [Range(0f, 1f)]
        public float noiseErosion  = 0.15f;
        public float noiseTiling   = 3.0f;

        // ── Fade ──────────────────────────────────────────────────────
        [Header("Fade")]
        [Range(0f, 0.5f)]
        public float headFadeEnd   = 0.04f;
        [Range(0.5f, 1f)]
        public float tailFadeStart = 0.75f;
        [Range(0.5f, 8f)]
        public float widthFalloff  = 2.0f;

        // ── Soft Particles ────────────────────────────────────────────
        [Header("Soft Particles")]
        public bool  softParticles    = true;
        public float softParticleNear = 0.05f;
        public float softParticleFar  = 0.5f;

        // ── Blend Mode ────────────────────────────────────────────────
        [Header("Blend Mode")]
        public BlendMode srcBlend = BlendMode.SrcAlpha;
        public BlendMode dstBlend = BlendMode.One;      // additive default
        public bool      zWrite   = false;

        // ═════════════════════════════════════════════════════════════
        //  Apply / Lerp
        // ═════════════════════════════════════════════════════════════

        /// <summary>
        /// Writes every shader property from this preset onto <paramref name="mat"/>.
        /// Call after confirming a selection.
        /// </summary>
        public void ApplyToMaterial(Material mat)
        {
            if (mat == null) return;

            // Colors
            mat.SetColor(ShaderID.ColorHead, colorHead);
            mat.SetColor(ShaderID.ColorMid,  colorMid);
            mat.SetColor(ShaderID.ColorTail, colorTail);
            mat.SetFloat(ShaderID.MidPoint,  midPoint);
            mat.SetFloat(ShaderID.FlipAlong, flipAlong ? 1f : 0f);

            // Textures
            if (mainTex  != null) mat.SetTexture(ShaderID.MainTex,  mainTex);
            if (noiseTex != null) mat.SetTexture(ShaderID.NoiseTex, noiseTex);
            mat.SetTextureScale (ShaderID.MainTex,  mainTexTiling);
            mat.SetTextureOffset(ShaderID.MainTex,  mainTexOffset);
            mat.SetTextureScale (ShaderID.NoiseTex, noiseTexTiling);
            mat.SetTextureOffset(ShaderID.NoiseTex, noiseTexOffset);

            // Emission
            mat.SetFloat(ShaderID.EmissionStrength, emissionStrength);
            mat.SetFloat(ShaderID.HueShiftSpeed,    hueShiftSpeed);
            mat.SetFloat(ShaderID.HueShiftAmount,   hueShiftAmount);

            // Scroll / Pulse
            mat.SetFloat(ShaderID.ScrollSpeed,  scrollSpeed);
            mat.SetFloat(ShaderID.PulseSpeed,   pulseSpeed);
            mat.SetFloat(ShaderID.PulseAmount,  pulseAmount);
            mat.SetFloat(ShaderID.WaveSpeed,    waveSpeed);
            mat.SetFloat(ShaderID.WaveStrength, waveStrength);
            mat.SetFloat(ShaderID.WaveFreq,     waveFreq);

            // Distortion
            mat.SetFloat(ShaderID.DistortAmount, distortAmount);
            mat.SetFloat(ShaderID.DistortSpeed,  distortSpeed);
            mat.SetFloat(ShaderID.DistortFreqA,  distortFreqA);
            mat.SetFloat(ShaderID.DistortFreqB,  distortFreqB);

            // Edge / Core
            mat.SetFloat(ShaderID.CoreGlow,  coreGlow);
            mat.SetFloat(ShaderID.CoreWidth, coreWidth);
            mat.SetFloat(ShaderID.EdgeGlow,  edgeGlow);
            mat.SetFloat(ShaderID.EdgeWidth, edgeWidth);

            // Sparkle
            mat.SetFloat(ShaderID.SparkleIntensity, sparkleIntensity);
            mat.SetFloat(ShaderID.SparkleDensity,   sparkleDensity);
            mat.SetFloat(ShaderID.SparkleSpeed,     sparkleSpeed);
            mat.SetFloat(ShaderID.SparkleThreshold, sparkleThreshold);

            // Speed Lines
            mat.SetFloat(ShaderID.LineIntensity, lineIntensity);
            mat.SetFloat(ShaderID.LineCount,     lineCount);
            mat.SetFloat(ShaderID.LineSharpness, lineSharpness);
            mat.SetFloat(ShaderID.LineSpeed,     lineSpeed);

            // Noise
            mat.SetFloat(ShaderID.NoiseStrength, noiseStrength);
            mat.SetFloat(ShaderID.NoiseErosion,  noiseErosion);
            mat.SetFloat(ShaderID.NoiseTiling,   noiseTiling);

            // Fade
            mat.SetFloat(ShaderID.HeadFadeEnd,   headFadeEnd);
            mat.SetFloat(ShaderID.TailFadeStart, tailFadeStart);
            mat.SetFloat(ShaderID.WidthFalloff,  widthFalloff);

            // Soft particles
            mat.SetFloat(ShaderID.SoftParticleNear, softParticleNear);
            mat.SetFloat(ShaderID.SoftParticleFar,  softParticleFar);
            if (softParticles) mat.EnableKeyword(ShaderID.KW_SoftParticles);
            else               mat.DisableKeyword(ShaderID.KW_SoftParticles);

            // Blend mode
            mat.SetFloat(ShaderID.SrcBlend, (float)srcBlend);
            mat.SetFloat(ShaderID.DstBlend, (float)dstBlend);
            mat.SetFloat(ShaderID.ZWrite,   zWrite ? 1f : 0f);
        }

        /// <summary>
        /// Writes a per-property lerp between <paramref name="from"/> and this preset
        /// onto <paramref name="mat"/>. Used by the transition coroutine in TrailCustomizer.
        /// <para>Discrete properties (keywords, blend mode) switch at t ≥ 0.5.</para>
        /// </summary>
        public void LerpToMaterial(Material mat, TrailPreset from, float t)
        {
            if (mat == null) return;
            if (from == null) { ApplyToMaterial(mat); return; }

            mat.SetColor(ShaderID.ColorHead, Color.Lerp(from.colorHead, colorHead, t));
            mat.SetColor(ShaderID.ColorMid,  Color.Lerp(from.colorMid,  colorMid,  t));
            mat.SetColor(ShaderID.ColorTail, Color.Lerp(from.colorTail, colorTail, t));
            mat.SetFloat(ShaderID.MidPoint,  Mathf.Lerp(from.midPoint,  midPoint,  t));

            mat.SetFloat(ShaderID.EmissionStrength, Mathf.Lerp(from.emissionStrength, emissionStrength, t));
            mat.SetFloat(ShaderID.HueShiftSpeed,    Mathf.Lerp(from.hueShiftSpeed,    hueShiftSpeed,    t));
            mat.SetFloat(ShaderID.HueShiftAmount,   Mathf.Lerp(from.hueShiftAmount,   hueShiftAmount,   t));

            mat.SetFloat(ShaderID.ScrollSpeed,  Mathf.Lerp(from.scrollSpeed,  scrollSpeed,  t));
            mat.SetFloat(ShaderID.PulseSpeed,   Mathf.Lerp(from.pulseSpeed,   pulseSpeed,   t));
            mat.SetFloat(ShaderID.PulseAmount,  Mathf.Lerp(from.pulseAmount,  pulseAmount,  t));
            mat.SetFloat(ShaderID.WaveSpeed,    Mathf.Lerp(from.waveSpeed,    waveSpeed,    t));
            mat.SetFloat(ShaderID.WaveStrength, Mathf.Lerp(from.waveStrength, waveStrength, t));
            mat.SetFloat(ShaderID.WaveFreq,     Mathf.Lerp(from.waveFreq,     waveFreq,     t));

            mat.SetFloat(ShaderID.DistortAmount, Mathf.Lerp(from.distortAmount, distortAmount, t));
            mat.SetFloat(ShaderID.DistortSpeed,  Mathf.Lerp(from.distortSpeed,  distortSpeed,  t));
            mat.SetFloat(ShaderID.DistortFreqA,  Mathf.Lerp(from.distortFreqA,  distortFreqA,  t));
            mat.SetFloat(ShaderID.DistortFreqB,  Mathf.Lerp(from.distortFreqB,  distortFreqB,  t));

            mat.SetFloat(ShaderID.CoreGlow,  Mathf.Lerp(from.coreGlow,  coreGlow,  t));
            mat.SetFloat(ShaderID.CoreWidth, Mathf.Lerp(from.coreWidth, coreWidth, t));
            mat.SetFloat(ShaderID.EdgeGlow,  Mathf.Lerp(from.edgeGlow,  edgeGlow,  t));
            mat.SetFloat(ShaderID.EdgeWidth, Mathf.Lerp(from.edgeWidth, edgeWidth, t));

            mat.SetFloat(ShaderID.SparkleIntensity, Mathf.Lerp(from.sparkleIntensity, sparkleIntensity, t));
            mat.SetFloat(ShaderID.SparkleDensity,   Mathf.Lerp(from.sparkleDensity,   sparkleDensity,   t));
            mat.SetFloat(ShaderID.SparkleSpeed,     Mathf.Lerp(from.sparkleSpeed,     sparkleSpeed,     t));
            mat.SetFloat(ShaderID.SparkleThreshold, Mathf.Lerp(from.sparkleThreshold, sparkleThreshold, t));

            mat.SetFloat(ShaderID.LineIntensity, Mathf.Lerp(from.lineIntensity, lineIntensity, t));
            mat.SetFloat(ShaderID.LineCount,     Mathf.Lerp(from.lineCount,     lineCount,     t));
            mat.SetFloat(ShaderID.LineSharpness, Mathf.Lerp(from.lineSharpness, lineSharpness, t));
            mat.SetFloat(ShaderID.LineSpeed,     Mathf.Lerp(from.lineSpeed,     lineSpeed,     t));

            mat.SetFloat(ShaderID.NoiseStrength, Mathf.Lerp(from.noiseStrength, noiseStrength, t));
            mat.SetFloat(ShaderID.NoiseErosion,  Mathf.Lerp(from.noiseErosion,  noiseErosion,  t));
            mat.SetFloat(ShaderID.NoiseTiling,   Mathf.Lerp(from.noiseTiling,   noiseTiling,   t));

            mat.SetFloat(ShaderID.HeadFadeEnd,   Mathf.Lerp(from.headFadeEnd,   headFadeEnd,   t));
            mat.SetFloat(ShaderID.TailFadeStart, Mathf.Lerp(from.tailFadeStart, tailFadeStart, t));
            mat.SetFloat(ShaderID.WidthFalloff,  Mathf.Lerp(from.widthFalloff,  widthFalloff,  t));

            mat.SetFloat(ShaderID.SoftParticleNear, Mathf.Lerp(from.softParticleNear, softParticleNear, t));
            mat.SetFloat(ShaderID.SoftParticleFar,  Mathf.Lerp(from.softParticleFar,  softParticleFar,  t));

            // Discrete properties flip at the halfway point.
            if (t >= 0.5f) ApplyDiscrete(mat);
            else           from.ApplyDiscrete(mat);
        }

        // Writes properties that cannot be interpolated.
        internal void ApplyDiscrete(Material mat)
        {
            mat.SetFloat(ShaderID.FlipAlong, flipAlong ? 1f : 0f);
            mat.SetFloat(ShaderID.SrcBlend,  (float)srcBlend);
            mat.SetFloat(ShaderID.DstBlend,  (float)dstBlend);
            mat.SetFloat(ShaderID.ZWrite,    zWrite ? 1f : 0f);
            if (softParticles) mat.EnableKeyword(ShaderID.KW_SoftParticles);
            else               mat.DisableKeyword(ShaderID.KW_SoftParticles);
        }

        // ─────────────────────────────────────────────────────────────
        //  Cached shader property IDs
        // ─────────────────────────────────────────────────────────────

        /// <summary>Pre-hashed shader property IDs. Avoids string lookups at runtime.</summary>
        public static class ShaderID
        {
            public static readonly int ColorHead        = Shader.PropertyToID("_ColorHead");
            public static readonly int ColorMid         = Shader.PropertyToID("_ColorMid");
            public static readonly int ColorTail        = Shader.PropertyToID("_ColorTail");
            public static readonly int MidPoint         = Shader.PropertyToID("_MidPoint");
            public static readonly int FlipAlong        = Shader.PropertyToID("_FlipAlong");
            public static readonly int MainTex          = Shader.PropertyToID("_MainTex");
            public static readonly int NoiseTex         = Shader.PropertyToID("_NoiseTex");
            public static readonly int EmissionStrength = Shader.PropertyToID("_EmissionStrength");
            public static readonly int HueShiftSpeed    = Shader.PropertyToID("_HueShiftSpeed");
            public static readonly int HueShiftAmount   = Shader.PropertyToID("_HueShiftAmount");
            public static readonly int ScrollSpeed      = Shader.PropertyToID("_ScrollSpeed");
            public static readonly int PulseSpeed       = Shader.PropertyToID("_PulseSpeed");
            public static readonly int PulseAmount      = Shader.PropertyToID("_PulseAmount");
            public static readonly int WaveSpeed        = Shader.PropertyToID("_WaveSpeed");
            public static readonly int WaveStrength     = Shader.PropertyToID("_WaveStrength");
            public static readonly int WaveFreq         = Shader.PropertyToID("_WaveFreq");
            public static readonly int DistortAmount    = Shader.PropertyToID("_DistortAmount");
            public static readonly int DistortSpeed     = Shader.PropertyToID("_DistortSpeed");
            public static readonly int DistortFreqA     = Shader.PropertyToID("_DistortFreqA");
            public static readonly int DistortFreqB     = Shader.PropertyToID("_DistortFreqB");
            public static readonly int CoreGlow         = Shader.PropertyToID("_CoreGlow");
            public static readonly int CoreWidth        = Shader.PropertyToID("_CoreWidth");
            public static readonly int EdgeGlow         = Shader.PropertyToID("_EdgeGlow");
            public static readonly int EdgeWidth        = Shader.PropertyToID("_EdgeWidth");
            public static readonly int SparkleIntensity = Shader.PropertyToID("_SparkleIntensity");
            public static readonly int SparkleDensity   = Shader.PropertyToID("_SparkleDensity");
            public static readonly int SparkleSpeed     = Shader.PropertyToID("_SparkleSpeed");
            public static readonly int SparkleThreshold = Shader.PropertyToID("_SparkleThreshold");
            public static readonly int LineIntensity    = Shader.PropertyToID("_LineIntensity");
            public static readonly int LineCount        = Shader.PropertyToID("_LineCount");
            public static readonly int LineSharpness    = Shader.PropertyToID("_LineSharpness");
            public static readonly int LineSpeed        = Shader.PropertyToID("_LineSpeed");
            public static readonly int NoiseStrength    = Shader.PropertyToID("_NoiseStrength");
            public static readonly int NoiseErosion     = Shader.PropertyToID("_NoiseErosion");
            public static readonly int NoiseTiling      = Shader.PropertyToID("_NoiseTiling");
            public static readonly int HeadFadeEnd      = Shader.PropertyToID("_HeadFadeEnd");
            public static readonly int TailFadeStart    = Shader.PropertyToID("_TailFadeStart");
            public static readonly int WidthFalloff     = Shader.PropertyToID("_WidthFalloff");
            public static readonly int SoftParticleNear = Shader.PropertyToID("_SoftParticleNear");
            public static readonly int SoftParticleFar  = Shader.PropertyToID("_SoftParticleFar");
            public static readonly int SrcBlend         = Shader.PropertyToID("_SrcBlend");
            public static readonly int DstBlend         = Shader.PropertyToID("_DstBlend");
            public static readonly int ZWrite           = Shader.PropertyToID("_ZWrite");

            public const string KW_SoftParticles = "_SOFTPARTICLES_ON";
        }
    }
}
