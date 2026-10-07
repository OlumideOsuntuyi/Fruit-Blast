using UnityEditor;
using UnityEngine;

namespace LostOasis.SDF.Editor
{
    /// <summary>One-line corner editor: type on the left, amount on the right.</summary>
    [CustomPropertyDrawer(typeof(SDFCorner))]
    public class SDFCornerDrawer : PropertyDrawer
    {
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
            => EditorGUIUtility.singleLineHeight;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            var type  = property.FindPropertyRelative("type");
            var size  = property.FindPropertyRelative("size");
            var blend = property.FindPropertyRelative("blend");

            var content = EditorGUI.PrefixLabel(position, GUIUtility.GetControlID(FocusType.Passive), label);

            int oldIndent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;

            bool rc = (SDFCornerType)type.enumValueIndex == SDFCornerType.RoundedChamfer;
            bool sharp = (SDFCornerType)type.enumValueIndex == SDFCornerType.Sharp;

            float w = content.width;
            float typeW = rc ? w * 0.42f : w * 0.55f;
            float rest  = w - typeW - 4f;

            EditorGUI.PropertyField(new Rect(content.x, content.y, typeW, content.height), type, GUIContent.none);

            if (!sharp)
            {
                if (rc)
                {
                    float half = (rest - 4f) * 0.5f;
                    EditorGUI.PropertyField(new Rect(content.x + typeW + 4f, content.y, half, content.height),
                        size, GUIContent.none);
                    EditorGUI.PropertyField(new Rect(content.x + typeW + 8f + half, content.y, half, content.height),
                        blend, GUIContent.none);
                }
                else
                {
                    EditorGUI.PropertyField(new Rect(content.x + typeW + 4f, content.y, rest, content.height),
                        size, GUIContent.none);
                }
            }

            EditorGUI.indentLevel = oldIndent;
            EditorGUI.EndProperty();
        }
    }
}
