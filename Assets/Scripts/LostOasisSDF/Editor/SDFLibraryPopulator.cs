using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LostOasis.SDF.Editor
{
    /// <summary>
    /// One-click sweep that resolves every SDF look in the project - every
    /// prefab plus every enabled build scene - and commits the resulting
    /// materials into the material library, so a fresh library can be filled
    /// without hand-opening each scene and waiting for the deferred store.
    /// </summary>
    public static class SDFLibraryPopulator
    {
        /// <summary>
        /// Commits immediately instead of via delayCall. Safe here because the
        /// sweep runs from a menu action, never from inside a canvas rebuild.
        /// </summary>
        class SyncStore : SDFMaterialCache.IMaterialStore
        {
            readonly SDFMaterialLibrary m_Lib;
            public int Added;
            public SyncStore(SDFMaterialLibrary lib) { m_Lib = lib; }

            public bool TryGet(long hash, out Material material) => m_Lib.TryGet(hash, out material);

            public void Register(long hash, Material material)
            {
                if (material == null || m_Lib.TryGet(hash, out _)) return;
                if (!string.IsNullOrEmpty(AssetDatabase.GetAssetPath(material))) return;

                material.hideFlags = HideFlags.None;
                AssetDatabase.AddObjectToAsset(material, m_Lib);
                if (m_Lib.AddEntry(hash, material)) Added++;
            }
        }

        [MenuItem("Tools/Lost Oasis SDF/Populate Material Library", priority = 12)]
        public static void Populate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[LostOasisSDF] Exit play mode before populating the library.");
                return;
            }

            var lib = SDFEditorMaterialStore.FindLibrary();
            if (lib == null)
            {
                EditorUtility.DisplayDialog("Lost Oasis SDF",
                    "No material library found.\n\nRun Tools > Lost Oasis SDF > Create Material Library first.", "OK");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            int before = lib.Entries.Count;
            var store = new SyncStore(lib);
            SDFMaterialCache.SetStore(store);

            // Session-created materials are served straight from the runtime
            // cache and never re-register, so drop them first.
            SDFMaterialCache.Clear();

            try
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Prefab"))
                {
                    var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                    if (go != null) Touch(go);
                }

                var setup = EditorSceneManager.GetSceneManagerSetup();

                var scenePaths = new List<string>();
                foreach (var s in EditorBuildSettings.scenes)
                    if (s.enabled) scenePaths.Add(s.path);
                if (scenePaths.Count == 0)
                    Debug.LogWarning("[LostOasisSDF] No enabled scenes in Build Settings - only prefabs were swept.");

                foreach (var path in scenePaths)
                {
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    foreach (var root in scene.GetRootGameObjects()) Touch(root);
                }

                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
            finally
            {
                EditorUtility.SetDirty(lib);
                AssetDatabase.SaveAssets();
                SDFEditorMaterialStore.Install();   // back to the normal deferred store
            }

            Debug.Log("[LostOasisSDF] Library populated: " + store.Added + " look(s) added (" +
                      before + " -> " + lib.Entries.Count + " entries) at " +
                      AssetDatabase.GetAssetPath(lib));

            SDFVariantTools.Collect();
        }

        static void Touch(GameObject root)
        {
            foreach (var g in root.GetComponentsInChildren<SDFGraphic>(true))
            {
                g.SetMaterialDirty();
                _ = g.material;   // forces resolution; Register commits into the library
            }
        }
    }
}
