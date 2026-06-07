// ───────────────────────────────────────────────────────────────────────────
//  ScreenControlEditor.cs
//  Custom inspector for ScreenControl with:
//   • Sectioned foldouts
//   • Reorderable boxes & overlays lists
//   • Live in-editor preview (jump to any screen)
//   • Quick-capture position buttons
//   • Status indicators (Open / Closed / Animating)
//   • Validation warnings
//
//  Place this file under any folder named "Editor".
// ───────────────────────────────────────────────────────────────────────────
#if UNITY_EDITOR
using System.Collections.Generic;

using UnityEditor;

using UnityEditorInternal;

using UnityEngine;

[CustomEditor(typeof(ScreenControl))]
public class ScreenControlEditor : Editor
{
    private ScreenControl _t;
    private ReorderableList _boxesList;
    private ReorderableList _overlaysList;

    // Foldout state (persisted via EditorPrefs)
    private const string PrefPrefix = "ScreenControlEditor.";
    private bool _foldIdentity, _foldState, _foldBoxes, _foldOverlays, _foldManager,
                 _foldSwipe, _foldFlags, _foldEvents, _foldDebug;

    // Search filter for boxes
    private string _boxSearch = string.Empty;

    private GUIStyle _headerStyle;
    private GUIStyle _statusBoxStyle;

    private void OnEnable()
    {
        _t = (ScreenControl)target;

        _foldIdentity = EditorPrefs.GetBool(PrefPrefix + "identity", true);
        _foldState = EditorPrefs.GetBool(PrefPrefix + "state", true);
        _foldBoxes = EditorPrefs.GetBool(PrefPrefix + "boxes", true);
        _foldOverlays = EditorPrefs.GetBool(PrefPrefix + "overlays", false);
        _foldManager = EditorPrefs.GetBool(PrefPrefix + "manager", false);
        _foldSwipe = EditorPrefs.GetBool(PrefPrefix + "swipe", false);
        _foldFlags = EditorPrefs.GetBool(PrefPrefix + "flags", false);
        _foldEvents = EditorPrefs.GetBool(PrefPrefix + "events", false);
        _foldDebug = EditorPrefs.GetBool(PrefPrefix + "debug", false);

        BuildBoxesList();
        BuildOverlaysList();
    }

    private void BuildBoxesList()
    {
        var prop = serializedObject.FindProperty("boxes");
        _boxesList = new ReorderableList(serializedObject, prop, true, true, true, true)
        {
            drawHeaderCallback = r =>
            {
                EditorGUI.LabelField(new Rect(r.x, r.y, 60, r.height), "#");
                EditorGUI.LabelField(new Rect(r.x + 30, r.y, 200, r.height), "ID");
                EditorGUI.LabelField(new Rect(r.x + 200, r.y, 100, r.height), "Mode");
                EditorGUI.LabelField(new Rect(r.x + 310, r.y, 80, r.height), "Time");
                EditorGUI.LabelField(new Rect(r.x + 400, r.y, 80, r.height), "Status");
            },
            elementHeight = EditorGUIUtility.singleLineHeight + 6,
            drawElementCallback = (r, idx, active, focused) =>
            {
                var elem = prop.GetArrayElementAtIndex(idx);
                var idP = elem.FindPropertyRelative("id");
                var modeP = elem.FindPropertyRelative("mode");
                var timeP = elem.FindPropertyRelative("animationTime");

                bool match = string.IsNullOrEmpty(_boxSearch) ||
                             (idP.stringValue != null && idP.stringValue.ToLower().Contains(_boxSearch.ToLower()));
                if (!match) { GUI.color = new Color(1, 1, 1, 0.4f); }

                r.y += 3;
                Color prev = GUI.color;
                if (idx == _t.active_box) GUI.color = new Color(0.55f, 0.95f, 0.55f);

                EditorGUI.LabelField(new Rect(r.x, r.y, 30, r.height), idx.ToString());
                EditorGUI.PropertyField(new Rect(r.x + 30, r.y, 165, EditorGUIUtility.singleLineHeight), idP, GUIContent.none);
                EditorGUI.PropertyField(new Rect(r.x + 200, r.y, 105, EditorGUIUtility.singleLineHeight), modeP, GUIContent.none);
                EditorGUI.PropertyField(new Rect(r.x + 310, r.y, 80, EditorGUIUtility.singleLineHeight), timeP, GUIContent.none);

                // Status pill
                string status = _t.active_box == idx ? "ACTIVE"
                              : (idx < _t.boxes.Count && _t.boxes[idx] != null && _t.boxes[idx].closed) ? "closed"
                              : "open";
                Color statusColor = _t.active_box == idx ? new Color(0.3f, 0.8f, 0.3f)
                                  : status == "closed" ? new Color(0.5f, 0.5f, 0.5f)
                                  : new Color(0.95f, 0.85f, 0.4f);
                Color before = GUI.backgroundColor;
                GUI.backgroundColor = statusColor;
                GUI.Box(new Rect(r.x + 400, r.y, 80, EditorGUIUtility.singleLineHeight), status);
                GUI.backgroundColor = before;

                GUI.color = prev;
            },
            onAddCallback = (l) =>
            {
                int oldCount = _t.boxes.Count;
                prop.arraySize++;
                serializedObject.ApplyModifiedProperties();
                if (_t.boxes.Count > oldCount)
                {
                    var nb = _t.boxes[oldCount];
                    if (nb != null && string.IsNullOrEmpty(nb.id))
                        nb.id = "screen_" + oldCount;
                }
            }
        };
    }

