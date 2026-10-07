using System;
using System.Collections.Generic;
using System.Text;

namespace FruitBlast.EditorTools.Agent
{
    /// <summary>A generated level before (and after) the agent tunes its moves.</summary>
    public sealed class LevelPlan
    {
        public int level;
        public LevelRecord record;
        public string shape;
        public string label;
        /// <summary>Win rate the bot should reach with the final move count.</summary>
        public double targetWin;
        /// <summary>Target (score) mode: the move budget the score is tuned for.</summary>
        public int scoreMoves;
        /// <summary>First level that shows a mechanic: kept gentle.</summary>
        public bool intro;
    }

    /// <summary>
    /// Procedural level designer. Mechanics are introduced one at a time over the first hundred
    /// levels, then mixed with a growing feature budget. Boards are mirror-symmetric shapes with
    /// patterned ice, chains, stains, blockers, jam, streams and gravity zones.
    /// Deterministic for a given (level, seed, attempt); pure C#, so levels build in parallel.
    /// </summary>
    public static class LevelGenerator
    {
        // Intro level of every mechanic.
        public const int HoneyAt = 6, DemolishAt = 8, IceAt = 12, StainAt = 18, CrateAt = 25, ChainAt = 32,
                         StreamAt = 40, JamAt = 48, GravityAt = 56, MixedGravityAt = 64, StoneAt = 72,
                         LoopAt = 80, FreedomAt = 90, LiquidAt = 96;

        public const int ChapterSize = 20;

        /// <summary>
        /// Adds Liquid levels (from <see cref="LiquidAt"/>). The juice is drawn by LiquidBinder, which
        /// needs no scene setup; the fill logic runs through LevelModeRunner.
        /// </summary>
        public static bool IncludeLiquid = true;
        public const int ThemeCount = 4;

        /// <summary>Win rate the bot should hit, by level: a slow ramp with a hard level every fifth.</summary>
        public static double TargetWin(int level, bool intro)
        {
            if (level <= 3) return 0.97;
            // the bot sees every move, so its win rate sits above a typical player's
            double t = Math.Min(1.0, (level - 1) / 420.0);
            t = t * t * (3 - 2 * t);
            double win = 0.92 + (0.6 - 0.92) * t;
            int m = level % 10;
            if (m == 5) win -= 0.1;
            else if (m == 0) win -= 0.18;
            else if (m == 1 || m == 6) win += 0.05;
            if (intro) win = Math.Max(win, 0.9);
            return Math.Clamp(win, 0.3, 0.97);
        }

        /// <summary>
        /// The mode of every level in a run, decided up front so neighbouring levels vary
        /// (never three in a row) while each level still builds independently.
        /// </summary>
        public static GameMode[] PlanModes(int firstLevel, int count, int seed)
        {
            var r = new Random(seed ^ 0x2F6B3A1);
            var modes = new GameMode[count];
            // warm up the sequence from level 1 so a partial run matches a full one
            GameMode a = GameMode.Pieces, b = GameMode.Target;
            for (int level = 1; level < firstLevel + count; level++)
            {
                var m = IntroMode(level) ?? Pick(level, r, a, b);
                if (level >= firstLevel) modes[level - firstLevel] = m;
                a = b;
                b = m;
            }
            return modes;
        }

        static GameMode? IntroMode(int level) => level switch
        {
            1 or 2 => GameMode.Pieces,
            3 => GameMode.Target,
            HoneyAt => GameMode.Pieces,
            DemolishAt => GameMode.Demolish,
            IceAt => GameMode.Thaw,
            StainAt => GameMode.Clean,
            CrateAt => GameMode.Demolish,
            ChainAt => GameMode.Unchain,
            StreamAt => GameMode.Pieces,
            JamAt => GameMode.Demolish,
            GravityAt => GameMode.Pieces,
            MixedGravityAt => GameMode.Clean,
            StoneAt => GameMode.Demolish,
            LoopAt => GameMode.Pieces,
            FreedomAt => GameMode.Freedom,
            LiquidAt => IncludeLiquid ? GameMode.Liquid : null,
            _ => null
        };

        static GameMode Pick(int level, Random r, GameMode prev2, GameMode prev1)
        {
            var options = new List<(GameMode m, double w)> { (GameMode.Pieces, level < 100 ? 20 : 13), (GameMode.Target, 9) };
            if (level >= DemolishAt) options.Add((GameMode.Demolish, 16));
            if (level >= IceAt) options.Add((GameMode.Thaw, 16));
            if (level >= StainAt) options.Add((GameMode.Clean, 18));
            if (level >= ChainAt) options.Add((GameMode.Unchain, 10));
            if (level >= FreedomAt) options.Add((GameMode.Freedom, 5));
            if (level >= LiquidAt && IncludeLiquid) options.Add((GameMode.Liquid, 5));
            for (int guard = 0; guard < 32; guard++)
            {
                double total = 0;
                foreach (var o in options) total += o.w;
                double v = r.NextDouble() * total;
                foreach (var o in options)
                {
                    v -= o.w;
                    if (v > 0) continue;
                    if (o.m == prev1 && o.m == prev2) break;   // no three in a row
                    return o.m;
                }
            }
            return GameMode.Pieces;
        }

