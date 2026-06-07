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
        public Match display => MatchBoard.Instance.board.boardItems[pos.x, pos.y];
        public Slot(int id, MatchItem.Phase phase, Vector2Int pos)
        {
            this.id = id;
            this.phase = phase;
            this.pos = pos;
            justMadeSpecial = false;
            producedSpecial = -1;
            if(id == -1)
            {
                brokenTimes = Mathf.Abs(id) + 1;
            }
        }
        public bool IsNormal()
        {
            return id > 0;
        }
        public bool IsObstacle()
        {
            return MatchBoard.breakablePhases.Contains(phase);
        }
        public bool IsBreakable()
        {
            return MatchBoard.breakablePhases.Contains(phase);
        }
        public void Break()
        {
            if(IsBreakable() && lastBrokenAtMove != MatchBoard.Instance._info.MovesLeft)
            {
                lastBrokenAtMove = MatchBoard.Instance._info.MovesLeft;
                if (phase is MatchItem.Phase.breakable_1)
                {
                    MatchBoard.Instance.queuedPops.Add(pos);
                }
                else
                {
                    phase = phase is MatchItem.Phase.breakable_3 ? MatchItem.Phase.breakable_2 : phase is MatchItem.Phase.breakable_2 ? MatchItem.Phase.breakable_1 : MatchItem.Phase.breakable_1;
                    if (display)
                    {
                        display.Set(this);
                    }
                }
            }
        }
        public object Clone()
        {
            return new Slot(id, phase, pos)
            {
                justMadeSpecial = justMadeSpecial,
                producedSpecial = producedSpecial,
                brokenTimes = brokenTimes
            };
        }
        public string Log()
        {
            return $"ID: {id} - Phase: {phase} - Position: {pos}";
        }
    }
}