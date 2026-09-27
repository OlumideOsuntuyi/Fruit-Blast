// LostOasis.TextEffector — TextEffectorPreset.cs
using System.Collections.Generic;
using UnityEngine;

namespace LostOasis.TextEffector
{
    /// <summary>
    /// A saved stack of effects. Create one from the inspector's Preset menu, then drop it on
    /// any other text to get the same look. Presets are plain assets, so they diff and merge.
    /// </summary>
    [CreateAssetMenu(fileName = "TextEffectorPreset", menuName = "Lost Oasis/Text Effector Preset", order = 200)]
    public class TextEffectorPreset : ScriptableObject
    {
        [TextArea(1, 4)] public string description;

        [SerializeReference] public List<TextEffectorModule> modules = new List<TextEffectorModule>();
        public TextEffectorLayerSet layers = new TextEffectorLayerSet();
        public TextEffectorStyle style = new TextEffectorStyle();

        [Tooltip("Also copy the layer settings when this preset is applied.")]
        public bool includeLayers = true;
        [Tooltip("Also copy the shader style settings when this preset is applied.")]
        public bool includeStyle = true;
    }
}
