// LostOasis.TextEffector — LOMenus.cs (Editor only)
using UnityEditor;
using UnityEngine;
using TMPro;

namespace LostOasis.TextEffector.EditorTools
{
    public static class LOMenus
    {
        [MenuItem("CONTEXT/TMP_Text/Add Text Effector", false, 1000)]
        static void AddEffector(MenuCommand cmd)
        {
            var text = cmd.context as TMP_Text;
            if (text == null) return;
            if (text.GetComponent<TextEffector>() != null)
            {
                Debug.LogWarning("[Lost Oasis] This text already has a Text Effector.", text);
                return;
            }
            Undo.AddComponent<TextEffector>(text.gameObject);
        }

        [MenuItem("GameObject/Lost Oasis/Text Effector (UI)", false, 10)]
        static void CreateUIText(MenuCommand cmd)
        {
            var parent = cmd.context as GameObject;
            var go = new GameObject("Effected Text", typeof(RectTransform));
            GameObjectUtility.SetParentAndAlign(go, parent);

            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = "LOST OASIS";
            tmp.fontSize = 72f;
            tmp.alignment = TextAlignmentOptions.Center;
            (go.transform as RectTransform).sizeDelta = new Vector2(600f, 160f);

            var fx = go.AddComponent<TextEffector>();
            Seed(fx);

            Undo.RegisterCreatedObjectUndo(go, "Create Effected Text");
            Selection.activeGameObject = go;
        }

        [MenuItem("GameObject/Lost Oasis/Text Effector (3D)", false, 11)]
        static void Create3DText(MenuCommand cmd)
        {
            var parent = cmd.context as GameObject;
            var go = new GameObject("Effected Text 3D");
            GameObjectUtility.SetParentAndAlign(go, parent);

            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = "LOST OASIS";
            tmp.fontSize = 12f;
            tmp.alignment = TextAlignmentOptions.Center;

            var fx = go.AddComponent<TextEffector>();
            Seed(fx);

            Undo.RegisterCreatedObjectUndo(go, "Create Effected Text 3D");
            Selection.activeGameObject = go;
        }

        static void Seed(TextEffector fx)
        {
            fx.AddModule(new WaveEffect());
            fx.AddModule(new GradientTint());
            fx.AddModule(new GlintEffect());

            fx.Layers.enabled = true;
            fx.Layers.extrude.enabled = true;
            fx.Layers.shadow.enabled = true;
            fx.SetDirty();
        }

        [MenuItem("Tools/Lost Oasis/Text Effector/Documentation", false, 100)]
        static void OpenDocs() => Application.OpenURL("https://lostoasis.dev/texteffector");

        [MenuItem("Tools/Lost Oasis/Text Effector/Refresh All Effectors In Scene", false, 101)]
        static void RefreshAll()
        {
            var all = Object.FindObjectsByType<TextEffector>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var fx in all) { fx.SetDirty(); fx.Evaluate(); }
            Debug.Log($"[Lost Oasis] Refreshed {all.Length} Text Effector(s).");
        }
    }
}
