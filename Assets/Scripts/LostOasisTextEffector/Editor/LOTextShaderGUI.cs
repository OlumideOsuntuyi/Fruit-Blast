// LostOasis.TextEffector — LOTextShaderGUI.cs (Editor only)
// Groups the shader's properties into collapsible sections and hides the ones that belong
// to features you have not switched on.
using UnityEditor;
using UnityEngine;

namespace LostOasis.TextEffector.EditorTools
{
    public class LOTextShaderGUI : ShaderGUI
    {
        static bool s_Face = true, s_Outline = true, s_Bevel, s_Light, s_Glint, s_Underlay, s_Render;

        MaterialEditor m_Editor;
        MaterialProperty[] m_Props;

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            m_Editor = materialEditor;
            m_Props = properties;
            var mat = materialEditor.target as Material;
            if (mat == null) return;

            EditorGUILayout.HelpBox(
                "Lost Oasis SDF text shader. Each toggle compiles a separate variant, so a material with only Outline on stays about as cheap as TMP's mobile shader.",
                MessageType.None);

            Section(ref s_Face, "Face", () =>
            {
                Draw("_FaceColor");
                Draw("_FaceDilate");
                Draw("_FaceSoftness");
                EditorGUILayout.Space(2f);
                if (Toggle("_FaceTexOn", "_FACETEX_ON", mat, "Face Texture"))
                {
                    Draw("_FaceTex");
                    Draw("_FaceTexParams");
                }
                if (Toggle("_GradientOn", "_GRADIENT_ON", mat, "Gradient"))
                {
                    Draw("_GradTopColor");
                    Draw("_GradBottomColor");
                    Draw("_GradientParams");
                }
            });

            Section(ref s_Outline, "Outline", () =>
            {
                if (!Toggle("_OutlineOn", "_OUTLINE_ON", mat, "Enable Outline")) return;
                Draw("_OutlineColor");
                Draw("_OutlineWidth");
                Draw("_OutlineSoftness");
                Draw("_OutlineColor2");
                Draw("_OutlineGradient");
                EditorGUILayout.Space(2f);
                if (Toggle("_Outline2On", "_OUTLINE2_ON", mat, "Second Outline"))
                {
                    Draw("_Outline2Color");
                    Draw("_Outline2Width");
                    Draw("_Outline2Gap");
                }
            });

            Section(ref s_Bevel, "Bevel", () =>
            {
                if (!Toggle("_BevelOn", "_BEVEL_ON", mat, "Enable Bevel")) return;
                Draw("_BevelAmount");
                Draw("_BevelWidth");
                Draw("_BevelRoundness");
                Draw("_BevelOffset");
                Draw("_BevelClamp");
                EditorGUILayout.HelpBox("The bevel builds a fake normal from the SDF gradient. It is what cel shading, specular and rim read from.", MessageType.None);
            });

            Section(ref s_Light, "Lighting", () =>
            {
                if (Toggle("_CelOn", "_CEL_ON", mat, "Cel Shading"))
                {
                    Draw("_CelBands");
                    Draw("_CelSharpness");
                    Draw("_CelWrap");
                    Draw("_CelLightColor");
                    Draw("_CelShadowColor");
                    Draw("_CelStrength");
                    EditorGUILayout.Space(4f);
                }

                if (Toggle("_SpecularOn", "_SPECULAR_ON", mat, "Specular Lights"))
                {
                    Draw("_DiffuseWrap");
                    LightBlock(0);
                    LightBlock(1);
                    LightBlock(2);
                    EditorGUILayout.Space(4f);
                }

                if (Toggle("_RimOn", "_RIM_ON", mat, "Rim"))
                {
                    Draw("_RimColor");
                    Draw("_RimPower");
                    Draw("_RimIntensity");
                }
            });

            Section(ref s_Glint, "Glint", () =>
            {
                if (!Toggle("_GlintOn", "_GLINT_ON", mat, "Enable Glint")) return;
                Draw("_GlintColor");
                Draw("_GlintParams");
                Draw("_GlintTiming");
                Draw("_GlintBevelMask");
                EditorGUILayout.HelpBox("Glint sweeps across the text bounds. The Text Effector component feeds those bounds in as _LOBounds; without the component set the vector manually.", MessageType.None);
            });

            Section(ref s_Underlay, "Underlay", () =>
            {
                if (!Toggle("_UnderlayOn", "_UNDERLAY_ON", mat, "Enable Underlay")) return;
                Draw("_UnderlayColor");
                Draw("_UnderlayParams");
            });

            Section(ref s_Render, "Rendering", () =>
            {
                Draw("_LOBounds");
                Draw("_LOTime");
                Draw("_CullMode");
                Draw("_ZTestMode");
                Draw("_ZWrite");
                EditorGUILayout.HelpBox("ZTest: use Always (8) for screen-space UI, Less Equal (4) for world-space text in a 3D scene.", MessageType.None);
                materialEditor.RenderQueueField();
                materialEditor.EnableInstancingField();
            });
        }

        void LightBlock(int index)
        {
            EditorGUILayout.LabelField($"Light {index}", EditorStyles.miniBoldLabel);
            EditorGUI.indentLevel++;
            Draw($"_Light{index}Color");
            Draw($"_Light{index}Params");
            EditorGUI.indentLevel--;
        }

        void Section(ref bool state, string title, System.Action body)
        {
            state = EditorGUILayout.BeginFoldoutHeaderGroup(state, title);
            if (state)
            {
                EditorGUI.indentLevel++;
                body();
                EditorGUI.indentLevel--;
                EditorGUILayout.Space(4f);
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        bool Toggle(string propName, string keyword, Material mat, string label)
        {
            var p = FindOptional(propName);
            if (p == null) return false;

            EditorGUI.BeginChangeCheck();
            bool on = p.floatValue > 0.5f;
            on = EditorGUILayout.ToggleLeft(label, on, EditorStyles.boldLabel);
            if (EditorGUI.EndChangeCheck())
            {
                p.floatValue = on ? 1f : 0f;
                foreach (var t in m_Editor.targets)
                {
                    var m = t as Material;
                    if (m == null) continue;
                    if (on) m.EnableKeyword(keyword);
                    else m.DisableKeyword(keyword);
                }
            }
            return on;
        }

        void Draw(string name)
        {
            var p = FindOptional(name);
            if (p == null) return;
            m_Editor.ShaderProperty(p, p.displayName);
        }

        MaterialProperty FindOptional(string name)
        {
            for (int i = 0; i < m_Props.Length; i++)
                if (m_Props[i].name == name) return m_Props[i];
            return null;
        }
    }
}
