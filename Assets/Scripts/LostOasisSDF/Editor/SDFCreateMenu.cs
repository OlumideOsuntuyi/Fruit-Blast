using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LostOasis.SDF.Editor
{
    /// <summary>GameObject / UI menu entries for the SDF widgets.</summary>
    public static class SDFCreateMenu
    {
        [MenuItem("GameObject/UI/Lost Oasis/SDF Title Bar", false, 2050)]
        static void CreateTitleBar(MenuCommand cmd)
        {
            var go = Create<SDFTitleBar>("SDF Title Bar", cmd, new Vector2(420f, 96f));
            go.GetComponent<SDFTitleBar>().ApplyLevelUpPlaquePreset();
        }

        [MenuItem("GameObject/UI/Lost Oasis/SDF Star", false, 2051)]
        static void CreateStar(MenuCommand cmd)
        {
            var go = Create<SDFStar>("SDF Star", cmd, new Vector2(128f, 128f));
            var s = go.GetComponent<SDFStar>();
            var fill = s.Fill; fill.color = new Color(1f, 0.78f, 0.15f, 1f); s.Fill = fill;
            var outline = s.Outline; outline.enabled = true; outline.width = 5f;
            outline.color = new Color(0.85f, 0.45f, 0.05f, 1f); s.Outline = outline;
        }

        [MenuItem("GameObject/UI/Lost Oasis/SDF Rectangle", false, 2052)]
        static void CreateRect(MenuCommand cmd)
        {
            var go = Create<SDFRectangle>("SDF Rectangle", cmd, new Vector2(320f, 200f));
            go.GetComponent<SDFRectangle>().SetCornerRadius(24f);
        }

        // -------------------------------------------------------------------
        static GameObject Create<T>(string name, MenuCommand cmd, Vector2 size) where T : SDFGraphic
        {
            var parent = cmd.context as GameObject;
            if (parent == null || parent.GetComponentInParent<Canvas>() == null)
                parent = GetOrCreateCanvas().gameObject;

            var go = new GameObject(name, typeof(RectTransform));
            GameObjectUtility.SetParentAndAlign(go, parent);

            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            rt.anchoredPosition = Vector2.zero;

            go.AddComponent<T>();

            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            Selection.activeGameObject = go;
            EditorSceneManager.MarkSceneDirty(go.scene);
            return go;
        }

        static Canvas GetOrCreateCanvas()
        {
#if UNITY_2023_1_OR_NEWER
            var existing = Object.FindFirstObjectByType<Canvas>();
#else
            var existing = Object.FindObjectOfType<Canvas>();
#endif
            if (existing != null) return existing;

            var go = new GameObject("Canvas", typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            go.AddComponent<CanvasScaler>();
            go.AddComponent<GraphicRaycaster>();
            Undo.RegisterCreatedObjectUndo(go, "Create Canvas");

#if UNITY_2023_1_OR_NEWER
            if (Object.FindFirstObjectByType<EventSystem>() == null)
#else
            if (Object.FindObjectOfType<EventSystem>() == null)
#endif
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
                Undo.RegisterCreatedObjectUndo(es, "Create EventSystem");
            }

            return canvas;
        }
    }
}
