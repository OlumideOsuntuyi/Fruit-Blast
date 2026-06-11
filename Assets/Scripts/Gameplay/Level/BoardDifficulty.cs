using System.Collections.Generic;

using UnityEngine;

namespace FruitBlast
{
    /// <summary>Coarse difficulty bucket used to lay out a level set.</summary>
    public enum DifficultyTier { Easy, Mid, Hard }

    /// <summary>
    /// Extrapolates a "base difficulty" for a <see cref="BoardInfo"/> from its geometry alone —
    /// independent of mode/targets. Considers board size, the count <i>and location</i> of air
    /// (empty) slots and permanent slots (central obstacles hurt more than corner ones), the
    /// breakable load, how fragmented the playable region is, and how <b>accessible</b> the board
    /// is (local openness + reachable region, treating empties and permanents as walls). Returns a
    /// raw score plus its components; normalise across a pool to map onto <see cref="DifficultyTier"/>.
    /// </summary>
    public static class BoardDifficulty
    {
        // Reference full board for the size penalty (a standard 9×9).
        const float REF_CELLS = 81f;

        // Component weights (sum ≈ 1).
        const float W_EMPTY = 0.18f;
        const float W_PERMANENT = 0.20f;
        const float W_BREAKABLE = 0.10f;
        const float W_CENTRAL = 0.16f;
        const float W_FRAGMENT = 0.12f;
        const float W_SIZE = 0.08f;
        const float W_ACCESS = 0.16f;   // applied to (1 - accessibility)

        public readonly struct Analysis
        {
            public readonly int width, height, cells, playable;
            public readonly int empty, normal, breakable, permanent;
            public readonly int components;
            public readonly float playableFraction;
            public readonly float centrality;      // 0..1, obstacle centrality
            public readonly float fragmentation;   // 0..1
            public readonly float accessibility;   // 0..1 (1 = wide open, 0 = boxed in)
            public readonly float sizePenalty;     // 0..1 (small = harder)
            public readonly float raw;             // weighted total (roughly 0..1)

            public Analysis(int width, int height, int empty, int normal, int breakable,
                            int permanent, int components, float centrality, float fragmentation,
                            float accessibility, float sizePenalty, float raw)
            {
                this.width = width; this.height = height;
                cells = width * height;
                this.empty = empty; this.normal = normal;
                this.breakable = breakable; this.permanent = permanent;
                playable = cells - empty;
                playableFraction = cells > 0 ? playable / (float)cells : 0f;
                this.components = components;
                this.centrality = centrality;
                this.fragmentation = fragmentation;
                this.accessibility = accessibility;
                this.sizePenalty = sizePenalty;
                this.raw = raw;
            }
        }

        /// <summary>Analyses a board's geometry and returns a raw base-difficulty score with breakdown.</summary>
        public static Analysis Analyze(BoardInfo board)
        {
            int w = board?.rows?.Count ?? 0;
            int h = w > 0 && board.rows[0]?.columns != null ? board.rows[0].columns.Count : 0;
            if (w == 0 || h == 0)
                return new Analysis(0, 0, 0, 0, 0, 0, 0, 0, 1f, 0f, 1f, 1f);

            SlotType TypeAt(int x, int y)
            {
                var row = board.rows[x];
                return (row?.columns != null && y < row.columns.Count) ? row.columns[y].type : SlotType.empty;
            }

            int empty = 0, normal = 0, breakable = 0, permanent = 0;
            float cx = (w - 1) * 0.5f, cy = (h - 1) * 0.5f;
            float maxDist = Mathf.Max(0.0001f, Mathf.Sqrt(cx * cx + cy * cy));

            float centralSum = 0f;
            int obstacleCount = 0;

            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                {
                    var t = TypeAt(x, y);
                    switch (t)
                    {
                        case SlotType.empty: empty++; break;
                        case SlotType.normal: normal++; break;
                        case SlotType.twoBreak: breakable++; break;
                        case SlotType.permanent: permanent++; break;
                    }

                    if (t == SlotType.empty || t == SlotType.permanent)
                    {
                        float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / maxDist;
                        float weight = t == SlotType.permanent ? 1f : 0.85f; // permanents bite harder
                        centralSum += (1f - d) * weight;
                        obstacleCount++;
                    }
                }

            int cells = w * h;
            int playable = cells - empty;
            float emptyFrac = cells > 0 ? empty / (float)cells : 0f;
            float permFrac = cells > 0 ? permanent / (float)cells : 0f;
            float breakFrac = cells > 0 ? breakable / (float)cells : 0f;
            float centrality = obstacleCount > 0 ? Mathf.Clamp01(centralSum / obstacleCount) : 0f;

            // Fragmentation: connectivity of the playable region (empties are walls).
            int components = LargestComponent(w, h, (x, y) => TypeAt(x, y) != SlotType.empty, out int largestPlayable);
            float fragmentation;
            if (playable <= 0) fragmentation = 1f;
            else
                fragmentation = Mathf.Clamp01((components - 1) / 3f) * 0.6f
                              + (1f - largestPlayable / (float)playable) * 0.4f;

            // Accessibility: how open/reachable the board is. Empties AND permanents are walls;
            // tiles can occupy normal & breakable cells. Combines average local openness with how
            // much of the passable area is one reachable region.
            float accessibility = ComputeAccessibility(w, h, TypeAt);

            // Size penalty: smaller playable area = harder (less room to manoeuvre).
            float sizePenalty = Mathf.Clamp01(1f - playable / REF_CELLS);

            float raw =
                  W_EMPTY * emptyFrac
                + W_PERMANENT * permFrac
                + W_BREAKABLE * breakFrac
                + W_CENTRAL * centrality
                + W_FRAGMENT * fragmentation
                + W_SIZE * sizePenalty
                + W_ACCESS * (1f - accessibility);

            return new Analysis(w, h, empty, normal, breakable, permanent, components,
                                centrality, fragmentation, accessibility, sizePenalty, raw);
        }

