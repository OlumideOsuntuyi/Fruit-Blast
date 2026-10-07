// FluidSettings.cs — FruitBlast Liquid mode visual parameters.
// The game loads Resources/Liquid/FluidSettings (created by Tools > Fruit Blast > Liquid >
// Create Fluid Settings, and automatically when the editor opens) through LiquidBinder.
// Extra instances: Assets > Create > FruitBlast > Fluid Settings, or one of the static preset
// factories below.  Hot-swap at runtime via LiquidRenderer.ApplySettings(newSettings).

using UnityEngine;

namespace FruitBlast
{
    /// <summary>
    /// ScriptableObject holding every visual parameter for the fluid layer rendered by
    /// <see cref="LiquidRenderer"/>.  Swap assets at runtime to change the look
    /// instantly.  All fields are independently togglable and range-constrained.
    /// </summary>
    [CreateAssetMenu(menuName = "FruitBlast/Fluid Settings", fileName = "FluidSettings_New")]
    public sealed class FluidSettings : ScriptableObject
    {
        /// <summary>Name of the fluid shader (see Fluid_URP.shader).</summary>
        public const string ShaderName = "FruitBlast/Fluid_URP";

        /// <summary>Number of juice flavours a level can pick (1 orange, 2 berry, 3 apple, 4 grape).</summary>
        public const int FlavourCount = 4;

        // ── Rendering ───────────────────────────────────────────────────────────────

        [Header("Rendering")]

        [Tooltip("The fluid shader.  Referenced here so the shader is pulled into builds " +
                 "together with this (Resources) asset; left empty it is looked up by name, " +
                 "which can fail in a build if nothing else references the shader.")]
        public Shader shader;

        // ── Colour ──────────────────────────────────────────────────────────────────

        [Header("Colour")]

        [Tooltip("Colour gradient of the orange flavour (the default juice).  " +
                 "Left (t = 0) = surface colour; Right (t = 1) = deep / far-wall colour.  " +
                 "Baked into a 64-texel 1-D texture and sampled per fragment.  " +
                 "The berry, apple and grape flavours use built-in gradients.")]
        public Gradient depthGradient = MakeDefaultGradient();

        [Tooltip("Overall opacity of the fluid layer (0 = invisible, 1 = fully opaque). " +
                 "Multiplied on top of any alpha in depthGradient.")]
        [Range(0f, 1f)] public float alpha = 0.9f;

        // ── Surface / Waves ──────────────────────────────────────────────────────────

        [Header("Surface / Waves")]

        [Tooltip("Enable the animated free-surface wave.")]
        public bool wavesEnabled = true;

        [Tooltip("Peak-to-trough height of the wave in cell units (0.08 = 8 % of one cell). " +
                 "Scaled down by viscosity at runtime.")]
        [Range(0f, 0.5f)] public float waveAmplitude = 0.10f;

        [Tooltip("Horizontal distance between consecutive wave crests, in cell units.")]
        [Range(1f, 20f)] public float waveWavelength = 3.5f;

        [Tooltip("Wave travel speed in cell-widths per second.  " +
                 "Viscosity scales this down at runtime.")]
        [Range(0f, 10f)] public float waveSpeed = 1.8f;

        [Tooltip("Number of summed sine octaves for a non-repetitive surface.  " +
                 "Keep at 1 on low-end devices; budget allows 2 on mid-range.")]
        [Range(1, 3)] public int waveOctaves = 2;

        // ── Noise ────────────────────────────────────────────────────────────────────

        [Header("Noise")]

        [Tooltip("Enable per-pixel value-noise colour variation so the fluid is not flat.")]
        public bool noiseEnabled = true;

        [Tooltip("±Brightness amount shifted by the noise pattern (0 = none, 0.5 = strong).")]
        [Range(0f, 0.5f)] public float noiseAmount = 0.05f;

        [Tooltip("Spatial frequency of the noise pattern in UV space.  " +
                 "Higher values = tighter, smaller patches.")]
        [Range(0.2f, 8f)] public float noiseScale = 1.5f;