    private void BuildOverlaysList()
    {
        var prop = serializedObject.FindProperty("overlays");
        _overlaysList = new ReorderableList(serializedObject, prop, true, true, true, true)
        {
            drawHeaderCallback = r => EditorGUI.LabelField(r, "Overlays"),
            elementHeightCallback = idx =>
            {
                var elem = prop.GetArrayElementAtIndex(idx);
                return EditorGUI.GetPropertyHeight(elem, true) + 4;
            },
            drawElementCallback = (r, idx, _, _) =>
            {
                var elem = prop.GetArrayElementAtIndex(idx);
                r.y += 2;
                EditorGUI.PropertyField(r, elem, true);
            }
        };
    }

    public override void OnInspectorGUI()
    {
        if (_t == null) _t = (ScreenControl)target;
        InitStyles();
        serializedObject.Update();

        // ─── Header banner ────────────────────────────────────────────
        DrawHeaderBanner();

        // ─── Quick actions ───────────────────────────────────────────
        DrawQuickActions();

        EditorGUILayout.Space(4);

        // ─── Identity ─────────────────────────────────────────────────
        DrawSection("Identity", ref _foldIdentity, "identity", () =>
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty("label"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("group"));
        });

        // ─── State ───────────────────────────────────────────────────
        DrawSection("State", ref _foldState, "state", () =>
        {
            EditorGUI.BeginChangeCheck();
            int idx = EditorGUILayout.IntSlider("Active box", _t.active_box, 0, Mathf.Max(0, _t.boxes.Count - 1));
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(_t, "Change active box");
                _t.active_box = idx;
                EditorUtility.SetDirty(_t);
            }
            EditorGUILayout.PropertyField(serializedObject.FindProperty("defaultBoxIndex"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("locked"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("remove_all_boxes"));
        });

        // ─── Screens ─────────────────────────────────────────────────
        DrawSection($"Screens ({_t.boxes.Count})", ref _foldBoxes, "boxes", () =>
        {
            EditorGUILayout.BeginHorizontal();
            _boxSearch = EditorGUILayout.TextField("Filter", _boxSearch);
            if (GUILayout.Button("Clear", GUILayout.Width(50))) _boxSearch = string.Empty;
            EditorGUILayout.EndHorizontal();
            _boxesList.DoLayoutList();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Sort A→Z"))
            {
                Undo.RecordObject(_t, "Sort screens");
                _t.boxes.Sort((a, b) => string.Compare(a?.id, b?.id, System.StringComparison.OrdinalIgnoreCase));
                EditorUtility.SetDirty(_t);
            }
            if (GUILayout.Button("Auto-name (id = child name)"))
            {
                Undo.RecordObject(_t, "Auto-name screens");
                foreach (var b in _t.boxes)
                    if (b != null && b.rect != null && string.IsNullOrEmpty(b.id))
                        b.id = b.rect.name;
                EditorUtility.SetDirty(_t);
            }
            EditorGUILayout.EndHorizontal();

            // Inspect current selection
            if (_t.active_box >= 0 && _t.active_box < _t.boxes.Count)
            {
                EditorGUILayout.Space(6);
                EditorGUILayout.LabelField("Selected screen", EditorStyles.boldLabel);
                var elemProp = serializedObject.FindProperty("boxes").GetArrayElementAtIndex(_t.active_box);
                EditorGUILayout.PropertyField(elemProp, true);

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("📍 Capture Open Position")) _t.EditorCaptureOpenPosition(_t.active_box);
                if (GUILayout.Button("📍 Capture Close Position")) _t.EditorCaptureClosePosition(_t.active_box);
                EditorGUILayout.EndHorizontal();
            }
        });

