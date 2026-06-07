// Place this file anywhere inside an "Editor" folder.
// e.g. Assets/LostOasis/Editor/UIButtonGroupEditor.cs

using System;

using UnityEditor;

using UnityEditorInternal;

using UnityEngine;
using UnityEngine.UI;

using LostOasis;

namespace LostOasis.Editor
{
    [CustomEditor(typeof(UIButtonGroup))]
    public class UIButtonGroupEditor : UnityEditor.Editor
    {
        // ── Serialized Properties ─────────────────────────────────────────────

        SerializedProperty _pAutoPopulate;
        SerializedProperty _pAutoPopulateMode;
        SerializedProperty _pButtons;
        SerializedProperty _pGraphicGroups;
        SerializedProperty _pOnGraphicElements;
        SerializedProperty _pActiveColor;
        SerializedProperty _pInactiveColor;
        SerializedProperty _pActiveColorsTint;
        SerializedProperty _pCurrent;
        SerializedProperty _pTransitionDuration;
        SerializedProperty _pOnValueChanged;
        SerializedProperty _pOnSelected;
        SerializedProperty _pCallbacks;
        SerializedProperty _pSkipButtonColorUpdate;

        // ── Reorderable Lists ─────────────────────────────────────────────────

        ReorderableList _buttonList;
        ReorderableList _groupList;
        ReorderableList _onElementList;

        // ── Foldout State ─────────────────────────────────────────────────────

        bool _showSources = true;
        bool _showColors = true;
        bool _showEvents = false;

        // ── Styles (lazy) ─────────────────────────────────────────────────────

        static GUIStyle _sectionHeader;
        static GUIStyle _slotActive;
        static GUIStyle _slotInactive;
        static GUIStyle _pillButton;
        static bool _stylesReady;

        // ─────────────────────────────────────────────────────────────────────

        private void OnEnable()
        {
            _pAutoPopulate = serializedObject.FindProperty("_autoPopulate");
            _pAutoPopulateMode = serializedObject.FindProperty("_autoPopulateMode");
            _pButtons = serializedObject.FindProperty("_buttons");
            _pGraphicGroups = serializedObject.FindProperty("_graphicGroups");
            _pOnGraphicElements = serializedObject.FindProperty("_onGraphicElements");
            _pActiveColor = serializedObject.FindProperty("_activeColor");
            _pInactiveColor = serializedObject.FindProperty("_inactiveColor");
            _pActiveColorsTint = serializedObject.FindProperty("_activeColorsTint");
            _pCurrent = serializedObject.FindProperty("_current");
            _pTransitionDuration = serializedObject.FindProperty("_transitionDuration");
            _pOnValueChanged = serializedObject.FindProperty("_onValueChanged");
            _pOnSelected = serializedObject.FindProperty("_onSelected");
            _pCallbacks = serializedObject.FindProperty("_callbacks");
            _pSkipButtonColorUpdate = serializedObject.FindProperty("_skipButtonColorUpdate");

            BuildButtonList();
            BuildGroupList(_pGraphicGroups, ref _groupList, "Graphic Groups", true);
            BuildGroupList(_pOnGraphicElements, ref _onElementList, "On-Elements", true);
        }

        // ── ReorderableList builders ──────────────────────────────────────────

        void BuildButtonList()
        {
            _buttonList = new ReorderableList(serializedObject, _pButtons, true, true, true, true);

            _buttonList.drawHeaderCallback = rect =>
                EditorGUI.LabelField(rect, $"Buttons — flat Graphic list  ({_pButtons.arraySize} slots)");

            _buttonList.drawElementCallback = (rect, index, isActive, isFocused) =>
            {
                rect.y += 2f;
                rect.height = EditorGUIUtility.singleLineHeight;

                var elem = _pButtons.GetArrayElementAtIndex(index);
                var label = new GUIContent($"[{index}]  Slot {index}");

                // Accent active slot.
                if (index == _pCurrent.intValue)
                {
                    var bg = new Rect(rect.x - 2, rect.y - 1, rect.width + 4, rect.height + 2);
                    EditorGUI.DrawRect(bg, new Color(0.25f, 0.6f, 1f, 0.18f));
                    label.text = $"[{index}]  Slot {index}  ◀ active";
                }

                EditorGUI.PropertyField(rect, elem, label);
            };

            _buttonList.onReorderCallback = _ => LivePreview();
        }