        [Tooltip("Speed at which the noise pattern drifts through the fluid (UV / second). " +
                 "Viscosity scales this down at runtime.")]
        [Range(0f, 2f)] public float noiseScrollSpeed = 0.2f;

        // ── Bubbles ───────────────────────────────────────────────────────────────────

        [Header("Bubbles")]

        [Tooltip("Enable ambient rising bubbles across the filled area.")]
        public bool bubblesEnabled = true;

        [Tooltip("Bubbles spawned per second across the entire filled area (ambient rate). " +
                 "Scaled down by viscosity at runtime.")]
        [Range(0f, 30f)] public float ambientBubbleRate = 6f;

        [Tooltip("Smallest bubble world-space diameter (metres / units).")]
        [Range(0.02f, 0.35f)] public float bubbleSizeMin = 0.05f;

        [Tooltip("Largest bubble world-space diameter.")]
        [Range(0.02f, 0.35f)] public float bubbleSizeMax = 0.14f;

        [Tooltip("Base rise speed in world units per second.  " +
                 "Viscosity halves this at maximum.")]
        [Range(0.05f, 4f)] public float bubbleRiseSpeed = 0.7f;

        [Tooltip("Amplitude of horizontal sinusoidal wobble while rising (world units).")]
        [Range(0f, 0.5f)] public float bubbleWobbleAmplitude = 0.04f;

        [Tooltip("Wobble oscillation rate in cycles per second.")]
        [Range(0.5f, 8f)] public float bubbleWobbleFrequency = 2.5f;

        [Tooltip("Bubble lifetime in seconds before it fades and is recycled. " +
                 "High viscosity stretches this.")]
        [Range(0.3f, 6f)] public float bubbleLifetime = 1.6f;

        [Tooltip("Maximum simultaneous bubbles (pool size).  " +
                 "Excess spawns evict the oldest bubble.  Keep ≤ 32 on low-end.")]
        [Range(4, 64)] public int bubblePoolSize = 24;

        // ── Flow ─────────────────────────────────────────────────────────────────────

        [Header("Flow")]

        [Tooltip("Master viscosity dial.  " +
                 "0 = watery / lively (fast waves, fast bubbles, active noise).  " +
                 "1 = syrupy / heavy (slow everything).  " +
                 "Scales wave speed, noise scroll speed, bubble rate and rise speed at runtime.")]
        [Range(0f, 1f)] public float viscosity = 0.15f;

        // ── Edge / Meniscus ───────────────────────────────────────────────────────────

        [Header("Edge / Meniscus")]

        [Tooltip("Enable a bright rim where fluid meets a non-fluid cell boundary.")]
        public bool edgeHighlightEnabled = true;

        [Tooltip("Brightness added at cell edges / the meniscus rim (0 = none, 1 = full white).")]
        [Range(0f, 1f)] public float edgeHighlightStrength = 0.35f;

        // ── Fill Animation ────────────────────────────────────────────────────────────

        [Header("Fill Animation")]

        [Tooltip("Duration in seconds for a newly-filled cell to animate from empty to fully filled. " +
                 "The fill bleeds inward from the side adjacent to existing liquid, " +
                 "reading as flow entering the cell.")]
        [Range(0.05f, 2f)] public float fillAnimDuration = 0.4f;

        // ── Refraction (performance kill-switch) ──────────────────────────────────────

        [Header("Refraction")]

        [Tooltip("Enable grab-pass background distortion behind the fluid.  " +
                 "LEAVE OFF for mobile — a grab-pass doubles render cost on this layer.  " +
                 "The field is kept for completeness; the shader ignores it on the current " +
                 "URP path until a distortion pass is added.")]
        public bool refractionEnabled = false;

        // ═════════════════════════════════════════════════════════════════════════════
        #region Gradient construction helpers

