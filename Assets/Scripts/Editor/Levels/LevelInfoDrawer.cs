#if UNITY_EDITOR
using System.Collections.Generic;

using UnityEditor;

using UnityEngine;

namespace FruitBlast.EditorTools
{
    /// <summary>
    /// Contextual inspector for <see cref="LevelInfo"/>: shows the common fields plus only the
    /// fields that matter for the selected <see cref="GameMode"/> and active modifiers. Applies
    /// anywhere a LevelInfo is serialized (e.g. <c>LevelGroup.Levels</c>).
    /// </summary>
    [CustomPropertyDrawer(typeof(LevelInfo))]
    public class LevelInfoDrawer : PropertyDrawer
    {
        const float Spacing = 2f;
        static float Line => EditorGUIUtility.singleLineHeight;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            var foldRect = new Rect(position.x, position.y, position.width, Line);
            property.isExpanded = EditorGUI.Foldout(foldRect, property.isExpanded, label, true);

            if (property.isExpanded)
            {
                EditorGUI.indentLevel++;
                float y = position.y + Line + Spacing;
                foreach (var p in Visible(property))
                {
                    float h = EditorGUI.GetPropertyHeight(p, true);
                    EditorGUI.PropertyField(new Rect(position.x, y, position.width, h), p, true);
                    y += h + Spacing;
                }
                EditorGUI.indentLevel--;
            }

            EditorGUI.EndProperty();
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            float h = Line;
            if (property.isExpanded)
                foreach (var p in Visible(property))
                    h += EditorGUI.GetPropertyHeight(p, true) + Spacing;
            return h;
        }

        /// <summary>The ordered set of properties to display for the current mode/modifiers.</summary>
        static IEnumerable<SerializedProperty> Visible(SerializedProperty root)
        {
            var names = new List<string> { "level", "board", "maxMoves", "maxTime", "gravity", "acceptableTypes", "mode" };

            var modeProp = root.FindPropertyRelative("mode");
            var mode = (GameMode)(modeProp != null ? modeProp.enumValueIndex : 0);

            switch (mode)
            {
                case GameMode.Pieces: names.Add("targetType"); names.Add("targetTypeAmount"); break;
                case GameMode.Target: names.Add("targetScore"); break;
                case GameMode.Freedom: names.Add("freedomReleaseAmount"); names.Add("freedomLockLevels"); break;
                case GameMode.Liquid: names.Add("liquidFillAmount"); names.Add("liquidSources"); names.Add("liquidFlavour"); break;
            }
            if (mode != GameMode.Target) names.Add("targetScore"); // star scoring

            names.Add("gravityShiftEnabled");
            var shift = root.FindPropertyRelative("gravityShiftEnabled");
            if (shift != null && shift.boolValue)
            {
                names.Add("gravityShiftInterval");
                names.Add("gravityShiftTriggerItem");
                names.Add("gravityShiftSequence");
            }

            names.Add("useSeed");
            var seed = root.FindPropertyRelative("useSeed");
            if (seed != null && seed.boolValue) names.Add("seed");

            foreach (var n in names)
            {
                var p = root.FindPropertyRelative(n);
                if (p != null) yield return p;
            }
        }
    }
}
#endif