        /// <summary>
        /// 0..1 accessibility. 1 = every passable cell is open and mutually reachable;
        /// lower values mean cells boxed in by obstacles, narrow corridors, or isolated pockets.
        /// Passable = normal/breakable; walls = empty/permanent.
        /// </summary>
        static float ComputeAccessibility(int w, int h, System.Func<int, int, SlotType> typeAt)
        {
            bool Passable(int x, int y)
            {
                if ((uint)x >= (uint)w || (uint)y >= (uint)h) return false;
                var t = typeAt(x, y);
                return t == SlotType.normal || t == SlotType.twoBreak;
            }

            int passable = 0;
            float opennessSum = 0f;

            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                {
                    if (!Passable(x, y)) continue;
                    passable++;

                    int inBoard = 0, open = 0;
                    void Check(int nx, int ny)
                    {
                        if ((uint)nx >= (uint)w || (uint)ny >= (uint)h) return;
                        inBoard++;
                        if (Passable(nx, ny)) open++;
                    }
                    Check(x + 1, y); Check(x - 1, y); Check(x, y + 1); Check(x, y - 1);
                    opennessSum += inBoard > 0 ? open / (float)inBoard : 0f;
                }

            if (passable == 0) return 0f;

            float avgOpenness = opennessSum / passable;
            int largest = LargestComponent(w, h, Passable, out _);
            float reachable = largest / (float)passable;

            return Mathf.Clamp01(0.6f * avgOpenness + 0.4f * reachable);
        }

        /// <summary>Returns the component count for the predicate and outputs the largest component size.</summary>
        static int LargestComponent(int w, int h, System.Func<int, int, bool> inRegion, out int largest)
        {
            largest = 0;
            var visited = new bool[w, h];
            var queue = new Queue<Vector2Int>();
            int components = 0;

            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                {
                    if (visited[x, y] || !inRegion(x, y)) continue;

                    components++;
                    int size = 0;
                    queue.Enqueue(new Vector2Int(x, y));
                    visited[x, y] = true;

                    while (queue.Count > 0)
                    {
                        var c = queue.Dequeue();
                        size++;
                        TryVisit(c.x + 1, c.y); TryVisit(c.x - 1, c.y);
                        TryVisit(c.x, c.y + 1); TryVisit(c.x, c.y - 1);
                    }
                    if (size > largest) largest = size;

                    void TryVisit(int nx, int ny)
                    {
                        if ((uint)nx >= (uint)w || (uint)ny >= (uint)h) return;
                        if (visited[nx, ny] || !inRegion(nx, ny)) return;
                        visited[nx, ny] = true;
                        queue.Enqueue(new Vector2Int(nx, ny));
                    }
                }

            return components;
        }

        /// <summary>Min-max normalises raw scores to 0..1 across a pool.</summary>
        public static float[] Normalize(IReadOnlyList<float> raws)
        {
            int n = raws.Count;
            var result = new float[n];
            if (n == 0) return result;

            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < n; i++) { min = Mathf.Min(min, raws[i]); max = Mathf.Max(max, raws[i]); }
            float range = Mathf.Max(0.0001f, max - min);
            for (int i = 0; i < n; i++) result[i] = (raws[i] - min) / range;
            return result;
        }

        /// <summary>Maps a normalised difficulty to a tier via two cut points.</summary>
        public static DifficultyTier TierFor(float norm, float easyMax, float midMax)
        {
            if (norm <= easyMax) return DifficultyTier.Easy;
            if (norm <= midMax) return DifficultyTier.Mid;
            return DifficultyTier.Hard;
        }

        /// <summary>Representative 0..1 centre of a tier (for nearest-board fallback).</summary>
        public static float TierCenter(DifficultyTier tier) => tier switch
        {
            DifficultyTier.Easy => 0.17f,
            DifficultyTier.Mid => 0.5f,
            _ => 0.83f
        };
    }
}
