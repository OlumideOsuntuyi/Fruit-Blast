// LostOasis.SpriteEffector — SpriteEffectorPreset.cs
using System.Collections.Generic;
using UnityEngine;

namespace LostOasis.SpriteEffector
{
    /// <summary>
    /// A saved stack of sprite effects — the sprite twin of
    /// <see cref="LostOasis.TextEffector.TextEffectorPreset"/>. Drop one on any effector via
    /// <see cref="SpriteEffectorBase.ApplyPreset"/> to get the same look. Presets are plain
    /// assets, so they diff and merge.
    /// </summary>
    [CreateAssetMenu(fileName = "SpriteEffectorPreset", menuName = "Lost Oasis/Sprite Effector Preset", order = 201)]
    public class SpriteEffectorPreset : ScriptableObject
    {
        [TextArea(1, 4)] public string description;

        [SerializeReference] public List<SpriteEffectorModule> modules = new List<SpriteEffectorModule>();
        public SpriteEffectorLayerSet layers = new SpriteEffectorLayerSet();

        [Tooltip("Also copy the layer settings when this preset is applied.")]
        public bool includeLayers = true;

        [Tooltip("Also copy the grid settings below when this preset is applied.")]
        public bool includeGrid = true;

        [Tooltip("Horizontal subdivisions of the sprite while this preset is in force.")]
        [Range(1, 64)] public int columns = 1;

        [Tooltip("Vertical subdivisions of the sprite while this preset is in force.")]
        [Range(1, 64)] public int rows = 1;

        [Tooltip("Let the effect stack raise the grid to whatever it needs.")]
        public bool autoGrid = true;
    }
}
