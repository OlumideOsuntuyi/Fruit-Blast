// LostOasis.SpriteEffector — SpriteEffectorEditor.cs (Editor only)
// Custom inspector shared by both drivers: tabbed layout, reorderable effect stack, grouped
// Add Effect menu, live edit-mode preview controls and preset save/load.
//
// LOClone and LOStyles come from the Text Effector's editor tools, so the two inspectors look and
// behave identically.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using LostOasis.TextEffector.EditorTools;

namespace LostOasis.SpriteEffector.EditorTools
{
    public abstract class SpriteEffectorEditorBase : UnityEditor.Editor
    {
        static readonly string[] kTabs = { "Effects", "Layers", "Setup" };
        static readonly HashSet<string> kBaseFields = new HashSet<string>
        {
            "m_Enabled", "m_Expanded", "m_Label", "m_Weight"
        };

        static SpriteEffectorModule s_Clipboard;

        SerializedProperty p_Modules, p_UpdateMode, p_TimeSource, p_TimeScale,
                           p_AnimateInEditMode, p_Seed, p_MaxRate,
                           p_Columns, p_Rows, p_AutoGrid, p_Layers;

        ReorderableList m_List;
        SpriteEffectorBase m_Target;
        SpriteEffectorPreset m_Preset;
        int m_Tab;
        bool m_ShowMirror = true, m_ShowShadow = true, m_ShowExtrude = true, m_ShowOutline = true;

        /// <summary>Title shown in the banner.</summary>
        protected abstract string Title { get; }
        protected abstract string Subtitle { get; }

        /// <summary>Driver-specific fields drawn at the top of the Setup tab.</summary>
        protected virtual void DrawSourceSection() { }

        /// <summary>Driver-specific read-outs appended to the diagnostics block.</summary>
        protected virtual void DrawDiagnostics() { }

        protected SpriteEffectorBase Target => m_Target;

        protected virtual void OnEnable()
        {
            m_Target = (SpriteEffectorBase)target;

            p_Modules = serializedObject.FindProperty("m_Modules");
            p_UpdateMode = serializedObject.FindProperty("m_UpdateMode");
            p_TimeSource = serializedObject.FindProperty("m_TimeSource");
            p_TimeScale = serializedObject.FindProperty("m_TimeScale");
            p_AnimateInEditMode = serializedObject.FindProperty("m_AnimateInEditMode");
            p_Seed = serializedObject.FindProperty("m_Seed");
            p_MaxRate = serializedObject.FindProperty("m_MaxUpdateRate");
            p_Columns = serializedObject.FindProperty("m_Columns");
            p_Rows = serializedObject.FindProperty("m_Rows");
            p_AutoGrid = serializedObject.FindProperty("m_AutoGrid");
            p_Layers = serializedObject.FindProperty("m_Layers");

            BuildList();
            m_Tab = EditorPrefs.GetInt("LO.SpriteEffector.Tab", 0);
        }

        protected virtual void OnDisable() => EditorPrefs.SetInt("LO.SpriteEffector.Tab", m_Tab);

        // ------------------------------------------------------------------ list

        void BuildList()
        {
            m_List = new ReorderableList(serializedObject, p_Modules, true, false, false, false)
            {
                headerHeight = 0f,
                footerHeight = 0f,
                showDefaultBackground = true,
                elementHeightCallback = ElementHeight,
                drawElementCallback = DrawElement,
                drawElementBackgroundCallback = DrawElementBackground,
                onChangedCallback = _ => m_Target.Refresh()
            };
        }

        float ElementHeight(int index)
        {
            if (index < 0 || index >= p_Modules.arraySize) return EditorGUIUtility.singleLineHeight;
            var element = p_Modules.GetArrayElementAtIndex(index);
            float h = EditorGUIUtility.singleLineHeight + 8f;

            var expanded = element.FindPropertyRelative("m_Expanded");
            if (expanded != null && expanded.boolValue)
            {
                h += EditorGUIUtility.singleLineHeight + 4f;  // weight row
                ForEachChild(element, child => h += EditorGUI.GetPropertyHeight(child, true) + 2f);
                h += 6f;
            }
            return h;
        }

