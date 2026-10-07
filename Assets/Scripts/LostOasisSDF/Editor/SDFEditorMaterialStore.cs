using System.IO;
using UnityEditor;
using UnityEngine;

namespace LostOasis.SDF.Editor
{
    /// <summary>
    /// Installs the project's <see cref="SDFMaterialLibrary"/> as the material
    /// store while the editor is open, and writes newly created looks into it as
    /// sub-assets so they survive the build-time shader variant stripper.
    ///
    /// If no library asset exists the package still works - materials are just
    /// created on the fly and marked DontSave. Create the asset when you are
    /// ready to ship; the menu item is under Tools.
    /// </summary>
    [InitializeOnLoad]
    public static class SDFEditorMaterialStore
    {
        const string k_DefaultDir = "Assets/LostOasisSDF/Resources";

        class Store : SDFMaterialCache.IMaterialStore
        {
            readonly SDFMaterialLibrary m_Lib;
            public Store(SDFMaterialLibrary lib) { m_Lib = lib; }

            public bool TryGet(long hash, out Material material) => m_Lib.TryGet(hash, out material);

            // Register can be reached from Graphic.materialForRendering, i.e. from
            // *inside* the canvas rebuild loop. Writing assets there triggers an
            // import which can re-enter the UI system, so the commit is always
            // deferred to the next editor tick.
            public void Register(long hash, Material material)
            {
                if (m_Lib == null || material == null) return;
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(m_Lib))) return;

                var lib = m_Lib;
                var mat = material;
                var h   = hash;
                EditorApplication.delayCall += () => Commit(lib, h, mat);
            }

            static void Commit(SDFMaterialLibrary lib, long hash, Material mat)
            {
                if (lib == null || mat == null) return;
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (lib.TryGet(hash, out _)) return;                    // already committed
                if (!string.IsNullOrEmpty(AssetDatabase.GetAssetPath(mat))) return;

                string libPath = AssetDatabase.GetAssetPath(lib);
                if (string.IsNullOrEmpty(libPath)) return;

                // The cache handed us a DontSave material; the library asset takes
                // ownership of it, and the cache keeps pointing at the same object.
                mat.hideFlags = HideFlags.None;
                AssetDatabase.AddObjectToAsset(mat, lib);

                if (lib.AddEntry(hash, mat))
                {
                    EditorUtility.SetDirty(lib);
                    AssetDatabase.SaveAssetIfDirty(lib);
                }
            }
        }

        static SDFEditorMaterialStore()
        {
            EditorApplication.delayCall += Install;
        }

        public static void Install()
        {
            var lib = FindLibrary();
            if (lib != null) SDFMaterialCache.SetStore(new Store(lib));
        }

        public static SDFMaterialLibrary FindLibrary()
        {
            var guids = AssetDatabase.FindAssets("t:" + nameof(SDFMaterialLibrary));
            if (guids.Length == 0) return null;
            return AssetDatabase.LoadAssetAtPath<SDFMaterialLibrary>(AssetDatabase.GUIDToAssetPath(guids[0]));
        }

        [MenuItem("Tools/Lost Oasis SDF/Create Material Library", priority = 10)]
        public static void CreateLibrary()
        {
            var existing = FindLibrary();
            if (existing != null)
            {
                Selection.activeObject = existing;
                EditorGUIUtility.PingObject(existing);
                Debug.Log("[LostOasisSDF] Material library already exists at " +
                          AssetDatabase.GetAssetPath(existing));
                return;
            }

            Directory.CreateDirectory(k_DefaultDir);
            var lib = ScriptableObject.CreateInstance<SDFMaterialLibrary>();
            string path = Path.Combine(k_DefaultDir, SDFMaterialLibrary.ResourcePath + ".asset")
                              .Replace('\\', '/');

            AssetDatabase.CreateAsset(lib, path);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Install();
            Selection.activeObject = lib;
            Debug.Log("[LostOasisSDF] Created material library at " + path +
                      ". New looks will be written into it automatically.");
        }

        [MenuItem("Tools/Lost Oasis SDF/Clean Material Library", priority = 11)]
        public static void CleanLibrary()
        {
            var lib = FindLibrary();
            if (lib == null) { Debug.LogWarning("[LostOasisSDF] No material library found."); return; }

            lib.RemoveMissing();
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssetIfDirty(lib);
            Debug.Log("[LostOasisSDF] Library cleaned. " + lib.Entries.Count + " entries remain.");
        }
    }
}
