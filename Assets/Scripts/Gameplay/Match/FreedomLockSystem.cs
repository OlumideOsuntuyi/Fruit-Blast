using System.Collections.Generic;

using UnityEngine;

namespace FruitBlast
{
    /// <summary>
    /// Freedom-mode logic. Seeds the board with locked special tiles and, whenever any tile
    /// pops, drops the lock level of every 8-adjacent locked special by 1. A special that
    /// reaches 0-lock is "released" (converted to a normal, matchable tile) and reported to
    /// the level's <see cref="ObjectiveTracker"/>.
    /// <para>Entirely event-driven via <see cref="CellSlotItem.AnyPopped"/> — no engine edits required.</para>
    /// </summary>
    public class FreedomLockSystem
    {
        static readonly Vector2Int[] Adjacent8 =
        {
            new(-1, -1), new(-1, 0), new(-1, 1),
            new( 0, -1),             new( 0, 1),
            new( 1, -1), new( 1, 0), new( 1, 1)
        };

        readonly GameData game;

        /// <summary>Raised when a locked special is released, with its board position.</summary>
        public System.Action<Vector2Int> SpecialReleased;

        public FreedomLockSystem(GameData game) => this.game = game;

        /// <summary>
        /// Converts <paramref name="amount"/> random normal tiles into locked specials.
        /// Call once the board is built and settled (i.e. on entering the running state).
        /// </summary>
        public void Initialize(int amount, int lockLevels)
        {
            var board = MatchBoard.Instance.board;
            if (board == null || amount <= 0) return;

            var candidates = new List<Vector2Int>();
            var size = MatchBoard.Instance._info.size;
            for (int x = 0; x < size.x; x++)
                for (int y = 0; y < size.y; y++)
                {
                    var pos = new Vector2Int(x, y);
                    if (!board.IsSlot(pos)) continue;
                    var slot = board.Get(pos);
                    if (slot.id > 0 && slot.phase is MatchItem.Phase.normal)
                        candidates.Add(pos);
                }

            int toPlace = Mathf.Min(amount, candidates.Count);
            for (int i = 0; i < toPlace; i++)
            {
                int idx = Random.Range(0, candidates.Count);
                var pos = candidates[idx];
                candidates.RemoveAt(idx);

                var slot = board.Get(pos);
                slot.phase = MatchItem.Phase.locked;
                slot.lockLevel = Mathf.Max(1, lockLevels);
                board.boardItems[pos.x, pos.y]?.Set(slot);
            }
        }

        /// <summary>
        /// Subscribe this to <see cref="CellSlotItem.AnyPopped"/> while in Freedom mode.
        /// Decrements 8-adjacent locked specials and releases any that hit 0-lock.
        /// </summary>
        public void OnAnyPop(PopContext ctx)
        {
            var board = MatchBoard.Instance.board;
            if (board == null) return;

            int released = 0;
            foreach (var offset in Adjacent8)
            {
                var pos = ctx.boardPosition + offset;
                if (!board.IsSlot(pos)) continue;

                var slot = board.Get(pos);
                if (!slot.IsFreedomLocked) continue;

                slot.lockLevel--;
                if (slot.lockLevel <= 0)
                {
                    Release(slot);
                    released++;
                }
                board.boardItems[pos.x, pos.y]?.Set(slot);
            }

            if (released > 0)
                game.objective?.NotifySpecialReleased(released);
        }

        /// <summary>Turns a fully-unlocked special back into a normal, matchable tile.</summary>
        void Release(Slot slot)
        {
            slot.phase = MatchItem.Phase.normal;
            slot.lockLevel = 0;
            if (slot.id <= 0)
            {
                var types = game.data.acceptableTypes;
                slot.id = types.Count > 0 ? types[Random.Range(0, types.Count)] : 1;
            }
            SpecialReleased?.Invoke(slot.pos);
        }
    }
}
