using UnityEditor;

using UnityEngine;

namespace FruitBlast.EditorTools
{
    /// <summary>
    /// Makes sure <c>Assets/Resources/Liquid/FluidSettings.asset</c> exists: the juice look that
    /// <see cref="LiquidBinder"/> loads at runtime (orange to strawberry-pink gradient, glossy rim,
    /// lively bubbles; the defaults of <see cref="FluidSettings"/>). The asset also holds the
    /// reference to the fluid shader, which is what pulls the shader into builds. Runs when the
    /// editor loads; Tools ▸ Fruit Blast ▸ Liquid ▸ Create Fluid Settings does the same on demand.
    /// An existing asset is never overwritten (only a missing shader reference is filled in).
    /// </summary>
    [InitializeOnLoad]
    static class FluidSettingsAsset
    {
        public const string AssetPath = "Assets/Resources/Liquid/FluidSettings.asset";
        const string ShaderPath = "Assets/Scripts/Gameplay/Liquid/Fluid_URP.shader";

        static FluidSettingsAsset()
        {
            EditorApplication.delayCall += EnsureOnLoad;
        }

        static void EnsureOnLoad()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Ensure();
        }

        [MenuItem("Tools/Fruit Blast/Liquid/Create Fluid Settings", priority = 0)]
        static void CreateFromMenu()
        {
            var asset = Ensure();
            if (asset == null)
            {
                EditorUtility.DisplayDialog("Fruit Blast liquid",
                    "The fluid shader was not found (" + ShaderPath + "), so no settings asset was made.", "OK");
                return;
            }
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }

        /// <summary>Returns the settings asset, creating it (with the shader assigned) when missing.</summary>
        static FluidSettings Ensure()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null) shader = Shader.Find(FluidSettings.ShaderName);

            var existing = AssetDatabase.LoadAssetAtPath<FluidSettings>(AssetPath);
            if (existing != null)
            {
                if (existing.shader == null && shader != null)
                {
                    existing.shader = shader;
                    EditorUtility.SetDirty(existing);
                    AssetDatabase.SaveAssets();
                }
                return existing;
            }

            if (shader == null) return null;   // not imported yet; the next editor load tries again

            EnsureFolder("Assets/Resources");
            EnsureFolder("Assets/Resources/Liquid");

            var created = ScriptableObject.CreateInstance<FluidSettings>();   // field defaults = the juice look
            created.shader = shader;
            AssetDatabase.CreateAsset(created, AssetPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Liquid] Created " + AssetPath);
            return created;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }
    }
}
