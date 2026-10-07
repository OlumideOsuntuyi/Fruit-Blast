using System;
using System.Collections.Generic;

using FruitBlast.Audio;

using UnityEditor;

using UnityEngine;

namespace FruitBlast.EditorTools
{
    /// <summary>
    /// Inspector for <see cref="SoundBank"/>: cues grouped by category, a preview button and a clip count on
    /// every row, warnings for cues without clips, drag-and-drop of audio files onto a row, and quick actions.
    /// </summary>
    [CustomEditor(typeof(SoundBank))]
    public sealed class SoundBankEditor : Editor
    {
        static readonly Color Good = new Color(0.45f, 0.85f, 0.45f);
        static readonly Color Warn = new Color(1f, 0.7f, 0.25f);

        readonly Dictionary<string, bool> categoryOpen = new Dictionary<string, bool>();
        readonly HashSet<int> entryOpen = new HashSet<int>();
        readonly List<string> categoryOrder = new List<string>();
        readonly Dictionary<string, List<int>> categoryEntries = new Dictionary<string, List<int>>();
        string filter = string.Empty;
        string report;
        int reportProblems;

        SerializedProperty entries;

        static AudioSource previewSource;
        static int previewCycle;

        void OnEnable()
        {
            entries = serializedObject.FindProperty("entries");
            AssemblyReloadEvents.beforeAssemblyReload += StopPreviewAndRelease;
        }

        void OnDisable()
        {
            AssemblyReloadEvents.beforeAssemblyReload -= StopPreviewAndRelease;
            StopPreviewAndRelease();
        }

        // ── GUI ─────────────────────────────────────────────────────────────────

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var bank = (SoundBank)target;

            DrawSummary();
            DrawToolbar(bank);
            filter = EditorGUILayout.TextField("Filter", filter);
            EditorGUILayout.Space(4);

            Group();
            foreach (string category in categoryOrder)
                DrawCategory(category);

            EditorGUILayout.Space(6);
            if (GUILayout.Button("Add Entry"))
            {
                entries.arraySize++;
                var added = entries.GetArrayElementAtIndex(entries.arraySize - 1);
                added.FindPropertyRelative("id").stringValue = string.Empty;
                added.FindPropertyRelative("clips").arraySize = 0;
            }

            if (!string.IsNullOrEmpty(report))
                EditorGUILayout.HelpBox(report, reportProblems > 0 ? MessageType.Warning : MessageType.Info);

            if (serializedObject.ApplyModifiedProperties())
                bank.Invalidate();
        }

        void DrawSummary()
        {
            int total = 0, withClips = 0;
            for (int i = 0; i < entries.arraySize; i++)
            {
                total++;
                if (ClipCount(entries.GetArrayElementAtIndex(i)) > 0) withClips++;
            }
            EditorGUILayout.HelpBox(
                $"{withClips} of {total} cues have clips. Cues without clips are silent. Drag audio files onto a row, " +
                "or name files after the cue id and use Auto-assign.", MessageType.None);
        }