        /// <summary>Every board shape the generator knows (Board Creator presets use these too).</summary>
        public static readonly string[] Shapes =
        {
            "rect", "corners", "diamond", "plus", "donut", "hourglass", "towers", "arch",
            "heart", "slits", "islands", "blob", "zigzag", "frame", "sieve", "steps"
        };

        /// <summary>The hole mask of a named shape (true = hole).</summary>
        public static bool[,] Shape(string name, int w, int h, int seed) =>
            new Builder(1000, GameMode.Pieces, new Random(seed), 1.0).ShapeOnly(name, w, h);

        public static bool IsIntro(int level) =>
            level is HoneyAt or DemolishAt or IceAt or StainAt or CrateAt or ChainAt or StreamAt or JamAt
                  or GravityAt or MixedGravityAt or StoneAt or LoopAt or FreedomAt || (level == LiquidAt && IncludeLiquid);

        /// <summary>
        /// Builds one level. <paramref name="attempt"/> reseeds the layout; <paramref name="intensity"/>
        /// scales goals and feature counts (below 1 when the agent found the last try too hard).
        /// </summary>
        public static LevelPlan Make(int level, GameMode mode, int seed, int attempt, double intensity = 1.0)
        {
            var r = new Random(unchecked(seed * 1000003 + level * 7919 + attempt * 104729));
            return new Builder(level, mode, r, intensity).Build();
        }

        // ─────────────────────────────────────────────────────────────────────────────
        sealed class Builder
        {
            readonly int level;
            readonly GameMode mode;
            readonly Random r;
            readonly double k;          // feature intensity (drops on retries)
            readonly bool intro;
            int w, h;
            bool[,] hole;
            BoardInfo b;
            TileDir levelGravity = TileDir.Down;
            bool gravityVariant;
            string shape;
            readonly List<string> tags = new List<string>();
            readonly HashSet<(int, int)> stream = new HashSet<(int, int)>();

            public Builder(int level, GameMode mode, Random r, double intensity)
            {
                this.level = level;
                this.mode = mode;
                this.r = r;
                k = intensity;
                intro = IsIntro(level);
            }

            bool Unlocked(int at) => level >= at;
            double Rand() => r.NextDouble();
            int Range(int min, int maxInclusive) => r.Next(min, maxInclusive + 1);
            bool Chance(double p) => r.NextDouble() < p;

            /// <summary>0 at level 1, 1 by level 800.</summary>
            double Depth => Math.Clamp((level - 1) / 800.0, 0, 1);

            BoardInfo.Row.Column C(int x, int y) => b[x, y];
            bool Playable(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && !hole[x, y] && C(x, y).type == SlotType.normal;
            bool Free(int x, int y) => Playable(x, y) && C(x, y).overlay == 0 && !stream.Contains((x, y));
            int Mirror(int x) => w - 1 - x;

            public bool[,] ShapeOnly(string name, int width, int height)
            {
                w = width;
                h = height;
                hole = new bool[w, h];
                Carve(name);
                return hole;
            }

            public LevelPlan Build()
            {
                PickSize();
                PickShape();
                b = LevelPack.NewBoard(w, h);
                for (int x = 0; x < w; x++)
                    for (int y = 0; y < h; y++)
                        if (hole[x, y]) C(x, y).type = SlotType.empty;

                PickGravity();
                PlaceStreams();
                PlacePrimary();
                PlaceSecondary();
                if (gravityVariant) MarkSpawners();

                var rec = new LevelRecord
                {
                    w = w,
                    h = h,
                    mode = (int)mode,
                    gravity = (int)ToLevelGravity(levelGravity),
                    backdrop = ((level - 1) / ChapterSize) % ThemeCount + 1,
                    designer = "agent",
                    gravityShiftTrigger = -1,
                };
                var types = PickTypes();
                rec.types = types;
                var plan = new LevelPlan { level = level, record = rec, shape = shape, intro = intro, targetWin = TargetWin(level, intro) };
                ModeParams(plan);
                rec.cells = LevelPack.EncodeCells(b);
                plan.label = Label();
                rec.designer = "agent · " + plan.label;
                return plan;
            }

            static LevelInfo.Gravity ToLevelGravity(TileDir d) => d switch
            {
                TileDir.Up => LevelInfo.Gravity.up,
                TileDir.Left => LevelInfo.Gravity.left,
                TileDir.Right => LevelInfo.Gravity.right,
                _ => LevelInfo.Gravity.down
            };

            string Label()
            {
                // merge repeats ("honey ×6", "honey ×4" -> "honey ×10"), keep first-seen order
                var names = new List<string>();
                var counts = new Dictionary<string, int>();
                foreach (var t in tags)
                {
                    int x = t.LastIndexOf(" ×", StringComparison.Ordinal);
                    string key = x > 0 ? t.Substring(0, x) : t;
                    int n = x > 0 && int.TryParse(t.Substring(x + 2), out int v) ? v : 0;
                    if (!counts.ContainsKey(key)) { names.Add(key); counts[key] = 0; }
                    counts[key] += n;
                }
                var sb = new StringBuilder();
                sb.Append(Title(shape)).Append(" · ").Append(mode);
                foreach (var key in names)
                {
                    sb.Append(" · ").Append(key);
                    if (counts[key] > 0) sb.Append(" ×").Append(counts[key]);
                }
                return sb.ToString();
            }

            static string Title(string s) => string.IsNullOrEmpty(s) ? "Board" : char.ToUpperInvariant(s[0]) + s.Substring(1);

            // ─────────────────────────────────────────────────── size & shape

            void PickSize()
            {
                if (level <= 10) { w = 7; h = Chance(0.5) ? 7 : 8; }
                else if (level <= 30) { w = Chance(0.5) ? 7 : 8; h = 8; }
                else if (level <= 80) { w = Chance(0.6) ? 8 : 9; h = Chance(0.5) ? 8 : 9; }
                else
                {
                    double v = Rand();
                    (w, h) = v < 0.4 ? (9, 9) : v < 0.65 ? (8, 9) : v < 0.8 ? (9, 8) : (8, 8);
                }
            }

            void PickShape()
            {
                var shapes = new List<string> { "rect" };
                if (level >= 4) shapes.Add("corners");
                if (level >= 9) shapes.Add("diamond");
                if (level >= 11) shapes.Add("plus");
                if (level >= 15) shapes.Add("donut");
                if (level >= 20) shapes.Add("hourglass");
                if (level >= 26) shapes.Add("towers");
                if (level >= 30) shapes.Add("arch");
                if (level >= 36) shapes.Add("heart");
                if (level >= 44) shapes.Add("slits");
                if (level >= 50) shapes.Add("islands");
                if (level >= 55) shapes.Add("blob");
                if (level >= 60) shapes.Add("zigzag");
                if (level >= 70) shapes.Add("frame");
                if (level >= 85) shapes.Add("sieve");
                if (level >= 100) shapes.Add("steps");
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    shape = level <= 3 ? "rect" : shapes[r.Next(shapes.Count)];
                    hole = new bool[w, h];
                    Carve(shape);
                    if (Count() >= Math.Min(w * h - 4, 34) && (shape == "islands" || Connected())) return;
                }
                shape = "rect";
                hole = new bool[w, h];
            }