        void BuildGroupList(SerializedProperty prop, ref ReorderableList list,
                            string header, bool showLabel)
        {
            list = new ReorderableList(serializedObject, prop, true, true, true, true);

            string cap = header;
            list.drawHeaderCallback = rect =>
                EditorGUI.LabelField(rect, $"{cap}  ({prop.arraySize} groups)");

            list.elementHeightCallback = index =>
            {
                if (index >= prop.arraySize) return EditorGUIUtility.singleLineHeight + 4f;
                var elem = prop.GetArrayElementAtIndex(index);
                return EditorGUI.GetPropertyHeight(elem, true) + 6f;
            };

            list.drawElementCallback = (rect, index, isActive, isFocused) =>
            {
                var elem = prop.GetArrayElementAtIndex(index);
                rect.y += 3f;
                rect.height -= 6f;

                // Accent active slot.
                if (index == _pCurrent.intValue)
                {
                    var bg = new Rect(rect.x - 2, rect.y - 2, rect.width + 4, rect.height + 4);
                    EditorGUI.DrawRect(bg, new Color(0.25f, 0.6f, 1f, 0.18f));
                }

                // Derive label: prefer the serialized "label" field, fall back to index.
                string slotLabel = $"Group {index}";
                var labelProp = elem.FindPropertyRelative("label");
                if (labelProp != null && !string.IsNullOrWhiteSpace(labelProp.stringValue))
                    slotLabel = $"[{index}]  {labelProp.stringValue}";

                EditorGUI.PropertyField(rect, elem, new GUIContent(slotLabel), true);
            };

            list.onReorderCallback = _ => LivePreview();
        }

        // ── Main Inspector ────────────────────────────────────────────────────

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EnsureStyles();
            var grp = (UIButtonGroup)target;

            // ── 1. Slot Selector ──────────────────────────────────────────────
            DrawSlotSelector(grp);
            Space(6);

            // ── 2. Auto Populate ──────────────────────────────────────────────
            DrawAutoPopulate(grp);
            Space(6);

            // ── 3. Button Sources ─────────────────────────────────────────────
            _showSources = SectionHeader("Button Sources", _showSources);
            if (_showSources)
            {
                EditorGUI.indentLevel++;
                Space(2);
                _buttonList.DoLayoutList();
                Space(4);
                _groupList.DoLayoutList();
                Space(4);
                _onElementList.DoLayoutList();
                Space(4);
                EditorGUILayout.PropertyField(_pSkipButtonColorUpdate,
                    new GUIContent("Skip Button Color Update"));
                EditorGUI.indentLevel--;
            }

            Space(6);

            // ── 4. Colors & Transition ────────────────────────────────────────
            _showColors = SectionHeader("Colors & Transition", _showColors);
            if (_showColors)
            {
                EditorGUI.indentLevel++;
                Space(2);

                DrawColorPreviewRow(grp);
                Space(4);

                EditorGUILayout.PropertyField(_pActiveColor);
                EditorGUILayout.PropertyField(_pInactiveColor);
                EditorGUILayout.PropertyField(_pActiveColorsTint, new GUIContent("Active Tints"), true);
                EditorGUILayout.PropertyField(_pTransitionDuration);

                EditorGUI.indentLevel--;
            }

            Space(6);

            // ── 5. Events & Callbacks ─────────────────────────────────────────
            _showEvents = SectionHeader("Events & Callbacks", _showEvents);
            if (_showEvents)
            {
                EditorGUI.indentLevel++;
                Space(2);
                EditorGUILayout.PropertyField(_pOnValueChanged);
                EditorGUILayout.PropertyField(_pOnSelected);
                EditorGUILayout.PropertyField(_pCallbacks, new GUIContent("Per-Slot Callbacks"), true);
                EditorGUI.indentLevel--;
            }

            serializedObject.ApplyModifiedProperties();
        }

        // ── Slot Selector ─────────────────────────────────────────────────────

