// ───────────────────────────────────────────────────────────────────────────
//  ScreenManagerEditor.cs
//  Custom inspector for ScreenManager.
//   • Live state read-out (active screen, history depth, modal depth).
//   • Registry browser — click any control to ping & focus it.
//   • Quick "Set" controls per registered ScreenControl.
//   • Path-based Go() field with autocomplete.
//   • Persistence + bulk action buttons.
//
//  Place this file under any folder named "Editor".
// ───────────────────────────────────────────────────────────────────────────
#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;

using UnityEditor;

using UnityEngine;

[CustomEditor(typeof(ScreenManager))]
public class ScreenManagerEditor : Editor
{
    private ScreenManager _t;
    private string _goPath = string.Empty;
    private string _registrySearch = string.Empty;
    private Vector2 _registryScroll;

    private bool _foldRoots = true, _foldBehaviour = true, _foldEvents = false,
                 _foldLive = true, _foldRegistry = true, _foldHistory = false, _foldActions = false;

    private GUIStyle _headerStyle;

    private void OnEnable() { _t = (ScreenManager)target; }

    public override void OnInspectorGUI()
    {
        if (_t == null) _t = (ScreenManager)target;
        InitStyles();
        serializedObject.Update();

        DrawHeader();

        DrawSection("Roots", ref _foldRoots, () =>
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty("mainScreenControl"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("gameplayControl"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("activeScreenID"));
        });

        DrawSection("Behaviour", ref _foldBehaviour, () =>
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty("persistAcrossScenes"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("handleEscapeKey"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("handleHardwareBack"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("persistActiveScreen"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("persistKey"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("modalBlocker"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("modalBlockerFadeTime"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("screenBool"));
        });

        DrawSection("Events", ref _foldEvents, () =>
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty("onScreenOpened"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("onScreenClosed"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("onAnyScreenChanged"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("onBackInvoked"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("onAllReturned"));
        });

        // ─── Live state ────────────────────────────────────────────
        DrawSection("Live State", ref _foldLive, () =>
        {
            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.TextField("Active screen ID", _t.activeScreenID ?? "(none)");
            EditorGUILayout.TextField("Active box label", _t.activeBox != null ? _t.activeBox.label : "(none)");
            EditorGUILayout.IntField("Controls registered", ScreenManager.Controls.Count);
            EditorGUILayout.IntField("Transitions registered", ScreenManager.Transitions.Count);
            EditorGUILayout.IntField("History depth", ScreenManager.HistoryDepth);
            EditorGUILayout.IntField("Modal depth", ScreenManager.ModalDepth);
            EditorGUILayout.Toggle("Block all input", ScreenManager.BlockAllInput);
            EditorGUILayout.Toggle("Freeze escape", ScreenManager.FreezePagesEscape);
            EditorGUI.EndDisabledGroup();
        });

        // ─── Registry browser ─────────────────────────────────────
        DrawSection($"Registry ({ScreenManager.Controls.Count})", ref _foldRegistry, () =>
        {
            EditorGUILayout.BeginHorizontal();
            _registrySearch = EditorGUILayout.TextField("Filter", _registrySearch);
            if (GUILayout.Button("Refresh", GUILayout.Width(70)))
            {
                // Force a re-scan
                if (Application.isPlaying)
                    _t.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
                Repaint();
            }
            EditorGUILayout.EndHorizontal();

            _registryScroll = EditorGUILayout.BeginScrollView(_registryScroll, GUILayout.MinHeight(120), GUILayout.MaxHeight(280));
            var keys = ScreenManager.Controls.Keys.ToList();
            keys.Sort();
            foreach (var k in keys)
            {
                if (!string.IsNullOrEmpty(_registrySearch) && !k.ToLower().Contains(_registrySearch.ToLower())) continue;
                if (!ScreenManager.Controls.TryGetValue(k, out var c) || c == null) continue;

                EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
                Color before = GUI.backgroundColor;
                if (c.IsTransitioning) GUI.backgroundColor = new Color(0.95f, 0.85f, 0.4f);
                else if (c.locked) GUI.backgroundColor = new Color(0.9f, 0.4f, 0.4f);
                else GUI.backgroundColor = new Color(0.4f, 0.8f, 0.45f);
                GUILayout.Box(GUIContent.none, GUILayout.Width(6), GUILayout.Height(18));
                GUI.backgroundColor = before;

                if (GUILayout.Button(k, EditorStyles.miniButtonLeft, GUILayout.Width(160)))
                {
                    EditorGUIUtility.PingObject(c);
                    Selection.activeObject = c;
                }
                GUILayout.Label($"box {c.active_box}/{Mathf.Max(0, c.boxes.Count - 1)} · {c.ActiveID ?? "?"}",
                                EditorStyles.miniLabel, GUILayout.MinWidth(160));

                using (new EditorGUI.DisabledScope(!Application.isPlaying))
                {
                    if (GUILayout.Button("◀", GUILayout.Width(22))) c.Prev();
                    if (GUILayout.Button("▶", GUILayout.Width(22))) c.Next();
                    if (GUILayout.Button("⌂", GUILayout.Width(22))) c.First();
                }
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndScrollView();
        });

        // ─── Deep link ────────────────────────────────────────────
        DrawSection("Deep Link / Go(path)", ref _foldHistory, () =>
        {
            EditorGUILayout.HelpBox("Path format: \"ControlA/PageA/ControlB/PageB\". " +
                                   "Each pair is a (control, page).", MessageType.Info);
            EditorGUILayout.BeginHorizontal();
            _goPath = EditorGUILayout.TextField("Path", _goPath);
            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                if (GUILayout.Button("Go", GUILayout.Width(60)))
                    ScreenManager.Go(_goPath);
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.LabelField("History stack depth:", ScreenManager.HistoryDepth.ToString());
            using (new EditorGUI.DisabledScope(!ScreenManager.CanGoBack))
            {
                if (GUILayout.Button("← Go Back")) ScreenManager.GoBack();
            }
            if (GUILayout.Button("Clear history")) ScreenManager.ClearHistory();
        });

        // ─── Bulk actions ─────────────────────────────────────────
        DrawSection("Bulk actions", ref _foldActions, () =>
        {
            EditorGUI.BeginDisabledGroup(!Application.isPlaying);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Close all")) ScreenManager.CloseAll();
            if (GUILayout.Button("Lock all")) ScreenManager.LockAll();
            if (GUILayout.Button("Unlock all")) ScreenManager.UnlockAll();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Return one")) _t.Return();
            if (GUILayout.Button("Return all")) _t.ReturnAll();
            if (GUILayout.Button("Pop modal")) ScreenManager.PopModal();
            EditorGUILayout.EndHorizontal();
            EditorGUI.EndDisabledGroup();

            if (GUILayout.Button("Clear persisted screen")) _t.ClearPersistedScreen();

            if (GUILayout.Button("Print state to console"))
                Debug.Log(ScreenManager.DescribeState());
        });

        serializedObject.ApplyModifiedProperties();

        if (Application.isPlaying) Repaint();
    }

    // ────────────────────────────────────────────────────────────────────
    private void InitStyles()
    {
        if (_headerStyle == null)
        {
            _headerStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 14,
                alignment = TextAnchor.MiddleLeft
            };
        }
    }

    private void DrawHeader()
    {
        Rect r = EditorGUILayout.GetControlRect(false, 36);
        EditorGUI.DrawRect(r, new Color(0.18f, 0.22f, 0.30f));
        GUI.Label(new Rect(r.x + 8, r.y + 6, r.width - 200, 24),
                  $"📺 ScreenManager  ·  {(Application.isPlaying ? "RUNNING" : "EDIT MODE")}", _headerStyle);
        Color pill = Application.isPlaying ? new Color(0.4f, 0.8f, 0.45f) : new Color(0.5f, 0.5f, 0.5f);
        Color before = GUI.backgroundColor;
        GUI.backgroundColor = pill;
        var stat = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        GUI.Box(new Rect(r.xMax - 110, r.y + 8, 100, 20), Application.isPlaying ? "LIVE" : "OFFLINE", stat);
        GUI.backgroundColor = before;
    }

    private delegate void SectionBody();

    private void DrawSection(string label, ref bool expanded, SectionBody body)
    {
        Rect r = EditorGUILayout.GetControlRect(false, 20);
        EditorGUI.DrawRect(r, new Color(0.15f, 0.16f, 0.2f));
        expanded = EditorGUI.Foldout(new Rect(r.x + 4, r.y + 1, r.width - 8, r.height), expanded, label, true, EditorStyles.foldoutHeader);
        if (expanded)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            body?.Invoke();
            EditorGUILayout.EndVertical();
        }
    }
}
#endif