            int Count()
            {
                int n = 0;
                for (int x = 0; x < w; x++) for (int y = 0; y < h; y++) if (!hole[x, y]) n++;
                return n;
            }

            bool Connected()
            {
                var seen = new bool[w, h];
                var q = new Queue<(int, int)>();
                int total = Count(), found = 0;
                for (int x = 0; x < w && q.Count == 0; x++)
                    for (int y = 0; y < h; y++)
                        if (!hole[x, y]) { q.Enqueue((x, y)); seen[x, y] = true; break; }
                while (q.Count > 0)
                {
                    var (x, y) = q.Dequeue();
                    found++;
                    foreach (var (dx, dy) in Dirs)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h || hole[nx, ny] || seen[nx, ny]) continue;
                        seen[nx, ny] = true;
                        q.Enqueue((nx, ny));
                    }
                }
                return found == total;
            }

            static readonly (int, int)[] Dirs = { (1, 0), (-1, 0), (0, 1), (0, -1) };

            void Hole(int x, int y)
            {
                if (x < 0 || y < 0 || x >= w || y >= h) return;
                hole[x, y] = true;
                hole[Mirror(x), y] = true;
            }

            void Carve(string s)
            {
                double cx = (w - 1) * 0.5, cy = (h - 1) * 0.5;
                switch (s)
                {
                    case "corners":
                    {
                        int c = Range(1, 2);
                        for (int i = 0; i < c; i++)
                            for (int j = 0; j < c - i; j++)
                            {
                                Hole(i, j);
                                Hole(i, h - 1 - j);
                            }
                        break;
                    }
                    case "diamond":
                        for (int x = 0; x < w; x++)
                            for (int y = 0; y < h; y++)
                                if (Math.Abs(x - cx) / (w * 0.5) + Math.Abs(y - cy) / (h * 0.5) > 1.18) Hole(x, y);
                        break;
                    case "plus":
                    {
                        int cw = Math.Max(1, w / 3 - (Chance(0.5) ? 1 : 0)), ch = Math.Max(1, h / 3 - (Chance(0.5) ? 1 : 0));
                        for (int x = 0; x < cw; x++)
                            for (int y = 0; y < ch; y++)
                            {
                                Hole(x, y);
                                Hole(x, h - 1 - y);
                            }
                        break;
                    }
                    case "donut":
                    {
                        int hw = w % 2 == 1 ? 1 : 2, hh = Chance(0.5) ? 2 : 1;
                        int x0 = (w - hw) / 2, y0 = (h - hh) / 2;
                        for (int x = x0; x < x0 + hw; x++) for (int y = y0; y < y0 + hh; y++) Hole(x, y);
                        break;
                    }
                    case "hourglass":
                        for (int y = 0; y < h; y++)
                        {
                            double t = Math.Abs(y - cy) / Math.Max(1.0, cy);
                            double half = Math.Max(1.6, w * 0.5 * (0.42 + 0.58 * t));
                            for (int x = 0; x < w; x++) if (Math.Abs(x - cx) > half) Hole(x, y);
                        }
                        break;
                    case "towers":
                    {
                        int gap = w % 2 == 1 ? 1 : 2, top = h - Range(2, 4);
                        int x0 = (w - gap) / 2;
                        for (int x = x0; x < x0 + gap; x++) for (int y = top; y < h; y++) Hole(x, y);
                        if (Chance(0.5)) { Hole(0, h - 1); }
                        break;
                    }
                    case "arch":
                    {
                        int gap = w % 2 == 1 ? 3 : 2, depth = Range(2, 3);
                        int x0 = (w - gap) / 2;
                        for (int x = x0; x < x0 + gap; x++) for (int y = 0; y < depth; y++) Hole(x, y);
                        break;
                    }
                    case "heart":
                        for (int x = 0; x < w; x++)
                            for (int y = 0; y < h; y++)
                            {
                                double u = (x - cx) / (w * 0.5) * 1.15, v = (y - cy) / (h * 0.5) * 1.15 + 0.1;
                                double f = Math.Pow(u * u + v * v - 1, 3) - u * u * v * v * v;
                                if (f > 0.02) Hole(x, y);
                            }
                        break;
                    case "slits":
                    {
                        int x1 = Chance(0.5) ? 1 : 2;
                        int len = Range(2, 3), y0 = Range(2, Math.Max(2, h - 2 - len));
                        for (int y = y0; y < y0 + len; y++) Hole(x1, y);
                        break;
                    }
                    case "islands":
                    {
                        int mx = w / 2, my = h / 2;
                        for (int y = 0; y < h; y++) if (w % 2 == 1) hole[mx, y] = true;
                        if (h % 2 == 1) for (int x = 0; x < w; x++) if (x % 3 != 1) hole[x, my] = true;
                        break;
                    }
                    case "blob":
                    {
                        int n = Range(3, 6);
                        for (int i = 0; i < n; i++)
                        {
                            int x = Range(0, w / 2), y = Range(0, h - 1);
                            bool edge = x == 0 || y == 0 || y == h - 1;
                            if (edge || Chance(0.35)) Hole(x, y);
                        }
                        break;
                    }
                    case "zigzag":
                        for (int y = 0; y < h; y++) if (y % 2 == 0) Hole(0, y);
                        break;
                    case "frame":
                    {
                        int t = w >= 9 ? 3 : 2;
                        for (int x = t; x < w - t; x++) for (int y = t; y < h - t; y++) Hole(x, y);
                        break;
                    }
                    case "sieve":
                        for (int x = 1; x < w - 1; x += 3)
                            for (int y = 2; y < h - 1; y += 3)
                                Hole(x, y);
                        break;
                    case "steps":
                        for (int x = 0; x < w / 2; x++)
                            for (int y = 0; y < w / 2 - x - 1; y++)
                            {
                                hole[x, h - 1 - y] = true;
                                hole[w - 1 - x, y] = true;
                            }
                        break;
                }
            }