        void DrawElementBackground(Rect rect, int index, bool active, bool focused)
        {
            if (index < 0 || index >= p_Modules.arraySize) return;
            var element = p_Modules.GetArrayElementAtIndex(index);
            var enabled = element.FindPropertyRelative("m_Enabled");

            Color bg = index % 2 == 0 ? new Color(1f, 1f, 1f, 0.03f) : new Color(0f, 0f, 0f, 0.06f);
            if (active || focused) bg = new Color(LOStyles.Accent.r, LOStyles.Accent.g, LOStyles.Accent.b, 0.14f);
            EditorGUI.DrawRect(rect, bg);

            if (enabled != null)
            {
                var stripe = new Rect(rect.x, rect.y + 1f, 2f, rect.height - 2f);
                EditorGUI.DrawRect(stripe, enabled.boolValue ? LOStyles.Accent : new Color(1f, 1f, 1f, 0.12f));
            }
        }

        void DrawElement(Rect rect, int index, bool active, bool focused)
        {
            if (index < 0 || index >= p_Modules.arraySize) return;
            var element = p_Modules.GetArrayElementAtIndex(index);
            var module = element.managedReferenceValue as SpriteEffectorModule;

            var expanded = element.FindPropertyRelative("m_Expanded");
            var enabled = element.FindPropertyRelative("m_Enabled");
            var label = element.FindPropertyRelative("m_Label");
            var weight = element.FindPropertyRelative("m_Weight");

            float line = EditorGUIUtility.singleLineHeight;
            var row = new Rect(rect.x + 8f, rect.y + 4f, rect.width - 12f, line);

            var foldRect = new Rect(row.x, row.y, 14f, line);
            var toggleRect = new Rect(row.x + 14f, row.y, 16f, line);
            var menuRect = new Rect(row.xMax - 22f, row.y, 22f, line);
            var stageRect = new Rect(menuRect.x - 74f, row.y, 72f, line);
            var nameRect = new Rect(toggleRect.xMax + 2f, row.y, stageRect.x - toggleRect.xMax - 6f, line);

            if (expanded != null)
                expanded.boolValue = EditorGUI.Foldout(foldRect, expanded.boolValue, GUIContent.none, true);
            if (enabled != null)
                enabled.boolValue = EditorGUI.Toggle(toggleRect, enabled.boolValue, EditorStyles.toggle);

            using (new EditorGUI.DisabledScope(enabled != null && !enabled.boolValue))
            {
                string title = module != null ? module.DisplayName : "<missing effect>";
                EditorGUI.LabelField(nameRect, title, LOStyles.ModuleHeader);
            }

            if (module != null)
            {
                var prev = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.45f);
                EditorGUI.LabelField(stageRect, module.Stage.ToString(), LOStyles.Tiny);
                GUI.color = prev;
            }

            if (GUI.Button(menuRect, EditorGUIUtility.IconContent("_Menu"), EditorStyles.iconButton))
                ShowElementMenu(index);

            if (expanded == null || !expanded.boolValue) return;

            float y = row.yMax + 4f;
            float indent = rect.x + 22f;
            float width = rect.width - 30f;

            if (weight != null && label != null)
            {
                var wRect = new Rect(indent, y, width * 0.58f, line);
                var lRect = new Rect(indent + width * 0.60f, y, width * 0.40f, line);
                EditorGUI.PropertyField(wRect, weight, new GUIContent("Weight", "Scales the whole effect. Animate this to blend an effect in and out."));
                EditorGUI.PropertyField(lRect, label, new GUIContent("Name", "Optional label shown in this list."));
                y += line + 4f;
            }

            ForEachChild(element, child =>
            {
                float h = EditorGUI.GetPropertyHeight(child, true);
                EditorGUI.PropertyField(new Rect(indent, y, width, h), child, true);
                y += h + 2f;
            });
        }

        static void ForEachChild(SerializedProperty element, Action<SerializedProperty> action)
        {
            var it = element.Copy();
            var end = element.GetEndProperty();
            bool enter = true;
            while (it.NextVisible(enter) && !SerializedProperty.EqualContents(it, end))
            {
                enter = false;
                if (kBaseFields.Contains(it.name)) continue;
                action(it.Copy());
            }
        }