        // ─── Overlays ────────────────────────────────────────────────
        DrawSection($"Overlays ({_t.overlays?.Count ?? 0})", ref _foldOverlays, "overlays", () =>
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty("checkOverlays"));
            _overlaysList.DoLayoutList();
        });

        // ─── Manager integration ─────────────────────────────────────
        DrawSection("Manager Integration", ref _foldManager, "manager", () =>
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty("sendBox"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("changeParentIndex"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("registerHistory"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("parent"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("parentIndex"));
        });

        // ─── Swipe ───────────────────────────────────────────────────
        DrawSection("Swipe Gestures", ref _foldSwipe, "swipe", () =>
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty("swipe"));
            using (new EditorGUI.DisabledScope(!_t.swipe))
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("swipeAxis"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("horizontal"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("swipeDistance"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("swipeCooldown"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("swipeVelocityThreshold"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("swipeRect"));
            }
        });

        // ─── Behaviour flags ─────────────────────────────────────────
        DrawSection("Behaviour Flags", ref _foldFlags, "flags", () =>
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty("runInEdit"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("invokeInEditMode"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("blockRaycastsDuringTransition"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("useUnscaledTime"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("wrapAround"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("debugLog"));
        });

        // ─── Events ──────────────────────────────────────────────────
        DrawSection("Events", ref _foldEvents, "events", () =>
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty("onValueChanged"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("onIndexChanged"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("onIDChanged"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("onLocked"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("onUnlocked"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("onAllClosed"));
        });

        // ─── Debug / runtime ─────────────────────────────────────────
        DrawSection("Debug / Runtime", ref _foldDebug, "debug", () =>
        {
            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.IntField("Previous active box", _t.previous_active_box);
            EditorGUILayout.TextField("Active ID", _t.ActiveID ?? "(none)");
            EditorGUILayout.EnumPopup("Lifecycle", _t.CurrentState);
            EditorGUILayout.Toggle("Is transitioning", _t.IsTransitioning);
            EditorGUI.EndDisabledGroup();

            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                if (GUILayout.Button("← Back")) _t.GoBack();
                if (GUILayout.Button("Clear history")) _t.ClearHistory();
                if (GUILayout.Button("Lock")) _t.Lock();
                if (GUILayout.Button("Unlock")) _t.Unlock();
            }
            EditorGUILayout.EndHorizontal();
        });

        // ─── Validation ──────────────────────────────────────────────
        DrawValidationWarnings();

        serializedObject.ApplyModifiedProperties();
    }

    // ────────────────────────────────────────────────────────────────────
    // UI helpers
    // ────────────────────────────────────────────────────────────────────
    private void InitStyles()
    {
        if (_headerStyle == null)
        {
            _headerStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleLeft,
                margin = new RectOffset(0, 0, 4, 4)
            };
        }
        if (_statusBoxStyle == null)
        {
            _statusBoxStyle = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold
            };
        }
    }

    private void DrawHeaderBanner()
    {
        Color bg = new Color(0.20f, 0.22f, 0.27f);
        Rect r = EditorGUILayout.GetControlRect(false, 36);
        EditorGUI.DrawRect(r, bg);
        Rect labelR = new Rect(r.x + 8, r.y + 6, r.width - 200, 24);
        GUI.Label(labelR, $"🧭 ScreenControl  ·  {(_t.label ?? "(no label)")}", _headerStyle);

        // status pill
        Color pill = _t.IsTransitioning ? new Color(0.95f, 0.85f, 0.4f)
                  : (_t.locked ? new Color(0.9f, 0.4f, 0.4f)
                                       : new Color(0.4f, 0.8f, 0.45f));
        Rect pillR = new Rect(r.xMax - 110, r.y + 8, 100, 20);
        Color before = GUI.backgroundColor;
        GUI.backgroundColor = pill;
        GUI.Box(pillR, _t.IsTransitioning ? "ANIMATING"
                       : _t.locked ? "LOCKED"
                                          : "READY", _statusBoxStyle);
        GUI.backgroundColor = before;
    }

    private void DrawQuickActions()
    {
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("◀ Prev")) _t.Prev();
        if (GUILayout.Button("Next ▶")) _t.Next();
        if (GUILayout.Button("⌂ First")) _t.First();
        if (GUILayout.Button("End")) _t.Last();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Apply Immediate (no anim)"))
        {
            Undo.RecordObject(_t, "Apply screen state immediate");
            _t.SetActiveBoxImmediate(_t.active_box);
        }
        if (GUILayout.Button("Preview Open"))
        {
            _t.EditorPreview(_t.active_box);
        }
        if (GUILayout.Button("Preview Close All"))
        {
            foreach (var b in _t.boxes)
            {
                if (b == null || b.rect == null) continue;
                if (b.mode == DeactivateMode.Disable) b.rect.gameObject.SetActive(false);
                else b.rect.localScale = Vector3.zero;
            }
            SceneView.RepaintAll();
        }
        EditorGUILayout.EndHorizontal();
    }

    private delegate void SectionBody();

    private void DrawSection(string label, ref bool expanded, string prefKey, SectionBody body)
    {
        Rect r = EditorGUILayout.GetControlRect(false, 20);
        EditorGUI.DrawRect(r, new Color(0.15f, 0.16f, 0.2f));
        bool newVal = EditorGUI.Foldout(new Rect(r.x + 4, r.y + 1, r.width - 8, r.height), expanded, label, true, EditorStyles.foldoutHeader);
        if (newVal != expanded)
        {
            expanded = newVal;
            EditorPrefs.SetBool(PrefPrefix + prefKey, expanded);
        }
        if (expanded)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            body?.Invoke();
            EditorGUILayout.EndVertical();
        }
    }

    private void DrawValidationWarnings()
    {
        var warnings = new List<string>();
        if (string.IsNullOrEmpty(_t.label))
            warnings.Add("Label is empty — this control won't be registered with ScreenManager.");
        if (_t.boxes != null)
        {
            var seen = new HashSet<string>();
            foreach (var b in _t.boxes)
            {
                if (b == null) continue;
                if (b.rect == null) warnings.Add($"Screen '{b.id ?? "(null)"}' has no rect assigned.");
                if (string.IsNullOrEmpty(b.id)) warnings.Add("A screen has an empty id.");
                else if (!seen.Add(b.id)) warnings.Add($"Duplicate screen id: '{b.id}'.");
                if (b.animationTime <= 0f) warnings.Add($"Screen '{b.id}' has zero or negative animation time.");
            }
        }
        if (_t.swipe && _t.swipeRect == null)
            warnings.Add("Swipe is enabled but no swipeRect is assigned.");

        if (warnings.Count == 0) return;
        EditorGUILayout.Space(4);
        foreach (var w in warnings)
            EditorGUILayout.HelpBox(w, MessageType.Warning);
    }
}
#endif