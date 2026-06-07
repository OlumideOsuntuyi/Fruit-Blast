#if UNITY_EDITOR
using System;
using System.Reflection;

using UnityEditor;

using UnityEngine;

/// <summary>
/// Custom inspector for CanvasScalingSystem.
///
/// Adds an "Editor Preview" panel that lets you:
///   • Pick any supported resolution preset
///   • Toggle portrait / landscape
///   • Optionally resize the Game View window to match
///   • Tweak the UI-scale match value via a live slider
///
/// All preview state is kept in [NonSerialized] fields on the component —
/// it has zero effect on builds and is stripped by the compiler.
/// </summary>
[CustomEditor(typeof(CanvasScalingSystem))]
public class CanvasScalingSystemEditor : Editor
{
    // ── Editor-only state ────────────────────────────────────────
    private bool _previewFoldout = true;
    private bool _debugFoldout = true;
    private int _selectedPreset = 1;   // default: 1080p
    private bool _portrait = false;
    private bool _resizeGameView = true;
    private float _previewUIScale;

    // Cached style built once
    private GUIStyle _headerStyle;
    private GUIStyle _labelStyle;

    // Preset display names (same order as SupportedResolution enum)
    private static readonly string[] PresetLabels = { "720p", "1080p", "1440p", "2160p" };

    // ── Inspector GUI ────────────────────────────────────────────

