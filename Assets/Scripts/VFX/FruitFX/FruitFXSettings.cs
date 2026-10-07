using TMPro;

using UnityEngine;

namespace FruitBlast.FX
{
    public enum FXQuality
    {
        /// <summary>Pick from device memory and core count at startup.</summary>
        Auto,
        Low,
        Medium,
        High
    }

    /// <summary>
    /// Tunables for the board effects. Lives at <c>Resources/FruitFXSettings</c> so the
    /// effect system can boot itself without touching any scene.
    /// </summary>
    [CreateAssetMenu(menuName = "Fruit Blast/FX Settings", fileName = "FruitFXSettings")]
    public sealed class FruitFXSettings : ScriptableObject
    {
        public const string ResourcePath = "FruitFXSettings";

        [Header("Atlas")]
        [Tooltip("The FruitFX sprite atlas. Every board effect draws from this one texture.")]
        public Texture2D atlas;
        [Tooltip("The sprites of the atlas. Effects look them up by name.")]
        public Sprite[] sprites;
        [Tooltip("FruitBlast/FX Particle.")]
        public Shader particleShader;

        [Header("Text")]
        [Tooltip("Font for combo words and score popups.")]
        public TMP_FontAsset comboFont;
        [Tooltip("Used when the font's own material shader is not supported on this device.")]
        public Shader textFallbackShader;

        [Header("Budget")]
        public FXQuality quality = FXQuality.Auto;
        [Tooltip("Particle pool size for the effects drawn above the pieces, at High quality.")]
        [Range(256, 4000)] public int maxParticles = 1600;
        [Tooltip("When many pieces pop in one frame, per-pop detail is scaled down past this many pops.")]
        [Range(4, 80)] public int popDetailFalloff = 18;

        [Header("Feel")]
        public bool screenShake = true;
        [Range(0f, 2f)] public float shakeScale = 1f;
        public bool comboWords = true;
        public bool scorePopups = true;
        [Tooltip("Adds effects to the HUD at runtime: star bursts, target pulses, low-moves warning.")]
        public bool hudEffects = true;
        [Tooltip("Skip the old per-pop ParticleSystem prefabs and trail specials while FruitFX is running.")]
        public bool replaceLegacyEffects = true;
        [Tooltip("Makes the fish face the way it swims and wiggle while it flies.")]
        public bool animateFish = true;

        [Header("Sorting (Default layer)")]
        public int underSortingOrder = BoardLayers.FxUnder;
        public int overSortingOrder = 60;
        public int textSortingOrder = 80;
        public int flyerSortingOrder = 70;

        [Header("Juice colours by item id (0 = fallback)")]
        public Color[] juiceColors =
        {
            new Color(1f, 1f, 1f),
            new Color(0.33f, 0.43f, 0.98f),   // 1 blueberry
            new Color(0.40f, 0.82f, 0.30f),   // 2 cucumber
            new Color(1.00f, 0.62f, 0.10f),   // 3 orange
            new Color(0.70f, 0.28f, 0.90f),   // 4 grapes
            new Color(0.96f, 0.20f, 0.24f),   // 5 apple
            new Color(1.00f, 0.82f, 0.18f),   // 6 pineapple
        };

        [Header("Combo words")]
        [Tooltip("Shown on consecutive cascades, starting at First Combo Word At.")]
        public string[] comboWordList = { "Juicy!", "Fresh!", "Delicious!", "Fruitastic!", "Tutti Frutti!" };
        [Min(2)] public int firstComboWordAt = 3;
        public string bonusRoundText = "Fruit Frenzy!";

        public Color JuiceColor(int itemId)
        {
            if (juiceColors == null || juiceColors.Length == 0) return Color.white;
            return (uint)itemId < (uint)juiceColors.Length ? juiceColors[itemId] : juiceColors[0];
        }
    }
}
