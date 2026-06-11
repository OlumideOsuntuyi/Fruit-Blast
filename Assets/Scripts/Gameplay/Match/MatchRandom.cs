using UnityEngine;

namespace FruitBlast
{
    /// <summary>
    /// Helper for reproducible boards. When a level opts into a seed, call <see cref="Apply"/>
    /// just before the board is built so every <c>Random</c>/<c>.Randomise()</c> call that
    /// follows is deterministic and the layout repeats exactly. Capture the chosen seed with
    /// <see cref="NewSeed"/> when you want a one-off board you can still reproduce later.
    /// </summary>
    public static class MatchRandom
    {
        /// <summary>Seeds Unity's RNG so the upcoming board build is reproducible.</summary>
        public static void Apply(int seed) => Random.InitState(seed);

        /// <summary>Generates a fresh seed (e.g. to record alongside a saved game).</summary>
        public static int NewSeed() => System.Environment.TickCount ^ Random.Range(int.MinValue, int.MaxValue);

        /// <summary>
        /// Applies the level's seed if it opted in; otherwise generates, applies and returns a
        /// fresh seed so the produced board can still be reproduced (e.g. stored in a save).
        /// </summary>
        public static int Resolve(LevelInfo level)
        {
            if (level.useSeed)
            {
                Apply(level.seed);
                return level.seed;
            }
            int seed = NewSeed();
            Apply(seed);
            return seed;
        }
    }
}