using System;

using FruitBlast.FX;

using LostOasis.SpriteEffector;
using LostOasis.TextEffector;

using TMPro;

using UnityEditor;

using UnityEngine;
using UnityEngine.UI;

namespace FruitBlast.EditorTools
{
    /// <summary>
    /// One-click UI effect presets built on LostOasis SpriteEffector / TextEffector, applied to
    /// the current selection through Undo so they land in the scene like any hand-made edit.
    /// </summary>
    static class FruitUIFXMenu
    {
        const string Root = "Tools/Fruit Blast/UI FX/";

        [MenuItem(Root + "Juicy Button (Sprite Effector)", priority = 0)]
        static void JuicyButton()
        {
            int n = 0;
            foreach (var go in Selection.gameObjects)
            {
                var g = go.GetComponent<Graphic>();
                if (g == null || g is TMP_Text) continue;
                var se = go.GetComponent<SpriteEffectorUI>();
                if (se == null) se = Undo.AddComponent<SpriteEffectorUI>(go);
                Undo.RecordObject(se, "Juicy Button FX");
                se.ClearModules();
                var pulse = se.AddModule<SpritePulseEffect>();
                pulse.amount = new Vector2(0.04f, 0.04f);
                pulse.positiveOnly = true;
                var glint = se.AddModule<SpriteGlintEffect>();
                glint.width = 0.18f;
                glint.speed = 0.45f;
                glint.interval = 0.72f;
                glint.intensity = 0.85f;
                se.Refresh();
                EditorUtility.SetDirty(se);
                n++;
            }
            Report(n, "Juicy Button");
        }

        [MenuItem(Root + "Floating Icon (Sprite Effector)", priority = 1)]
        static void FloatingIcon()
        {
            int n = 0;
            foreach (var go in Selection.gameObjects)
            {
                var g = go.GetComponent<Graphic>();
                if (g == null || g is TMP_Text) continue;
                var se = go.GetComponent<SpriteEffectorUI>();
                if (se == null) se = Undo.AddComponent<SpriteEffectorUI>(go);
                Undo.RecordObject(se, "Floating Icon FX");
                se.ClearModules();
                var f = se.AddModule<SpriteFloatEffect>();
                f.amplitude = new Vector2(0.02f, 0.05f);
                f.rotation = 5f;
                var glint = se.AddModule<SpriteGlintEffect>();
                glint.speed = 0.3f;
                glint.interval = 0.8f;
                se.Refresh();
                EditorUtility.SetDirty(se);
                n++;
            }
            Report(n, "Floating Icon");
        }

        [MenuItem(Root + "Candy Title (Text Effector)", priority = 20)]
        static void CandyTitle()
        {
            int n = 0;
            foreach (var go in Selection.gameObjects)
            {
                var text = go.GetComponent<TMP_Text>();
                if (text == null) continue;
                var fx = go.GetComponent<TextEffector>();
                if (fx == null) fx = Undo.AddComponent<TextEffector>(go);
                Undo.RecordObject(fx, "Candy Title FX");
                fx.ClearModules();

                var wave = fx.AddModule<WaveEffect>();
                float em = text.fontSize * (text is TextMeshProUGUI ? 1f : 0.1f);
                wave.amplitude = new Vector2(0f, em * 0.08f);
                var tm = LOTimeSettings.Default;
                tm.speed = 0.8f;
                tm.perCharacterOffset = 0.3f;
                wave.timing = tm;

                var grad = fx.AddModule<GradientTint>();
                grad.angle = 90f;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.45f, 0.1f), 0f), new GradientColorKey(new Color(1f, 0.95f, 0.55f), 1f) },
                          new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
                grad.gradient = g;

                var glint = fx.AddModule<GlintEffect>();
                glint.speed = 0.5f;
                glint.interval = 0.6f;

