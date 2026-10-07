using UnityEditor;
using UnityEngine;

namespace LostOasis.SDF.Editor
{
    [CustomEditor(typeof(SDFRectangle), true)]
    [CanEditMultipleObjects]
    public class SDFRectangleEditor : SDFGraphicEditor
    {
        SerializedProperty m_UniformCorners, m_Uniform, m_TL, m_TR, m_BR, m_BL, m_Skew, m_Taper;

        protected override void OnEnable()
        {
            base.OnEnable();
            m_UniformCorners = serializedObject.FindProperty("m_UniformCorners");
            m_Uniform = serializedObject.FindProperty("m_Uniform");
            m_TL = serializedObject.FindProperty("m_TopLeft");
            m_TR = serializedObject.FindProperty("m_TopRight");
            m_BR = serializedObject.FindProperty("m_BottomRight");
            m_BL = serializedObject.FindProperty("m_BottomLeft");
            m_Skew = serializedObject.FindProperty("m_Skew");
            m_Taper = serializedObject.FindProperty("m_Taper");
        }

        protected override void DrawPresets()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Card", EditorStyles.miniButtonLeft)) ApplyCard();
                if (GUILayout.Button("Pill", EditorStyles.miniButtonMid)) ApplyPill();
                if (GUILayout.Button("Ticket", EditorStyles.miniButtonMid)) ApplyTicket();
                if (GUILayout.Button("Tab", EditorStyles.miniButtonRight)) ApplyTab();
            }
        }

        protected override void DrawShapeSection()
        {
            EditorGUILayout.PropertyField(m_UniformCorners, new GUIContent("Uniform Corners"));

            if (m_UniformCorners.boolValue)
            {
                EditorGUILayout.PropertyField(m_Uniform, new GUIContent("Corner"));
            }
            else
            {
                EditorGUILayout.LabelField("Per Corner", EditorStyles.miniBoldLabel);
                EditorGUILayout.PropertyField(m_TL, new GUIContent("Top Left"));
                EditorGUILayout.PropertyField(m_TR, new GUIContent("Top Right"));
                EditorGUILayout.PropertyField(m_BR, new GUIContent("Bottom Right"));
                EditorGUILayout.PropertyField(m_BL, new GUIContent("Bottom Left"));

                EditorGUILayout.LabelField(
                    "Each distinct corner family in use adds one shader_feature. " +
                    "Mixing Round with Chamfer costs two cheap max() terms, not two shapes.",
                    EditorStyles.wordWrappedMiniLabel);
            }

            EditorGUILayout.Space(4f);
            EditorGUILayout.PropertyField(m_Skew, new GUIContent("Skew (shear x, shear y)"));
            EditorGUILayout.PropertyField(m_Taper, new GUIContent("Taper (width, height)"));

            if (m_Skew.vector2Value != Vector2.zero || m_Taper.vector2Value != Vector2.zero)
                EditorGUILayout.HelpBox(
                    "Skew and taper turn the box into an implicit function, so field renormalisation " +
                    "switches on automatically (~10 ALU) to keep outline and bevel widths even.",
                    MessageType.Info);
        }

        // ---- presets ----
        void SetAllCorners(SDFCornerType type, float size, float blend = 0.5f)
        {
            m_UniformCorners.boolValue = true;
            m_Uniform.FindPropertyRelative("type").enumValueIndex = (int)type;
            m_Uniform.FindPropertyRelative("size").floatValue = size;
            m_Uniform.FindPropertyRelative("blend").floatValue = blend;
        }

        void ApplyCard()
        {
            SetAllCorners(SDFCornerType.Round, 22f);
            m_Skew.vector2Value = Vector2.zero;
            m_Taper.vector2Value = Vector2.zero;
            foreach (var t in targets)
            {
                var g = t as SDFRectangle;
                if (g == null) continue;
                var sh = g.Shadow; sh.drop = true; sh.offset = new Vector2(0f, -6f); sh.blur = 10f; g.Shadow = sh;
                var gr = g.Gradient; gr.mode = SDFGradientMode.Linear; gr.angle = 90f; g.Gradient = gr;
            }
        }

        void ApplyPill()
        {
            SetAllCorners(SDFCornerType.Round, 999f);
            m_Skew.vector2Value = Vector2.zero;
            m_Taper.vector2Value = Vector2.zero;
        }

        void ApplyTicket()
        {
            m_UniformCorners.boolValue = false;
            SetCorner(m_TL, SDFCornerType.Round, 8f);
            SetCorner(m_TR, SDFCornerType.Round, 8f);
            SetCorner(m_BR, SDFCornerType.Chamfer, 22f);
            SetCorner(m_BL, SDFCornerType.Chamfer, 22f);
        }

        void ApplyTab()
        {
            m_UniformCorners.boolValue = false;
            SetCorner(m_TL, SDFCornerType.Round, 20f);
            SetCorner(m_TR, SDFCornerType.Round, 20f);
            SetCorner(m_BR, SDFCornerType.Sharp, 0f);
            SetCorner(m_BL, SDFCornerType.Sharp, 0f);
        }

        static void SetCorner(SerializedProperty p, SDFCornerType t, float s)
        {
            p.FindPropertyRelative("type").enumValueIndex = (int)t;
            p.FindPropertyRelative("size").floatValue = s;
        }
    }
}
