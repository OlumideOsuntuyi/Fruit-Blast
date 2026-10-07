using UnityEditor;

using UnityEngine;

namespace LostOasis.SDF.Editor
{
    [CustomEditor(typeof(SDFTitleBar), true)]
    [CanEditMultipleObjects]
    public class SDFTitleBarEditor : SDFGraphicEditor
    {
        SerializedProperty m_Pattern;
        SerializedProperty m_ArcTop, m_ArcBottom, m_ArcSharpTop, m_ArcSharpBottom, m_ArcBias, m_BodyRound;
        SerializedProperty m_EdgeWidth, m_EdgeHeight, m_EdgeOffset, m_EdgeArc, m_EdgeArcSharp, m_EdgeRound, m_EdgeSlant, m_FoldSize;
        SerializedProperty m_PartTint, m_PartDarken;

        protected override void OnEnable()
        {
            base.OnEnable();
            m_Pattern = serializedObject.FindProperty("m_RibbonPattern");
            m_ArcTop = serializedObject.FindProperty("m_ArcTop");
            m_ArcBottom = serializedObject.FindProperty("m_ArcBottom");
            m_ArcSharpTop = serializedObject.FindProperty("m_ArcSharpnessTop");
            m_ArcSharpBottom = serializedObject.FindProperty("m_ArcSharpnessBottom");
            m_ArcBias = serializedObject.FindProperty("m_ArcBias");
            m_BodyRound = serializedObject.FindProperty("m_BodyRound");
            m_EdgeWidth = serializedObject.FindProperty("m_EdgeWidth");
            m_EdgeHeight = serializedObject.FindProperty("m_EdgeHeight");
            m_EdgeOffset = serializedObject.FindProperty("m_EdgeOffset");
            m_EdgeArc = serializedObject.FindProperty("m_EdgeArc");
            m_EdgeArcSharp = serializedObject.FindProperty("m_EdgeArcSharpness");
            m_EdgeRound = serializedObject.FindProperty("m_EdgeRound");
            m_EdgeSlant = serializedObject.FindProperty("m_EdgeSlant");
            m_FoldSize = serializedObject.FindProperty("m_FoldSize");
            m_PartTint = serializedObject.FindProperty("m_PartTint");
            m_PartDarken = serializedObject.FindProperty("m_PartDarken");
        }

        protected override void DrawPresets()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Level-Up Plaque", EditorStyles.miniButtonLeft))
                {
                    foreach (var t in targets)
                    {
                        var g = t as SDFTitleBar;
                        if (g == null) continue;
                        Undo.RecordObject(g, "Apply Plaque Preset");
                        g.ApplyLevelUpPlaquePreset();
                    }
                    serializedObject.Update();
                }
                if (GUILayout.Button("Classic Ribbon", EditorStyles.miniButtonRight))
                {
                    foreach (var t in targets)
                    {
                        var g = t as SDFTitleBar;
                        if (g == null) continue;
                        Undo.RecordObject(g, "Apply Ribbon Preset");
                        g.ApplyClassicRibbonPreset();
                    }
                    serializedObject.Update();
                }
            }
        }

        protected override void DrawShapeSection()
        {
            EditorGUILayout.PropertyField(m_Pattern, new GUIContent("Pattern"));
            var pattern = (SDFRibbonPattern)m_Pattern.enumValueIndex;

            EditorGUILayout.Space(3f);
            EditorGUILayout.LabelField("Main Arc", EditorStyles.miniBoldLabel);
            EditorGUILayout.PropertyField(m_ArcTop, new GUIContent("Top Amount"));
            EditorGUILayout.PropertyField(m_ArcSharpTop, new GUIContent("Top Sharpness"));
            SDFEditorUtil.ArcProfilePreview(m_ArcSharpTop.floatValue, m_ArcTop.floatValue, "Top edge");

            EditorGUILayout.PropertyField(m_ArcBottom, new GUIContent("Bottom Amount"));
            EditorGUILayout.PropertyField(m_ArcSharpBottom, new GUIContent("Bottom Sharpness"));
            SDFEditorUtil.ArcProfilePreview(m_ArcSharpBottom.floatValue, m_ArcBottom.floatValue, "Bottom edge");

            EditorGUILayout.PropertyField(m_ArcBias, new GUIContent("Bias"));
            EditorGUILayout.PropertyField(m_BodyRound, new GUIContent("Body Round"));

            if (pattern == SDFRibbonPattern.Plaque)
            {
                EditorGUILayout.LabelField(
                    "Plaque is the cheapest pattern: one arched body, no end pieces.",
                    EditorStyles.wordWrappedMiniLabel);
                return;
            }

            EditorGUILayout.Space(3f);
            EditorGUILayout.LabelField("Edge Ribbon", EditorStyles.miniBoldLabel);

            EditorGUILayout.PropertyField(m_EdgeWidth,
                new GUIContent(pattern == SDFRibbonPattern.Scroll ? "Roll Radius" : "Width"));

            if (pattern != SDFRibbonPattern.Scroll && pattern != SDFRibbonPattern.Pennant)
                EditorGUILayout.PropertyField(m_EdgeHeight, new GUIContent("Height"));

            if (pattern != SDFRibbonPattern.Pennant && pattern != SDFRibbonPattern.Chevron)
                EditorGUILayout.PropertyField(m_EdgeOffset, new GUIContent("Vertical Offset"));

            EditorGUILayout.PropertyField(m_EdgeArc,
                new GUIContent(pattern == SDFRibbonPattern.Scroll ? "Hole Ratio" : "Arc Amount",
                    "Positive notches the outer edge inwards (swallow tail); negative bulges it outwards."));

            EditorGUILayout.PropertyField(m_EdgeArcSharp, new GUIContent("Arc Sharpness"));
            SDFEditorUtil.ArcProfilePreview(m_EdgeArcSharp.floatValue, 1f, "Edge profile");

            if (pattern == SDFRibbonPattern.ClassicRibbon || pattern == SDFRibbonPattern.FoldedBanner)
            {
                EditorGUILayout.PropertyField(m_EdgeRound, new GUIContent("Round"));
                EditorGUILayout.PropertyField(m_EdgeSlant, new GUIContent("Slant"));
            }

            if (pattern == SDFRibbonPattern.FoldedBanner)
                EditorGUILayout.PropertyField(m_FoldSize, new GUIContent("Fold Size"));

            EditorGUILayout.Space(3f);
            EditorGUILayout.LabelField("Part Shading", EditorStyles.miniBoldLabel);
            EditorGUILayout.PropertyField(m_PartTint, new GUIContent("Tint"));
            EditorGUILayout.PropertyField(m_PartDarken, new GUIContent("Amount"));

            EditorGUILayout.LabelField(
                "The tails, folds and rolls come back from the shape function as a mask, so darkening " +
                "them is one lerp - no extra geometry, no second draw call.",
                EditorStyles.wordWrappedMiniLabel);
        }
    }
}