                var L = fx.Layers;
                L.enabled = true;
                L.unit = LOSizeUnit.Em;
                L.outline.enabled = true;
                L.outline.mode = LOOutlineMode.Ring;
                L.outline.thickness = 0.08f;
                L.outline.quality = 12;
                L.outline.color = new Color(0.3f, 0.05f, 0.36f, 1f);
                L.outline.colorSecondary = new Color(0.5f, 0.1f, 0.42f, 1f);
                L.extrude.enabled = true;
                L.extrude.mode = LOExtrudeMode.Flat;
                L.extrude.angle = -90f;
                L.extrude.length = 0.1f;
                L.extrude.steps = 8;
                L.extrude.nearColor = new Color(0.62f, 0.16f, 0.46f, 1f);
                L.extrude.farColor = new Color(0.22f, 0.03f, 0.26f, 1f);
                L.shadow.enabled = true;
                L.shadow.offset = new Vector2(0.03f, -0.14f);
                fx.SetDirty();
                EditorUtility.SetDirty(fx);
                n++;
            }
            Report(n, "Candy Title");
        }

        [MenuItem(Root + "Remove Effectors From Selection", priority = 40)]
        static void Remove()
        {
            int n = 0;
            foreach (var go in Selection.gameObjects)
            {
                foreach (var c in go.GetComponents<SpriteEffectorBase>()) { Undo.DestroyObjectImmediate(c); n++; }
                foreach (var c in go.GetComponents<TextEffector>()) { Undo.DestroyObjectImmediate(c); n++; }
            }
            Debug.Log($"[FruitFX] Removed {n} effector(s).");
        }

        [MenuItem(Root + "Juicy Button (Sprite Effector)", true)]
        [MenuItem(Root + "Floating Icon (Sprite Effector)", true)]
        [MenuItem(Root + "Candy Title (Text Effector)", true)]
        [MenuItem(Root + "Remove Effectors From Selection", true)]
        static bool HasSelection() => Selection.gameObjects.Length > 0;

        static void Report(int n, string what)
        {
            if (n == 0) Debug.LogWarning($"[FruitFX] {what}: select UI objects with the right component first.");
            else Debug.Log($"[FruitFX] {what} added to {n} object(s).");
        }
    }

    /// <summary>Play-mode window that fires every board effect on demand, for tuning.</summary>
    sealed class FruitFXPreviewWindow : EditorWindow
    {
        int fruit;
        bool follow = true;

        [MenuItem("Tools/Fruit Blast/FX/Effect Preview", priority = 0)]
        static void Open() => GetWindow<FruitFXPreviewWindow>("Fruit FX");

        [MenuItem("Tools/Fruit Blast/FX/Select FX Settings", priority = 1)]
        static void SelectSettings()
        {
            var s = Resources.Load<FruitFXSettings>(FruitFXSettings.ResourcePath);
            if (s == null) return;
            Selection.activeObject = s;
            EditorGUIUtility.PingObject(s);
        }

        void OnInspectorUpdate()
        {
            if (Application.isPlaying) Repaint();
        }

        void OnGUI()
        {
            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Enter Play Mode, then fire effects from here. They play at the board centre " +
                                        "(or in front of the main camera when no level is loaded).", MessageType.Info);
                return;
            }
            var fx = FruitFX.Instance;
            if (fx == null)
            {
                EditorGUILayout.HelpBox("FruitFX is not running. Check Resources/FruitFXSettings.", MessageType.Warning);
                return;
            }

            fruit = EditorGUILayout.IntSlider(new GUIContent("Fruit id", "0 = random"), fruit, 0, 6);
            follow = EditorGUILayout.Toggle(new GUIContent("Use board cell size"), follow);
            EditorGUILayout.Space();

            foreach (FXPreview kind in Enum.GetValues(typeof(FXPreview)))
            {
                if (GUILayout.Button(ObjectNames.NicifyVariableName(kind.ToString())))
                    fx.Preview(kind, fx.PreviewCenter(), follow ? fx.PreviewCellSize() : 1f, fruit);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Quality", fx.Quality.ToString());
            EditorGUILayout.LabelField("Particles", $"{fx.ParticleCount} / {fx.ParticleCapacity}");
        }
    }
}
