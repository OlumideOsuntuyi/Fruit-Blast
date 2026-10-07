using UnityEditor;
using UnityEngine;

namespace LostOasis.SDF.Editor
{
    /// <summary>
    /// Compact two-column (Idle | Active) animation editor with one-click
    /// presets. The point is that wiring a whole button's idle shimmer and press
    /// reaction should take about four seconds and no Animator, no coroutine and
    /// no per-frame CPU.
    /// </summary>
    public static class SDFAnimationQuickSetup
    {
        struct Row
        {
            public string field, label, tip;
            public Row(string f, string l, string t) { field = f; label = l; tip = t; }
        }

        static readonly Row[] k_Rows =
        {
            new Row("speed",        "Speed",     "Cycles per second for this channel."),
            new Row("pulse",        "Pulse",     "Uniform scale, as a fraction of size."),
            new Row("breathe",      "Breathe",   "Alpha rise and fall."),
            new Row("rotate",       "Spin",      "Star only. Turns per second."),
            new Row("shimmerSpeed", "Shim Speed","Multiplier on the highlight drift speed."),
            new Row("shimmer",      "Shimmer",   "Highlight drift and breathe."),
            new Row("bob",          "Bob",       "Vertical bob, as a fraction of half height."),
            new Row("hue",          "Hue",       "Hue rotation, turns per second."),
            new Row("flow",         "Flow",      "Scrolls the gradient and the outline gradient."),
            new Row("patternSpeed", "Pattern",   "Extra multiplier on the pattern scroll."),
            new Row("glow",         "Glow",      "Adds to the highlight intensity."),
        };

        public static void Draw(SerializedProperty animation, SDFGraphic graphic)
        {
            var idle   = animation.FindPropertyRelative("idle");
            var active = animation.FindPropertyRelative("active");
            if (idle == null || active == null) return;

            DrawPresets(idle, active);

            EditorGUILayout.Space(4f);

            // header
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(GUIContent.none, GUILayout.Width(EditorGUIUtility.labelWidth - 14f));
                EditorGUILayout.LabelField("Idle", EditorStyles.miniBoldLabel);
                EditorGUILayout.LabelField("Active", EditorStyles.miniBoldLabel);
            }

            foreach (var row in k_Rows)
            {
                var pi = idle.FindPropertyRelative(row.field);
                var pa = active.FindPropertyRelative(row.field);
                if (pi == null || pa == null) continue;

                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(new GUIContent(row.label, row.tip),
                        GUILayout.Width(EditorGUIUtility.labelWidth - 14f));

                    DrawCell(pi);
                    DrawCell(pa);
                }
            }

            EditorGUILayout.Space(4f);
            if (graphic != null && Application.isPlaying)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Preview Idle"))   graphic.SetAnimationActive(false);
                    if (GUILayout.Button("Preview Active")) graphic.SetAnimationActive(true);
                }
                EditorGUILayout.LabelField("Active weight: " + graphic.ActiveWeight.ToString("0.00"),
                    EditorStyles.miniLabel);
            }
        }

        static void DrawCell(SerializedProperty p)
        {
            EditorGUI.BeginChangeCheck();
            float v = EditorGUILayout.FloatField(p.floatValue);
            if (EditorGUI.EndChangeCheck()) p.floatValue = v;
        }

        // -------------------------------------------------------------------
        static void DrawPresets(SerializedProperty idle, SerializedProperty active)
        {
            EditorGUILayout.LabelField("Presets", EditorStyles.miniBoldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Clear", EditorStyles.miniButtonLeft)) { Zero(idle); Zero(active); }
                if (GUILayout.Button("Idle Breathe", EditorStyles.miniButtonMid))
                {
                    Zero(idle);
                    Set(idle, "speed", 0.45f); Set(idle, "pulse", 0.02f); Set(idle, "breathe", 0.10f);
                    Set(idle, "shimmerSpeed", 1f);
                }
                if (GUILayout.Button("Idle Shimmer", EditorStyles.miniButtonMid))
                {
                    Zero(idle);
                    Set(idle, "speed", 0.35f); Set(idle, "shimmerSpeed", 1.2f); Set(idle, "shimmer", 0.5f);
                    Set(idle, "glow", 0.08f);
                }
                if (GUILayout.Button("Idle Spin", EditorStyles.miniButtonRight))
                {
                    Zero(idle);
                    Set(idle, "speed", 0.2f); Set(idle, "rotate", 0.12f); Set(idle, "shimmerSpeed", 1f);
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Active Pop", EditorStyles.miniButtonLeft))
                {
                    Zero(active);
                    Set(active, "speed", 3f); Set(active, "pulse", 0.07f);
                    Set(active, "shimmerSpeed", 3f); Set(active, "shimmer", 0.4f); Set(active, "glow", 0.3f);
                }
                if (GUILayout.Button("Active Bounce", EditorStyles.miniButtonMid))
                {
                    Zero(active);
                    Set(active, "speed", 2.2f); Set(active, "bob", 0.10f); Set(active, "pulse", 0.03f);
                    Set(active, "shimmerSpeed", 2f);
                }
                if (GUILayout.Button("Active Rainbow", EditorStyles.miniButtonMid))
                {
                    Zero(active);
                    Set(active, "speed", 1f); Set(active, "hue", 0.25f); Set(active, "glow", 0.15f);
                    Set(active, "shimmerSpeed", 2f);
                }
                if (GUILayout.Button("Active Flow", EditorStyles.miniButtonRight))
                {
                    Zero(active);
                    Set(active, "speed", 1f); Set(active, "flow", 0.5f); Set(active, "patternSpeed", 1.5f);
                    Set(active, "shimmerSpeed", 1.5f);
                }
            }
        }

        static void Zero(SerializedProperty channel)
        {
            foreach (var row in k_Rows)
            {
                var p = channel.FindPropertyRelative(row.field);
                if (p != null) p.floatValue = 0f;
            }
            Set(channel, "speed", 1f);
            Set(channel, "shimmerSpeed", 1f);
        }

        static void Set(SerializedProperty channel, string field, float v)
        {
            var p = channel.FindPropertyRelative(field);
            if (p != null) p.floatValue = v;
        }
    }
}
