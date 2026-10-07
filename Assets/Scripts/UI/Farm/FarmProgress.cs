using System;
using System.Collections.Generic;

using FruitBlast.Backdrops;

using UnityEngine;

namespace FruitBlast.UI.Farm
{
    /// <summary>
    /// Progression as the map shows it. The 1000-level pack is split into <b>areas</b> of
    /// <see cref="AreaSize"/> levels (the Level Agent's chapters); each area takes its look from its
    /// backdrop theme (Sunny Farm, Tropical Beach, Fruit Orchard, Sunset Bay) and gets its own name.
    /// <para>
    /// Unlocking still comes from <see cref="PlayerHistory"/>. Stars are kept here as well, one byte per
    /// level: the history only stores scores, and a won level must never show zero stars. Levels won
    /// before this existed are imported once from the history.
    /// </para>
    /// </summary>
    public static class FarmProgress
    {
        public const int AreaSize = 20;
        const string K_Stars = "Farm_Stars";

        /// <summary>A level result was recorded (level index, stars now held).</summary>
        public static event Action<int, int> StarsChanged;

        static byte[] stars;
        static string[] areaNames;

        // ── Levels & areas ────────────────────────────────────────────────────

        public static int LevelCount
        {
            get
            {
                var g = LevelGroup.Instance;
                if (g == null) return 0;
                return g.Levels != null && g.Levels.Count > 0 ? g.Levels.Count : g.levelCount;
            }
        }

        public static int AreaCount => Mathf.Max(1, (LevelCount + AreaSize - 1) / AreaSize);
        public static int AreaOf(int level) => Mathf.Clamp(level / AreaSize, 0, AreaCount - 1);
        public static int FirstLevel(int area) => area * AreaSize;
        public static int LevelsIn(int area) => Mathf.Clamp(LevelCount - FirstLevel(area), 0, AreaSize);
        public static int LastLevel(int area) => FirstLevel(area) + LevelsIn(area) - 1;

        public static LevelInfo Level(int index)
        {
            var g = LevelGroup.Instance;
            if (g == null || g.Levels == null || index < 0 || index >= g.Levels.Count) return null;
            return g.Levels[index];
        }

        /// <summary>The backdrop theme an area shows (from its first level).</summary>
        public static BackdropTheme ThemeOf(int area)
        {
            var level = Level(FirstLevel(area));
            return level != null ? FruitBackdrop.ThemeFor(level) : BackdropTheme.Farm;
        }

        public static string ThemeName(BackdropTheme theme) => theme switch
        {
            BackdropTheme.Beach => "Tropical Beach",
            BackdropTheme.Orchard => "Fruit Orchard",
            BackdropTheme.Sunset => "Sunset Bay",
            _ => "Sunny Farm"
        };

        static readonly string[] FarmNames =
        {
            "Clover Meadow", "Haystack Hill", "Duck Pond", "Pumpkin Patch", "Windmill Way", "Sunflower Fields",
            "Buttercup Barn", "Carrot Corner", "Henhouse Hollow", "Daisy Dell", "Mulberry Mill", "Honeycomb Hedge", "Turnip Trail"
        };
        static readonly string[] BeachNames =
        {
            "Coconut Cove", "Seashell Shore", "Mango Lagoon", "Pineapple Pier", "Starfish Sands", "Papaya Point",
            "Lime Bay", "Banana Boardwalk", "Dolphin Dunes", "Kiwi Keys", "Guava Grotto", "Passionfruit Port", "Melon Marina"
        };
        static readonly string[] OrchardNames =
        {
            "Apple Lane", "Pear Grove", "Cherry Hill", "Plum Park", "Peach Path", "Quince Glade",
            "Apricot Arbor", "Berry Bramble", "Fig Orchard", "Walnut Wood", "Lemon Terrace", "Nectarine Knoll", "Grapevine Gate"
        };
        static readonly string[] SunsetNames =
        {
            "Lantern Pier", "Firefly Fen", "Dusk Harbor", "Moonberry Marsh", "Twilight Wharf", "Starlit Strand",
            "Amber Bay", "Glowbug Glen", "Lighthouse Rock", "Cider Cove", "Evening Orchard", "Moonlit Market", "Rosy Reef"
        };

