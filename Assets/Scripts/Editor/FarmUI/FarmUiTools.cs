using System.IO;

using FruitBlast.UI.Farm;

using LostOasis.SDF;
using LostOasis.SDF.Editor;

using TMPro;

using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

using UnityEngine;
using UnityEngine.UI;

namespace FruitBlast.EditorTools
{
    /// <summary>
    /// Editor side of the farm UI:
    /// <list type="bullet">
    /// <item>creates <c>Resources/FarmUI/FarmTheme</c> (with the two fonts assigned) when it is missing;</item>
    /// <item>bakes every SDF look the farm UI uses into the LostOasis material library and refreshes the
    /// shader variant collection. The UI is built in code at runtime, so without this its looks would
    /// only exist as runtime materials, which the build's variant stripper can't see (magenta on
    /// device). The bake also runs automatically before every player build.</item>
    /// </list>
    /// </summary>
    [InitializeOnLoad]
    public static class FarmUiTools
    {
        const string ThemeDir = "Assets/Resources/FarmUI";
        const string ThemePath = ThemeDir + "/FarmTheme.asset";

        static FarmUiTools()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (AssetDatabase.LoadAssetAtPath<FarmTheme>(ThemePath) == null) CreateTheme(false);
            };
        }

        [MenuItem("Tools/Fruit Blast/UI/Create Theme", priority = 40)]
        public static void CreateThemeMenu() => CreateTheme(true);

        static void CreateTheme(bool select)
        {
            var theme = AssetDatabase.LoadAssetAtPath<FarmTheme>(ThemePath);
            if (theme == null)
            {
                Directory.CreateDirectory(ThemeDir);
                theme = ScriptableObject.CreateInstance<FarmTheme>();
                AssetDatabase.CreateAsset(theme, ThemePath);
                Debug.Log("[Farm UI] Created " + ThemePath);
            }
            if (theme.displayFont == null) theme.displayFont = FindFont("fFeelingSoon SDF");
            if (theme.bodyFont == null) theme.bodyFont = FindFont("October Night SDF");
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();
            if (select)
            {
                Selection.activeObject = theme;
                EditorGUIUtility.PingObject(theme);
            }
        }

        static TMP_FontAsset FindFont(string name)
        {
            foreach (var guid in AssetDatabase.FindAssets(name + " t:TMP_FontAsset"))
            {
                var f = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));
                if (f != null && f.name == name) return f;
            }
            return null;
        }

        // ── SDF bake ──────────────────────────────────────────────────────────

        /// <summary>Commits materials straight into the library (the normal store defers to delayCall).</summary>
        sealed class SyncStore : SDFMaterialCache.IMaterialStore
        {
            readonly SDFMaterialLibrary lib;
            public int added;
            public SyncStore(SDFMaterialLibrary lib) { this.lib = lib; }

            public bool TryGet(long hash, out Material material) => lib.TryGet(hash, out material);

            public void Register(long hash, Material material)
            {
                if (material == null || lib.TryGet(hash, out _)) return;
                if (!string.IsNullOrEmpty(AssetDatabase.GetAssetPath(material))) return;
                material.hideFlags = HideFlags.None;
                AssetDatabase.AddObjectToAsset(material, lib);
                if (lib.AddEntry(hash, material)) added++;
            }
        }

        [MenuItem("Tools/Fruit Blast/UI/Bake SDF Materials", priority = 41)]
        public static void BakeMenu() => Bake(true);

        /// <summary>Builds the whole farm UI off-screen, resolves every SDF look into the library, then collects variants.</summary>
        public static int Bake(bool log)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Farm UI] Exit play mode before baking.");
                return 0;
            }
            var lib = SDFEditorMaterialStore.FindLibrary();
            if (lib == null)
            {
                SDFEditorMaterialStore.CreateLibrary();
                lib = SDFEditorMaterialStore.FindLibrary();
                if (lib == null) return 0;
            }
            if (AssetDatabase.LoadAssetAtPath<FarmTheme>(ThemePath) == null) CreateTheme(false);

            var store = new SyncStore(lib);
            SDFMaterialCache.SetStore(store);
            SDFMaterialCache.Clear();
            var go = new GameObject("Farm UI Bake", typeof(RectTransform)) { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.additionalShaderChannels |= SDFGraphic.RequiredChannels;
                go.AddComponent<CanvasScaler>();
                var rt = (RectTransform)go.transform;
                rt.sizeDelta = FarmUiRoot.Reference;
                var screens = FarmUi.Stretch(FarmUi.Rect(rt, "Screens"));
                var popups = FarmUi.Stretch(FarmUi.Rect(rt, "Popups"));
                var overlay = FarmUi.Stretch(FarmUi.Rect(rt, "Overlay"));
                FarmUiRoot.BuildAll(null, screens, popups, overlay);

                foreach (var g in go.GetComponentsInChildren<SDFGraphic>(true))
                {
                    g.SetMaterialDirty();
                    _ = g.material;
                }
                // the states the code switches to at runtime (filled / empty stars)
                var probe = FarmUi.Star(rt, "Probe", 64f, true);
                _ = probe.material;
                FarmUi.SetStarFilled(probe, false);
                _ = probe.material;
            }
            finally
            {
                Object.DestroyImmediate(go);
                EditorUtility.SetDirty(lib);
                AssetDatabase.SaveAssets();
                SDFEditorMaterialStore.Install();
            }
            if (log)
                Debug.Log("[Farm UI] Baked " + store.added + " new SDF look(s) into " + AssetDatabase.GetAssetPath(lib) +
                          " (" + lib.Entries.Count + " total).");
            SDFVariantTools.Collect();
            return store.added;
        }

        /// <summary>Bakes before every player build so new looks never ship as magenta.</summary>
        sealed class BakeBeforeBuild : IPreprocessBuildWithReport
        {
            public int callbackOrder => -100;
            public void OnPreprocessBuild(BuildReport report) => Bake(true);
        }
    }
}
