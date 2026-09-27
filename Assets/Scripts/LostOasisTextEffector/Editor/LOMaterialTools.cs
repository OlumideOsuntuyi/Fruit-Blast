// LostOasis.TextEffector — LOMaterialTools.cs (Editor only)
using UnityEditor;
using UnityEngine;
using TMPro;

namespace LostOasis.TextEffector.EditorTools
{
    public static class LOMaterialTools
    {
        /// <summary>
        /// Duplicates the text's current font material onto the Lost Oasis shader, keeps the
        /// atlas assignment, saves it next to the font asset and assigns it to the text.
        /// </summary>
        public static Material CreateAndAssign(TextEffector effector)
        {
            if (effector == null || effector.Text == null) return null;
            var text = effector.Text;

            var shader = Shader.Find(TextEffectorStyle.ShaderName);
            if (shader == null)
            {
                EditorUtility.DisplayDialog("Shader missing",
                    "Could not find the shader \"" + TextEffectorStyle.ShaderName +
                    "\". Make sure LostOasis_TMP_Effects.shader is in the project and has compiled.", "OK");
                return null;
            }

            Material src = text.fontSharedMaterial;
            var mat = new Material(shader) { name = (src != null ? src.name : text.name) + " (Lost Oasis)" };

            if (src != null)
            {
                if (src.HasProperty(ShaderUtilities.ID_MainTex))
                    mat.SetTexture(ShaderUtilities.ID_MainTex, src.GetTexture(ShaderUtilities.ID_MainTex));
                if (src.HasProperty(ShaderUtilities.ID_FaceColor))
                    mat.SetColor("_FaceColor", src.GetColor(ShaderUtilities.ID_FaceColor));
            }
            else if (text.font != null)
            {
                mat.SetTexture("_MainTex", text.font.atlasTexture);
            }

            // Canvas UI wants Always so it never depth-tests against 3D geometry; world-space text
            // wants LessEqual so it sits correctly in the scene. Getting this wrong is what made
            // world-space text draw nothing at all in 1.0.
            bool isUGUI = text is TextMeshProUGUI;
            if (mat.HasProperty("_ZTestMode")) mat.SetFloat("_ZTestMode", isUGUI ? 8f : 4f);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);

            string folder = "Assets";
            if (text.font != null)
            {
                string fontPath = AssetDatabase.GetAssetPath(text.font);
                if (!string.IsNullOrEmpty(fontPath))
                {
                    folder = System.IO.Path.GetDirectoryName(fontPath);
                    if (string.IsNullOrEmpty(folder)) folder = "Assets";
                }
            }

            string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + mat.name + ".mat");
            AssetDatabase.CreateAsset(mat, path);
            AssetDatabase.SaveAssets();

            Undo.RecordObject(text, "Assign Lost Oasis Material");
            text.fontSharedMaterial = mat;
            EditorUtility.SetDirty(text);

            var so = new SerializedObject(effector);
            var styleProp = so.FindProperty("m_Style");
            styleProp.FindPropertyRelative("enabled").boolValue = true;
            so.ApplyModifiedProperties();

            effector.SetDirty();
            effector.Evaluate();
            EditorGUIUtility.PingObject(mat);
            return mat;
        }
    }
}