        /// <summary>The area's own name ("Duck Pond"); unique per theme, cycling after 13 of one theme.</summary>
        public static string AreaName(int area)
        {
            int count = AreaCount;
            if (areaNames == null || areaNames.Length != count)
            {
                areaNames = new string[count];
                var seen = new Dictionary<BackdropTheme, int>();
                for (int a = 0; a < count; a++)
                {
                    var theme = ThemeOf(a);
                    seen.TryGetValue(theme, out int n);
                    seen[theme] = n + 1;
                    var names = theme switch
                    {
                        BackdropTheme.Beach => BeachNames,
                        BackdropTheme.Orchard => OrchardNames,
                        BackdropTheme.Sunset => SunsetNames,
                        _ => FarmNames
                    };
                    string name = names[n % names.Length];
                    if (n >= names.Length) name += " " + (n / names.Length + 1);
                    areaNames[a] = name;
                }
            }
            return areaNames[Mathf.Clamp(area, 0, count - 1)];
        }

        // ── Unlocks ───────────────────────────────────────────────────────────

        /// <summary>The next level to play: the highest unlocked one.</summary>
        public static int CurrentLevel => Mathf.Clamp(PlayerHistory.MaxLevel, 0, Mathf.Max(0, LevelCount - 1));

        public static bool IsUnlocked(int level) => level >= 0 && level < LevelCount && PlayerHistory.IsLevelUnlocked(level);
        public static bool IsAreaUnlocked(int area) => IsUnlocked(FirstLevel(area));
        public static int CurrentArea => AreaOf(CurrentLevel);

        /// <summary>Level 15 of every area is a hard one and level 20 its finale (the Level Agent dips the target win rate there).</summary>
        public static bool IsHard(int level) => (level % AreaSize) == 14;
        public static bool IsBoss(int level) => (level % AreaSize) == AreaSize - 1;

        // ── Stars ─────────────────────────────────────────────────────────────

        public static int Stars(int level)
        {
            Load();
            return level >= 0 && level < stars.Length ? stars[level] : 0;
        }

        public static bool IsCompleted(int level) => Stars(level) > 0;

        public struct AreaStats
        {
            public int completed, levels, stars, maxStars;
            public float Fraction => levels > 0 ? completed / (float)levels : 0f;
        }

        public static AreaStats StatsFor(int area)
        {
            Load();
            var s = new AreaStats { levels = LevelsIn(area) };
            s.maxStars = s.levels * 3;
            int first = FirstLevel(area);
            for (int i = 0; i < s.levels; i++)
            {
                int st = Stars(first + i);
                if (st > 0) s.completed++;
                s.stars += st;
            }
            return s;
        }

        public static int TotalStars
        {
            get
            {
                Load();
                int n = 0;
                foreach (var b in stars) n += b;
                return n;
            }
        }

        /// <summary>Keeps the best result for a finished level. A win is always worth at least one star.</summary>
        public static void Record(int level, bool won, int earned)
        {
            if (!won || level < 0) return;
            Load();
            EnsureSize(level + 1);
            int value = Mathf.Clamp(Mathf.Max(1, earned), 1, 3);
            if (value > stars[level])
            {
                stars[level] = (byte)value;
                Save();
            }
            StarsChanged?.Invoke(level, stars[level]);
        }

        static void Load()
        {
            if (stars != null) return;
            string saved = PlayerPrefs.GetString(K_Stars, null);
            if (!string.IsNullOrEmpty(saved))
            {
                try { stars = Convert.FromBase64String(saved); }
                catch (FormatException) { stars = null; }
            }
            if (stars == null)
            {
                stars = new byte[0];
                ImportHistory();
            }
            EnsureSize(LevelCount);
        }

        /// <summary>One-off import of levels won before stars were stored here.</summary>
        static void ImportHistory()
        {
            int max = Mathf.Min(PlayerHistory.MaxLevel, Mathf.Max(0, LevelCount));
            EnsureSize(max);
            for (int level = 0; level < max; level++)
            {
                var result = PlayerHistory.GetLevelResult(level);
                var info = Level(level);
                int earned = info != null && result.maxScore > 0 ? LevelInfo.CalculateStars(result.maxScore, info.targetScore) : 0;
                // every level below the unlock frontier has been beaten
                stars[level] = (byte)Mathf.Clamp(Mathf.Max(1, earned), 1, 3);
            }
            Save();
        }

        static void EnsureSize(int size)
        {
            if (stars.Length >= size) return;
            Array.Resize(ref stars, size);
        }

        static void Save()
        {
            PlayerPrefs.SetString(K_Stars, Convert.ToBase64String(stars));
            PlayerPrefs.Save();
        }
    }
}