        void ShowElementMenu(int index)
        {
            var menu = new GenericMenu();
            var element = p_Modules.GetArrayElementAtIndex(index);
            var module = element.managedReferenceValue as SpriteEffectorModule;

            menu.AddItem(new GUIContent("Duplicate"), false, () =>
            {
                if (module == null) return;
                Undo.RecordObject(m_Target, "Duplicate Effect");
                var clone = LOClone.Deep(module);
                serializedObject.Update();
                p_Modules.InsertArrayElementAtIndex(index);
                p_Modules.GetArrayElementAtIndex(index + 1).managedReferenceValue = clone;
                serializedObject.ApplyModifiedProperties();
                m_Target.Refresh();
            });

            menu.AddItem(new GUIContent("Copy"), false, () => s_Clipboard = module == null ? null : LOClone.Deep(module));

            if (s_Clipboard != null)
                menu.AddItem(new GUIContent("Paste As New"), false, () =>
                {
                    Undo.RecordObject(m_Target, "Paste Effect");
                    serializedObject.Update();
                    p_Modules.InsertArrayElementAtIndex(index);
                    p_Modules.GetArrayElementAtIndex(index + 1).managedReferenceValue = LOClone.Deep(s_Clipboard);
                    serializedObject.ApplyModifiedProperties();
                    m_Target.Refresh();
                });
            else menu.AddDisabledItem(new GUIContent("Paste As New"));

            menu.AddSeparator("");
            menu.AddItem(new GUIContent("Move To Top"), false, () => Move(index, 0));
            menu.AddItem(new GUIContent("Move To Bottom"), false, () => Move(index, p_Modules.arraySize - 1));
            menu.AddSeparator("");

            menu.AddItem(new GUIContent("Reset Values"), false, () =>
            {
                if (module == null) return;
                Undo.RecordObject(m_Target, "Reset Effect");
                serializedObject.Update();
                p_Modules.GetArrayElementAtIndex(index).managedReferenceValue =
                    Activator.CreateInstance(module.GetType());
                serializedObject.ApplyModifiedProperties();
                m_Target.Refresh();
            });

            menu.AddItem(new GUIContent("Remove"), false, () =>
            {
                Undo.RecordObject(m_Target, "Remove Effect");
                serializedObject.Update();
                p_Modules.DeleteArrayElementAtIndex(index);
                serializedObject.ApplyModifiedProperties();
                m_Target.Refresh();
            });

            menu.ShowAsContext();
        }

        void Move(int from, int to)
        {
            if (from == to) return;
            Undo.RecordObject(m_Target, "Reorder Effects");
            serializedObject.Update();
            p_Modules.MoveArrayElement(from, Mathf.Clamp(to, 0, p_Modules.arraySize - 1));
            serializedObject.ApplyModifiedProperties();
            m_Target.Refresh();
        }

        // ------------------------------------------------------------------ inspector

        public override bool RequiresConstantRepaint() => m_Target != null && !Application.isPlaying;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            LOStyles.Banner(Title, Subtitle);
            GUILayout.Space(4f);

            DrawTransportBar();
            GUILayout.Space(4f);

            m_Tab = GUILayout.Toolbar(m_Tab, kTabs, EditorStyles.miniButtonMid, GUILayout.Height(22f));
            GUILayout.Space(6f);

            switch (m_Tab)
            {
                case 0: DrawEffectsTab(); break;
                case 1: DrawLayersTab(); break;
                default: DrawSetupTab(); break;
            }