            // ─────────────────────────────────────────────────── gravity

            void PickGravity()
            {
                bool want = level == GravityAt || level == MixedGravityAt
                            || (Unlocked(GravityAt) && !IsIntroOfOther() && Chance(0.14 + 0.1 * Depth));
                if (!want) return;
                bool mixed = level == MixedGravityAt || (Unlocked(MixedGravityAt) && level != GravityAt && Chance(0.55));
                gravityVariant = true;
                if (!mixed)
                {
                    levelGravity = Pick(new[] { TileDir.Up, TileDir.Left, TileDir.Right });
                    tags.Add(levelGravity switch { TileDir.Up => "rising", TileDir.Left => "west wind", _ => "east wind" });
                    return;
                }
                string kind = Pick(new[] { "split", "gather", "fountain", "band" });
                int mid = w / 2;
                for (int x = 0; x < w; x++)
                    for (int y = 0; y < h; y++)
                    {
                        TileDir d = TileDir.None;
                        switch (kind)
                        {
                            case "split":     // fall outward, away from the middle column
                                d = w % 2 == 1 && x == mid ? TileDir.Down : x < mid ? TileDir.Left : TileDir.Right;
                                break;
                            case "gather":    // fall inward, into the middle
                                d = w % 2 == 1 && x == mid ? TileDir.Down : x < mid ? TileDir.Right : TileDir.Left;
                                break;
                            case "fountain":  // top half rises, bottom half falls
                                d = y >= h / 2 ? TileDir.Up : TileDir.Down;
                                break;
                            case "band":      // a middle band drifts sideways
                                if (y >= h / 2 - 1 && y <= h / 2) d = x < mid ? TileDir.Left : TileDir.Right;
                                break;
                        }
                        if (d != TileDir.None) C(x, y).gravity = (byte)d;
                    }
                tags.Add(kind switch { "split" => "split gravity", "gather" => "gathering gravity", "fountain" => "fountain", _ => "crosswind" });
            }

