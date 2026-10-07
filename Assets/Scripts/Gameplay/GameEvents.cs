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
        /// <summary>
        /// A cascade pass resolved: how many pieces popped, the score it earned and where.
        /// Drives combo words and score popups.
        /// </summary>
        public static event Action<CascadeInfo> Cascade;
        /// <summary>A move's cascades are over: the highest <see cref="CascadeInfo.combo"/> it reached.</summary>
        public static event Action<int> ChainEnded;
        /// <summary>The level was won and the leftover moves are being spent as specials.</summary>
        public static event Action BonusRound;
        /// <summary>Two specials were swapped into each other (board positions of both).</summary>
        public static event Action<Vector2Int, Vector2Int> SpecialsCombined;
        /// <summary>Ice or a chain around a fruit took a hit (position, kind, layers left).</summary>
        public static event Action<Vector2Int, OverlayKind, int> OverlayHit;
        /// <summary>A juice stain lost a layer (position, layers left).</summary>
        public static event Action<Vector2Int, int> FloorCleaned;
        /// <summary>Jam spread from one cell onto the fruit in another.</summary>
        public static event Action<Vector2Int, Vector2Int> JamSpread;
        /// <summary>Streams carried fruit along this turn.</summary>
        public static event Action StreamsFlowed;
        /// <summary>A stream washed a fruit off the board (from cell, towards cell).</summary>
        public static event Action<Vector2Int, Vector2Int> PieceWashed;
        /// <summary>A player swap was accepted (from, to).</summary>
        public static event Action<Vector2Int, Vector2Int> SwapAccepted;
        /// <summary>A player swap was rejected (from, to).</summary>
        public static event Action<Vector2Int, Vector2Int> SwapRejected;
        /// <summary>A saved game was stamped back onto the board: rebuild anything drawn from tile state.</summary>
        public static event Action BoardRestored;
        public static void RaiseBoardRestored() => BoardRestored?.Invoke();
        /// <summary>
        /// The board settled with no possible swap and is about to be reset. Show the
        /// "no more moves" banner and play the cue here; the reset follows after a short beat.
        /// </summary>
        public static event Action BoardResetStarted;
        /// <summary>The reset finished and the pieces are back in place (the kind that actually ran).</summary>
        public static event Action<BoardResetKind> BoardResetFinished;
        public static void RaiseBoardResetStarted() => BoardResetStarted?.Invoke();
        public static void RaiseBoardResetFinished(BoardResetKind kind) => BoardResetFinished?.Invoke(kind);

        public static void RaiseLevelStarted(GameData g) => LevelStarted?.Invoke(g);
        public static void RaiseTick(GameData g) => Tick?.Invoke(g);
        public static void RaiseStateChanged(GameData.GameState s) => StateChanged?.Invoke(s);
        public static void RaiseBeforeGravity(IReadOnlyList<Vector2Int> popped) => BeforeGravity?.Invoke(popped);
        public static void RaiseGameOver(GameOverInfo info) => GameOver?.Invoke(info);
        public static void RaiseCascade(CascadeInfo info) => Cascade?.Invoke(info);
        public static void RaiseChainEnded(int combo) => ChainEnded?.Invoke(combo);
        public static void RaiseBonusRound() => BonusRound?.Invoke();
        public static void RaiseSpecialsCombined(Vector2Int a, Vector2Int b) => SpecialsCombined?.Invoke(a, b);
        public static void RaiseOverlayHit(Vector2Int p, OverlayKind kind, int left) => OverlayHit?.Invoke(p, kind, left);
        public static void RaiseFloorCleaned(Vector2Int p, int left) => FloorCleaned?.Invoke(p, left);
        public static void RaiseJamSpread(Vector2Int from, Vector2Int to) => JamSpread?.Invoke(from, to);
        public static void RaiseStreamsFlowed() => StreamsFlowed?.Invoke();
        public static void RaisePieceWashed(Vector2Int from, Vector2Int to) => PieceWashed?.Invoke(from, to);
        public static void RaiseSwapAccepted(Vector2Int a, Vector2Int b) => SwapAccepted?.Invoke(a, b);
        public static void RaiseSwapRejected(Vector2Int a, Vector2Int b) => SwapRejected?.Invoke(a, b);
    }

    /// <summary>How a board with no possible swap was fixed.</summary>
    public enum BoardResetKind
    {
        /// <summary>The same pieces were moved to new cells.</summary>
        Shuffle,
        /// <summary>No arrangement of the pieces had a move, so fresh fruit replaced them.</summary>
        Refill
    }

    /// <summary>One resolved cascade pass.</summary>
    public readonly struct CascadeInfo
    {
        /// <summary>1 for the player's own match, 2+ for chain reactions.</summary>
        public readonly int combo;
        /// <summary>Pieces popped in this pass.</summary>
        public readonly int popped;
        /// <summary>Score gained in this pass.</summary>
        public readonly int scoreGained;
        /// <summary>Mean board position (grid units) of the popped pieces.</summary>
        public readonly Vector2 centroid;
        /// <summary>Most common item id among the popped pieces (0 if none).</summary>
        public readonly int dominantId;

        public CascadeInfo(int combo, int popped, int scoreGained, Vector2 centroid, int dominantId)
        {
            this.combo = combo;
            this.popped = popped;
            this.scoreGained = scoreGained;
            this.centroid = centroid;
            this.dominantId = dominantId;
        }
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