            if (serializedObject.ApplyModifiedProperties())
            {
                m_Target.Refresh();
                SceneView.RepaintAll();
            }
        }

        void DrawTransportBar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                bool animate = p_AnimateInEditMode.boolValue;
                var icon = EditorGUIUtility.IconContent(animate ? "PauseButton" : "PlayButton");
                if (GUILayout.Button(icon, EditorStyles.miniButtonLeft, GUILayout.Width(30f), GUILayout.Height(18f)))
                    p_AnimateInEditMode.boolValue = !animate;

                if (GUILayout.Button(EditorGUIUtility.IconContent("Refresh"), EditorStyles.miniButtonRight,
                                     GUILayout.Width(30f), GUILayout.Height(18f)))
                {
                    m_Target.ResetTime();
                    m_Target.Refresh();
                }

                GUILayout.Space(6f);
                EditorGUILayout.LabelField($"t = {m_Target.CurrentTime:0.00}s", EditorStyles.miniLabel, GUILayout.Width(70f));

                EditorGUILayout.PropertyField(p_TimeScale, GUIContent.none, GUILayout.MinWidth(40f));
                GUILayout.Label("speed", EditorStyles.miniLabel, GUILayout.Width(38f));

                GUILayout.FlexibleSpace();

                int count = 0;
                for (int i = 0; i < m_Target.Modules.Count; i++)
                    if (m_Target.Modules[i] != null && m_Target.Modules[i].Enabled) count++;
                GUILayout.Label($"{count}/{m_Target.Modules.Count} active", EditorStyles.miniLabel);
            }
        }

        void DrawEffectsTab()
        {
            if (p_Modules.arraySize == 0)
            {
                EditorGUILayout.HelpBox("No effects yet. Hit Add Effect below — try Distort ▸ Wave, then Color ▸ Gradient.",
                                        MessageType.Info);
            }
            else
            {
                m_List.DoLayoutList();
            }

            GUILayout.Space(4f);
            using (new EditorGUILayout.HorizontalScope())
            {
                var addRect = GUILayoutUtility.GetRect(new GUIContent("Add Effect"), EditorStyles.miniButton, GUILayout.Height(24f));
                if (GUI.Button(addRect, "＋  Add Effect", EditorStyles.miniButton))
                    ShowAddMenu(addRect);

                if (GUILayout.Button("Clear", EditorStyles.miniButton, GUILayout.Width(60f), GUILayout.Height(24f))
                    && EditorUtility.DisplayDialog("Clear effects", "Remove every effect from this Sprite Effector?", "Clear", "Cancel"))
                {
                    Undo.RecordObject(m_Target, "Clear Effects");
                    p_Modules.ClearArray();
                }
            }

            GUILayout.Space(8f);
            DrawPresetBox();
        }

        void ShowAddMenu(Rect rect)
        {
            var menu = new GenericMenu();
            foreach (var entry in LOSpriteEffectCatalog.All)
            {
                var t = entry.type;
                menu.AddItem(new GUIContent(entry.path, entry.tooltip), false, () =>
                {
                    Undo.RecordObject(m_Target, "Add Effect");
                    serializedObject.Update();
                    int i = p_Modules.arraySize;
                    p_Modules.arraySize++;
                    p_Modules.GetArrayElementAtIndex(i).managedReferenceValue = Activator.CreateInstance(t);
                    serializedObject.ApplyModifiedProperties();
                    m_Target.Refresh();
                });
            }
            menu.DropDown(rect);
        }

        void DrawPresetBox()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Presets", EditorStyles.boldLabel);
                m_Preset = (SpriteEffectorPreset)EditorGUILayout.ObjectField("Preset", m_Preset, typeof(SpriteEffectorPreset), false);

                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(m_Preset == null))
                    {
                        if (GUILayout.Button("Apply To This", EditorStyles.miniButtonLeft)) ApplyPreset();
                        if (GUILayout.Button("Overwrite Preset", EditorStyles.miniButtonMid)) SavePreset(m_Preset);
                    }
                    if (GUILayout.Button("Save As New…", EditorStyles.miniButtonRight)) SaveAsNewPreset();
                }
            }
        }

        void ApplyPreset()
        {
            if (m_Preset == null) return;
            Undo.RecordObject(m_Target, "Apply Preset");
            serializedObject.Update();

            p_Modules.ClearArray();
            for (int i = 0; i < m_Preset.modules.Count; i++)
            {
                if (m_Preset.modules[i] == null) continue;
                p_Modules.arraySize++;
                p_Modules.GetArrayElementAtIndex(p_Modules.arraySize - 1).managedReferenceValue =
                    LOClone.Deep(m_Preset.modules[i]);
            }

            if (m_Preset.includeGrid)
            {
                p_Columns.intValue = Mathf.Clamp(m_Preset.columns, 1, 64);
                p_Rows.intValue = Mathf.Clamp(m_Preset.rows, 1, 64);
                p_AutoGrid.boolValue = m_Preset.autoGrid;
            }
            serializedObject.ApplyModifiedProperties();

            if (m_Preset.includeLayers)
            {
                var copy = LOClone.Deep(m_Preset.layers);
                typeof(SpriteEffectorBase).GetField("m_Layers", System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic)?.SetValue(m_Target, copy);
            }

            EditorUtility.SetDirty(m_Target);
            m_Target.Refresh();
        }

        void SavePreset(SpriteEffectorPreset preset)
        {
            if (preset == null) return;
            Undo.RecordObject(preset, "Save Preset");
            preset.modules.Clear();
            for (int i = 0; i < m_Target.Modules.Count; i++)
            {
                var m = m_Target.Modules[i];
                if (m != null) preset.modules.Add(LOClone.Deep(m));
            }
            preset.layers = LOClone.Deep(m_Target.Layers);
            preset.columns = m_Target.Columns;
            preset.rows = m_Target.Rows;
            preset.autoGrid = m_Target.AutoGrid;
            EditorUtility.SetDirty(preset);
            AssetDatabase.SaveAssetIfDirty(preset);
        }

        void SaveAsNewPreset()
        {
            string path = EditorUtility.SaveFilePanelInProject("Save Sprite Effector Preset",
                                                               m_Target.name + " Preset", "asset",
                                                               "Choose where to save the preset");
            if (string.IsNullOrEmpty(path)) return;
            var preset = ScriptableObject.CreateInstance<SpriteEffectorPreset>();
            AssetDatabase.CreateAsset(preset, path);
            SavePreset(preset);
            AssetDatabase.SaveAssets();
            m_Preset = preset;
            EditorGUIUtility.PingObject(preset);
        }

        // ------------------------------------------------------------------ layers tab

        void DrawLayersTab()
        {
            var enabled = p_Layers.FindPropertyRelative("enabled");
            var master = p_Layers.FindPropertyRelative("masterOpacity");

            EditorGUILayout.PropertyField(enabled, new GUIContent("Enable Layers",
                "Master switch for the extra geometry passes below."));

            if (!enabled.boolValue)
            {
                EditorGUILayout.HelpBox("Extrusion, shadow, mirror and outline. Every copy is merged into the same mesh, " +
                                        "so the whole stack still draws in a single call — it costs vertices, not draw calls.",
                                        MessageType.None);
                return;
            }

            var unit = p_Layers.FindPropertyRelative("unit");
            if (unit != null) EditorGUILayout.PropertyField(unit);
            EditorGUILayout.PropertyField(master);
            LOStyles.Divider();

            DrawLayerGroup(ref m_ShowMirror, "Mirror", p_Layers.FindPropertyRelative("mirror"));
            DrawLayerGroup(ref m_ShowShadow, "Drop Shadow", p_Layers.FindPropertyRelative("shadow"));
            DrawLayerGroup(ref m_ShowExtrude, "3D Extrude", p_Layers.FindPropertyRelative("extrude"));
            DrawLayerGroup(ref m_ShowOutline, "Outline", p_Layers.FindPropertyRelative("outline"));

            GUILayout.Space(6f);
            int passes = EstimatePasses();
            var grid = m_Target.ResolvedGrid;
            int verts = grid.x * grid.y * 4 * Mathf.Max(1, m_Target.Context.quadCount) * (passes + 1);
            EditorGUILayout.HelpBox(
                $"{passes} extra copies of a {grid.x} x {grid.y} grid — about {verts:n0} vertices in one draw call.\n" +
                "Copies are cheap; vertex count is the budget to watch, especially on a canvas.",
                passes > 0 ? MessageType.Info : MessageType.None);
        }

        void DrawLayerGroup(ref bool foldout, string title, SerializedProperty prop)
        {
            if (prop == null) return;
            var on = prop.FindPropertyRelative("enabled");

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    foldout = EditorGUILayout.Foldout(foldout, GUIContent.none, true);
                    GUILayout.Space(-30f);
                    if (on != null) on.boolValue = EditorGUILayout.ToggleLeft(title, on.boolValue, EditorStyles.boldLabel);
                }

                if (!foldout) return;
                using (new EditorGUI.DisabledScope(on != null && !on.boolValue))
                {
                    var it = prop.Copy();
                    var end = prop.GetEndProperty();
                    bool enter = true;
                    while (it.NextVisible(enter) && !SerializedProperty.EqualContents(it, end))
                    {
                        enter = false;
                        if (it.name == "enabled") continue;
                        EditorGUILayout.PropertyField(it, true);
                    }
                }
            }
        }

        int EstimatePasses()
        {
            var l = m_Target.Layers;
            if (l == null || !l.enabled) return 0;
            int n = 0;
            if (l.mirror.enabled) n += l.mirror.softness > 0f ? l.mirror.softnessSamples : 1;
            if (l.shadow.enabled) n += l.shadow.softness > 0f ? l.shadow.softnessSamples : 1;
            if (l.extrude.enabled) n += l.extrude.steps + (l.extrude.chamfer ? l.extrude.chamferSteps : 0);
            if (l.outline.enabled)
            {
                if (l.outline.mode == LOSpriteOutlineMode.Scale)
                {
                    n += l.outline.doubleOutline ? 2 : 1;
                }
                else
                {
                    int samples = l.outline.mode == LOSpriteOutlineMode.Cross ? 4
                                : l.outline.mode == LOSpriteOutlineMode.Box ? 8
                                : l.outline.quality;
                    int rings = l.outline.softness > 0f ? l.outline.softRings : 1;
                    n += samples * rings;
                    if (l.outline.doubleOutline) n += samples;
                }
            }
            return n;
        }

        // ------------------------------------------------------------------ setup tab

        void DrawSetupTab()
        {
            DrawSourceSection();

            EditorGUILayout.LabelField("Grid", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(p_AutoGrid, new GUIContent("Auto Grid",
                "Raises the grid to whatever the current effects need. Turn it off to pin the grid by hand."));

            EditorGUILayout.PropertyField(p_Columns);
            EditorGUILayout.PropertyField(p_Rows);

            var grid = m_Target.ResolvedGrid;
            if (p_AutoGrid.boolValue && (grid.x != p_Columns.intValue || grid.y != p_Rows.intValue))
                EditorGUILayout.HelpBox($"Auto Grid raised this to {grid.x} x {grid.y} for the effects in the stack.",
                                        MessageType.None);

            LOStyles.Divider();
            EditorGUILayout.PropertyField(p_UpdateMode);
            EditorGUILayout.PropertyField(p_TimeSource);
            EditorGUILayout.PropertyField(p_TimeScale);
            EditorGUILayout.PropertyField(p_AnimateInEditMode);

            LOStyles.Divider();
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PropertyField(p_Seed);
                if (GUILayout.Button("Roll", EditorStyles.miniButton, GUILayout.Width(48f)))
                    p_Seed.intValue = UnityEngine.Random.Range(1, 999999);
            }

            EditorGUILayout.PropertyField(p_MaxRate);
            if (p_MaxRate.floatValue > 0f && p_MaxRate.floatValue < 20f)
                EditorGUILayout.HelpBox("Below about 20 Hz motion starts to look stepped. That is often fine for slow ambient effects and saves real battery.", MessageType.None);

            LOStyles.Divider();
            if (GUILayout.Button("Force Rebuild")) m_Target.Refresh();

            GUILayout.Space(8f);
            EditorGUILayout.LabelField("Diagnostics", EditorStyles.boldLabel);
            var ctx = m_Target.Context;
            EditorGUILayout.LabelField("Source quads", ctx.quadCount.ToString());
            EditorGUILayout.LabelField("Grid in use", $"{grid.x} x {grid.y}");
            EditorGUILayout.LabelField("Cells", ctx.cellCount.ToString());
            EditorGUILayout.LabelField("Layer copies", EstimatePasses().ToString());
            EditorGUILayout.LabelField("Vertices drawn", m_Target.LastVertexCount.ToString("n0"));
            DrawDiagnostics();
        }
    }

    // ------------------------------------------------------------------ concrete editors

    [CustomEditor(typeof(SpriteEffectorUI))]
    public class SpriteEffectorUIEditor : SpriteEffectorEditorBase
    {
        protected override string Title => "Lost Oasis  ·  Sprite Effector (UI)";
        protected override string Subtitle => "Deforms the mesh an Image already generated. Everything previews live in edit mode.";

        protected override void DrawSourceSection()
        {
            var fx = (SpriteEffectorUI)target;
            var graphic = fx.Graphic;

            if (graphic == null)
            {
                EditorGUILayout.HelpBox("No Graphic on this GameObject. Add an Image or a Raw Image.", MessageType.Error);
                return;
            }

            EditorGUILayout.LabelField("Source", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.ObjectField("Graphic", graphic, typeof(UnityEngine.UI.Graphic), true);

            var image = graphic as UnityEngine.UI.Image;
            if (image != null && image.sprite == null)
                EditorGUILayout.HelpBox("The Image has no sprite, so it draws a plain white rect. That still works, it is just a rectangle.", MessageType.None);

            LOStyles.Divider();
        }

        protected override void DrawDiagnostics()
        {
            var fx = (SpriteEffectorUI)target;
            EditorGUILayout.LabelField("Graphic", fx.Graphic == null ? "none" : fx.Graphic.GetType().Name);
        }
    }

    [CustomEditor(typeof(SpriteEffector3D))]
    public class SpriteEffector3DEditor : SpriteEffectorEditorBase
    {
        SerializedProperty p_Sprite, p_Color, p_FlipX, p_FlipY, p_Material,
                           p_Adopt, p_SortingLayer, p_SortingOrder, p_CastShadows;

        protected override string Title => "Lost Oasis  ·  Sprite Effector (3D)";
        protected override string Subtitle => "Draws a sprite as a deformable mesh in world space. Everything previews live in edit mode.";

        protected override void OnEnable()
        {
            base.OnEnable();
            p_Sprite = serializedObject.FindProperty("m_Sprite");
            p_Color = serializedObject.FindProperty("m_Color");
            p_FlipX = serializedObject.FindProperty("m_FlipX");
            p_FlipY = serializedObject.FindProperty("m_FlipY");
            p_Material = serializedObject.FindProperty("m_Material");
            p_Adopt = serializedObject.FindProperty("m_AdoptSpriteRenderer");
            p_SortingLayer = serializedObject.FindProperty("m_SortingLayer");
            p_SortingOrder = serializedObject.FindProperty("m_SortingOrder");
            p_CastShadows = serializedObject.FindProperty("m_CastShadows");
        }

        protected override void DrawSourceSection()
        {
            var fx = (SpriteEffector3D)target;
            var sr = fx.GetComponent<SpriteRenderer>();

            EditorGUILayout.LabelField("Source", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(p_Sprite);

            if (p_Sprite.objectReferenceValue == null && sr == null)
                EditorGUILayout.HelpBox("Assign a sprite, or add a SpriteRenderer for this effector to follow.", MessageType.Warning);

            EditorGUILayout.PropertyField(p_Color);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PropertyField(p_FlipX, GUILayout.MinWidth(60f));
                EditorGUILayout.PropertyField(p_FlipY, GUILayout.MinWidth(60f));
            }

            EditorGUILayout.PropertyField(p_Material);
            EditorGUILayout.PropertyField(p_CastShadows);

            if (sr != null)
            {
                EditorGUILayout.PropertyField(p_Adopt, new GUIContent("Follow Sprite Renderer"));
                if (p_Adopt.boolValue)
                    EditorGUILayout.HelpBox("Following the SpriteRenderer: its sprite, colour, flip, material and sorting win, " +
                                            "and it is hidden with forceRenderingOff so nothing draws twice. The scene file is not modified.",
                                            MessageType.None);
            }

            using (new EditorGUI.DisabledScope(sr != null && p_Adopt.boolValue))
            {
                EditorGUILayout.PropertyField(p_SortingLayer);
                EditorGUILayout.PropertyField(p_SortingOrder);
            }

            LOStyles.Divider();
        }

        protected override void DrawDiagnostics()
        {
            var fx = (SpriteEffector3D)target;
            var sprite = fx.ResolvedSprite;
            EditorGUILayout.LabelField("Sprite", sprite == null ? "none" : sprite.name);
            EditorGUILayout.LabelField("Texture", sprite == null || sprite.texture == null ? "none" : sprite.texture.name);
        }
    }
}
#endif
