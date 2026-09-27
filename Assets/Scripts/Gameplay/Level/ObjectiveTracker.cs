using UnityEngine;

namespace FruitBlast
{
    /// <summary>
    /// Evaluates the active level's win condition. Target/Pieces read straight from
    /// <see cref="GameData"/> (so they behave exactly as before); Freedom/Liquid keep their
    /// own counters that the mode systems push into via <see cref="NotifySpecialReleased"/>
    /// and <see cref="NotifySlotFilled"/>.
    /// </summary>
    public class ObjectiveTracker
    {
        readonly GameData game;
        LevelInfo Level => game.data;

        int specialsReleased;
        int slotsFilled;
        int iceCleared, chainsCleared, stainsCleared, blockersCleared;

        /// <summary>Freedom mode: number of locked specials released so far.</summary>
        public int SpecialsReleased => specialsReleased;
        /// <summary>Liquid mode: number of slots filled so far.</summary>
        public int SlotsFilled => slotsFilled;
        /// <summary>Tile objectives: ice blocks fully thawed, chains fully broken, stains washed, blockers cleared.</summary>
        public int IceCleared => iceCleared;
        public int ChainsCleared => chainsCleared;
        public int StainsCleared => stainsCleared;
        public int BlockersCleared => blockersCleared;

        public ObjectiveTracker(GameData game) => this.game = game;

        /// <summary>Freedom mode hook: report that one (or more) locked specials reached 0-lock.</summary>
        public void NotifySpecialReleased(int count = 1) => specialsReleased += Mathf.Max(0, count);

        /// <summary>Liquid mode hook: report that one (or more) slots were filled by liquid.</summary>
        public void NotifySlotFilled(int count = 1) => slotsFilled += Mathf.Max(0, count);

        /// <summary>A frozen fruit was completely thawed.</summary>
        public void NotifyIceCleared() => iceCleared++;
        /// <summary>A chained fruit was completely freed.</summary>
        public void NotifyChainCleared() => chainsCleared++;
        /// <summary>A juice stain was completely washed away.</summary>
        public void NotifyStainCleared() => stainsCleared++;
        /// <summary>A blocker was destroyed.</summary>
        public void NotifyBlockerCleared() => blockersCleared++;

        int extraGoal;
        /// <summary>Jam spread onto a fruit: in Demolish mode that blocker has to be cleared too.</summary>
        public void NotifyBlockerSpawned()
        {
            if (Level.mode == GameMode.Demolish) extraGoal++;
        }

        /// <summary>Restores Freedom/Liquid counters when resuming a saved game.</summary>
        public void Restore(int released, int filled)
        {
            specialsReleased = Mathf.Max(0, released);
            slotsFilled = Mathf.Max(0, filled);
        }

        /// <summary>Restores the tile-objective counters when resuming a saved game.</summary>
        public void RestoreTiles(int ice, int chains, int stains, int blockers)
        {
            iceCleared = Mathf.Max(0, ice);
            chainsCleared = Mathf.Max(0, chains);
            stainsCleared = Mathf.Max(0, stains);
            blockersCleared = Mathf.Max(0, blockers);
        }

        /// <summary>Current progress value in the active mode's units.</summary>
        public int Current => Level.mode switch
        {
            GameMode.Target => game.CurrentScore,
            GameMode.Pieces => game.Popped(),
            GameMode.Freedom => specialsReleased,
            GameMode.Liquid => slotsFilled,
            GameMode.Thaw => iceCleared,
            GameMode.Unchain => chainsCleared,
            GameMode.Clean => stainsCleared,
            GameMode.Demolish => blockersCleared,
            _ => game.Popped()
        };

        /// <summary>Goal value in the active mode's units.</summary>
        public int Goal => Level.ObjectiveGoal() + extraGoal;

        /// <summary>Extra goal added during play (jam that spread in Demolish mode). Saved for resume.</summary>
        public int ExtraGoal { get => extraGoal; set => extraGoal = Mathf.Max(0, value); }

        /// <summary>True once the level's objective is satisfied.</summary>
        public bool IsComplete => Goal > 0 && Current >= Goal;

        /// <summary>Objective completion as 0..1, clamped.</summary>
        public float Progress => Goal <= 0 ? 0f : Mathf.Clamp01((float)Current / Goal);

        /// <summary>HUD-ready "current / goal" (or score) text.</summary>
        public string Text => Level.mode == GameMode.Target
            ? $"{MegaUtils.AbbreviateNumber(Current)} / {MegaUtils.AbbreviateNumber(Goal)}"
            : $"{Current} / {Goal}";
    }
}
