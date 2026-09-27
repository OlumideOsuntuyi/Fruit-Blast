// LostOasis.SpriteEffector — SpriteEffectorCatalog.cs (Editor only)
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;

namespace LostOasis.SpriteEffector.EditorTools
{
    /// <summary>One entry in the Add Effect dropdown.</summary>
    public struct LOSpriteEffectEntry
    {
        public Type type;
        public string path;
        public string tooltip;
        public int order;
    }

    /// <summary>
    /// Every concrete SpriteEffectorModule in the project, sorted for the menu. Anything you write
    /// yourself shows up here automatically as soon as it has a [SpriteEffectMenu] and a
    /// parameterless constructor — there is no registry to keep in sync.
    /// </summary>
    public static class LOSpriteEffectCatalog
    {
        static List<LOSpriteEffectEntry> s_Cache;

        public static IReadOnlyList<LOSpriteEffectEntry> All
        {
            get
            {
                if (s_Cache != null) return s_Cache;
                s_Cache = new List<LOSpriteEffectEntry>();

                foreach (var t in TypeCache.GetTypesDerivedFrom<SpriteEffectorModule>())
                {
                    if (t.IsAbstract || t.IsGenericType) continue;
                    if (t.GetConstructor(Type.EmptyTypes) == null) continue;

                    var attr = t.GetCustomAttribute<SpriteEffectMenuAttribute>();
                    s_Cache.Add(new LOSpriteEffectEntry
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
}
#endif
