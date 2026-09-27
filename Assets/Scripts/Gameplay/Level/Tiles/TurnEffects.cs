using System.Collections.Generic;

using UnityEngine;

namespace FruitBlast
{
    /// <summary>
    /// What the board does by itself once a player's move has fully settled:
    /// <list type="bullet">
    /// <item><b>Streams</b> carry every free fruit one cell downstream. A stream that loops back on
    /// itself rotates like a conveyor; an open stream washes the fruit at its mouth off the board
    /// (when it runs off an edge or into a hole) and the gap refills from the spawners.
    /// Ice, chains and blockers dam a stream: nothing upstream of them moves.</item>
    /// <item><b>Jam</b> spreads onto one neighbouring fruit on any turn in which no jam was cleared.</item>
    /// </list>
    /// </summary>
    public sealed class TurnEffects
    {
        readonly MatchBoard mb;
        readonly List<Vector2Int> chain = new List<Vector2Int>(16);
        readonly List<Vector2Int> candidates = new List<Vector2Int>(32);

        /// <summary>Set by the board whenever a jam blob is destroyed; cleared at the end of each turn.</summary>
        public bool JamClearedThisTurn;

        public TurnEffects(MatchBoard mb) => this.mb = mb;

        GameBoard B => mb.board;
        GameData Info => mb._info;

        /// <summary>Runs every end-of-turn effect. Returns true when the board changed.</summary>
        public bool Run()
        {
            bool changed = AdvanceStreams();
            changed |= SpreadJam();
            JamClearedThisTurn = false;
            return changed;
        }

        // ─────────────────────────────────────────────────────────── streams

        public bool HasStreams()
        {
            var size = Info.size;
            for (int x = 0; x < size.x; x++)
                for (int y = 0; y < size.y; y++)
                    if (Info.boardInfo[x, y].Current != TileDir.None) return true;
            return false;
        }

        bool IsStream(Vector2Int p) =>
            B.IsInBoard(p) && !Info.boardInfo[p.x, p.y].IsHole && Info.boardInfo[p.x, p.y].Current != TileDir.None;

        Vector2Int Next(Vector2Int p) => p + Info.boardInfo[p.x, p.y].Current.ToVector();

        bool AdvanceStreams()
        {
            var size = Info.size;
            int w = size.x, h = size.y;
            var inDegree = new int[w, h];
            var visited = new bool[w, h];
            bool any = false;
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                {
                    var p = new Vector2Int(x, y);
                    if (!IsStream(p)) continue;
                    any = true;
                    var n = Next(p);
                    if (IsStream(n)) inDegree[n.x, n.y]++;
                }
            if (!any) return false;

            bool changed = false;
            // open chains: start where nothing flows in
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                {
                    var p = new Vector2Int(x, y);
                    if (!IsStream(p) || inDegree[x, y] != 0 || visited[x, y]) continue;
                    chain.Clear();
                    var q = p;
                    while (IsStream(q) && !visited[q.x, q.y])
                    {
                        visited[q.x, q.y] = true;
                        chain.Add(q);
                        q = Next(q);
                    }
                    changed |= FlowOpen(chain, q);
                }
            // whatever is left belongs to loops
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                {
                    if (!IsStream(new Vector2Int(x, y)) || visited[x, y]) continue;
                    chain.Clear();
                    var q = new Vector2Int(x, y);
                    while (IsStream(q) && !visited[q.x, q.y])
                    {
                        visited[q.x, q.y] = true;
                        chain.Add(q);
                        q = Next(q);
                    }
                    if (q == chain[0]) changed |= Rotate(chain);
                    else changed |= FlowOpen(chain, q);
                }
            if (changed) GameEvents.RaiseStreamsFlowed();
            return changed;
        }

        bool Blocker(Vector2Int p)
        {
            if (!B.IsSlot(p)) return true;          // blocker / hole cells dam the stream
            var s = B.Get(p);
            return s.id != 0 && !s.IsMovable;
        }

