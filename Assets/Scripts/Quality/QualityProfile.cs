using System;

using UnityEngine;

namespace FruitBlast.Quality
{
    /// <summary>The four picture-quality presets, from lightest to richest.</summary>
    public enum QualityTier { Saver = 0, Balanced = 1, Juicy = 2, Max = 3 }

    /// <summary>
    /// Everything one quality tier switches. Levels are small integers so systems can compare them
    /// ("liquid >= 2") instead of reading several booleans. Every consumer must render something
    /// sensible at level 0; that is the still, cheap version.
    /// </summary>
    [Serializable]
    public sealed class QualityProfile
    {
        [Tooltip("Application.targetFrameRate. 120 is only used where the display supports it.")]
        public int frameRate = 60;
        [Tooltip("URP render scale for the world camera (UI overlays are unaffected). Player builds only.")]
        [Range(0.5f, 1f)] public float renderScale = 1f;
        [Tooltip("Multiplier on board particle counts (FruitFX budget).")]
        [Range(0.1f, 1.5f)] public float particles = 1f;
        [Tooltip("0 flat fills, 1 one wave octave and bubbles, 2 two octaves plus stains and liquid text, 3 three octaves and refraction.")]
        [Range(0, 3)] public int liquid = 2;
        [Tooltip("0 a plain fade, 1 the juice pour, 2 the pour with a splash.")]
        [Range(0, 2)] public int juicePour = 1;
        [Tooltip("0 straight edges, 1 a still hand-cut wobble, 2 the wobble boils on hero moments.")]
        [Range(0, 2)] public int paperEdges = 1;
        [Tooltip("0 tags and jars hold still, 1 spring physics, 2 springs plus device-tilt slosh (needs the Tilt toggle).")]
        [Range(0, 2)] public int physics = 1;
        [Tooltip("0 still backdrop, 1 sway and critters, 2 sway plus tilt parallax (needs the Tilt toggle).")]
        [Range(0, 2)] public int backdrop = 1;
        [Tooltip("0 pieces hold still, 1 breathing and sway, 2 plus glints, 3 every special idle.")]
        [Range(0, 3)] public int pieceIdle = 2;
        [Tooltip("Soft bloom on the post stack, where the scene has one.")]
        public bool bloom;

        public QualityProfile Clone() => (QualityProfile)MemberwiseClone();

        public static QualityProfile Default(QualityTier tier)
        {
            switch (tier)
            {
                case QualityTier.Saver:
                    return new QualityProfile { frameRate = 30, renderScale = 0.75f, particles = 0.4f, liquid = 0, juicePour = 0, paperEdges = 0, physics = 0, backdrop = 0, pieceIdle = 0, bloom = false };
                case QualityTier.Balanced:
                    return new QualityProfile { frameRate = 60, renderScale = 0.9f, particles = 0.7f, liquid = 1, juicePour = 1, paperEdges = 1, physics = 1, backdrop = 1, pieceIdle = 1, bloom = false };
                case QualityTier.Juicy:
                    return new QualityProfile { frameRate = 60, renderScale = 1f, particles = 1f, liquid = 2, juicePour = 1, paperEdges = 2, physics = 1, backdrop = 2, pieceIdle = 2, bloom = true };
                default:
                    return new QualityProfile { frameRate = 120, renderScale = 1f, particles = 1.3f, liquid = 3, juicePour = 2, paperEdges = 2, physics = 2, backdrop = 2, pieceIdle = 3, bloom = true };
            }
        }
    }

    /// <summary>
    /// Optional overrides for the four presets (<c>Resources/Quality/QualityProfiles</c>, created by
    /// Tools ▸ Fruit Blast ▸ Quality ▸ Create Profiles). Without the asset the built-in defaults apply.
    /// </summary>
    [CreateAssetMenu(menuName = "Fruit Blast/Quality Profiles", fileName = "QualityProfiles")]
    public sealed class QualityProfiles : ScriptableObject
    {
        public const string ResourcePath = "Quality/QualityProfiles";

        public QualityProfile saver = QualityProfile.Default(QualityTier.Saver);
        public QualityProfile balanced = QualityProfile.Default(QualityTier.Balanced);
        public QualityProfile juicy = QualityProfile.Default(QualityTier.Juicy);
        public QualityProfile max = QualityProfile.Default(QualityTier.Max);

        [Header("Auto governor")]
        [Tooltip("Seconds the slow 90th-percentile frame time must last before Auto drops a tier.")]
        public float dropAfter = 3f;
        [Tooltip("Seconds of headroom before Auto tries a tier up again.")]
        public float raiseAfter = 30f;
        [Tooltip("A frame counts as slow above this multiple of the target frame time.")]
        public float slowFactor = 1.2f;
        [Tooltip("Headroom means the 90th percentile stays under this multiple of the target frame time.")]
        public float headroomFactor = 0.75f;

        public QualityProfile For(QualityTier tier)
        {
            switch (tier)
            {
                case QualityTier.Saver: return saver;
                case QualityTier.Balanced: return balanced;
                case QualityTier.Juicy: return juicy;
                default: return max;
            }
        }
    }
}