        void DrawSlotSelector(UIButtonGroup grp)
        {
            int max = grp.Max;

            DrawSectionLabel("Selection");
            Space(2);

            if (max < 0)
            {
                EditorGUILayout.HelpBox(
                    "No slots found. Add buttons / groups below, or use Auto Populate.",
                    MessageType.Info);
                return;
            }

            int current = _pCurrent.intValue;
            int slotCount = max + 1;
            int slotsPerRow = Mathf.Max(1, Mathf.FloorToInt((EditorGUIUtility.currentViewWidth - 32f) / 36f));

            // Draw slot pills in rows.
            for (int rowStart = 0; rowStart < slotCount; rowStart += slotsPerRow)
            {
                EditorGUILayout.BeginHorizontal();

                for (int i = rowStart; i < Mathf.Min(rowStart + slotsPerRow, slotCount); i++)
                {
                    bool isActive = (i == current);
                    GUI.backgroundColor = isActive
                        ? new Color(0.35f, 0.7f, 1f)
                        : new Color(0.55f, 0.55f, 0.55f, 0.6f);

                    if (GUILayout.Button(i.ToString(),
                        isActive ? _slotActive : _slotInactive,
                        GUILayout.Width(32f), GUILayout.Height(26f)))
                    {
                        Undo.RecordObject(grp, "UIButtonGroup Select Slot");
                        _pCurrent.intValue = i;
                        serializedObject.ApplyModifiedProperties();
                        grp.Select(i);
                        EditorUtility.SetDirty(grp);
                    }
                }

                GUI.backgroundColor = Color.white;
                EditorGUILayout.EndHorizontal();
            }

            Space(4);

            // Prev / Slider / Next row.
            EditorGUILayout.BeginHorizontal();

            GUI.backgroundColor = new Color(0.8f, 0.8f, 0.8f);
            if (GUILayout.Button("◀", _pillButton, GUILayout.Width(36f)))
            {
                Undo.RecordObject(grp, "UIButtonGroup Prev");
                grp.Prev();
                _pCurrent.intValue = grp.Current;
                serializedObject.ApplyModifiedProperties();
                EditorUtility.SetDirty(grp);
            }
            GUI.backgroundColor = Color.white;

            EditorGUI.BeginChangeCheck();
            int sliderVal = EditorGUILayout.IntSlider(_pCurrent.intValue, 0, max);
            if (EditorGUI.EndChangeCheck())
            {
                _pCurrent.intValue = sliderVal;
                serializedObject.ApplyModifiedProperties();
                grp.Select(sliderVal);
                EditorUtility.SetDirty(grp);
            }

            GUI.backgroundColor = new Color(0.8f, 0.8f, 0.8f);
            if (GUILayout.Button("▶", _pillButton, GUILayout.Width(36f)))
            {
                Undo.RecordObject(grp, "UIButtonGroup Next");
                grp.Next();
                _pCurrent.intValue = grp.Current;
                serializedObject.ApplyModifiedProperties();
                EditorUtility.SetDirty(grp);
            }
            GUI.backgroundColor = Color.white;

            EditorGUILayout.EndHorizontal();

            Space(2);
            EditorGUILayout.LabelField($"Slot {grp.Current} of {slotCount - 1}",
                EditorStyles.centeredGreyMiniLabel);
        }

        // ── Auto Populate ─────────────────────────────────────────────────────

