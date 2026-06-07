#if UNITY_EDITOR
using System;
using System.Collections.Generic;

using Core.Audio;

using UnityEditor;

using UnityEngine;

namespace Core.Audio.Editor
{
    [CustomEditor(typeof(AudioSystem))]
    public class AudioSystemEditor : UnityEditor.Editor
    {
        // ── Serialised properties ─────────────────────────────────────────────
        private SerializedProperty _channelsDataProp;
        private SerializedProperty _clipsDataProp;

        // ── Foldout states ────────────────────────────────────────────────────
        private bool _showChannels = true;
        private bool _showClips = true;
        private bool _showRuntime = true;

        // ── Clip list search ──────────────────────────────────────────────────
        private string _clipFilter = "";

        // ── Cached styles ─────────────────────────────────────────────────────
        private GUIStyle _sectionBox;
        private GUIStyle _rowBox;
        private GUIStyle _headerLabel;
        private GUIStyle _subLabel;
        private GUIStyle _pillLabel;
        private GUIStyle _tagLabel;
        private bool _stylesReady;

        // ─────────────────────────────────────────────────────────────────────
        //  Unity callbacks
        // ─────────────────────────────────────────────────────────────────────

        private void OnEnable()
        {
            _channelsDataProp = serializedObject.FindProperty("channelsData");
            _clipsDataProp = serializedObject.FindProperty("clipsData");
        }

        public override void OnInspectorGUI()
        {
            EnsureStyles();
            serializedObject.Update();

            DrawBanner();
            GUILayout.Space(6);

            DrawChannelsSection();
            GUILayout.Space(4);

            DrawClipsSection();
            GUILayout.Space(4);

            if (Application.isPlaying)
            {
                DrawRuntimeSection();
                GUILayout.Space(4);
            }

            serializedObject.ApplyModifiedProperties();

            // Keep runtime stats animating
            if (Application.isPlaying) Repaint();
        }

        // ─────────────────────────────────────────────────────────────────────
        //  Banner
        // ─────────────────────────────────────────────────────────────────────

        private void DrawBanner()
        {
            using (new EditorGUILayout.VerticalScope(_sectionBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("🔊  Audio System", _headerLabel);

                    bool live = Application.isPlaying;
                    GUI.color = live ? new Color(0.35f, 0.9f, 0.45f) : new Color(0.7f, 0.7f, 0.7f);
                    GUILayout.Label(live ? " ● LIVE " : " ● EDIT ", _pillLabel, GUILayout.Width(58));
                    GUI.color = Color.white;
                }

                // Summary line
                int clipErrors = 0;
                for (int i = 0; i < _clipsDataProp.arraySize; i++)
                {
                    var e = _clipsDataProp.GetArrayElementAtIndex(i);
                    if (e.FindPropertyRelative("clip").objectReferenceValue == null ||
                        string.IsNullOrWhiteSpace(e.FindPropertyRelative("uniqueName").stringValue))
                        clipErrors++;
                }

                string summary = $"Channels: {_channelsDataProp.arraySize}   Clips: {_clipsDataProp.arraySize}";
                if (clipErrors > 0)
                {
                    GUI.color = new Color(1f, 0.65f, 0.2f);
                    summary += $"   ⚠ {clipErrors} clip issue{(clipErrors > 1 ? "s" : "")}";
                }

                EditorGUILayout.LabelField(summary, EditorStyles.centeredGreyMiniLabel);
                GUI.color = Color.white;
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        //  Channels section
        // ─────────────────────────────────────────────────────────────────────

        private void DrawChannelsSection()
        {
            using (new EditorGUILayout.VerticalScope(_sectionBox))
            {
                _showChannels = SectionHeader("  ⬡  Channels", _showChannels, _channelsDataProp.arraySize);
                if (!_showChannels) return;

                GUILayout.Space(4);

                for (int i = 0; i < _channelsDataProp.arraySize; i++)
                {
                    if (DrawChannelRow(_channelsDataProp.GetArrayElementAtIndex(i), i))
                    {
                        _channelsDataProp.DeleteArrayElementAtIndex(i);
                        break;
                    }
                    GUILayout.Space(2);
                }

                GUILayout.Space(4);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("＋  Add Channel", GUILayout.Width(130), GUILayout.Height(22)))
                        _channelsDataProp.InsertArrayElementAtIndex(_channelsDataProp.arraySize);
                }
            }
        }

