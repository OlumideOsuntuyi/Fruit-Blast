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

        /// <summary>Freedom mode: number of locked specials released so far.</summary>
        public int SpecialsReleased => specialsReleased;
        /// <summary>Liquid mode: number of slots filled so far.</summary>
        public int SlotsFilled => slotsFilled;

        public ObjectiveTracker(GameData game) => this.game = game;

        /// <summary>Freedom mode hook: report that one (or more) locked specials reached 0-lock.</summary>
        public void NotifySpecialReleased(int count = 1) => specialsReleased += Mathf.Max(0, count);

        /// <summary>Liquid mode hook: report that one (or more) slots were filled by liquid.</summary>
        public void NotifySlotFilled(int count = 1) => slotsFilled += Mathf.Max(0, count);

        /// <summary>Restores Freedom/Liquid counters when resuming a saved game.</summary>
        public void Restore(int released, int filled)
        {
            specialsReleased = Mathf.Max(0, released);
            slotsFilled = Mathf.Max(0, filled);
        }

        /// <summary>Current progress value in the active mode's units.</summary>
        public int Current => Level.mode switch
        {
            GameMode.Target => game.CurrentScore,
            GameMode.Pieces => game.Popped(),
            GameMode.Freedom => specialsReleased,
            GameMode.Liquid => slotsFilled,
            _ => game.Popped()
        };

        /// <summary>Goal value in the active mode's units.</summary>
        public int Goal => Level.ObjectiveGoal();

        /// <summary>True once the level's objective is satisfied.</summary>
        public bool IsComplete => Goal > 0 && Current >= Goal;

        /// <summary>Objective completion as 0..1, clamped.</summary>
        public float Progress => Goal <= 0 ? 0f : Mathf.Clamp01((float)Current / Goal);

        /// <summary>HUD-ready "current / goal" (or score) text.</summary>
        public string Text => Level.mode == GameMode.Target
            ? $"{Current:N0} / {Goal:N0}"
            : $"{Current} / {Goal}";
    }
}
