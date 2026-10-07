using System.Collections.Generic;

using UnityEngine;

namespace FruitBlast
{
    /// <summary>
    /// Refills the board after pops with per-cell gravity.
    /// <list type="number">
    /// <item><b>Straight falls</b>: every free fruit moves one cell along its cell's gravity into an
    /// empty playable cell. Cells are processed downstream-first, so a whole column shifts in
    /// one pass.</item>
    /// <item><b>Spawns</b>: empty spawner cells receive a new fruit that slides in from upstream.
    /// Spawners are marked in the board, or any playable cell nothing flows into.</item>
    /// <item><b>Diagonal slides</b>: when nothing else can move, empty cells that straight gravity
    /// can't reach (under a crate, beside a frozen fruit) take a fruit from an upstream diagonal.</item>
    /// </list>
    /// With every cell on the level gravity this reproduces the original column refill, except
    /// that cells under blockers now fill diagonally instead of spawning fruit out of thin air.
    /// </summary>
    public sealed class GravityResolver
    {
        const int MaxPasses = 256;

        readonly MatchBoard mb;
        int w, h;
        TileDir[,] dir;
        bool[,] spawner;
        int[,] spawnedThisResolve;
        readonly List<Vector2Int> order = new List<Vector2Int>(144);
        readonly List<Vector2Int> diag = new List<Vector2Int>(4);

        public GravityResolver(MatchBoard mb) => this.mb = mb;

        GameBoard B => mb.board;
        GameData Info => mb._info;

        /// <summary>Runs until nothing moves. Returns true when anything moved or spawned.</summary>
        public bool Resolve()
        {
            Prepare();
            bool any = false;
            for (int pass = 0; pass < MaxPasses; pass++)
            {
                bool moved = StraightPass();
                moved |= SpawnPass();
                if (!moved) moved = DiagonalPass();
                if (!moved) break;
                any = true;
            }
            return any;
        }

        // ─────────────────────────────────────────────────────────── field

        void Prepare()
        {
            var size = Info.size;
            if (dir == null || w != size.x || h != size.y)
            {
                w = size.x;
                h = size.y;
                dir = new TileDir[w, h];
                spawner = new bool[w, h];
                spawnedThisResolve = new int[w, h];
            }
            var level = TileDirs.FromGravity(Info.data.gravity);
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                {
                    var c = Info.boardInfo[x, y];
                    dir[x, y] = c.Gravity == TileDir.None ? level : c.Gravity;
                    spawnedThisResolve[x, y] = 0;
                }

            // Spawners: marked cells, or playable cells no board cell flows into.
            // Blocker cells count as "flowing in" so the space under them fills diagonally.
            var fed = new bool[w, h];
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                {
                    if (Info.boardInfo[x, y].IsHole) continue;
                    var t = new Vector2Int(x, y) + dir[x, y].ToVector();
                    if (InBoard(t)) fed[t.x, t.y] = true;
                }
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                    spawner[x, y] = Playable(new Vector2Int(x, y)) && (Info.boardInfo[x, y].spawner || !fed[x, y]);

            // Downstream-first processing order (distance to the end of each gravity chain).
            order.Clear();
            var depth = new int[w, h];
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                {
                    depth[x, y] = Depth(new Vector2Int(x, y));
                    order.Add(new Vector2Int(x, y));
                }
            order.Sort((a, b) => depth[a.x, a.y].CompareTo(depth[b.x, b.y]));
        }

        int Depth(Vector2Int p)
        {
            int d = 0;
            var q = p;
            while (d < w * h)
            {
                var n = q + dir[q.x, q.y].ToVector();
                if (!Playable(n)) break;
                q = n;
                d++;
            }
            return d;
        }

        bool InBoard(Vector2Int p) => p.x >= 0 && p.y >= 0 && p.x < w && p.y < h;
        bool Playable(Vector2Int p) => InBoard(p) && B.IsSlot(p);
        bool Empty(Vector2Int p) => Playable(p) && B.Get(p).id == 0;
        bool Movable(Vector2Int p) => Playable(p) && B.Get(p).IsMovable;

        // ─────────────────────────────────────────────────────────── passes

        bool StraightPass()
        {
            bool moved = false;
            for (int i = 0; i < order.Count; i++)
            {
                var p = order[i];
                if (!Movable(p)) continue;
                var t = p + dir[p.x, p.y].ToVector();
                if (!Empty(t)) continue;
                B.Swap(p, t);
                moved = true;
            }
            return moved;
        }

        bool SpawnPass()
        {
            bool spawned = false;
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                {
                    if (!spawner[x, y]) continue;
                    var p = new Vector2Int(x, y);
                    if (!Empty(p)) continue;
                    // Stack new fruit upstream so a refilled column visibly drops in as a stream.
                    int k = ++spawnedThisResolve[x, y];
                    Vector2 from = p - (Vector2)dir[x, y].ToVector() * k;
                    B.CreateNewMatchItems(SlotType.normal, p);
                    var existing = B.boardItems[x, y];
                    // a piece still playing its pop/flight is leaving: never recycle it in place
                    if (existing != null && existing.popped) existing = null;
                    if (existing == null) B.MakeAt(p, from);
                    else
                    {
                        existing.Set(B.Get(p));
                        existing.Move();
                    }
                    spawned = true;
                }
            return spawned;
        }

        bool DiagonalPass()
        {
            bool moved = false;
            for (int i = 0; i < order.Count; i++)
            {
                var e = order[i];
                if (spawner[e.x, e.y] || !Empty(e)) continue;
                var g = dir[e.x, e.y].ToVector();
                var perp = new Vector2Int(g.y, g.x);
                diag.Clear();
                diag.Add(e - g + perp);
                diag.Add(e - g - perp);
                if (Random.value < 0.5f) (diag[0], diag[1]) = (diag[1], diag[0]);
                foreach (var d in diag)
                {
                    if (!Movable(d)) continue;
                    // only fruit that can't fall straight slides sideways
                    var straight = d + dir[d.x, d.y].ToVector();
                    if (Empty(straight)) continue;
                    B.Swap(d, e);
                    moved = true;
                    break;
                }
            }
            return moved;
        }
    }
}