            bool IsIntroOfOther() => intro && level != GravityAt && level != MixedGravityAt;

            TileDir CellGravity(int x, int y)
            {
                var g = C(x, y).Gravity;
                return g == TileDir.None ? levelGravity : g;
            }

            /// <summary>Marks the cells new fruit enter from (the engine finds them anyway; this shows them).</summary>
            void MarkSpawners()
            {
                var fed = new bool[w, h];
                for (int x = 0; x < w; x++)
                    for (int y = 0; y < h; y++)
                    {
                        if (C(x, y).IsHole) continue;
                        var v = CellGravity(x, y).ToVector();
                        int tx = x + v.x, ty = y + v.y;
                        if (tx >= 0 && ty >= 0 && tx < w && ty < h) fed[tx, ty] = true;
                    }
                for (int x = 0; x < w; x++)
                    for (int y = 0; y < h; y++)
                        if (Playable(x, y) && !fed[x, y]) C(x, y).spawner = true;
            }

            T Pick<T>(IReadOnlyList<T> list) => list[r.Next(list.Count)];

            // ─────────────────────────────────────────────────── streams

            void PlaceStreams()
            {
                bool river = level == StreamAt || (Unlocked(StreamAt) && !IsIntroOfOther() && mode != GameMode.Liquid && Chance(0.16 + 0.08 * Depth));
                bool loop = level == LoopAt || (Unlocked(LoopAt) && !IsIntroOfOther() && mode != GameMode.Liquid && !river && Chance(0.1 + 0.06 * Depth));
                if (level == LoopAt) river = false;
                if (river) River();
                if (loop) Loop();
            }

            /// <summary>A row (or column, on sideways boards) that flows off the board.</summary>
            void River()
            {
                bool sideways = levelGravity is TileDir.Left or TileDir.Right;
                if (sideways)
                {
                    int x = Range(1, w - 2);
                    var d = Chance(0.5) ? TileDir.Up : TileDir.Down;
                    for (int y = 0; y < h; y++) SetStream(x, y, d);
                }
                else
                {
                    int y = Range(1, Math.Max(1, h / 2));
                    var d = Chance(0.5) ? TileDir.Left : TileDir.Right;
                    for (int x = 0; x < w; x++) SetStream(x, y, d);
                    if (level > StreamAt + 40 && Chance(0.3))
                    {
                        int y2 = Math.Min(h - 2, y + Range(2, 3));
                        var d2 = d == TileDir.Left ? TileDir.Right : TileDir.Left;
                        for (int x = 0; x < w; x++) SetStream(x, y2, d2);
                    }
                }
                tags.Add("river");
            }

            /// <summary>A rectangular conveyor that turns every move.</summary>
            void Loop()
            {
                for (int attempt = 0; attempt < 8; attempt++)
                {
                    int lw = Range(3, Math.Min(5, w - 2)), lh = Range(2, 3);
                    int x0 = (w - lw) / 2, y0 = Range(1, Math.Max(1, h - lh - 2));
                    bool ok = true;
                    for (int x = x0; x < x0 + lw && ok; x++)
                        for (int y = y0; y < y0 + lh && ok; y++)
                            if (!Playable(x, y)) ok = false;
                    if (!ok) continue;
                    bool cw = Chance(0.5);
                    for (int x = x0; x < x0 + lw; x++)
                        for (int y = y0; y < y0 + lh; y++)
                        {
                            bool edge = x == x0 || x == x0 + lw - 1 || y == y0 || y == y0 + lh - 1;
                            if (!edge) continue;
                            TileDir d;
                            // counter-clockwise ring: bottom row flows right, right column up, top row left, left column down
                            if (y == y0 && x < x0 + lw - 1) d = TileDir.Right;
                            else if (x == x0 + lw - 1 && y < y0 + lh - 1) d = TileDir.Up;
                            else if (y == y0 + lh - 1 && x > x0) d = TileDir.Left;
                            else d = TileDir.Down;
                            if (cw) d = d.Opposite();
                            SetStream(x, y, d);
                        }
                    // a clockwise ring needs its corners re-aimed so it still closes
                    if (cw) FixClockwise(x0, y0, lw, lh);
                    tags.Add("conveyor");
                    return;
                }
            }

            void FixClockwise(int x0, int y0, int lw, int lh)
            {
                int x1 = x0 + lw - 1, y1 = y0 + lh - 1;
                for (int x = x0 + 1; x <= x1; x++) C(x, y0).current = (byte)TileDir.Left;
                for (int y = y0; y < y1; y++) C(x0, y).current = (byte)TileDir.Up;
                for (int x = x0; x < x1; x++) C(x, y1).current = (byte)TileDir.Right;
                for (int y = y1; y > y0; y--) C(x1, y).current = (byte)TileDir.Down;
            }

            void SetStream(int x, int y, TileDir d)
            {
                if (!Playable(x, y)) return;
                C(x, y).current = (byte)d;
                stream.Add((x, y));
            }

            // ─────────────────────────────────────────────────── primary objective

