using System.Collections.Generic;

using UnityEngine;

namespace FruitBlast
{
    /// <summary>
    /// Art for board tiles: blockers, ice / chain overlays, juice stains, stream water, gravity
    /// arrows, spawners and objective icons, from the <c>Resources/TileArt/FruitTiles</c> atlas.
    /// <para>
    /// Also registers the blocker <see cref="MatchItem"/>s at runtime (Crate -2, Stone -3, Jam -4)
    /// and swaps Honey (-1) for a copy that uses the redrawn art, so no scene or asset has to change.
    /// </para>
    /// </summary>
    public static class TileArt
    {
        public const string AtlasPath = "TileArt/FruitTiles";
        public const string WaterPath = "TileArt/StreamWater";

        static Dictionary<string, Sprite> sprites;
        static Sprite water;
        static readonly Dictionary<int, MatchItem> runtimeItems = new Dictionary<int, MatchItem>();

        static void Load()
        {
            if (sprites != null) return;
            sprites = new Dictionary<string, Sprite>();
            foreach (var s in Resources.LoadAll<Sprite>(AtlasPath))
                if (s != null) sprites[s.name] = s;
            water = Resources.Load<Sprite>(WaterPath);
        }

        public static Sprite Get(string name)
        {
            Load();
            return name != null && sprites.TryGetValue(name, out var s) ? s : null;
        }

        public static bool Available
        {
            get { Load(); return sprites.Count > 0; }
        }

        public static Sprite Water
        {
            get { Load(); return water; }
        }

        public static string ObstacleKey(ObstacleKind kind) => kind switch
        {
            ObstacleKind.Honey => "honey",
            ObstacleKind.Crate => "crate",
            ObstacleKind.Stone => "stone",
            ObstacleKind.Jam => "jam",
            _ => null
        };

        public static Sprite ObstacleSprite(ObstacleKind kind, int hp)
        {
            var key = ObstacleKey(kind);
            if (key == null) return null;
            hp = Mathf.Clamp(hp, 1, ObstacleRules.MaxHp(kind));
            return Get($"{key}_{hp}") ?? Get($"{key}_1");
        }

        public static Sprite OverlaySprite(OverlayKind kind, int hp) => kind switch
        {
            OverlayKind.Ice => Get($"ice_{Mathf.Clamp(hp, 1, 3)}"),
            OverlayKind.Chain => Get($"chain_{Mathf.Clamp(hp, 1, 2)}"),
            _ => null
        };

        public static Sprite FloorSprite(int hp) => Get($"stain_{Mathf.Clamp(hp, 1, 2)}");

        public static Sprite GravityArrow => Get("arrow");
        public static Sprite StreamArrow => Get("stream_arrow");
        public static Sprite Spawner => Get("spawner");

        /// <summary>HUD icon for a tile objective (null for the fruit-based modes).</summary>
        public static Sprite ObjectiveIcon(GameMode mode) => mode switch
        {
            GameMode.Thaw => Get("icon_ice"),
            GameMode.Unchain => Get("icon_chain"),
            GameMode.Clean => Get("icon_stain"),
            GameMode.Demolish => Get("icon_blocker"),
            _ => null
        };

        /// <summary>
        /// Makes sure every blocker id has a <see cref="MatchItem"/> in <see cref="Gameplay.items"/>.
        /// Called before a board is built; cheap after the first call.
        /// </summary>
        public static void EnsureItemsRegistered()
        {
            if (!Available) return;
            MatchItem honey = null;
            Gameplay.items.TryGetValue(-1, out honey);
            for (int k = 1; k < ObstacleRules.KindCount; k++)
            {
                var kind = (ObstacleKind)k;
                int id = ObstacleRules.ItemId(kind);
                if (runtimeItems.TryGetValue(id, out var existing) && existing != null)
                {
                    Gameplay.items[id] = existing;
                    continue;
                }
                // Honey keeps its asset's sounds and rewards; only the art is redrawn.
                var template = kind == ObstacleKind.Honey ? honey : null;
                var item = Build(kind, template, honey);
                if (item == null) continue;
                runtimeItems[id] = item;
                Gameplay.items[id] = item;
            }
        }

        static MatchItem Build(ObstacleKind kind, MatchItem template, MatchItem audioSource)
        {
            if (ObstacleSprite(kind, 1) == null) return template;
            var item = template != null ? Object.Instantiate(template) : ScriptableObject.CreateInstance<MatchItem>();
            item.name = ObstacleRules.Name(kind) + " (runtime)";
            item.hideFlags = HideFlags.DontSave;
            item.itemName = ObstacleRules.Name(kind);
            item.itemID = ObstacleRules.ItemId(kind);
            var clips = audioSource != null && audioSource.phases.Count > 0 ? audioSource.phases[0] : null;
            if (template == null) item.phases = new List<MatchItem.PhaseDetails>();
            for (int hp = 1; hp <= 3; hp++)
            {
                var phase = ObstacleRules.PhaseForHp(hp);
                var details = item.phases.Find(p => p.phase == phase);
                if (details == null)
                {
                    details = new MatchItem.PhaseDetails
                    {
                        phase = phase,
                        reward = kind == ObstacleKind.Stone ? 150 : kind == ObstacleKind.Jam ? 60 : 100,
                        sizeMultiplier = 0.8f,
                        ondestroy = clips?.ondestroy,
                        onUse = clips?.onUse,
                        trailGradient = new Gradient(),
                    };
                    item.phases.Add(details);
                }
                details.icon = ObstacleSprite(kind, hp);
            }
            return item;
        }
    }
}
