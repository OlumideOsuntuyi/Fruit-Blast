using UnityEditor;
using UnityEngine;

namespace LostOasis.SDF.Editor
{
    [CustomEditor(typeof(SDFStar), true)]
    [CanEditMultipleObjects]
    public class SDFStarEditor : SDFGraphicEditor
    {
        SerializedProperty m_Points, m_InnerRadius, m_Rotation, m_TipRound, m_InnerRound, m_Twist, m_Jitter, m_Seed;

        protected override void OnEnable()
        {
            base.OnEnable();
            m_Points      = serializedObject.FindProperty("m_Points");
            m_InnerRadius = serializedObject.FindProperty("m_InnerRadius");
            m_Rotation    = serializedObject.FindProperty("m_Rotation");
            m_TipRound    = serializedObject.FindProperty("m_TipRound");
            m_InnerRound  = serializedObject.FindProperty("m_InnerRound");
            m_Twist       = serializedObject.FindProperty("m_Twist");
            m_Jitter      = serializedObject.FindProperty("m_Jitter");
            m_Seed        = serializedObject.FindProperty("m_Seed");
        }

        protected override void DrawPresets()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Reward Star", EditorStyles.miniButtonLeft)) Preset(5, 0.55f, 0f, 8f, 3f, 0f);
                if (GUILayout.Button("Sparkle", EditorStyles.miniButtonMid))     Preset(4, 0.12f, 45f, 1f, 0f, 0f);
                if (GUILayout.Button("Burst", EditorStyles.miniButtonMid))       Preset(12, 0.7f, 0f, 2f, 2f, 0f);
                if (GUILayout.Button("Pinwheel", EditorStyles.miniButtonRight))  Preset(6, 0.45f, 0f, 6f, 2f, 0.6f);
            }
        }

        void Preset(int pts, float inner, float rot, float tip, float innerR, float twist)
        {
            m_Points.intValue = pts;
            m_InnerRadius.floatValue = inner;
            m_Rotation.floatValue = rot;
            m_TipRound.floatValue = tip;
            m_InnerRound.floatValue = innerR;
            m_Twist.floatValue = twist;
        }

        protected override void DrawShapeSection()
        {
            EditorGUILayout.PropertyField(m_Points, new GUIContent("Points"));
            EditorGUILayout.PropertyField(m_InnerRadius, new GUIContent("Inner Radius"));

            var star = target as SDFStar;
            if (star != null && !serializedObject.isEditingMultipleObjects)
            {
                float ratio = star.innerRadius * star.MaxInnerRadius;
                EditorGUILayout.LabelField(
                    string.Format("   = {0:0.000} of the outer radius   (max for {1} points is {2:0.000}, m = {3:0.00})",
                        ratio, star.points, star.MaxInnerRadius, star.NotchParameter),
                    EditorStyles.miniLabel);
            }

            EditorGUILayout.PropertyField(m_Rotation, new GUIContent("Rotation"));

            EditorGUILayout.Space(2f);
            EditorGUILayout.LabelField("Rounding", EditorStyles.miniBoldLabel);
            EditorGUILayout.PropertyField(m_TipRound, new GUIContent("Tips"));
            EditorGUILayout.PropertyField(m_InnerRound, new GUIContent("Inner Corners"));

            EditorGUILayout.Space(2f);
            EditorGUILayout.LabelField("Distortion", EditorStyles.miniBoldLabel);
            EditorGUILayout.PropertyField(m_Twist, new GUIContent("Twist"));
            EditorGUILayout.PropertyField(m_Jitter, new GUIContent("Point Jitter"));
            if (m_Jitter.floatValue > 0f)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.PropertyField(m_Seed, new GUIContent("Seed"));
                    if (GUILayout.Button("Reroll", GUILayout.Width(58f)))
                        m_Seed.intValue = Random.Range(0, 9999);
                }
            }

            if (m_Twist.floatValue != 0f)
                EditorGUILayout.HelpBox(
                    "Twist bends the field. The shader applies a Lipschitz correction and field " +
                    "renormalisation so outline and bevel widths stay even.", MessageType.Info);

            EditorGUILayout.LabelField(
                "To spin the star, use the Animation section's Spin channel - it rotates in the " +
                "fragment shader, so the mesh and the transform never change and batching holds.",
                EditorStyles.wordWrappedMiniLabel);
        }
    }
}
