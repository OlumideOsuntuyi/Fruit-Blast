using System.Collections.Generic;

using UnityEngine;

namespace FruitBlast
{
    /// <summary>
    /// Liquid-mode logic. The liquid is a background layer: it starts from a seed slot and
    /// spreads into <b>empty or just-popped</b> slots that are contiguous with existing liquid,
    /// in the window <b>after a cascade's pops and before gravity</b> refills them. Filled cells
    /// stay filled even once a new tile falls in, so the goal is filling a target number of slots.
    /// <para>Visuals are left to subscribers of <see cref="SlotFilled"/> / <see cref="Reset"/>.</para>
    /// </summary>
    public class LiquidSystem
    {
        readonly GameData game;
        readonly HashSet<Vector2Int> filled = new();

        static readonly Vector2Int[] Neighbours =
        {
            new(1, 0), new(-1, 0), new(0, 1), new(0, -1)
        };

        /// <summary>Number of slots currently filled with liquid.</summary>
        public int FilledCount => filled.Count;

        /// <summary>Raised whenever a slot's background becomes filled. Hook your liquid art here.</summary>
        public System.Action<Vector2Int> SlotFilled;
        /// <summary>Raised when the liquid is cleared. Hook teardown visuals here.</summary>
        public System.Action Reset;

        public LiquidSystem(GameData game) => this.game = game;

        /// <summary>Seeds the liquid at a random playable slot. Call on entering the running state.</summary>
        public void Initialize()
        {
            filled.Clear();
            Reset?.Invoke();

            var board = MatchBoard.Instance.board;
            var size = MatchBoard.Instance._info.size;
            var seeds = new List<Vector2Int>();
            for (int x = 0; x < size.x; x++)
                for (int y = 0; y < size.y; y++)
                {
                    var pos = new Vector2Int(x, y);
                    if (board.IsSlot(pos)) seeds.Add(pos);
                }
            if (seeds.Count == 0) return;

            Fill(seeds[Random.Range(0, seeds.Count)]);
        }

        /// <summary>
        /// Spreads the liquid into empty / just-popped cells adjacent to existing liquid.
        /// Call from <see cref="GameEvents.BeforeGravity"/> so it claims cleared cells before
        /// gravity drops new tiles into them.
        /// </summary>
        public void OnBeforeGravity(IReadOnlyList<Vector2Int> poppedThisPass)
        {
            var board = MatchBoard.Instance.board;
            if (board == null) return;

            var popped = poppedThisPass as HashSet<Vector2Int> ?? new HashSet<Vector2Int>(poppedThisPass);

            // Flood from current liquid into contiguous eligible cells.
            var queue = new Queue<Vector2Int>(filled);
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                foreach (var n in Neighbours)
                {
                    var pos = cell + n;
                    if (!board.IsSlot(pos) || filled.Contains(pos)) continue;

                    bool eligible = popped.Contains(pos) || board.Get(pos).id == 0;
                    if (!eligible) continue;

                    Fill(pos);
                    queue.Enqueue(pos);
                }
            }
        }

        /// <summary>True if a given slot's background has been filled.</summary>
        public bool IsFilled(Vector2Int pos) => filled.Contains(pos);

        void Fill(Vector2Int pos)
        {
            if (!filled.Add(pos)) return;
            game.objective?.NotifySlotFilled(1);
            SlotFilled?.Invoke(pos);   // liquid visuals hook into this
        }
    }
}