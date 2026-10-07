using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LostOasis.SDF.Editor
{
    /// <summary>
    /// Build a ShaderVariantCollection from every look in the material library,
    /// and report what the current project actually compiles.
    ///
    /// The uber shader uses local shader_features, so Unity only compiles the
    /// combinations that exist on real materials. This is what makes an "uber"
    /// shader viable on mobile - but it also means anything created purely at
    /// runtime has no material to be collected from. Warming the collection at
    /// load removes the first-use compile hitch as well.
    /// </summary>
    public static class SDFVariantTools
    {
        const string k_Dir = "Assets/LostOasisSDF";

        [MenuItem("Tools/Lost Oasis SDF/Collect Shader Variants", priority = 30)]
        public static void Collect()
        {
            var lib = SDFEditorMaterialStore.FindLibrary();
            if (lib == null)
            {
                EditorUtility.DisplayDialog("Lost Oasis SDF",
                    "No material library found.\n\nRun Tools > Lost Oasis SDF > Create Material Library first, " +
                    "then open the scenes that use SDF widgets so their looks are registered.", "OK");
                return;
            }

            var shader = Shader.Find(SDFShaderIDs.ShaderName);
            if (shader == null)
            {
                Debug.LogError("[LostOasisSDF] Shader not found: " + SDFShaderIDs.ShaderName);
                return;
            }

            Directory.CreateDirectory(k_Dir);
            string path = k_Dir + "/LostOasisSDFVariants.shadervariants";

            var svc = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(path);
            if (svc == null)
            {
                svc = new ShaderVariantCollection();
                AssetDatabase.CreateAsset(svc, path);
            }
            svc.Clear();

            int added = 0;
            foreach (var e in lib.Entries)
            {
                if (e.material == null) continue;

                var variant = new ShaderVariantCollection.ShaderVariant
                {
                    shader = shader,
                    passType = PassType.Normal,
                    keywords = e.material.shaderKeywords
                };

                if (svc.Add(variant)) added++;
            }

            EditorUtility.SetDirty(svc);
            AssetDatabase.SaveAssets();
            Selection.activeObject = svc;

            Debug.Log("[LostOasisSDF] Collected " + added + " shader variants into " + path +
                      ". Add it to Project Settings > Graphics > Preloaded Shaders to remove first-use hitches.");
        }

        [MenuItem("Tools/Lost Oasis SDF/Report Looks In Use", priority = 31)]
        public static void Report()
        {
            var lib = SDFEditorMaterialStore.FindLibrary();
            var sb = new StringBuilder();
            sb.AppendLine("Lost Oasis SDF - looks in use");
            sb.AppendLine("Live runtime materials: " + SDFMaterialCache.Count);

            if (lib == null)
            {
                sb.AppendLine("No material library asset. Looks are being created on the fly.");
            }
            else
            {
                sb.AppendLine("Library entries: " + lib.Entries.Count);
                var counts = new Dictionary<string, int>();
                foreach (var e in lib.Entries)
                {
                    if (e.material == null) continue;
                    foreach (var k in e.material.shaderKeywords)
                        counts[k] = counts.TryGetValue(k, out var c) ? c + 1 : 1;
                }

                sb.AppendLine();
                sb.AppendLine("Keyword usage:");
                foreach (var kv in counts)
                    sb.AppendLine("  " + kv.Key + "  x" + kv.Value);
            }

            Debug.Log(sb.ToString());
        }
    }
}
