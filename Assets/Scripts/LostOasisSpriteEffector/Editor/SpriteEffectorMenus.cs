// LostOasis.SpriteEffector — SpriteEffectorMenus.cs (Editor only)
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace LostOasis.SpriteEffector.EditorTools
{
    public static class LOSpriteMenus
    {
        // ------------------------------------------------------------------ component context

        [MenuItem("CONTEXT/Image/Add Sprite Effector", false, 1000)]
        static void AddToImage(MenuCommand cmd)
        {
            var image = cmd.context as Image;
            if (image == null) return;
            if (image.GetComponent<SpriteEffectorUI>() != null)
            {
                Debug.LogWarning("[Lost Oasis] This Image already has a Sprite Effector.", image);
                return;
            }
            Undo.AddComponent<SpriteEffectorUI>(image.gameObject);
        }

        [MenuItem("CONTEXT/RawImage/Add Sprite Effector", false, 1000)]
        static void AddToRawImage(MenuCommand cmd)
        {
            var image = cmd.context as RawImage;
            if (image == null) return;
            if (image.GetComponent<SpriteEffectorUI>() != null)
            {
                Debug.LogWarning("[Lost Oasis] This Raw Image already has a Sprite Effector.", image);
                return;
            }
            Undo.AddComponent<SpriteEffectorUI>(image.gameObject);
        }

        [MenuItem("CONTEXT/SpriteRenderer/Add Sprite Effector (3D)", false, 1000)]
        static void AddToSpriteRenderer(MenuCommand cmd)
        {
            var sr = cmd.context as SpriteRenderer;
            if (sr == null) return;
            if (sr.GetComponent<SpriteEffector3D>() != null)
            {
                Debug.LogWarning("[Lost Oasis] This Sprite Renderer already has a Sprite Effector.", sr);
                return;
            }

            // No MeshRenderer is added here: Unity allows only one Renderer per GameObject, which
            // is exactly why the effector draws through a hidden child of its own.
            Undo.AddComponent<SpriteEffector3D>(sr.gameObject);
        }

        // ------------------------------------------------------------------ create

        [MenuItem("GameObject/Lost Oasis/Sprite Effector (UI)", false, 12)]
        static void CreateUI(MenuCommand cmd)
        {
            var parent = cmd.context as GameObject;
            var canvas = ResolveCanvas(parent);

            var go = new GameObject("Effected Image", typeof(RectTransform));
            GameObjectUtility.SetParentAndAlign(go, parent != null ? parent : canvas.gameObject);

            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(256f, 256f);
            rt.anchoredPosition = Vector2.zero;

            var image = go.AddComponent<Image>();
            image.color = Color.white;

            var fx = go.AddComponent<SpriteEffectorUI>();
            Seed(fx);

            Undo.RegisterCreatedObjectUndo(go, "Create Effected Image");
            Selection.activeGameObject = go;
        }

        [MenuItem("GameObject/Lost Oasis/Sprite Effector (3D)", false, 13)]
        static void Create3D(MenuCommand cmd)
        {
            var parent = cmd.context as GameObject;

            var go = new GameObject("Effected Sprite");
            GameObjectUtility.SetParentAndAlign(go, parent);

            var fx = go.AddComponent<SpriteEffector3D>();
            Seed(fx);

            Undo.RegisterCreatedObjectUndo(go, "Create Effected Sprite");
            Selection.activeGameObject = go;
        }

        static Canvas ResolveCanvas(GameObject parent)
        {
            if (parent != null)
            {
                var inParent = parent.GetComponentInParent<Canvas>();
                if (inParent != null) return inParent;
            }

            var existing = Object.FindFirstObjectByType<Canvas>();
            if (existing != null) return existing;

            var go = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Undo.RegisterCreatedObjectUndo(go, "Create Canvas");
            return canvas;
        }

        static void Seed(SpriteEffectorBase fx)
        {
            fx.AddModule(new SpriteWaveDistortion { amplitude = 0.04f, wavelength = 0.6f });
            fx.AddModule(new SpriteGradientTint());

            fx.Layers.enabled = true;
            fx.Layers.shadow.enabled = true;
            fx.Refresh();
        }

        // ------------------------------------------------------------------ tools

        [MenuItem("Tools/Lost Oasis/Sprite Effector/Refresh All Effectors In Scene", false, 111)]
        static void RefreshAll()
        {
            var all = Object.FindObjectsByType<SpriteEffectorBase>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var fx in all) fx.Refresh();
            Debug.Log($"[Lost Oasis] Refreshed {all.Length} Sprite Effector(s).");
        }
    }
}
#endif