        void DrawAutoPopulate(UIButtonGroup grp)
        {
            DrawSectionLabel("Auto Populate");
            Space(2);

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            Space(2);

            EditorGUILayout.PropertyField(_pAutoPopulate,
                new GUIContent("Auto on Validate",
                    "Re-scans children every time the Inspector changes or scripts recompile."));

            EditorGUILayout.PropertyField(_pAutoPopulateMode,
                new GUIContent("Mode",
                    "DirectGraphics — one Graphic per child → _buttons.\n" +
                    "ChildGraphicGroups — each child's full subtree → one GraphicGroup.\n" +
                    "ChildGraphicGroupsWithOnElements — same, plus any child named \"On\" feeds _onGraphicElements."));

            Space(4);

            // Mode description hint.
            string hint = (UIButtonGroup.AutoPopulateMode)_pAutoPopulateMode.enumValueIndex switch
            {
                UIButtonGroup.AutoPopulateMode.DirectGraphics =>
                    "Each direct child with a Graphic → one entry in Buttons.",
                UIButtonGroup.AutoPopulateMode.ChildGraphicGroups =>
                    "Each direct child → one GraphicGroup containing all Graphic descendants.",
                UIButtonGroup.AutoPopulateMode.ChildGraphicGroupsWithOnElements =>
                    "Same as above. Sub-children named \"On\" are separated into On-Elements.",
                _ => string.Empty
            };
            EditorGUILayout.LabelField(hint, EditorStyles.wordWrappedMiniLabel);

            Space(4);

            GUI.backgroundColor = new Color(0.5f, 0.85f, 0.5f);
            if (GUILayout.Button("↻  Refresh from Children", GUILayout.Height(26f)))
            {
                Undo.RecordObject(grp, "UIButtonGroup Refresh from Children");
                serializedObject.ApplyModifiedProperties();
                grp.RefreshFromChildren();
                serializedObject.Update();
                EditorUtility.SetDirty(grp);
                LivePreview();
            }
            GUI.backgroundColor = Color.white;

            Space(2);
            EditorGUILayout.EndVertical();
        }

        // ── Color Preview Row ─────────────────────────────────────────────────

        void DrawColorPreviewRow(UIButtonGroup grp)
        {
            int total = grp.SlotCount;
            if (total == 0) return;

            float w = (EditorGUIUtility.currentViewWidth - 32f) / Mathf.Max(1, total);
            float h = 14f;
            var rowRect = GUILayoutUtility.GetRect(0f, h + 2f, GUILayout.ExpandWidth(true));

            Color active = _pActiveColor.colorValue;
            Color inactive = _pInactiveColor.colorValue;

            for (int i = 0; i < total; i++)
            {
                var r = new Rect(rowRect.x + i * w, rowRect.y + 1f, w - 2f, h);
                EditorGUI.DrawRect(r, i == grp.Current ? active : inactive);

                // White border on active slot.
                if (i == grp.Current)
                {
                    DrawRectOutline(r, Color.white, 1f);
                }
            }
        }

        // ── Live Preview ──────────────────────────────────────────────────────

        void LivePreview()
        {
            serializedObject.ApplyModifiedProperties();
            var grp = (UIButtonGroup)target;
            // Force re-apply at the current slot.
            grp.Select(grp.Current);
            EditorUtility.SetDirty(grp);
        }

        // ── Layout Helpers ────────────────────────────────────────────────────

        static void Space(float px) => GUILayout.Space(px);

        static void DrawSectionLabel(string title)
        {
            EditorGUILayout.LabelField(title, _sectionHeader);
        }

        static bool SectionHeader(string title, bool foldout)
        {
            foldout = EditorGUILayout.BeginFoldoutHeaderGroup(foldout, title);
            EditorGUILayout.EndFoldoutHeaderGroup();
            return foldout;
        }

        static void DrawRectOutline(Rect r, Color c, float thickness)
        {
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, thickness), c);
            EditorGUI.DrawRect(new Rect(r.x, r.yMax - thickness, r.width, thickness), c);
            EditorGUI.DrawRect(new Rect(r.x, r.y, thickness, r.height), c);
            EditorGUI.DrawRect(new Rect(r.xMax - thickness, r.y, thickness, r.height), c);
        }

        // ── Style Init ────────────────────────────────────────────────────────

        static void EnsureStyles()
        {
            if (_stylesReady) return;
            _stylesReady = true;

            _sectionHeader = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleLeft,
            };

            _slotActive = new GUIStyle(GUI.skin.button)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 11,
                alignment = TextAnchor.MiddleCenter,
            };
            _slotActive.normal.textColor = Color.white;
            _slotActive.hover.textColor = Color.white;

            _slotInactive = new GUIStyle(GUI.skin.button)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleCenter,
            };
            _slotInactive.normal.textColor = new Color(0.85f, 0.85f, 0.85f);

            _pillButton = new GUIStyle(GUI.skin.button)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 13,
                alignment = TextAnchor.MiddleCenter,
            };
        }
    }
}