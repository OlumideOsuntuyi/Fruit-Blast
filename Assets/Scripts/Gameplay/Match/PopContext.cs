using UnityEngine;

namespace FruitBlast
{
    /// <summary>
    /// Why a tile left the board. Listeners (audio, scoring, VFX, objective trackers)
    /// can react differently depending on the cause without re-reading board state.
    /// </summary>
    public enum PopMethod
    {
        /// <summary>Removed by a normal line / square match.</summary>
        Match,
        /// <summary>Cleared by a striped (row/column) sweep.</summary>
        Sweep,
        /// <summary>Cleared by a bomb's area blast.</summary>
        Bomb,
        /// <summary>Cleared by a colour bomb.</summary>
        ColorBomb,
        /// <summary>Teleport / search special.</summary>
        Search,
        /// <summary>Broken because it was adjacent to a pop (breakables, freedom locks).</summary>
        Adjacent,
        /// <summary>Removed by gravity cleanup.</summary>
        Gravity,
        /// <summary>Cleared during the end-of-level "use remaining moves" sequence.</summary>
        EndGame,
        /// <summary>Programmatically force-cleared (e.g. board reset).</summary>
        Forced,
        /// <summary>Carried off the board by a stream.</summary>
        Washed
    }

    /// <summary>
    /// Visual style a <see cref="CellSlotItem"/> plays as it leaves the board.
    /// Selected per-pop, with a serialized default on the prefab.
    /// </summary>
    public enum ItemPopAnimation
    {
        /// <summary>Ease down to zero scale.</summary>
        Shrink,
        /// <summary>Curve-driven zoom (pops bigger, then vanishes).</summary>
        CurveZoom,
        /// <summary>Jitter with decaying amplitude while shrinking.</summary>
        Shake,
        /// <summary>Squash/stretch then collapse.</summary>
        Stretch,
        /// <summary>Quick stacked squash-down.</summary>
        Stack,
        /// <summary>Legacy behaviour: slide far off-screen, then destroy.</summary>
        Fall
    }

    /// <summary>
    /// Immutable snapshot describing a single pop. Passed to every pop callback so
    /// subscribers get a complete, allocation-free description of what happened.
    /// </summary>
    public readonly struct PopContext
    {
        /// <summary>World-space position the tile occupied when it popped.</summary>
        public readonly Vector3 worldPosition;
        /// <summary>Board grid coordinate the tile occupied.</summary>
        public readonly Vector2Int boardPosition;
        /// <summary>The item id (>0 normal, &lt;0 obstacle, 0 empty).</summary>
        public readonly int itemId;
        /// <summary>The phase the tile was in when popped.</summary>
        public readonly MatchItem.Phase phase;
        /// <summary>What caused the pop.</summary>
        public readonly PopMethod method;
        /// <summary>Which visual animation was played.</summary>
        public readonly ItemPopAnimation animation;
        /// <summary>Combo multiplier active at pop time.</summary>
        public readonly int combo;

        public PopContext(Vector3 worldPosition, Vector2Int boardPosition, int itemId,
                          MatchItem.Phase phase, PopMethod method, ItemPopAnimation animation, int combo)
        {
            this.worldPosition = worldPosition;
            this.boardPosition = boardPosition;
            this.itemId = itemId;
            this.phase = phase;
            this.method = method;
            this.animation = animation;
            this.combo = combo;
        }

        public override string ToString() =>
            $"Pop[id:{itemId} phase:{phase} via:{method} anim:{animation} combo:{combo} @ {boardPosition}]";
    }
}