            void PlacePrimary()
            {
                switch (mode)
                {
                    case GameMode.Thaw: Ice(Primary(10, 26), true); break;
                    case GameMode.Unchain: Chains(Primary(8, 20), true); break;
                    case GameMode.Clean: Stains(true); break;
                    case GameMode.Demolish: Blockers(true); break;
                }
            }

            /// <summary>An amount that grows with the level, shrinks on retries.</summary>
            int Primary(int min, int max)
            {
                double t = intro ? 0 : Math.Min(1.0, Depth * 1.4 + Rand() * 0.35);
                return Math.Max(min / 2 + 2, (int)Math.Round((min + (max - min) * t) * k));
            }

            void PlaceSecondary()
            {
                if (intro && level != HoneyAt) return;
                if (level == HoneyAt) { Honeycombs(Range(3, 4)); return; }
                if (level <= 5) return;
                int budget = 1 + (Chance(0.3 + 0.45 * Depth) ? 1 : 0) + (Chance(0.08 + 0.3 * Depth) ? 1 : 0);
                if (Chance(0.12)) budget = 0;
                if (k > 1.2) budget++;          // the agent found the plain version too easy
                var pool = new List<string>();
                if (Unlocked(HoneyAt)) pool.Add("honey");
                if (Unlocked(IceAt) && mode != GameMode.Thaw) pool.Add("ice");
                if (Unlocked(CrateAt)) pool.Add("crate");
                if (Unlocked(ChainAt) && mode != GameMode.Unchain) pool.Add("chain");
                if (Unlocked(JamAt) && mode != GameMode.Demolish) pool.Add("jam");
                if (Unlocked(StoneAt) && mode != GameMode.Demolish) pool.Add("stone");
                for (int i = 0; i < budget && pool.Count > 0; i++)
                {
                    string f = pool[r.Next(pool.Count)];
                    pool.Remove(f);
                    switch (f)
                    {
                        case "honey": Honeycombs((int)Math.Round(Range(3, 8) * k)); break;
                        case "crate": Crates((int)Math.Round(Range(3, 8) * k)); break;
                        case "ice": Ice((int)Math.Round(Range(4, 10) * k), false); break;
                        case "chain": Chains((int)Math.Round(Range(3, 8) * k), false); break;
                        case "jam": Jam(Range(1, 2)); break;
                        case "stone": Stones(Range(1, 2) * 2); break;
                    }
                }
            }

            // ─────────────────────────────────────────────────── ice & chains

            int OverlayHp(int max)
            {
                if (level < IceAt + 20) return 1;
                double v = Rand();
                if (max >= 3) return v < 0.45 - 0.2 * Depth ? 1 : v < 0.85 - 0.15 * Depth ? 2 : 3;
                return v < 0.6 - 0.25 * Depth ? 1 : 2;
            }