        /// <returns>true if the row was deleted</returns>
        private bool DrawChannelRow(SerializedProperty prop, int index)
        {
            var typeProp = prop.FindPropertyRelative("type");
            var capacityProp = prop.FindPropertyRelative("capacity");
            var volumeProp = prop.FindPropertyRelative("defaultVolume");

            var channelType = (AudioChannelType)typeProp.enumValueIndex;
            Color accentColor = GetChannelColor(channelType);
            bool deleted = false;

            using (new EditorGUILayout.HorizontalScope(_rowBox))
            {
                ColorRect(GUILayoutUtility.GetRect(6, 46, GUILayout.Width(6)), accentColor);
                GUILayout.Space(6);

                using (new EditorGUILayout.VerticalScope())
                {
                    // ── Row 1: type + capacity ──
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.PropertyField(typeProp, GUIContent.none, GUILayout.Width(72));
                        GUILayout.Space(6);

                        EditorGUILayout.LabelField("Cap:", GUILayout.Width(30));
                        capacityProp.intValue = EditorGUILayout.IntSlider(
                            capacityProp.intValue, 1, 32, GUILayout.Width(160));

                        GUILayout.FlexibleSpace();

                        GUI.color = new Color(1f, 0.45f, 0.45f);
                        if (GUILayout.Button("✕", GUILayout.Width(22), GUILayout.Height(17)))
                            deleted = true;
                        GUI.color = Color.white;
                    }

                    // ── Row 2: default volume ──
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField("Default Vol:", GUILayout.Width(74));
                        DrawColoredSlider(ref volumeProp, accentColor, 0f, 1f);
                        EditorGUILayout.LabelField(
                            $"{volumeProp.floatValue * 100f:F0}%",
                            _subLabel, GUILayout.Width(34));
                    }
                }
            }

