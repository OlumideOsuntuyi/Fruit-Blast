#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;

using FruitBlast;

using LostOasis;

using UnityEditor;

using UnityEngine;

namespace FruitBlast.EditorTools
{
    /// <summary>
    /// Whole-set level generator. Analyses every board's base difficulty (size, air/permanent
    /// counts &amp; locations, fragmentation), lays a repeating natural difficulty pattern across
    /// the set, and generates the entire level list in one pass — with global control over which
    /// game modes, target types, and time settings are used. Writes the same <c>levels.bin</c> the
    /// runtime loads (<see cref="LevelGroup.LevelsSave"/>), in pattern order (not difficulty-sorted).
    /// <para>Open via <b>FruitBlast ▸ Level Designer</b>.</para>
    /// </summary>
    public class LevelDesignerWindow : EditorWindow
    {
        enum Tab { Setup, Preview }

        [System.Serializable]
        class TierConfig
        {
            public Vector2Int moves;
            public int typeCount;
            public Vector2Int scoreThousands;     // targetScore = k*1000 (+jitter)
            public Vector2Int pieceAmount;        // Pieces mode
            public Vector2Int freedomRelease;     // Freedom mode
            public int freedomLock;
            [Range(0.05f, 1f)] public float liquidFillFraction;  // Liquid mode (of playable)
            public int timeSeconds;               // when timed
            public bool allowGravityShift;
        }

        Tab tab = Tab.Setup;

        // Board pool
        List<BoardInfo> boards = new();
        string[] boardNames = new string[0];
        float[] boardNorm = new float[0];
        BoardDifficulty.Analysis[] boardAnalysis = new BoardDifficulty.Analysis[0];
        DifficultyTier[] boardTier = new DifficultyTier[0];
        readonly HashSet<string> excluded = new();
        EditorBoardCatalog.CatalogInfo catalogInfo;
        float easyMax = 0.34f, midMax = 0.67f;

        // Distribution
        List<DifficultyTier> pattern = DefaultPattern();
        int totalLevels = 100;

        // Global mode / target / time config
        readonly bool[] modeEnabled = { true, true, false, false }; // Pieces, Target, Freedom, Liquid
        readonly bool[] typeAllowed = { true, true, true, true, true, true }; // ids 1..6
        bool allowTimed;
        [Range(0f, 1f)] float timedChance = 0.25f;
        bool useSeed;
        int baseSeed = 1000;

        TierConfig[] tiers;

        // Output
        List<LevelInfo> generated = new();
        Vector2 setupScroll, previewScroll;

        [MenuItem("FruitBlast/Level Designer")]
        public static void Open()
        {
            var w = GetWindow<LevelDesignerWindow>("Level Designer");
            w.minSize = new Vector2(720, 520);
        }

        void OnEnable()
        {
            if (tiers == null) tiers = DefaultTiers();
            RefreshBoards();
        }

        static List<DifficultyTier> DefaultPattern() => new()
        {
            DifficultyTier.Easy, DifficultyTier.Easy, DifficultyTier.Easy,
            DifficultyTier.Mid, DifficultyTier.Hard, DifficultyTier.Easy,
            DifficultyTier.Hard, DifficultyTier.Easy, DifficultyTier.Mid, DifficultyTier.Mid
        };

        static TierConfig[] DefaultTiers() => new[]
        {
            new TierConfig { moves = new(26, 32), typeCount = 4, scoreThousands = new(11, 19),
                pieceAmount = new(6, 10), freedomRelease = new(3, 5), freedomLock = 2,
                liquidFillFraction = 0.25f, timeSeconds = 90, allowGravityShift = false },
            new TierConfig { moves = new(22, 28), typeCount = 5, scoreThousands = new(19, 31),
                pieceAmount = new(9, 14), freedomRelease = new(5, 8), freedomLock = 3,
                liquidFillFraction = 0.4f, timeSeconds = 75, allowGravityShift = false },
            new TierConfig { moves = new(16, 22), typeCount = 6, scoreThousands = new(31, 47),
                pieceAmount = new(13, 20), freedomRelease = new(8, 12), freedomLock = 4,
                liquidFillFraction = 0.6f, timeSeconds = 60, allowGravityShift = true },
        };