        // Bright juice: golden surface, orange body, strawberry-pink depths.
        private static Gradient MakeDefaultGradient()
        {
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.80f, 0.30f), 0f),
                    new GradientColorKey(new Color(1.00f, 0.55f, 0.20f), 0.55f),
                    new GradientColorKey(new Color(0.96f, 0.30f, 0.45f), 1f),
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }

        static Gradient berryGradient, appleGradient, grapeGradient;

        /// <summary>
        /// The colour gradient of a juice flavour: 2 berry, 3 apple, 4 grape; anything else (0, 1)
        /// is the orange juice of <see cref="depthGradient"/>.
        /// </summary>
        public Gradient GradientFor(int flavour)
        {
            switch (flavour)
            {
                case 2: return berryGradient ??= MakeGradient(new Color(1.00f, 0.55f, 0.70f), new Color(0.85f, 0.15f, 0.40f));
                case 3: return appleGradient ??= MakeGradient(new Color(0.78f, 0.95f, 0.40f), new Color(0.30f, 0.70f, 0.20f));
                case 4: return grapeGradient ??= MakeGradient(new Color(0.75f, 0.55f, 0.95f), new Color(0.42f, 0.18f, 0.70f));
                default: return depthGradient;
            }
        }

#if UNITY_EDITOR
        // A freshly created asset picks up the fluid shader so builds include it.
        private void Reset()
        {
            if (shader == null) shader = Shader.Find(ShaderName);
        }