        void DrawToolbar(SoundBank bank)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Add Missing Ids"))
                {
                    serializedObject.ApplyModifiedProperties();
                    int n = SoundBankTools.AddMissing(bank);
                    Commit(bank);
                    report = n > 0 ? $"Added or described {n} entr{(n == 1 ? "y" : "ies")}." : "Every cue id already has an entry.";
                    reportProblems = 0;
                    GUIUtility.ExitGUI();
                }
                if (GUILayout.Button("Auto-assign Clips"))
                {
                    serializedObject.ApplyModifiedProperties();
                    int n = SoundBankTools.AutoAssign(bank);
                    Commit(bank);
                    report = $"Auto-assign added {n} clip(s) to cues that had none.";
                    reportProblems = 0;
                    GUIUtility.ExitGUI();
                }
                if (GUILayout.Button("Validate"))
                {
                    serializedObject.ApplyModifiedProperties();
                    var messages = new List<string>();
                    reportProblems = bank.Validate(messages);
                    report = reportProblems == 0
                        ? "No problems found."
                        : reportProblems + " problem(s):\n" + string.Join("\n", messages);
                    if (reportProblems > 0) Debug.LogWarning("[Audio] Sound bank:\n" + string.Join("\n", messages), bank);
                    GUIUtility.ExitGUI();
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Write Cue List (Docs/AUDIO_CUES.md)"))
                {
                    serializedObject.ApplyModifiedProperties();
                    string path = SoundBankTools.WriteCueList(bank);
                    report = "Wrote " + path;
                    reportProblems = 0;
                    GUIUtility.ExitGUI();
                }
                if (GUILayout.Button("Stop Preview", GUILayout.Width(100f)))
                    StopPreview();
            }
        }

        static void Commit(SoundBank bank)
        {
            bank.Invalidate();
            EditorUtility.SetDirty(bank);
            AssetDatabase.SaveAssets();
            SoundBank.Reload();
        }

        // ── Grouping ────────────────────────────────────────────────────────────

        void Group()
        {
            categoryOrder.Clear();
            foreach (var list in categoryEntries.Values) list.Clear();

            for (int i = 0; i < entries.arraySize; i++)
            {
                string id = entries.GetArrayElementAtIndex(i).FindPropertyRelative("id").stringValue;
                if (!string.IsNullOrEmpty(filter) &&
                    id.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;

                string category = string.IsNullOrEmpty(id) ? "(no id)" : Cue.CategoryOf(id);
                if (!categoryEntries.TryGetValue(category, out var list))
                    categoryEntries[category] = list = new List<int>();
                if (list.Count == 0) categoryOrder.Add(category);
                list.Add(i);
            }
        }

        void DrawCategory(string category)
        {
            var indices = categoryEntries[category];
            int empty = 0;
            foreach (int i in indices)
                if (ClipCount(entries.GetArrayElementAtIndex(i)) == 0) empty++;

            categoryOpen.TryGetValue(category, out bool open);
            string title = $"{Capitalise(category)}  ({indices.Count - empty}/{indices.Count})";
            var old = GUI.color;
            if (empty > 0) GUI.color = Warn;
            open = EditorGUILayout.Foldout(open || !string.IsNullOrEmpty(filter), title, true, EditorStyles.foldoutHeader);
            GUI.color = old;
            categoryOpen[category] = open;
            if (!open) return;

            EditorGUI.indentLevel++;
            foreach (int i in indices) DrawEntry(i);
            EditorGUI.indentLevel--;
            EditorGUILayout.Space(2);
        }

        void DrawEntry(int index)
        {
            var element = entries.GetArrayElementAtIndex(index);
            var idProp = element.FindPropertyRelative("id");
            var clipsProp = element.FindPropertyRelative("clips");
            int clips = ClipCount(element);
            bool known = Array.IndexOf(Cue.All, idProp.stringValue) >= 0;

            Rect row = EditorGUILayout.GetControlRect();
            HandleDrop(row, clipsProp);

            var labelRect = new Rect(row.x, row.y, row.width - 120f, row.height);
            var countRect = new Rect(row.xMax - 118f, row.y, 62f, row.height);
            var playRect = new Rect(row.xMax - 54f, row.y, 24f, row.height);
            var removeRect = new Rect(row.xMax - 28f, row.y, 28f, row.height);

            bool open = entryOpen.Contains(index);
            bool nowOpen = EditorGUI.Foldout(labelRect, open, string.IsNullOrEmpty(idProp.stringValue) ? "(no id)" : idProp.stringValue, true);
            if (nowOpen != open)
            {
                if (nowOpen) entryOpen.Add(index);
                else entryOpen.Remove(index);
            }

            var old = GUI.color;
            GUI.color = clips > 0 ? Good : Warn;
            GUI.Label(countRect, clips > 0 ? clips + (clips == 1 ? " clip" : " clips") : "no clips");
            GUI.color = old;

            using (new EditorGUI.DisabledScope(clips == 0))
            {
                if (GUI.Button(playRect, "▶"))
                    Preview(element);
            }
            using (new EditorGUI.DisabledScope(known))
            {
                if (GUI.Button(removeRect, "x"))
                {
                    entries.DeleteArrayElementAtIndex(index);
                    entryOpen.Clear();
                    GUIUtility.ExitGUI();
                }
            }

            if (!nowOpen) return;

            EditorGUI.indentLevel++;
            if (clips == 0)
                EditorGUILayout.HelpBox("No clips assigned: this cue is silent. Drag audio files onto the row, or " +
                                        "add them to the list below.", MessageType.Warning);
            else if (clips != clipsProp.arraySize)
                EditorGUILayout.HelpBox("The clip list has an empty slot.", MessageType.Warning);

            EditorGUILayout.PropertyField(idProp);
            EditorGUILayout.PropertyField(clipsProp, true);
            EditorGUILayout.PropertyField(element.FindPropertyRelative("volume"));
            EditorGUILayout.PropertyField(element.FindPropertyRelative("pitch"));
            EditorGUILayout.PropertyField(element.FindPropertyRelative("pitchStep"));
            EditorGUILayout.PropertyField(element.FindPropertyRelative("minInterval"));
            EditorGUILayout.PropertyField(element.FindPropertyRelative("maxVoices"));
            EditorGUILayout.PropertyField(element.FindPropertyRelative("channel"));
            EditorGUILayout.PropertyField(element.FindPropertyRelative("loop"));
            EditorGUILayout.PropertyField(element.FindPropertyRelative("note"));
            EditorGUI.indentLevel--;
            EditorGUILayout.Space(2);
        }

        static int ClipCount(SerializedProperty element)
        {
            var clips = element.FindPropertyRelative("clips");
            int n = 0;
            for (int i = 0; i < clips.arraySize; i++)
                if (clips.GetArrayElementAtIndex(i).objectReferenceValue != null) n++;
            return n;
        }

        static string Capitalise(string s) =>
            string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        static void HandleDrop(Rect rect, SerializedProperty clipsProp)
        {
            var e = Event.current;
            if (e.type != EventType.DragUpdated && e.type != EventType.DragPerform) return;
            if (!rect.Contains(e.mousePosition)) return;

            bool any = false;
            foreach (var o in DragAndDrop.objectReferences)
                if (o is AudioClip) { any = true; break; }
            if (!any) return;

            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            if (e.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                foreach (var o in DragAndDrop.objectReferences)
                {
                    if (!(o is AudioClip)) continue;
                    int n = clipsProp.arraySize;
                    clipsProp.arraySize = n + 1;
                    clipsProp.GetArrayElementAtIndex(n).objectReferenceValue = o;
                }
            }
            e.Use();
        }

        // ── Preview ─────────────────────────────────────────────────────────────

        static void Preview(SerializedProperty element)
        {
            var clipsProp = element.FindPropertyRelative("clips");
            int count = clipsProp.arraySize;
            if (count == 0) return;

            AudioClip clip = null;
            for (int attempt = 0; attempt < count && clip == null; attempt++)
            {
                previewCycle = (previewCycle + 1) % count;
                clip = clipsProp.GetArrayElementAtIndex(previewCycle).objectReferenceValue as AudioClip;
            }
            if (clip == null) return;

            if (previewSource == null)
            {
                var go = EditorUtility.CreateGameObjectWithHideFlags(
                    "Sound Bank Preview", HideFlags.HideAndDontSave, typeof(AudioSource));
                previewSource = go.GetComponent<AudioSource>();
                previewSource.playOnAwake = false;
                previewSource.spatialBlend = 0f;
            }

            var pitch = element.FindPropertyRelative("pitch").vector2Value;
            previewSource.Stop();
            previewSource.clip = clip;
            previewSource.volume = Mathf.Clamp01(element.FindPropertyRelative("volume").floatValue);
            previewSource.pitch = Mathf.Clamp((pitch.x + pitch.y) * 0.5f, 0.5f, 2f);
            previewSource.loop = element.FindPropertyRelative("loop").boolValue;
            previewSource.Play();
        }

        static void StopPreview()
        {
            if (previewSource != null) previewSource.Stop();
        }

        static void StopPreviewAndRelease()
        {
            if (previewSource == null) return;
            previewSource.Stop();
            DestroyImmediate(previewSource.gameObject);
            previewSource = null;
        }
    }
}