            List<(int x, int y)> Pattern(int count, bool allowFull)
            {
                string[] names = { "bottom", "center", "ring", "checker", "columns", "scatter", "cross", "top" };
                string p = names[r.Next(names.Length)];
                var cells = new List<(int, int)>();
                double cx = (w - 1) * 0.5, cy = (h - 1) * 0.5;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x <= (w - 1) / 2; x++)
                    {
                        bool pick = p switch
                        {
                            "bottom" => y < 3,
                            "top" => y >= h - 3,
                            "center" => Math.Abs(x - cx) <= 1.6 && Math.Abs(y - cy) <= 1.6,
                            "ring" => x == 0 || y == 0 || y == h - 1,
                            "checker" => (x + y) % 2 == 0,
                            "columns" => x == 1 || x == 2,
                            "cross" => Math.Abs(x - cx) < 1 || Math.Abs(y - cy) < 1,
                            _ => true
                        };
                        if (pick) cells.Add((x, y));
                    }
                Shuffle(cells);
                return cells;
            }

            void Shuffle<T>(List<T> list)
            {
                for (int i = list.Count - 1; i > 0; i--)
                {
                    int j = r.Next(i + 1);
                    (list[i], list[j]) = (list[j], list[i]);
                }
            }

            /// <summary>Applies an action to a cell and its mirror; returns how many cells changed.</summary>
            int Sym(int x, int y, Func<int, int, bool> apply)
            {
                int n = apply(x, y) ? 1 : 0;
                int mx = Mirror(x);
                if (mx != x && apply(mx, y)) n++;
                return n;
            }

            void Ice(int count, bool primary)
            {
                int placed = 0;
                foreach (var (x, y) in Pattern(count, primary))
                {
                    if (placed >= count) break;
                    placed += Sym(x, y, (px, py) =>
                    {
                        if (!Free(px, py)) return false;
                        var c = C(px, py);
                        c.overlay = (byte)OverlayKind.Ice;
                        c.overlayHp = (byte)OverlayHp(3);
                        return true;
                    });
                }
                if (placed > 0) tags.Add($"ice ×{placed}");
            }

            void Chains(int count, bool primary)
            {
                int placed = 0;
                foreach (var (x, y) in Pattern(count, primary))
                {
                    if (placed >= count) break;
                    placed += Sym(x, y, (px, py) =>
                    {
                        if (!Free(px, py)) return false;
                        var c = C(px, py);
                        c.overlay = (byte)OverlayKind.Chain;
                        c.overlayHp = (byte)OverlayHp(2);
                        return true;
                    });
                }
                if (placed > 0) tags.Add($"chains ×{placed}");
            }

            // ─────────────────────────────────────────────────── stains

            void Stains(bool primary)
            {
                string[] regions = { "all", "lower", "center", "ring", "blobs", "stripes" };
                string reg = intro ? "lower" : regions[r.Next(regions.Length)];
                double cx = (w - 1) * 0.5, cy = (h - 1) * 0.5;
                int placed = 0;
                bool twoLayer = level >= StainAt + 25 && Chance(0.25 + 0.35 * Depth);
                var blobs = new List<(double x, double y, double rad)>();
                for (int i = 0; i < 3; i++) blobs.Add((Range(0, w - 1), Range(0, h - 1), 1.3 + Rand() * 1.2));
                for (int x = 0; x < w; x++)
                    for (int y = 0; y < h; y++)
                    {
                        if (C(x, y).IsHole) continue;
                        int mx = Math.Min(x, Mirror(x));
                        bool pick = reg switch
                        {
                            "all" => true,
                            "lower" => y < (int)Math.Ceiling(h * (0.4 + 0.2 * k)),
                            "center" => Math.Abs(x - cx) + Math.Abs(y - cy) <= 2.5 + 1.5 * k,
                            "ring" => mx <= 1 || y <= 1 || y >= h - 2,
                            "stripes" => (y % 3) != 2,
                            _ => blobs.Exists(bl => Math.Pow(mx - Math.Min(bl.x, Mirror((int)bl.x)), 2) + Math.Pow(y - bl.y, 2) <= bl.rad * bl.rad)
                        };
                        if (!pick) continue;
                        if (reg == "all" && k < 0.9 && Rand() > k) continue;
                        var c = C(x, y);
                        c.floor = (byte)FloorKind.Juice;
                        c.floorHp = (byte)(twoLayer && Chance(0.6) ? 2 : 1);
                        placed++;
                    }
                if (placed < 10 && primary)
                {
                    for (int x = 0; x < w; x++)
                        for (int y = 0; y < 3; y++)
                            if (!C(x, y).IsHole && C(x, y).floor == 0) { C(x, y).floor = 1; C(x, y).floorHp = 1; placed++; }
                }
                tags.Add($"stains ×{placed}");
            }

            // ─────────────────────────────────────────────────── blockers

            void Blockers(bool primary)
            {
                if (level == DemolishAt) { Honeycombs(6); return; }
                if (level == CrateAt) { Crates(8); return; }
                if (level == JamAt) { Jam(2); Honeycombs(4); return; }
                if (level == StoneAt) { Stones(4); Crates(4); return; }
                int total = Primary(8, 20);
                var kinds = new List<string> { "honey" };
                if (Unlocked(CrateAt)) kinds.Add("crate");
                if (Unlocked(JamAt)) kinds.Add("jam");
                if (Unlocked(StoneAt)) kinds.Add("stone");
                string a = kinds[r.Next(kinds.Count)];
                string bk = kinds[r.Next(kinds.Count)];
                int first = a == "jam" ? 2 : a == "stone" ? Math.Min(6, total / 2) : total * 2 / 3;
                Place(a, first);
                if (bk != a || kinds.Count == 1) Place(bk, bk == "jam" ? 1 : bk == "stone" ? 2 : Math.Max(2, total - first));
                else Place("honey", Math.Max(2, total - first));

                void Place(string kind, int n)
                {
                    switch (kind)
                    {
                        case "honey": Honeycombs(n); break;
                        case "crate": Crates(n); break;
                        case "jam": Jam(Math.Min(3, n)); break;
                        case "stone": Stones(n); break;
                    }
                }
            }

            int BlockerHp(ObstacleKind kind)
            {
                if (kind == ObstacleKind.Jam) return 1;
                if (kind == ObstacleKind.Stone) return level < StoneAt + 40 ? 1 : Chance(0.6) ? 1 : 2;
                if (level < 40) return Chance(0.6) ? 1 : 2;
                double v = Rand();
                return v < 0.35 - 0.15 * Depth ? 1 : v < 0.75 - 0.1 * Depth ? 2 : 3;
            }

            List<(int x, int y)> BlockerSpots()
            {
                string[] layouts = { "wall", "clusters", "pillars", "scatter", "corners", "center" };
                string lay = layouts[r.Next(layouts.Length)];
                var cells = new List<(int, int)>();
                double cx = (w - 1) * 0.5, cy = (h - 1) * 0.5;
                int wallY = Range(1, Math.Max(1, h / 2 - 1));
                int gap = Range(0, w / 2 - 1);
                for (int y = 0; y < h; y++)
                    for (int x = 0; x <= (w - 1) / 2; x++)
                    {
                        bool pick = lay switch
                        {
                            "wall" => y == wallY && x != gap,
                            "clusters" => (x % 4 == 1 || x % 4 == 2) && (y % 4 == 1 || y % 4 == 2),
                            "pillars" => (x == 1 || x == w / 2 - 1) && y < h / 2 + 1,
                            "corners" => (x <= 1 && (y <= 1 || y >= h - 2)),
                            "center" => Math.Abs(x - cx) <= 1.5 && Math.Abs(y - cy) <= 1.5,
                            _ => true
                        };
                        if (pick) cells.Add((x, y));
                    }
                Shuffle(cells);
                if (lay == "wall") cells.Sort((p, q) => p.Item2 == wallY ? (q.Item2 == wallY ? 0 : -1) : (q.Item2 == wallY ? 1 : 0));
                return cells;
            }

            int PlaceBlockers(ObstacleKind kind, int count)
            {
                int placed = 0;
                foreach (var (x, y) in BlockerSpots())
                {
                    if (placed >= count) break;
                    placed += Sym(x, y, (px, py) =>
                    {
                        if (!Free(px, py)) return false;
                        // keep the top row open so the board can always refill
                        if (py == h - 1 && CellGravity(px, py) == TileDir.Down) return false;
                        var c = C(px, py);
                        c.type = SlotType.twoBreak;
                        c.obstacle = (byte)kind;
                        c.obstacleHp = (byte)BlockerHp(kind);
                        c.overlay = 0;
                        c.overlayHp = 0;
                        return true;
                    });
                }
                return placed;
            }

            void Honeycombs(int n) { int p = PlaceBlockers(ObstacleKind.Honey, n); if (p > 0) tags.Add($"honey ×{p}"); }
            void Crates(int n) { int p = PlaceBlockers(ObstacleKind.Crate, n); if (p > 0) tags.Add($"crates ×{p}"); }
            void Stones(int n) { int p = PlaceBlockers(ObstacleKind.Stone, n); if (p > 0) tags.Add($"stone ×{p}"); }

            void Jam(int seeds)
            {
                int placed = 0;
                for (int attempt = 0; attempt < 40 && placed < seeds; attempt++)
                {
                    int x = Range(0, w - 1), y = Range(0, h - 2);
                    if (!Free(x, y)) continue;
                    var c = C(x, y);
                    c.type = SlotType.twoBreak;
                    c.obstacle = (byte)ObstacleKind.Jam;
                    c.obstacleHp = 1;
                    placed++;
                }
                if (placed > 0) tags.Add($"jam ×{placed}");
            }

            // ─────────────────────────────────────────────────── level parameters

            string PickTypes()
            {
                int colors;
                if (level <= 15) colors = 4;
                else if (level <= 60) colors = Chance(0.8) ? 5 : 4;
                else
                {
                    double v = Rand();
                    colors = v < 0.14 ? 4 : v < 0.86 ? 5 : 6;
                }
                if (k > 1.2 && level > 15) colors = Math.Min(6, colors + 1);
                if (intro) colors = Math.Min(colors, 5);
                var all = new List<int> { 1, 2, 3, 4, 5, 6 };
                Shuffle(all);
                var pick = all.GetRange(0, colors);
                pick.Sort();
                var sb = new StringBuilder();
                foreach (int t in pick) sb.Append((char)('0' + t));
                return sb.ToString();
            }

            int PlayableFruit()
            {
                int n = 0;
                for (int x = 0; x < w; x++) for (int y = 0; y < h; y++) if (Playable(x, y) && C(x, y).overlay == 0) n++;
                return n;
            }

            void ModeParams(LevelPlan plan)
            {
                var rec = plan.record;
                int fruit = PlayableFruit();
                switch (mode)
                {
                    case GameMode.Pieces:
                        rec.targetType = rec.types[r.Next(rec.types.Length)] - '0';
                        rec.targetAmount = Math.Clamp((int)Math.Round((8 + 22 * Math.Min(1.0, Depth * 1.3 + Rand() * 0.3)) * k), 5, Math.Max(5, fruit * 45 / 100));
                        if (level <= 2) rec.targetAmount = level == 1 ? 6 : 8;
                        tags.Insert(0, $"collect {rec.targetAmount}");
                        break;
                    case GameMode.Target:
                        plan.scoreMoves = level <= 10 ? Range(15, 20) : Range(16, 30);
                        rec.targetType = rec.types[0] - '0';
                        break;
                    case GameMode.Freedom:
                        rec.freedomAmount = Math.Max(2, (int)Math.Round(Range(3, 7) * k));
                        rec.freedomLock = (level < FreedomAt + 30 ? 2 : Range(2, 4)) + (k > 1.2 ? 1 : 0);
                        tags.Insert(0, $"free {rec.freedomAmount} (lock {rec.freedomLock})");
                        rec.targetType = rec.types[0] - '0';
                        break;
                    case GameMode.Liquid:
                        rec.liquidAmount = Math.Max(10, (int)Math.Round(fruit * (0.4 + 0.35 * Math.Min(1.0, Depth + Rand() * 0.3)) * k));
                        rec.liquidFlavour = 1 + r.Next(FluidSettings.FlavourCount);
                        tags.Insert(0, $"fill {rec.liquidAmount}");
                        rec.targetType = rec.types[0] - '0';
                        break;
                    default:
                        rec.targetType = rec.types[0] - '0';
                        break;
                }
            }
        }
    }
}