#endif

        private static Gradient MakeGradient(Color surface, Color deep)
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(surface, 0f), new GradientColorKey(deep, 1f) },
                new[] { new GradientAlphaKey(1f, 0f),      new GradientAlphaKey(1f, 1f) });
            return g;
        }

        #endregion

        // ═════════════════════════════════════════════════════════════════════════════
        #region Built-in preset factories

        // Each factory returns a fresh ScriptableObject instance (not saved to disk).
        // To get a saved asset, call AssetDatabase.CreateAsset in an Editor script.

        /// <summary>
        /// Translucent blue-cyan gradient, fast small ripples, frequent small fast-rising
        /// bubbles, low viscosity, mild colour noise.
        /// </summary>
        public static FluidSettings CreateWaterPreset()
        {
            var s = CreateInstance<FluidSettings>();
            s.name              = "Water";
            s.depthGradient     = MakeGradient(new Color(0.50f, 0.85f, 1.00f),
                                               new Color(0.10f, 0.40f, 0.75f));
            s.alpha             = 0.80f;
            s.wavesEnabled      = true;
            s.waveAmplitude     = 0.07f;
            s.waveWavelength    = 3.5f;
            s.waveSpeed         = 2.0f;
            s.waveOctaves       = 2;
            s.noiseEnabled      = true;
            s.noiseAmount       = 0.05f;
            s.noiseScale        = 1.5f;
            s.noiseScrollSpeed  = 0.30f;
            s.bubblesEnabled    = true;
            s.ambientBubbleRate = 5f;
            s.bubbleSizeMin     = 0.03f;
            s.bubbleSizeMax     = 0.08f;
            s.bubbleRiseSpeed   = 0.80f;
            s.bubbleWobbleAmplitude  = 0.04f;
            s.bubbleWobbleFrequency  = 3.0f;
            s.bubbleLifetime    = 1.5f;
            s.bubblePoolSize    = 24;
            s.viscosity         = 0.10f;
            s.edgeHighlightEnabled   = true;
            s.edgeHighlightStrength  = 0.30f;
            s.fillAnimDuration  = 0.30f;
            return s;
        }

        /// <summary>
        /// Opaque off-white gradient, very gentle slow waves, almost no transparency,
        /// sparse tiny bubbles, medium-high viscosity, soft warm noise, subtle gradient.
        /// </summary>
        public static FluidSettings CreateMilkPreset()
        {
            var s = CreateInstance<FluidSettings>();
            s.name              = "Milk";
            s.depthGradient     = MakeGradient(new Color(0.97f, 0.95f, 0.92f),
                                               new Color(0.88f, 0.85f, 0.78f));
            s.alpha             = 0.97f;
            s.wavesEnabled      = true;
            s.waveAmplitude     = 0.02f;
            s.waveWavelength    = 6.0f;
            s.waveSpeed         = 0.40f;
            s.waveOctaves       = 1;
            s.noiseEnabled      = true;
            s.noiseAmount       = 0.03f;
            s.noiseScale        = 0.8f;
            s.noiseScrollSpeed  = 0.05f;
            s.bubblesEnabled    = true;
            s.ambientBubbleRate = 1.0f;
            s.bubbleSizeMin     = 0.02f;
            s.bubbleSizeMax     = 0.05f;
            s.bubbleRiseSpeed   = 0.30f;
            s.bubbleWobbleAmplitude  = 0.02f;
            s.bubbleWobbleFrequency  = 1.5f;
            s.bubbleLifetime    = 3.0f;
            s.bubblePoolSize    = 10;
            s.viscosity         = 0.75f;
            s.edgeHighlightEnabled   = true;
            s.edgeHighlightStrength  = 0.15f;
            s.fillAnimDuration  = 0.60f;
            return s;
        }

        /// <summary>
        /// Translucent amber-cola gradient, lively surface, lots of small fast bubbles
        /// (fizz), low viscosity, brighter meniscus.
        /// </summary>
        public static FluidSettings CreateSodaPreset()
        {
            var s = CreateInstance<FluidSettings>();
            s.name              = "Soda";
            s.depthGradient     = MakeGradient(new Color(0.85f, 0.50f, 0.08f),
                                               new Color(0.28f, 0.12f, 0.02f));
            s.alpha             = 0.72f;
            s.wavesEnabled      = true;
            s.waveAmplitude     = 0.05f;
            s.waveWavelength    = 2.5f;
            s.waveSpeed         = 3.0f;
            s.waveOctaves       = 2;
            s.noiseEnabled      = true;
            s.noiseAmount       = 0.12f;
            s.noiseScale        = 2.0f;
            s.noiseScrollSpeed  = 0.50f;
            s.bubblesEnabled    = true;
            s.ambientBubbleRate = 15f;
            s.bubbleSizeMin     = 0.02f;
            s.bubbleSizeMax     = 0.06f;
            s.bubbleRiseSpeed   = 1.50f;
            s.bubbleWobbleAmplitude  = 0.02f;
            s.bubbleWobbleFrequency  = 4.0f;
            s.bubbleLifetime    = 1.0f;
            s.bubblePoolSize    = 32;
            s.viscosity         = 0.05f;
            s.edgeHighlightEnabled   = true;
            s.edgeHighlightStrength  = 0.50f;
            s.fillAnimDuration  = 0.20f;
            return s;
        }

        /// <summary>
        /// Semi-opaque vivid pink-purple, thick slow wobbly waves (high amplitude, low
        /// speed), no/rare large slow bubbles, very high viscosity, gelatinous wobble.
        /// </summary>
        public static FluidSettings CreateJellyPreset()
        {
            var s = CreateInstance<FluidSettings>();
            s.name              = "Jelly";
            s.depthGradient     = MakeGradient(new Color(0.90f, 0.20f, 0.60f),
                                               new Color(0.45f, 0.08f, 0.75f));
            s.alpha             = 0.88f;
            s.wavesEnabled      = true;
            s.waveAmplitude     = 0.15f;
            s.waveWavelength    = 5.0f;
            s.waveSpeed         = 0.30f;
            s.waveOctaves       = 1;
            s.noiseEnabled      = true;
            s.noiseAmount       = 0.04f;
            s.noiseScale        = 0.6f;
            s.noiseScrollSpeed  = 0.03f;
            s.bubblesEnabled    = true;
            s.ambientBubbleRate = 0.3f;
            s.bubbleSizeMin     = 0.10f;
            s.bubbleSizeMax     = 0.20f;
            s.bubbleRiseSpeed   = 0.15f;
            s.bubbleWobbleAmplitude  = 0.06f;
            s.bubbleWobbleFrequency  = 1.0f;
            s.bubbleLifetime    = 5.0f;
            s.bubblePoolSize    = 8;
            s.viscosity         = 0.95f;
            s.edgeHighlightEnabled   = true;
            s.edgeHighlightStrength  = 0.20f;
            s.fillAnimDuration  = 0.80f;
            return s;
        }

        #endregion
    }
}