        bool Washable(Slot s) => s.IsMovable && s.phase is MatchItem.Phase.normal;

        bool FlowOpen(List<Vector2Int> c, Vector2Int mouth)
        {
            bool inBoard = B.IsInBoard(mouth);
            bool mouthIsHole = inBoard && Info.boardInfo[mouth.x, mouth.y].IsHole;
            bool washOut = !inBoard || mouthIsHole;
            bool destFree = washOut || (B.IsSlot(mouth) && B.Get(mouth).id == 0);
            bool changed = false;
            for (int i = c.Count - 1; i >= 0; i--)
            {
                var cur = c[i];
                var dest = i == c.Count - 1 ? mouth : c[i + 1];
                if (!B.IsSlot(cur)) { destFree = false; continue; }
                var s = B.Get(cur);
                if (s.id == 0) { destFree = true; continue; }
                if (Blocker(cur) || !destFree) { destFree = false; continue; }
                if (i == c.Count - 1 && washOut)
                {
                    if (!Washable(s)) { destFree = false; continue; }
                    var item = B.boardItems[cur.x, cur.y];
                    Vector3 exit = mb.GetPosition(mouth);
                    if (item != null) item.WashAway(exit);
                    else { s.id = 0; s.phase = MatchItem.Phase.normal; }
                    GameEvents.RaisePieceWashed(cur, dest);
                }
                else
                {
                    B.Swap(cur, dest);
                }
                destFree = true;
                changed = true;
            }
            return changed;
        }

        bool Rotate(List<Vector2Int> loop)
        {
            if (loop.Count < 2) return false;
            bool anyPiece = false;
            foreach (var p in loop)
            {
                if (Blocker(p)) return false;       // a frozen fruit jams the whole conveyor
                if (B.Get(p).id != 0) anyPiece = true;
            }
            if (!anyPiece) return false;
            // piece at loop[i] moves to loop[i+1]
            for (int i = loop.Count - 2; i >= 0; i--)
                B.Swap(loop[i], loop[i + 1]);
            return true;
        }

        // ─────────────────────────────────────────────────────────── jam

        bool IsJam(Vector2Int p) =>
            B.IsInBoard(p) && Info.boardInfo[p.x, p.y].type == SlotType.twoBreak
            && ObstacleRules.KindOf(B.Get(p).id) == ObstacleKind.Jam;

        bool SpreadJam()
        {
            if (JamClearedThisTurn) return false;
            var size = Info.size;
            candidates.Clear();
            var from = new List<Vector2Int>(8);
            for (int x = 0; x < size.x; x++)
                for (int y = 0; y < size.y; y++)
                {
                    var p = new Vector2Int(x, y);
                    if (!IsJam(p)) continue;
                    foreach (var d in GameBoard.adjacent)
                    {
                        var n = p + d;
                        if (!B.IsSlot(n)) continue;
                        var s = B.Get(n);
                        if (s.id > 0 && s.IsMovable && s.phase is MatchItem.Phase.normal)
                        {
                            candidates.Add(n);
                            from.Add(p);
                        }
                    }
                }
            if (candidates.Count == 0) return false;
            int k = Random.Range(0, candidates.Count);
            var t = candidates[k];
            var cell = Info.boardInfo[t.x, t.y];
            cell.type = SlotType.twoBreak;
            cell.obstacle = (byte)ObstacleKind.Jam;
            cell.obstacleHp = 1;
            var slot = B.Get(t);
            slot.id = ObstacleRules.ItemId(ObstacleKind.Jam);
            slot.phase = MatchItem.Phase.breakable_1;
            slot.overlay = 0;
            slot.overlayHp = 0;
            B.boardItems[t.x, t.y]?.Set(slot);
            Info.objective?.NotifyBlockerSpawned();
            GameEvents.RaiseJamSpread(from[k], t);
            return true;
        }
    }
}