        // ── Board pool ──────────────────────────────────────────────────────────────
        void RefreshBoards()
        {
            boards = EditorBoardCatalog.LoadAll(out catalogInfo);

            int n = boards.Count;
            boardNames = new string[n];
            boardAnalysis = new BoardDifficulty.Analysis[n];
            var raws = new float[n];
            for (int i = 0; i < n; i++)
            {
                boardNames[i] = string.IsNullOrEmpty(boards[i].name) ? $"board {i}" : boards[i].name;
                boardAnalysis[i] = BoardDifficulty.Analyze(boards[i]);
                raws[i] = boardAnalysis[i].raw;
            }
            boardNorm = BoardDifficulty.Normalize(raws);
            RecomputeTiers();
        }

        void RecomputeTiers()
        {
            boardTier = new DifficultyTier[boardNorm.Length];
            for (int i = 0; i < boardNorm.Length; i++)
                boardTier[i] = BoardDifficulty.TierFor(boardNorm[i], easyMax, midMax);
        }

        bool Included(int i) => !excluded.Contains(boardNames[i]);

        // ── GUI ───────────────────────────────────────────────────────────────────
        void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Toggle(tab == Tab.Setup, "Setup", EditorStyles.toolbarButton)) tab = Tab.Setup;
                if (GUILayout.Toggle(tab == Tab.Preview, "Preview", EditorStyles.toolbarButton)) tab = Tab.Preview;
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Reload boards", EditorStyles.toolbarButton)) RefreshBoards();
            }

            if (catalogInfo.loadedFiles == 0)
                EditorGUILayout.HelpBox("No custom .board files loaded — only default boards are available. "
                    + "Build & save boards in the Board Template Maker first.\n" + catalogInfo.Summary,
                    MessageType.Warning);

            if (tab == Tab.Setup) DrawSetup();
            else DrawPreview();
        }

        // ── Setup tab ─────────────────────────────────────────────────────────────────
        void DrawSetup()
        {
            using var sv = new EditorGUILayout.ScrollViewScope(setupScroll);
            setupScroll = sv.scrollPosition;

            DrawDistribution();
            EditorGUILayout.Space(8);
            DrawGlobalConfig();
            EditorGUILayout.Space(8);
            DrawTiers();
            EditorGUILayout.Space(8);
            DrawBoardPool();

            EditorGUILayout.Space(10);
            totalLevels = Mathf.Max(1, EditorGUILayout.IntField("Total levels", totalLevels));
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Generate all", GUILayout.Height(28))) { GenerateAll(); tab = Tab.Preview; }
                using (new EditorGUI.DisabledScope(generated.Count == 0))
                    if (GUILayout.Button("Save levels", GUILayout.Height(28))) SaveLevels();
            }
        }

        void DrawDistribution()
        {
            EditorGUILayout.LabelField("Difficulty pattern (repeats across the set)", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Click a step to cycle Easy → Mid → Hard.", EditorStyles.miniLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                for (int i = 0; i < pattern.Count; i++)
                {
                    var prev = GUI.backgroundColor;
                    GUI.backgroundColor = TierColor(pattern[i]);
                    if (GUILayout.Button(TierShort(pattern[i]), GUILayout.Width(30), GUILayout.Height(24)))
                        pattern[i] = (DifficultyTier)(((int)pattern[i] + 1) % 3);
                    GUI.backgroundColor = prev;
                }
                GUILayout.Space(8);
                if (GUILayout.Button("+", GUILayout.Width(26), GUILayout.Height(24))) pattern.Add(DifficultyTier.Easy);
                if (GUILayout.Button("-", GUILayout.Width(26), GUILayout.Height(24)) && pattern.Count > 1) pattern.RemoveAt(pattern.Count - 1);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Default (E E E M H E H E M M)")) pattern = DefaultPattern();
                if (GUILayout.Button("Gentle ramp")) pattern = new() { DifficultyTier.Easy, DifficultyTier.Easy, DifficultyTier.Mid, DifficultyTier.Easy, DifficultyTier.Mid, DifficultyTier.Hard };
                if (GUILayout.Button("Wave")) pattern = new() { DifficultyTier.Easy, DifficultyTier.Mid, DifficultyTier.Hard, DifficultyTier.Mid, DifficultyTier.Easy };
            }
        }

        void DrawGlobalConfig()
        {
            EditorGUILayout.LabelField("Modes (applied across the whole set)", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                string[] names = { "Pieces", "Target", "Freedom", "Liquid" };
                for (int i = 0; i < 4; i++) modeEnabled[i] = GUILayout.Toggle(modeEnabled[i], names[i], "Button");
            }

            EditorGUILayout.LabelField("Allowed target types", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
                for (int i = 0; i < 6; i++) typeAllowed[i] = GUILayout.Toggle(typeAllowed[i], (i + 1).ToString(), "Button", GUILayout.Width(34));

            EditorGUILayout.LabelField("Time", EditorStyles.boldLabel);
            allowTimed = EditorGUILayout.ToggleLeft("Allow timed boards", allowTimed);
            using (new EditorGUI.DisabledScope(!allowTimed))
                timedChance = EditorGUILayout.Slider("Timed chance", timedChance, 0f, 1f);

            EditorGUILayout.LabelField("Determinism", EditorStyles.boldLabel);
            useSeed = EditorGUILayout.ToggleLeft("Seed each level (reproducible boards)", useSeed);
            using (new EditorGUI.DisabledScope(!useSeed))
                baseSeed = EditorGUILayout.IntField("Base seed (level i → base+i)", baseSeed);
        }

        void DrawTiers()
        {
            EditorGUILayout.LabelField("Per-tier objective tuning", EditorStyles.boldLabel);
            string[] tn = { "Easy", "Mid", "Hard" };
            for (int t = 0; t < 3; t++)
            {
                var c = tiers[t];
                using (new EditorGUILayout.VerticalScope("box"))
                {
                    var prev = GUI.color; GUI.color = TierColor((DifficultyTier)t);
                    EditorGUILayout.LabelField(tn[t], EditorStyles.boldLabel);
                    GUI.color = prev;

                    c.moves = Vec2IntField("Moves (min/max)", c.moves);
                    c.typeCount = EditorGUILayout.IntSlider("Colour count", c.typeCount, 3, 6);
                    c.scoreThousands = Vec2IntField("Star target (×1000)", c.scoreThousands);
                    c.pieceAmount = Vec2IntField("Pieces amount", c.pieceAmount);
                    c.freedomRelease = Vec2IntField("Freedom release", c.freedomRelease);
                    c.freedomLock = EditorGUILayout.IntField("Freedom lock levels", c.freedomLock);
                    c.liquidFillFraction = EditorGUILayout.Slider("Liquid fill (of playable)", c.liquidFillFraction, 0.05f, 1f);
                    using (new EditorGUI.DisabledScope(!allowTimed))
                        c.timeSeconds = EditorGUILayout.IntField("Time (s)", c.timeSeconds);
                    c.allowGravityShift = EditorGUILayout.ToggleLeft("Gravity-shift modifier", c.allowGravityShift);
                }
            }
        }

        void DrawBoardPool()
        {
            EditorGUILayout.LabelField("Board pool & base difficulty", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(catalogInfo.Summary,
                catalogInfo.loadedFiles == 0 ? MessageType.Warning : MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                easyMax = EditorGUILayout.Slider("Easy ≤", easyMax, 0f, midMax);
                midMax = EditorGUILayout.Slider("Mid ≤", midMax, easyMax, 1f);
                if (GUILayout.Button("Apply", GUILayout.Width(60))) RecomputeTiers();
            }

            for (int i = 0; i < boards.Count; i++)
            {
                var a = boardAnalysis[i];
                using (new EditorGUILayout.HorizontalScope())
                {
                    bool inc = GUILayout.Toggle(Included(i), "", GUILayout.Width(18));
                    if (inc && excluded.Contains(boardNames[i])) excluded.Remove(boardNames[i]);
                    else if (!inc && !excluded.Contains(boardNames[i])) excluded.Add(boardNames[i]);

                    EditorGUILayout.LabelField(boardNames[i], GUILayout.Width(120));
                    EditorGUILayout.LabelField($"{a.width}×{a.height}", GUILayout.Width(48));
                    EditorGUILayout.LabelField($"air {a.empty}", GUILayout.Width(50));
                    EditorGUILayout.LabelField($"perm {a.permanent}", GUILayout.Width(60));
                    EditorGUILayout.LabelField($"acc {a.accessibility:P0}", GUILayout.Width(64));
                    EditorGUILayout.LabelField($"frag {a.fragmentation:F2}", GUILayout.Width(70));

                    // difficulty bar
                    var bar = GUILayoutUtility.GetRect(120, 14, GUILayout.Width(120));
                    EditorGUI.DrawRect(bar, new Color(0, 0, 0, .25f));
                    EditorGUI.DrawRect(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(boardNorm[i]), bar.height), TierColor(boardTier[i]));

                    EditorGUILayout.LabelField(TierShort(boardTier[i]), GUILayout.Width(28));
                }
            }
        }

        // ── Generation ───────────────────────────────────────────────────────────────
        void GenerateAll()
        {
            if (boards.Count == 0) { EditorUtility.DisplayDialog("No boards", "Open a scene with a BoardGroup.", "OK"); return; }
            RecomputeTiers();

            generated = new List<LevelInfo>(totalLevels);
            for (int i = 0; i < totalLevels; i++)
            {
                var tier = pattern[i % pattern.Count];
                int boardIndex = PickBoardIndex(tier);
                if (boardIndex < 0) continue;
                generated.Add(BuildLevel(i, tier, boardIndex));
            }
            Debug.Log($"Generated {generated.Count} levels following the pattern.");
        }

        int PickBoardIndex(DifficultyTier tier)
        {
            var band = new List<int>();
            for (int i = 0; i < boards.Count; i++)
                if (Included(i) && boardTier[i] == tier) band.Add(i);

            if (band.Count > 0) return band[Random.Range(0, band.Count)];

            // Fallback: nearest included board to the tier centre.
            float center = BoardDifficulty.TierCenter(tier);
            int best = -1; float bestD = float.MaxValue;
            for (int i = 0; i < boards.Count; i++)
            {
                if (!Included(i)) continue;
                float d = Mathf.Abs(boardNorm[i] - center);
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        LevelInfo BuildLevel(int index, DifficultyTier tier, int boardIndex)
        {
            var cfg = tiers[(int)tier];
            var board = boards[boardIndex];
            var a = boardAnalysis[boardIndex];

            var lv = new LevelInfo
            {
                level = index,
                board = boardIndex,
                maxMoves = Random.Range(cfg.moves.x, cfg.moves.y + 1),
                maxTime = (allowTimed && Random.value < timedChance) ? cfg.timeSeconds : 0,
                gravity = PickGravity(board, tier),
                acceptableTypes = PickTypes(cfg.typeCount),
                targetScore = Random.Range(cfg.scoreThousands.x, cfg.scoreThousands.y + 1) * 1000 + Random.Range(1, 1000),
                mode = PickMode(),
            };

            switch (lv.mode)
            {
                case GameMode.Pieces:
                    lv.targetType = lv.acceptableTypes.Count > 0 ? lv.acceptableTypes[Random.Range(0, lv.acceptableTypes.Count)] : 1;
                    lv.targetTypeAmount = Random.Range(cfg.pieceAmount.x, cfg.pieceAmount.y + 1);
                    break;
                case GameMode.Freedom:
                    lv.freedomReleaseAmount = Mathf.Min(Random.Range(cfg.freedomRelease.x, cfg.freedomRelease.y + 1), Mathf.Max(1, a.playable));
                    lv.freedomLockLevels = Mathf.Max(1, cfg.freedomLock);
                    break;
                case GameMode.Liquid:
                    lv.liquidFillAmount = Mathf.Clamp(Mathf.RoundToInt(cfg.liquidFillFraction * a.playable), 4, Mathf.Max(4, a.playable));
                    break;
            }

            if (cfg.allowGravityShift)
            {
                lv.gravityShiftEnabled = true;
                lv.gravityShiftInterval = 12f;
                lv.gravityShiftTriggerItem = -1;
            }

            if (useSeed)
            {
                lv.useSeed = true;
                lv.seed = baseSeed + index;
            }

            return lv;
        }

        GameMode PickMode()
        {
            var enabled = new List<GameMode>();
            for (int i = 0; i < 4; i++) if (modeEnabled[i]) enabled.Add((GameMode)i);
            return enabled.Count == 0 ? GameMode.Pieces : enabled[Random.Range(0, enabled.Count)];
        }

        List<int> PickTypes(int count)
        {
            var allowed = new List<int>();
            for (int i = 0; i < 6; i++) if (typeAllowed[i]) allowed.Add(i + 1);
            if (allowed.Count == 0) allowed.AddRange(new[] { 1, 2, 3, 4, 5, 6 });

            // shuffle
            for (int i = allowed.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (allowed[i], allowed[j]) = (allowed[j], allowed[i]);
            }
            int take = Mathf.Clamp(count, 1, allowed.Count);
            return allowed.GetRange(0, take);
        }

        LevelInfo.Gravity PickGravity(BoardInfo board, DifficultyTier tier)
        {
            var allowed = new List<LevelInfo.Gravity> { LevelInfo.Gravity.down, LevelInfo.Gravity.up, LevelInfo.Gravity.left, LevelInfo.Gravity.right };
            if (board.excludeGravityTypes != null)
                foreach (var ex in board.excludeGravityTypes) allowed.Remove(ex);
            if (allowed.Count == 0) return LevelInfo.Gravity.down;

            if (tier == DifficultyTier.Easy)
                return allowed.Contains(LevelInfo.Gravity.down) ? LevelInfo.Gravity.down : allowed[0];
            return allowed[Random.Range(0, allowed.Count)];
        }

        // ── Preview tab ─────────────────────────────────────────────────────────────
        void DrawPreview()
        {
            if (generated.Count == 0)
            {
                EditorGUILayout.HelpBox("Nothing generated yet. Configure in Setup, then 'Generate all'.", MessageType.Info);
                return;
            }

            EditorGUILayout.LabelField($"{generated.Count} levels", EditorStyles.boldLabel);
            DrawCurve();

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Save levels")) SaveLevels();
                if (GUILayout.Button("Regenerate")) GenerateAll();
            }

            using var sv = new EditorGUILayout.ScrollViewScope(previewScroll);
            previewScroll = sv.scrollPosition;
            for (int i = 0; i < generated.Count; i++)
            {
                var lv = generated[i];
                var tier = pattern[i % pattern.Count];
                using (new EditorGUILayout.HorizontalScope("box"))
                {
                    var dot = GUILayoutUtility.GetRect(10, 10, GUILayout.Width(10));
                    EditorGUI.DrawRect(dot, TierColor(tier));
                    EditorGUILayout.LabelField($"#{i}", GUILayout.Width(38));
                    EditorGUILayout.LabelField(BoardName(lv.board), GUILayout.Width(110));
                    EditorGUILayout.LabelField(lv.mode.ToString(), GUILayout.Width(64));
                    EditorGUILayout.LabelField(lv.maxTime > 0 ? $"{lv.maxTime}s" : "moves", GUILayout.Width(54));
                    EditorGUILayout.LabelField($"mv {lv.maxMoves}", GUILayout.Width(54));
                    EditorGUILayout.LabelField(lv.GoalText(), GUILayout.Width(110));
                    if (GUILayout.Button("Reroll", GUILayout.Width(60)))
                        generated[i] = BuildLevel(i, tier, PickBoardIndex(tier));
                }
            }
        }

        void DrawCurve()
        {
            var area = GUILayoutUtility.GetRect(100, 60, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(area, new Color(0, 0, 0, .2f));
            int n = generated.Count;
            if (n == 0) return;
            float bw = area.width / n;
            for (int i = 0; i < n; i++)
            {
                var tier = pattern[i % pattern.Count];
                float t = (int)tier / 2f;                  // 0,0.5,1
                float h = Mathf.Lerp(8, area.height - 4, t);
                var r = new Rect(area.x + i * bw, area.yMax - h, Mathf.Max(1, bw - 1), h);
                EditorGUI.DrawRect(r, TierColor(tier));
            }
        }

        // ── Save / load ────────────────────────────────────────────────────────────
        void SaveLevels()
        {
            Directory.CreateDirectory(LevelGroup.SavePath);
            FileHandler.SaveObject(generated, LevelGroup.LevelsSave, false);
            AssetDatabase.Refresh();
            Debug.Log($"Saved {generated.Count} levels → {LevelGroup.LevelsSave}");
        }

        // ── Helpers ───────────────────────────────────────────────────────────────
        string BoardName(int index) => index >= 0 && index < boardNames.Length ? boardNames[index] : $"board {index}";

        static Vector2Int Vec2IntField(string label, Vector2Int v)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel(label);
                v.x = EditorGUILayout.IntField(v.x);
                v.y = EditorGUILayout.IntField(v.y);
            }
            if (v.y < v.x) v.y = v.x;
            return v;
        }

        static string TierShort(DifficultyTier t) => t switch
        {
            DifficultyTier.Easy => "E", DifficultyTier.Mid => "M", _ => "H"
        };

        static Color TierColor(DifficultyTier t) => t switch
        {
            DifficultyTier.Easy => new Color(0.36f, 0.78f, 0.4f),
            DifficultyTier.Mid => new Color(0.95f, 0.78f, 0.25f),
            _ => new Color(0.9f, 0.35f, 0.32f)
        };
    }
}
#endif
