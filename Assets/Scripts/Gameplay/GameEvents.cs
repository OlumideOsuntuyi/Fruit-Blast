using System;
using System.Collections.Generic;

using UnityEngine;

namespace FruitBlast
{
    /// <summary>
    /// Lightweight broadcast hub that decouples the board engine from the HUD/result/loading
    /// panels and the mode systems. The engine raises; panels and systems listen. This is what
    /// lets the UI live in its own MonoBehaviours instead of inside <c>MatchBoard.UIElements</c>.
    /// </summary>
    public static class GameEvents
    {
        /// <summary>A level finished loading and is about to play. Bind/show the HUD here.</summary>
        public static event Action<GameData> LevelStarted;
        /// <summary>Per-frame snapshot while running. HUD refreshes from this.</summary>
        public static event Action<GameData> Tick;
        /// <summary>The game state changed (running, paused, quit, …).</summary>
        public static event Action<GameData.GameState> StateChanged;
        /// <summary>
        /// Raised after a cascade's pops are applied but before gravity runs, with the
        /// positions cleared this pass. Liquid mode fills empties/popped cells here.
        /// </summary>
        public static event Action<IReadOnlyList<Vector2Int>> BeforeGravity;
        /// <summary>The level ended. Show the result panel from this.</summary>
        public static event Action<GameOverInfo> GameOver;

        public static void RaiseLevelStarted(GameData g) => LevelStarted?.Invoke(g);
        public static void RaiseTick(GameData g) => Tick?.Invoke(g);
        public static void RaiseStateChanged(GameData.GameState s) => StateChanged?.Invoke(s);
        public static void RaiseBeforeGravity(IReadOnlyList<Vector2Int> popped) => BeforeGravity?.Invoke(popped);
        public static void RaiseGameOver(GameOverInfo info) => GameOver?.Invoke(info);
    }

    /// <summary>Immutable result of a finished level.</summary>
    public readonly struct GameOverInfo
    {
        public readonly bool won;
        public readonly int level;
        public readonly int score;
        public readonly int targetScore;
        public readonly int stars;
        /// <summary>True when shown because a timed game was resumed (which is not allowed).</summary>
        public readonly bool fromExpiredResume;

        public GameOverInfo(bool won, int level, int score, int targetScore, int stars, bool fromExpiredResume = false)
        {
            this.won = won;
            this.level = level;
            this.score = score;
            this.targetScore = targetScore;
            this.stars = stars;
            this.fromExpiredResume = fromExpiredResume;
        }
    }
}