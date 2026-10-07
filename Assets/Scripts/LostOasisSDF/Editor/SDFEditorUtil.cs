using UnityEditor;
using UnityEngine;

namespace LostOasis.SDF.Editor
{
    /// <summary>Shared inspector chrome: collapsible groups with a toggle in the header.</summary>
    public static class SDFEditorUtil
    {
        public static readonly Color HeaderBg = new Color(0f, 0f, 0f, 0.12f);

        static GUIStyle s_HeaderStyle;
        public static GUIStyle HeaderStyle
        {
            get
            {
                if (s_HeaderStyle == null)
                {
                    s_HeaderStyle = new GUIStyle(EditorStyles.foldout)
                    {
                        fontStyle = FontStyle.Bold
                    };
                }
                return s_HeaderStyle;
            }
        }

        static string Key(SerializedObject so, string id) =>
            "LostOasisSDF." + so.targetObject.GetType().Name + "." + id;

        /// <summary>Header with an optional enable toggle. Returns true when the group is expanded.</summary>
        public static bool Group(SerializedObject so, string id, string label, SerializedProperty toggle = null)
        {
            string key = Key(so, id);
            bool open = EditorPrefs.GetBool(key, true);

            var rect = GUILayoutUtility.GetRect(1f, 22f);
            EditorGUI.DrawRect(new Rect(rect.x - 2f, rect.y, rect.width + 4f, rect.height), HeaderBg);

            var foldRect = new Rect(rect.x + 4f, rect.y + 3f, rect.width - 34f, 16f);
            bool newOpen = EditorGUI.Foldout(foldRect, open, label, true, HeaderStyle);

            if (toggle != null)
            {
                var tRect = new Rect(rect.xMax - 22f, rect.y + 3f, 18f, 16f);
                EditorGUI.BeginProperty(tRect, GUIContent.none, toggle);
                EditorGUI.BeginChangeCheck();
                bool v = EditorGUI.Toggle(tRect, toggle.boolValue);
                if (EditorGUI.EndChangeCheck()) toggle.boolValue = v;
                EditorGUI.EndProperty();
            }

            if (newOpen != open) EditorPrefs.SetBool(key, newOpen);
            return newOpen;
        }

        public static void Prop(SerializedProperty parent, string relative, string label = null)
        {
            var p = parent.FindPropertyRelative(relative);
            if (p == null)
            {
                EditorGUILayout.HelpBox("Missing property: " + relative, MessageType.Error);
                return;
            }
            if (label == null) EditorGUILayout.PropertyField(p, true);
            else EditorGUILayout.PropertyField(p, new GUIContent(label), true);
        }

        public static void Indented(System.Action body)
        {
            EditorGUI.indentLevel++;
            body();
            EditorGUI.indentLevel--;
        }

        public static void Note(string msg, MessageType type = MessageType.None)
        {
            EditorGUILayout.HelpBox(msg, type);
        }

        /// <summary>Small inline swatch/curve preview used by the arc sharpness sliders.</summary>
        public static void ArcProfilePreview(float sharpness, float amount, string caption)
        {
            var r = GUILayoutUtility.GetRect(1f, 42f);
            r = EditorGUI.IndentedRect(r);

            EditorGUI.DrawRect(r, new Color(0f, 0f, 0f, 0.2f));

            float k = SDFMathCPU.ArcK(sharpness);
            Handles.BeginGUI();
            Handles.color = new Color(0.4f, 0.85f, 1f, 1f);

            const int N = 48;
            Vector3 prev = Vector3.zero;
            for (int i = 0; i <= N; i++)
            {
                float t = i / (float)N * 2f - 1f;
                float f = SDFMathCPU.ArcProfile(t, k);
                float x = r.x + 4f + (t * 0.5f + 0.5f) * (r.width - 8f);
                float y = r.yMax - 6f - f * (r.height - 14f) * Mathf.Sign(amount == 0f ? 1f : amount);
                y = Mathf.Clamp(y, r.y + 2f, r.yMax - 2f);
                var cur = new Vector3(x, y, 0f);
                if (i > 0) Handles.DrawLine(prev, cur);
                prev = cur;
            }
            Handles.EndGUI();

            string shape = sharpness < 0.1f ? "straight chamfer"
                         : sharpness < 0.45f ? "soft chamfer"
                         : sharpness < 0.6f ? "circular arc"
                         : sharpness < 0.85f ? "flattened arc" : "square shoulder";

            EditorGUI.LabelField(new Rect(r.x + 4f, r.y + 1f, r.width - 8f, 14f),
                caption + "  -  " + shape, EditorStyles.miniLabel);
        }
    }
}
