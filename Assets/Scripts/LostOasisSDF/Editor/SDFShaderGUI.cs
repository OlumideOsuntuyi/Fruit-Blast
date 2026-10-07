using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace LostOasis.SDF.Editor
{
    /// <summary>
    /// Material inspector for the uber shader. The components normally own the
    /// material, so this exists mostly for hand-authored materials and for
    /// inspecting what a cached look actually resolved to.
    /// </summary>
    public class SDFShaderGUI : ShaderGUI
    {
        struct Group
        {
            public string title;
            public string[] prefixes;
            public Group(string t, string[] p) { title = t; prefixes = p; }
        }

        static readonly Group[] k_Groups =
        {
            new Group("Global",     new[] { "_Opacity", "_AAWidth", "_ShapeExpand" }),
            new Group("Fill",       new[] { "_Fill" }),
            new Group("Rectangle",  new[] { "_Corner", "_Rect" }),
            new Group("Star",       new[] { "_Star" }),
            new Group("Title Bar",  new[] { "_Arc", "_Body", "_Edge", "_Fold", "_Part" }),
            new Group("Gradation",  new[] { "_Grad" }),
            new Group("Outline",    new[] { "_Outline" }),
            new Group("Bevel",      new[] { "_Bevel" }),
            new Group("Shadow",     new[] { "_Shadow", "_InnerShadow" }),
            new Group("Highlights", new[] { "_HL" }),
            new Group("Pattern",    new[] { "_Pat" }),
            new Group("Animation",  new[] { "_Anim" }),
            new Group("uGUI",       new[] { "_Stencil", "_ColorMask", "_ClipRect", "_UseUIAlphaClip", "_MainTex", "_Color" }),
        };

        readonly Dictionary<string, bool> m_Open = new Dictionary<string, bool>();

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            var mat = materialEditor.target as Material;

            EditorGUILayout.HelpBox(
                "Materials for Lost Oasis SDF widgets are normally resolved automatically and shared " +
                "between every widget with the same look. Editing one here affects every widget using it.",
                MessageType.Info);

            if (mat != null)
            {
                var kws = mat.shaderKeywords;
                EditorGUILayout.LabelField("Active keywords (" + kws.Length + ")", EditorStyles.miniBoldLabel);
                EditorGUILayout.LabelField(kws.Length == 0 ? "  (none)" : "  " + string.Join("  ", kws),
                    EditorStyles.wordWrappedMiniLabel);
            }

            EditorGUILayout.Space(4f);

            var used = new HashSet<string>();

            foreach (var group in k_Groups)
            {
                var members = new List<MaterialProperty>();
                foreach (var p in properties)
                {
                    if (used.Contains(p.name)) continue;
                    foreach (var prefix in group.prefixes)
                    {
                        if (p.name.StartsWith(prefix))
                        {
                            members.Add(p);
                            used.Add(p.name);
                            break;
                        }
                    }
                }
                if (members.Count == 0) continue;

                if (!m_Open.TryGetValue(group.title, out bool open))
                    open = group.title == "Global";

                open = EditorGUILayout.Foldout(open, group.title, true, EditorStyles.foldoutHeader);
                m_Open[group.title] = open;

                if (!open) continue;

                EditorGUI.indentLevel++;
                foreach (var p in members)
                {
                    if ((p.propertyFlags & UnityEngine.Rendering.ShaderPropertyFlags.HideInInspector) != 0) continue;
                    materialEditor.ShaderProperty(p, p.displayName);
                }
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.Space(6f);
            materialEditor.RenderQueueField();
            materialEditor.EnableInstancingField();
        }
    }
}