    public override void OnInspectorGUI()
    {
        BuildStyles();

        DrawDefaultInspector();

        GUILayout.Space(6);
        DrawSeparator();

        var sys = (CanvasScalingSystem)target;

        // ── Editor Preview Section ───────────────────────────────
        _previewFoldout = EditorGUILayout.BeginFoldoutHeaderGroup(_previewFoldout, "  🖥  Editor Preview Override");
        if (_previewFoldout)
        {
            GUILayout.Space(4);

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    "Enter Play Mode to activate the preview — the CanvasScaler will respond in real time.",
                    MessageType.Info);
            }
            else
            {
                // ── Enable / Disable toggle ──────────────────────
                bool wasEnabled = sys.EditorPreviewEnabled;
                sys.EditorPreviewEnabled = EditorGUILayout.Toggle(
                    new GUIContent("Enable Preview", "Override device resolution with the settings below."),
                    sys.EditorPreviewEnabled);

                if (sys.EditorPreviewEnabled != wasEnabled)
                    ApplyPreview(sys);

                EditorGUI.BeginDisabledGroup(!sys.EditorPreviewEnabled);

                GUILayout.Space(4);

                // ── Resolution preset buttons ────────────────────
                EditorGUILayout.LabelField("Resolution Preset", EditorStyles.miniBoldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    for (int i = 0; i < PresetLabels.Length; i++)
                    {
                        GUIStyle btn = (_selectedPreset == i)
                            ? GetActiveButtonStyle()
                            : GUI.skin.button;

                        if (GUILayout.Button(PresetLabels[i], btn))
                        {
                            _selectedPreset = i;
                            SyncPreviewResolution(sys);
                            ApplyPreview(sys);
                        }
                    }
                }

                GUILayout.Space(4);

                // ── Orientation toggle ───────────────────────────
                EditorGUILayout.LabelField("Orientation", EditorStyles.miniBoldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUIStyle lsBtn = (!_portrait) ? GetActiveButtonStyle() : GUI.skin.button;
                    GUIStyle ptBtn = (_portrait) ? GetActiveButtonStyle() : GUI.skin.button;

                    if (GUILayout.Button("⬛ Landscape", lsBtn) && _portrait)
                    {
                        _portrait = false;
                        SyncPreviewResolution(sys);
                        ApplyPreview(sys);
                    }
                    if (GUILayout.Button("📱 Portrait", ptBtn) && !_portrait)
                    {
                        _portrait = true;
                        SyncPreviewResolution(sys);
                        ApplyPreview(sys);
                    }
                }

                GUILayout.Space(4);

                // ── Resize Game View option ──────────────────────
                bool wasResize = _resizeGameView;
                _resizeGameView = EditorGUILayout.Toggle(
                    new GUIContent("Resize Game View", "Physically resize the Game View window to match the selected resolution."),
                    _resizeGameView);

                if (_resizeGameView != wasResize && sys.EditorPreviewEnabled)
                    ApplyPreview(sys);

                GUILayout.Space(4);

                // ── Live UI-scale slider ─────────────────────────
                EditorGUILayout.LabelField("UI Scale (Match Width ↔ Height)", EditorStyles.miniBoldLabel);
                float newScale = EditorGUILayout.Slider(_previewUIScale, 0f, 1f);
                if (!Mathf.Approximately(newScale, _previewUIScale))
                {
                    _previewUIScale = newScale;
                    if (Application.isPlaying) sys.SetUIScale(_previewUIScale);
                }

                // ── Current effective resolution readout ─────────
                GUILayout.Space(4);
                Vector2 refSize = sys.CurrentReferenceResolution;
                EditorGUILayout.LabelField(
                    $"Reference Resolution  →  {(int)refSize.x} × {(int)refSize.y}   [{sys.CurrentSnappedResolution}]",
                    EditorStyles.helpBox);

                EditorGUI.EndDisabledGroup();
            }
        }
        EditorGUILayout.EndFoldoutHeaderGroup();

        GUILayout.Space(4);
        DrawSeparator();

        // ── Runtime Debug Section ────────────────────────────────
        _debugFoldout = EditorGUILayout.BeginFoldoutHeaderGroup(_debugFoldout, "  📊  Runtime State");
        if (_debugFoldout)
        {
            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Play Mode required for live values.", MessageType.None);
            }
            else
            {
                EditorGUI.BeginDisabledGroup(true);
                EditorGUILayout.TextField("Snapped Preset", sys.CurrentSnappedResolution.ToString());
                EditorGUILayout.TextField("Reference Size", $"{(int)sys.CurrentReferenceResolution.x} × {(int)sys.CurrentReferenceResolution.y}");
                EditorGUILayout.TextField("Orientation", sys.IsCurrentlyPortrait ? "Portrait" : "Landscape");
                EditorGUILayout.TextField("Orientation Mode", sys.CurrentOrientationMode.ToString());
                EditorGUILayout.TextField("UI Scale", sys.CurrentUIScale.ToString("F3"));
                EditorGUILayout.TextField("Device Screen", $"{Screen.width} × {Screen.height}");
                EditorGUI.EndDisabledGroup();

                GUILayout.Space(4);
                EditorGUILayout.LabelField("Force Orientation", EditorStyles.miniBoldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Auto")) sys.SetOrientationMode(CanvasScalingSystem.OrientationMode.Auto);
                    if (GUILayout.Button("Landscape")) sys.SetOrientationMode(CanvasScalingSystem.OrientationMode.LandscapeOnly);
                    if (GUILayout.Button("Portrait")) sys.SetOrientationMode(CanvasScalingSystem.OrientationMode.PortraitOnly);
                }
            }
        }
        EditorGUILayout.EndFoldoutHeaderGroup();

        // Continuous repaint so the debug readout stays live
        if (Application.isPlaying) Repaint();
    }

    // ── Preview Application ──────────────────────────────────────

    private void ApplyPreview(CanvasScalingSystem sys)
    {
        if (!Application.isPlaying) return;

        SyncPreviewResolution(sys);

        sys.EditorPreviewPortrait = _portrait;
        sys.Editor_ForceRefresh();

        if (sys.EditorPreviewEnabled && _resizeGameView)
            SetGameViewSize(sys.EditorPreviewWidth, sys.EditorPreviewHeight, _portrait);
    }

    private void SyncPreviewResolution(CanvasScalingSystem sys)
    {
        if (_selectedPreset < 0 || _selectedPreset >= sys.ResolutionPresets.Length) return;

        var preset = sys.ResolutionPresets[_selectedPreset];
        // Always store the landscape dimensions; the portrait flag flips w/h at read time.
        sys.EditorPreviewWidth = (int)preset.landscapeSize.x;
        sys.EditorPreviewHeight = (int)preset.landscapeSize.y;
        sys.EditorPreviewPortrait = _portrait;
    }

    // ── Game View Resizing (via reflection) ──────────────────────
    // Unity doesn't expose a public API for this, so we poke the internal
    // GameView class. Works on Unity 2020–2023 LTS. If Unity internals change
    // the worst case is a silent no-op (the try/catch eats the error).

    private static void SetGameViewSize(int landscapeW, int landscapeH, bool portrait)
    {
        int w = portrait ? landscapeH : landscapeW;
        int h = portrait ? landscapeW : landscapeH;

        try
        {
            // Find the GameView window type
            var gameViewType = Type.GetType("UnityEditor.GameView,UnityEditor");
            if (gameViewType == null) return;

            var window = EditorWindow.GetWindow(gameViewType);
            if (window == null) return;

            // Access the SizeSelectionCallback or use the internal free-aspect override
            // We use the "selectedSizeIndex" + custom size approach where available,
            // but the simplest cross-version path is to set the free-aspect resolution directly.

            // Try Unity 2022+ path first
            var setCustomResMethod = gameViewType.GetMethod(
                "SetCustomResolution",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

            if (setCustomResMethod != null)
            {
                setCustomResMethod.Invoke(window, new object[] { new Vector2(w, h), true });
                window.Repaint();
                return;
            }

            // Fallback: write to the free-aspect backing field
            var sizeProp = gameViewType.GetProperty(
                "currentGameViewSize",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

            if (sizeProp != null)
            {
                var sizeObj = sizeProp.GetValue(window);
                if (sizeObj != null)
                {
                    var sizeType = sizeObj.GetType();
                    SetField(sizeType, sizeObj, "m_Width", w);
                    SetField(sizeType, sizeObj, "m_Height", h);
                    sizeProp.SetValue(window, sizeObj);
                    window.Repaint();
                    return;
                }
            }

            // Last-resort: just resize the EditorWindow rect (affects the window, not the viewport)
            var r = window.position;
            r.width = w;
            r.height = h;
            window.position = r;
            window.Repaint();
        }
        catch (Exception e)
        {
            // Silently swallow — the Game View size change is cosmetic, never fatal.
            Debug.LogWarning($"[CanvasScalingSystemEditor] Could not resize Game View: {e.Message}");
        }
    }

    private static void SetField(Type type, object obj, string fieldName, object value)
    {
        var field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        field?.SetValue(obj, value);
    }

    // ── Styles ───────────────────────────────────────────────────

    private void BuildStyles()
    {
        if (_headerStyle != null) return;

        _headerStyle = new GUIStyle(EditorStyles.boldLabel)
        {
            fontSize = 12,
            margin = new RectOffset(0, 0, 6, 2)
        };

        _labelStyle = new GUIStyle(EditorStyles.label)
        {
            fontSize = 11
        };
    }

    private static GUIStyle GetActiveButtonStyle()
    {
        var s = new GUIStyle(GUI.skin.button);
        s.normal.textColor = Color.white;
        s.normal.background = MakeTex(2, 2, new Color(0.2f, 0.5f, 0.9f, 1f));
        return s;
    }

    private static Texture2D MakeTex(int w, int h, Color col)
    {
        var pix = new Color[w * h];
        for (int i = 0; i < pix.Length; i++) pix[i] = col;
        var t = new Texture2D(w, h);
        t.SetPixels(pix);
        t.Apply();
        return t;
    }

    private static void DrawSeparator()
    {
        var rect = EditorGUILayout.GetControlRect(false, 1);
        EditorGUI.DrawRect(rect, new Color(0.5f, 0.5f, 0.5f, 0.3f));
        GUILayout.Space(2);
    }
}
#endif