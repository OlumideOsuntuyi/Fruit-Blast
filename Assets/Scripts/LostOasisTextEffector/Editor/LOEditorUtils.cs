// LostOasis.TextEffector — LOEditorUtils.cs (Editor only)
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace LostOasis.TextEffector.EditorTools
{
    /// <summary>Reflection based deep clone for [SerializeReference] modules and their settings.</summary>
    public static class LOClone
    {
        const BindingFlags kFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        public static T Deep<T>(T source) where T : class => (T)DeepObject(source);

        public static object DeepObject(object source)
        {
            if (source == null) return null;
            Type t = source.GetType();

            if (t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal)) return source;
            if (typeof(UnityEngine.Object).IsAssignableFrom(t)) return source;      // keep asset references

            if (t == typeof(Gradient)) return CloneGradient((Gradient)source);
            if (t == typeof(AnimationCurve)) return new AnimationCurve(((AnimationCurve)source).keys)
            {
                preWrapMode = ((AnimationCurve)source).preWrapMode,
                postWrapMode = ((AnimationCurve)source).postWrapMode
            };

            if (t.IsArray)
            {
                var src = (Array)source;
                var dst = Array.CreateInstance(t.GetElementType(), src.Length);
                for (int i = 0; i < src.Length; i++) dst.SetValue(DeepObject(src.GetValue(i)), i);
                return dst;
            }

            if (typeof(IList).IsAssignableFrom(t) && t.IsGenericType)
            {
                var dst = (IList)Activator.CreateInstance(t);
                foreach (var item in (IList)source) dst.Add(DeepObject(item));
                return dst;
            }

            if (t.IsValueType && !t.IsPrimitive)
            {
                object boxed = source;
                object copy = Activator.CreateInstance(t);
                CopyFields(boxed, copy, t);
                return copy;
            }

            if (t.IsClass)
            {
                object copy;
                try { copy = Activator.CreateInstance(t); }
                catch { return source; }
                CopyFields(source, copy, t);
                return copy;
            }

            return source;
        }

        static void CopyFields(object src, object dst, Type t)
        {
            while (t != null && t != typeof(object))
            {
                foreach (var f in t.GetFields(kFlags | BindingFlags.DeclaredOnly))
                {
                    if (f.IsStatic || f.IsLiteral || f.IsInitOnly) continue;
                    if (f.IsNotSerialized) continue;
                    if (!f.IsPublic && f.GetCustomAttribute<SerializeField>() == null
                        && f.GetCustomAttribute<SerializeReference>() == null) continue;
                    f.SetValue(dst, DeepObject(f.GetValue(src)));
                }
                t = t.BaseType;
            }
        }

        static Gradient CloneGradient(Gradient g)
        {
            var n = new Gradient();
            n.SetKeys(g.colorKeys, g.alphaKeys);
            n.mode = g.mode;
            return n;
        }
    }

    /// <summary>One entry in the Add Effect dropdown.</summary>
    public struct LOEffectEntry
    {
        public Type type;
        public string path;
        public string tooltip;
        public int order;
    }

    public static class LOEffectCatalog
    {
        static List<LOEffectEntry> s_Cache;

        public static IReadOnlyList<LOEffectEntry> All
        {
            get
            {
                if (s_Cache != null) return s_Cache;
                s_Cache = new List<LOEffectEntry>();

                foreach (var t in TypeCache.GetTypesDerivedFrom<TextEffectorModule>())
                {
                    if (t.IsAbstract || t.IsGenericType) continue;
                    if (t.GetConstructor(Type.EmptyTypes) == null) continue;

                    var attr = t.GetCustomAttribute<EffectMenuAttribute>();
                    s_Cache.Add(new LOEffectEntry
                    {
                        type = t,
                        path = attr != null ? attr.Path : "Custom/" + ObjectNames.NicifyVariableName(t.Name),
                        tooltip = attr != null ? attr.Tooltip : string.Empty,
                        order = attr != null ? attr.Order : 0
                    });
                }

                s_Cache.Sort((a, b) =>
                {
                    int c = a.order.CompareTo(b.order);
                    return c != 0 ? c : string.Compare(a.path, b.path, StringComparison.Ordinal);
                });
                return s_Cache;
            }
        }
    }

    public static class LOStyles
    {
        static GUIStyle s_Header, s_SubHeader, s_ModuleHeader, s_Tiny;

        public static readonly Color Accent = new Color(0.98f, 0.72f, 0.35f);
        public static readonly Color AccentDim = new Color(0.98f, 0.72f, 0.35f, 0.35f);

        public static GUIStyle Header
        {
            get
            {
                if (s_Header == null)
                    s_Header = new GUIStyle(EditorStyles.boldLabel) { fontSize = 14, alignment = TextAnchor.MiddleLeft };
                return s_Header;
            }
        }

        public static GUIStyle SubHeader
        {
            get
            {
                if (s_SubHeader == null)
                    s_SubHeader = new GUIStyle(EditorStyles.miniLabel)
                    { fontSize = 10, alignment = TextAnchor.MiddleLeft, wordWrap = true };
                return s_SubHeader;
            }
        }

        public static GUIStyle ModuleHeader
        {
            get
            {
                if (s_ModuleHeader == null)
                    s_ModuleHeader = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleLeft };
                return s_ModuleHeader;
            }
        }

        public static GUIStyle Tiny
        {
            get
            {
                if (s_Tiny == null)
                    s_Tiny = new GUIStyle(EditorStyles.miniLabel) { fontSize = 9, alignment = TextAnchor.MiddleRight };
                return s_Tiny;
            }
        }

        public static void Divider(float pad = 4f)
        {
            GUILayout.Space(pad);
            var r = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(r, new Color(0f, 0f, 0f, 0.25f));
            GUILayout.Space(pad);
        }

        public static void Banner(string title, string subtitle)
        {
            var rect = GUILayoutUtility.GetRect(1f, 42f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(rect, new Color(0.13f, 0.13f, 0.16f, 1f));
            var bar = new Rect(rect.x, rect.y, 3f, rect.height);
            EditorGUI.DrawRect(bar, Accent);

            var titleRect = new Rect(rect.x + 12f, rect.y + 4f, rect.width - 16f, 18f);
            var subRect = new Rect(rect.x + 12f, rect.y + 21f, rect.width - 16f, 16f);

            var prev = GUI.color;
            GUI.color = Color.white;
            GUI.Label(titleRect, title, Header);
            GUI.color = new Color(1f, 1f, 1f, 0.55f);
            GUI.Label(subRect, subtitle, SubHeader);
            GUI.color = prev;
        }
    }
}
