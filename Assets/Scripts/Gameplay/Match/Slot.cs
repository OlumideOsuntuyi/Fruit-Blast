using System;
using UnityEngine;

namespace FruitBlast
{
    [System.Serializable]
    public class Slot : ICloneable
    {
        public int id;
        public MatchItem.Phase phase = MatchItem.Phase.normal;
        public MatchItem item => Gameplay.items[id];
        public MatchItem.PhaseDetails details => id == 0 ? new()
        {
            phase = MatchItem.Phase.normal
        } : item.GetDetails(phase);
        public Vector2Int pos;
        public bool justMadeSpecial = false;
        public int producedSpecial = -1;
        public bool canDisplace => (id > 0);
        public bool canPop => (id > 0) || (id is -1 && brokenTimes == 2);
        public int brokenTimes = 0;
        public int lastBrokenAtMove;

        /// <summary>
        /// Freedom-mode lock level. While &gt; 0 and <see cref="phase"/> is
        /// <see cref="MatchItem.Phase.locked"/>, the tile is a locked special; each adjacent
        /// break drops this by 1, and at 0 it is released.
        /// </summary>
        public int lockLevel = 0;

        /// <summary><see cref="OverlayKind"/> wrapped around this fruit (ice / chain).</summary>
        public int overlay;
        /// <summary>Layers of <see cref="overlay"/> left. 0 = free.</summary>
        public int overlayHp;

        /// <summary>Frozen in ice: can't move or match until the ice is gone.</summary>
        public bool IsFrozen => overlay == (int)OverlayKind.Ice && overlayHp > 0;
        /// <summary>Held by chains: can't move, but can still match.</summary>
        public bool IsChained => overlay == (int)OverlayKind.Chain && overlayHp > 0;
        public bool HasOverlay => overlay != 0 && overlayHp > 0;
        /// <summary>Can this fruit be swapped, fall, shuffle or ride a stream?</summary>
        public bool IsMovable => id > 0 && !HasOverlay;
        /// <summary>Can this fruit take part in a colour match? (Not while frozen, or locked in Freedom mode.)</summary>
        public bool CanMatch => id > 0 && !IsFrozen && !IsFreedomLocked;

        public CellSlotItem display => MatchBoard.Instance.board.boardItems[pos.x, pos.y];

        public Slot(int id, MatchItem.Phase phase, Vector2Int pos)
        {
            this.id = id;
            this.phase = phase;
            this.pos = pos;
            justMadeSpecial = false;
            producedSpecial = -1;
            if (id == -1)
            {
                brokenTimes = Mathf.Abs(id) + 1;
            }
        }

        public bool IsNormal() => id > 0;

        public bool IsObstacle() => MatchBoard.breakablePhases.Contains(phase);

        public bool IsBreakable() => MatchBoard.breakablePhases.Contains(phase);

        /// <summary>True when this tile is a freedom special that hasn't been released yet.</summary>
        public bool IsFreedomLocked => phase is MatchItem.Phase.locked && lockLevel > 0;

        /// <summary>
        /// Chips one layer off an obstacle. <paramref name="fromSpecial"/> marks hits from striped,
        /// bomb or fish specials — the only thing that can crack stone.
        /// </summary>
        /// <summary>Raised when an obstacle takes a hit: the slot, and true when that was its last layer.</summary>
        public static event System.Action<Slot, bool> ObstacleHit;

        public void Break(bool fromSpecial = false)
        {
            if (!fromSpecial && ObstacleRules.NeedsSpecial(id)) return;
            if (IsBreakable() && lastBrokenAtMove != MatchBoard.Instance._info.MovesLeft)
            {
                lastBrokenAtMove = MatchBoard.Instance._info.MovesLeft;
                if (phase is MatchItem.Phase.breakable_1)
                {
                    MatchBoard.Instance.queuedPops.Add(pos);
                    ObstacleHit?.Invoke(this, true);
                }
                else
                {
                    phase = phase is MatchItem.Phase.breakable_3 ? MatchItem.Phase.breakable_2 : phase is MatchItem.Phase.breakable_2 ? MatchItem.Phase.breakable_1 : MatchItem.Phase.breakable_1;
                    if (display)
                    {
                        display.Set(this);
                    }
                    ObstacleHit?.Invoke(this, false);
                }
            }
        }

        public object Clone()
        {
            return new Slot(id, phase, pos)
            {
                justMadeSpecial = justMadeSpecial,
                producedSpecial = producedSpecial,
                brokenTimes = brokenTimes,
                lockLevel = lockLevel,
                lastBrokenAtMove = lastBrokenAtMove,
                overlay = overlay,
                overlayHp = overlayHp
            };
        }

        public string Log() => $"ID: {id} - Phase: {phase} - Position: {pos} - Lock: {lockLevel} - Overlay: {(OverlayKind)overlay}x{overlayHp}";
    }
}