            return deleted;
        }

        // ─────────────────────────────────────────────────────────────────────
        //  Clips section
        // ─────────────────────────────────────────────────────────────────────

        private void DrawClipsSection()
        {
            using (new EditorGUILayout.VerticalScope(_sectionBox))
            {
                _showClips = SectionHeader("  ♪  Clips", _showClips, _clipsDataProp.arraySize);
                if (!_showClips) return;

                GUILayout.Space(4);

                // Filter bar
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("🔍", GUILayout.Width(18));
                    _clipFilter = EditorGUILayout.TextField(_clipFilter, EditorStyles.toolbarSearchField);
                    if (!string.IsNullOrEmpty(_clipFilter) && GUILayout.Button("✕", GUILayout.Width(20)))
                        _clipFilter = "";
                }

                GUILayout.Space(4);

                bool hasFilter = !string.IsNullOrWhiteSpace(_clipFilter);
                int deleteIdx = -1;

                for (int i = 0; i < _clipsDataProp.arraySize; i++)
                {
                    var entry = _clipsDataProp.GetArrayElementAtIndex(i);
                    var nameProp = entry.FindPropertyRelative("uniqueName");

                    if (hasFilter && !nameProp.stringValue.Contains(_clipFilter, StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (DrawClipRow(entry, i))
                        deleteIdx = i;

                    GUILayout.Space(2);
                }

                if (deleteIdx >= 0)
                    _clipsDataProp.DeleteArrayElementAtIndex(deleteIdx);
                else
                {
                    GUILayout.Space(4);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();
                        if (GUILayout.Button("＋  Add Clip", GUILayout.Width(110), GUILayout.Height(22)))
                            _clipsDataProp.InsertArrayElementAtIndex(_clipsDataProp.arraySize);
                    }
                }
            }
        }

        /// <returns>true if the row was deleted</returns>
        private bool DrawClipRow(SerializedProperty prop, int index)
        {
            var nameProp = prop.FindPropertyRelative("uniqueName");
            var clipProp = prop.FindPropertyRelative("clip");

            bool hasName = !string.IsNullOrWhiteSpace(nameProp.stringValue);
            bool hasClip = clipProp.objectReferenceValue != null;

            Color rowBg = (!hasName || !hasClip)
                ? new Color(1f, 0.55f, 0.55f, 0.18f)
                : new Color(0.55f, 1f, 0.6f, 0.12f);

            bool deleted = false;

            using (new GUIBackgroundColor(rowBg))
            using (new EditorGUILayout.VerticalScope(_rowBox))
            {
                // ── Main row ──
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField($"#{index + 1}", _subLabel, GUILayout.Width(28));

                    nameProp.stringValue = EditorGUILayout.TextField(nameProp.stringValue, GUILayout.MinWidth(90));
                    clipProp.objectReferenceValue = EditorGUILayout.ObjectField(
                        clipProp.objectReferenceValue, typeof(AudioClip), false, GUILayout.MinWidth(110));

                    // ▶ Preview (play mode only)
                    EditorGUI.BeginDisabledGroup(!Application.isPlaying || !hasClip || !hasName);
                    if (GUILayout.Button("▶", GUILayout.Width(24), GUILayout.Height(18)))
                        AudioSystem.PlayAudio(nameProp.stringValue, AudioChannelType.UI, SourceMode.Playing);
                    EditorGUI.EndDisabledGroup();

                    GUI.color = new Color(1f, 0.45f, 0.45f);
                    if (GUILayout.Button("✕", GUILayout.Width(22), GUILayout.Height(18)))
                        deleted = true;
                    GUI.color = Color.white;
                }

                // ── Clip metadata ──
                if (hasClip)
                {
                    var clip = (AudioClip)clipProp.objectReferenceValue;
                    EditorGUILayout.LabelField(
                        $"  {clip.length:F2}s  ·  {clip.channels}ch  ·  {clip.frequency / 1000f:F0}kHz  ·  {FormatSamples(clip.samples)}",
                        EditorStyles.miniLabel);
                }
                else
                {
                    EditorGUILayout.HelpBox("No AudioClip assigned.", MessageType.Warning);
                }

                if (!hasName)
                    EditorGUILayout.HelpBox("Name is empty — clip will not be registered.", MessageType.Error);
            }

            return deleted;
        }

        // ─────────────────────────────────────────────────────────────────────
        //  Runtime section
        // ─────────────────────────────────────────────────────────────────────

        private void DrawRuntimeSection()
        {
            using (new EditorGUILayout.VerticalScope(_sectionBox))
            {
                _showRuntime = SectionHeader("  ◈  Runtime", _showRuntime);
                if (!_showRuntime) return;

                GUILayout.Space(4);

                // Gather all ChannelVolumeSliderLinkage components in the scene once per repaint
                var allLinkages = FindObjectsByType<ChannelVolumeSliderLinkage>(FindObjectsSortMode.None);

                foreach (AudioChannelType ct in Enum.GetValues(typeof(AudioChannelType)))
                {
                    var channel = AudioSystem.GetChannel(ct);
                    if (channel == null) continue;
                    DrawRuntimeRow(ct, channel, allLinkages);
                    GUILayout.Space(2);
                }

                GUILayout.Space(6);

                // Global controls
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();

                    if (GUILayout.Button("⏸  Pause All", GUILayout.Width(100), GUILayout.Height(22)))
                        AudioSystem.PauseAll();
                    if (GUILayout.Button("▶  Resume All", GUILayout.Width(105), GUILayout.Height(22)))
                        AudioSystem.ResumeAll();

                    GUI.color = new Color(1f, 0.5f, 0.5f);
                    if (GUILayout.Button("■  Stop All", GUILayout.Width(95), GUILayout.Height(22)))
                        AudioSystem.StopAll();
                    GUI.color = Color.white;
                }
            }
        }

        private void DrawRuntimeRow(
            AudioChannelType type,
            AudioChannel channel,
            ChannelVolumeSliderLinkage[] allLinkages)
        {
            Color accent = GetChannelColor(type);
            int available = channel.PoolAvailable;
            int active = channel.PoolRunning;
            int total = available + active;

            // Count how many sliders are linked to this channel
            int linkedSliders = 0;
            foreach (var l in allLinkages)
                if (l.ChannelType == type) linkedSliders++;

            using (new EditorGUILayout.HorizontalScope(_rowBox))
            {
                ColorRect(GUILayoutUtility.GetRect(6, 60, GUILayout.Width(6)), accent);
                GUILayout.Space(6);

                using (new EditorGUILayout.VerticalScope())
                {
                    // ── Row 1: channel name + pool bar ──
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField(type.ToString(), EditorStyles.boldLabel, GUILayout.Width(46));

                        Rect bar = EditorGUILayout.GetControlRect(false, 15f, GUILayout.MinWidth(80));
                        DrawPoolBar(bar, active, available, total);

                        GUILayout.Space(4);
                        EditorGUILayout.LabelField($"{active}/{total}", _subLabel, GUILayout.Width(34));
                        GUILayout.FlexibleSpace();

                        GUI.color = new Color(1f, 0.55f, 0.55f);
                        if (GUILayout.Button("■", GUILayout.Width(22), GUILayout.Height(17)))
                            AudioSystem.StopChannel(type);
                        GUI.color = Color.white;
                    }

                    // ── Row 2: volume slider + percentage + mute ──
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField("Vol:", GUILayout.Width(30));

                        float newVol = EditorGUILayout.Slider(channel.RawVolume, 0f, 1f);
                        if (!Mathf.Approximately(newVol, channel.RawVolume))
                            AudioSystem.SetChannelVolume(type, newVol);

                        EditorGUILayout.LabelField(
                            $"{channel.RawVolume * 100f:F0}%",
                            _subLabel, GUILayout.Width(34));

                        bool muted = channel.IsMuted;
                        bool newMuted = GUILayout.Toggle(muted, muted ? "🔇" : "🔉", "Button",
                            GUILayout.Width(30), GUILayout.Height(17));
                        if (newMuted != muted)
                            AudioSystem.SetChannelMute(type, newMuted);
                    }

                    // ── Row 3: linked sliders tag ──
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (linkedSliders > 0)
                        {
                            GUI.color = new Color(accent.r, accent.g, accent.b, 0.85f);
                            GUILayout.Label(
                                $"  🎚 {linkedSliders} slider{(linkedSliders > 1 ? "s" : "")} linked",
                                _tagLabel);
                            GUI.color = Color.white;
                        }
                        else
                        {
                            GUI.color = new Color(0.55f, 0.55f, 0.55f, 0.7f);
                            GUILayout.Label("  no sliders linked", _tagLabel);
                            GUI.color = Color.white;
                        }

                        GUILayout.FlexibleSpace();

                        // Muted indicator badge
                        if (channel.IsMuted)
                        {
                            GUI.color = new Color(1f, 0.5f, 0.2f, 0.9f);
                            GUILayout.Label(" MUTED ", _tagLabel);
                            GUI.color = Color.white;
                        }
                    }
                }
            }
        }

        private static void DrawPoolBar(Rect rect, int active, int available, int total)
        {
            // Background track
            EditorGUI.DrawRect(rect, new Color(0.15f, 0.15f, 0.15f));

            if (total <= 0) return;

            // Active (warm red)
            if (active > 0)
            {
                float f = (float)active / total;
                EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width * f, rect.height),
                    new Color(0.92f, 0.35f, 0.35f));
            }

            // Available (cool green)
            if (available > 0)
            {
                float offset = (float)active / total;
                float f = (float)available / total;
                EditorGUI.DrawRect(
                    new Rect(rect.x + rect.width * offset, rect.y, rect.width * f, rect.height),
                    new Color(0.32f, 0.82f, 0.45f));
            }

            // Thin top highlight
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 1f),
                new Color(1f, 1f, 1f, 0.08f));

            // Text overlay
            EditorGUI.LabelField(rect,
                $"  {active} playing · {available} free",
                new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = Color.white } });
        }

        // ─────────────────────────────────────────────────────────────────────
        //  Helpers
        // ─────────────────────────────────────────────────────────────────────

        private bool SectionHeader(string title, bool expanded, int count = -1)
        {
            string label = count >= 0
                ? $"{title}  <color=#888888><size=10>({count})</size></color>"
                : title;
            var style = new GUIStyle(EditorStyles.foldoutHeader) { richText = true };
            return EditorGUILayout.Foldout(expanded, new GUIContent(label), true, style);
        }

        private static void ColorRect(Rect rect, Color c)
        {
            var prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = prev;
        }

        private static void DrawColoredSlider(ref SerializedProperty prop, Color tint, float min, float max)
        {
            var prev = GUI.color;
            GUI.color = tint;
            prop.floatValue = EditorGUILayout.Slider(prop.floatValue, min, max);
            GUI.color = prev;
        }

        private static Color GetChannelColor(AudioChannelType type) => type switch
        {
            AudioChannelType.Music => new Color(0.40f, 0.62f, 1.00f),
            AudioChannelType.UI => new Color(0.40f, 1.00f, 0.62f),
            AudioChannelType.SFX => new Color(1.00f, 0.82f, 0.30f),
            AudioChannelType.Voice => new Color(0.90f, 0.50f, 0.90f),
            _ => Color.white
        };

        private static string FormatSamples(int samples) =>
            samples >= 1_000_000
                ? $"{samples / 1_000_000f:F1}M samples"
                : $"{samples / 1_000f:F0}k samples";

        private void EnsureStyles()
        {
            if (_stylesReady) return;
            _stylesReady = true;

            _sectionBox = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(8, 8, 6, 8),
                margin = new RectOffset(0, 0, 0, 2)
            };

            _rowBox = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(4, 6, 4, 4),
                margin = new RectOffset(0, 0, 0, 0)
            };

            _headerLabel = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 13
            };

            _subLabel = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleLeft
            };

            _pillLabel = new GUIStyle(EditorStyles.miniLabel)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 10,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(4, 4, 2, 2)
            };

            _tagLabel = new GUIStyle(EditorStyles.miniLabel)
            {
                fontStyle = FontStyle.Italic,
                alignment = TextAnchor.MiddleLeft
            };
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  Utility: scoped GUI background colour
    // ─────────────────────────────────────────────────────────────────────────

    internal readonly struct GUIBackgroundColor : IDisposable
    {
        private readonly Color _prev;
        public GUIBackgroundColor(Color c) { _prev = GUI.backgroundColor; GUI.backgroundColor = c; }
        public void Dispose() { GUI.backgroundColor = _prev; }
    }
}
#endif