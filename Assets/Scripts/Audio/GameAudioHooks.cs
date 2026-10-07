using System.Collections.Generic;

using UnityEngine;

namespace FruitBlast.Audio
{
    /// <summary>
    /// Turns gameplay events into audio cues. It only listens (<see cref="GameEvents"/>, the tile events on
    /// <see cref="CellSlotItem"/>), so the board engine never needs to know about sound. Every cue is
    /// played through <see cref="Sfx"/>; with no clips in the bank all of this is silent and free.
    /// <para>
    /// Created at start-up, persists across scenes, and does no per-frame work unless a delayed cue is waiting.
    /// </para>
    /// </summary>
    [AddComponentMenu("")]
    public sealed class GameAudioHooks : MonoBehaviour
    {
        public static GameAudioHooks Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("Game Audio Hooks") { hideFlags = HideFlags.DontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<GameAudioHooks>();
        }

        // ── Tuning ──────────────────────────────────────────────────────────────
        const int MovesLowAt = 5;
        const float LandDelay = 0.25f;          // tiles take about this long to drop
        const float ShuffleDelay = 0.6f;        // after the "no more moves" cue
        const float MenuMusicDelay = 3f;        // after the result cue
        const float QuietAfterStart = 1f;       // no board cues while a level or a saved game is being laid out
        const float PourSpacing = 0.16f;        // at most about six pours per second
        const float PassGap = 0.4f;             // fills further apart than this belong to a new pass
        const int MaxPourStep = 10;

        // ── Level state ─────────────────────────────────────────────────────────
        GameData game;
        int prevMoves = -1;
        bool movesLowPlayed, lastChancePlayed, goalDonePlayed, playerMoved;
        float quietUntil;

        int lastLiquid = -1;        // -1: read the value before comparing again
        float lastFillTime = -10f, lastPourTime = -10f;
        int fillStreak;

        // ── Once-per-frame guards ───────────────────────────────────────────────
        int frameLine = -1, frameBomb = -1, frameRainbow = -1, frameBlocker = -1, frameTarget = -1;
        int frameIce = -1, frameStain = -1, frameLineMade = -1, frameBombMade = -1, frameRainbowMade = -1;
        int frameCombo = -1;

        // ── Delayed cues (fixed-size, no allocations) ───────────────────────────
        enum Kind : byte { Sound, Music }
        const int QueueSize = 16;
        readonly string[] queuedId = new string[QueueSize];
        readonly float[] queuedAt = new float[QueueSize];
        readonly Kind[] queuedKind = new Kind[QueueSize];
        int queued;

        bool subscribed;

        // ── Lifecycle ───────────────────────────────────────────────────────────

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        void Start()
        {
            if (Instance != this) return;
            Sfx.PlayMusic(Cue.MusicMenu, 0.5f);
        }

        void OnEnable()
        {
            if (Instance != this || subscribed) return;
            subscribed = true;

            GameEvents.LevelStarted += OnLevelStarted;
            GameEvents.Tick += OnTick;
            GameEvents.GameOver += OnGameOver;
            GameEvents.Cascade += OnCascade;
            GameEvents.BonusRound += OnBonusRound;
            GameEvents.SpecialsCombined += OnSpecialsCombined;
            GameEvents.OverlayHit += OnOverlayHit;
            GameEvents.FloorCleaned += OnFloorCleaned;
            GameEvents.SwapAccepted += OnSwapAccepted;
            GameEvents.SwapRejected += OnSwapRejected;
            GameEvents.BoardRestored += OnBoardRestored;
            GameEvents.BoardResetStarted += OnBoardResetStarted;
            GameEvents.BoardResetFinished += OnBoardResetFinished;
            GameEvents.BeforeGravity += OnBeforeGravity;
            CellSlotItem.AnyPopped += OnAnyPopped;
            CellSlotItem.SpecialFormed += OnSpecialFormed;
            CellSlotItem.SearchLaunched += OnSearchLaunched;
        }

        void OnDisable()
        {
            if (!subscribed) return;
            subscribed = false;

            GameEvents.LevelStarted -= OnLevelStarted;
            GameEvents.Tick -= OnTick;
            GameEvents.GameOver -= OnGameOver;
            GameEvents.Cascade -= OnCascade;
            GameEvents.BonusRound -= OnBonusRound;
            GameEvents.SpecialsCombined -= OnSpecialsCombined;
            GameEvents.OverlayHit -= OnOverlayHit;
            GameEvents.FloorCleaned -= OnFloorCleaned;
            GameEvents.SwapAccepted -= OnSwapAccepted;
            GameEvents.SwapRejected -= OnSwapRejected;
            GameEvents.BoardRestored -= OnBoardRestored;
            GameEvents.BoardResetStarted -= OnBoardResetStarted;
            GameEvents.BoardResetFinished -= OnBoardResetFinished;
            GameEvents.BeforeGravity -= OnBeforeGravity;
            CellSlotItem.AnyPopped -= OnAnyPopped;
            CellSlotItem.SpecialFormed -= OnSpecialFormed;
            CellSlotItem.SearchLaunched -= OnSearchLaunched;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnApplicationQuit()
        {
            // DontSave objects would otherwise outlive play mode in the editor.
            if (Application.isEditor) DestroyImmediate(gameObject);
        }

        void Update()
        {
            if (queued == 0) return;

            float now = Time.unscaledTime;
            for (int i = queued - 1; i >= 0; i--)
            {
                if (now < queuedAt[i]) continue;

                string id = queuedId[i];
                var kind = queuedKind[i];

                // Remove first: playing a cue can schedule another one.
                queued--;
                queuedId[i] = queuedId[queued];
                queuedAt[i] = queuedAt[queued];
                queuedKind[i] = queuedKind[queued];
                queuedId[queued] = null;

                if (kind == Kind.Music) Sfx.PlayMusic(id);
                else Sfx.Play(id);
            }
        }

        // ── Helpers ─────────────────────────────────────────────────────────────

        /// <summary>
        /// True while a level is in progress and the player has used a move: the same rule the legacy audio
        /// uses, so setting up the board (or restoring a saved one) stays quiet.
        /// </summary>
        bool BoardLive => game != null && Time.unscaledTime >= quietUntil && game.MovesLeft < game.data.maxMoves;

        static bool Once(ref int lastFrame)
        {
            int frame = Time.frameCount;
            if (lastFrame == frame) return false;
            lastFrame = frame;
            return true;
        }

        void Schedule(string id, float delay, Kind kind = Kind.Sound, bool unique = true)
        {
            if (unique)
            {
                for (int i = 0; i < queued; i++)
                    if (queuedKind[i] == kind && queuedId[i] == id) return;
            }
            if (queued >= QueueSize) return;

            queuedId[queued] = id;
            queuedAt[queued] = Time.unscaledTime + delay;
            queuedKind[queued] = kind;
            queued++;
        }

        void ClearScheduled()
        {
            for (int i = 0; i < queued; i++) queuedId[i] = null;
            queued = 0;
        }

        // ── Level flow ──────────────────────────────────────────────────────────

        void OnLevelStarted(GameData g)
        {
            game = g;
            prevMoves = -1;
            movesLowPlayed = lastChancePlayed = goalDonePlayed = playerMoved = false;
            lastLiquid = -1;
            fillStreak = 0;
            quietUntil = Time.unscaledTime + QuietAfterStart;

            ClearScheduled();
            Sfx.Play(Cue.LevelStart);
            Sfx.PlayMusic(Cue.MusicLevel);
        }

        void OnTick(GameData g)
        {
            game = g;
            int moves = g.MovesLeft;
            bool complete = g.IsObjectiveComplete();

            if (prevMoves < 0)
            {
                // First tick of a level: take the starting values without announcing them.
                goalDonePlayed = complete;
            }
            else
            {
                if (!movesLowPlayed && prevMoves > MovesLowAt && moves <= MovesLowAt && moves > 1)
                {
                    movesLowPlayed = true;
                    Sfx.Play(Cue.LevelMovesLow);
                }
                if (!lastChancePlayed && prevMoves > 1 && moves == 1)
                {
                    lastChancePlayed = true;
                    Sfx.Play(Cue.LevelLastChance);
                }
                if (!goalDonePlayed && complete)
                {
                    goalDonePlayed = true;
                    Sfx.Play(Cue.LevelGoalDone);
                    if (g.data.mode == GameMode.Liquid) Sfx.Play(Cue.LiquidFillDone);
                }
            }
            prevMoves = moves;

            if (g.data.mode == GameMode.Liquid) WatchLiquid(g.ObjectiveCurrent());
        }

        void OnGameOver(GameOverInfo info)
        {
            ClearScheduled();
            Sfx.StopMusic(0.6f);
            if (!info.fromExpiredResume) Sfx.Play(info.won ? Cue.LevelWin : Cue.LevelLose);
            Schedule(Cue.MusicMenu, MenuMusicDelay, Kind.Music);
        }

        void OnBonusRound()
        {
            Sfx.Play(Cue.LevelBonusRound);
            Sfx.PlayMusic(Cue.MusicBonus);
        }

        void OnBoardRestored()
        {
            quietUntil = Time.unscaledTime + QuietAfterStart;
            prevMoves = -1;
            lastLiquid = -1;
        }

        // ── Liquid (follows the objective counter, which counts filled cells) ──

        void WatchLiquid(int filled)
        {
            if (lastLiquid < 0 || filled < lastLiquid) { lastLiquid = filled; return; }
            if (filled == lastLiquid) return;

            int added = filled - lastLiquid;
            lastLiquid = filled;
            if (!playerMoved) return;       // the seed cell at level start is silent

            float now = Time.unscaledTime;
            if (now - lastFillTime > PassGap)
            {
                fillStreak = 0;
                Sfx.Play(Cue.LiquidSplash);
            }
            lastFillTime = now;
            fillStreak += added;

            if (now - lastPourTime >= PourSpacing)
            {
                lastPourTime = now;
                Sfx.Play(Cue.LiquidPour, Mathf.Min(fillStreak, MaxPourStep));
            }
        }

        // ── Swaps ───────────────────────────────────────────────────────────────

        void OnSwapAccepted(Vector2Int from, Vector2Int to)
        {
            playerMoved = true;
            Sfx.Play(Cue.BoardSwap);
        }

        void OnSwapRejected(Vector2Int from, Vector2Int to) => Sfx.Play(Cue.BoardSwapFail);

        // ── Matching ────────────────────────────────────────────────────────────

        void OnCascade(CascadeInfo info)
        {
            if (!BoardLive) return;

            if (info.combo >= 2)
            {
                Sfx.Play(Cue.BoardCascade, info.combo - 1);
            }
            else
            {
                float scale = Mathf.Clamp(0.7f + info.popped * 0.05f, 0.7f, 1f);
                Sfx.Play(Cue.BoardMatch, 0, scale);
            }
        }

        void OnAnyPopped(PopContext ctx)
        {
            if (ctx.method == PopMethod.Forced || ctx.method == PopMethod.Washed) return;
            if (!BoardLive) return;

            switch (ctx.phase)
            {
                case MatchItem.Phase.horizontalStriped:
                case MatchItem.Phase.verticalStriped:
                    if (Once(ref frameLine)) Sfx.Play(Farm(Cue.BoardSeamUnzip, Cue.BoardLineBlast));
                    break;
                case MatchItem.Phase.bomb:
                    if (Once(ref frameBomb)) Sfx.Play(Farm(Cue.BoardJarPop, Cue.BoardBomb));
                    break;
                case MatchItem.Phase.colorbomb:
                    if (Once(ref frameRainbow)) Sfx.Play(Farm(Cue.BoardBasket, Cue.BoardRainbow));
                    break;
                case MatchItem.Phase.target:
                    if (Once(ref frameTarget)) Sfx.Play(Cue.BoardTargetCollect);
                    break;
                case MatchItem.Phase.locked:
                case MatchItem.Phase.breakable_1:
                case MatchItem.Phase.breakable_2:
                case MatchItem.Phase.breakable_3:
                    if (Once(ref frameBlocker)) Sfx.Play(Cue.BoardBlockerBreak);
                    break;
            }
        }

        void OnSearchLaunched(CellSlotItem item, Vector3 destination)
        {
            if (BoardLive && Once(ref frameRainbow)) Sfx.Play(Farm(Cue.BoardBee, Cue.BoardRainbow));
        }

        /// <summary>The farm special's own cue when the bank has a clip for it, else the older generic one.</summary>
        static string Farm(string farm, string fallback) => Sfx.Has(farm) ? farm : fallback;

        void OnSpecialFormed(CellSlotItem item)
        {
            if (item == null || item.slot == null || !BoardLive) return;

            switch (item.slot.phase)
            {
                case MatchItem.Phase.horizontalStriped:
                case MatchItem.Phase.verticalStriped:
                    if (Once(ref frameLineMade)) Sfx.Play(Cue.BoardLineCreated);
                    break;
                case MatchItem.Phase.bomb:
                    if (Once(ref frameBombMade)) Sfx.Play(Cue.BoardBombCreated);
                    break;
                case MatchItem.Phase.colorbomb:
                case MatchItem.Phase.search:
                    if (Once(ref frameRainbowMade)) Sfx.Play(Cue.BoardRainbowCreated);
                    break;
            }
        }

        void OnSpecialsCombined(Vector2Int a, Vector2Int b)
        {
            if (Once(ref frameCombo)) Sfx.Play(Cue.BoardComboSpecial);
        }

        void OnBeforeGravity(IReadOnlyList<Vector2Int> popped)
        {
            if (popped != null && popped.Count > 0 && BoardLive) Schedule(Cue.BoardLand, LandDelay);
        }

        // ── Blockers ────────────────────────────────────────────────────────────

        void OnOverlayHit(Vector2Int pos, OverlayKind kind, int left)
        {
            if (!BoardLive) return;

            if (kind == OverlayKind.Ice)
            {
                if (Once(ref frameIce)) Sfx.Play(Cue.BoardIceCrack);
            }
            else if (kind == OverlayKind.Chain)
            {
                if (Once(ref frameBlocker)) Sfx.Play(Cue.BoardBlockerBreak);
            }
        }

        void OnFloorCleaned(Vector2Int pos, int left)
        {
            if (BoardLive && Once(ref frameStain)) Sfx.Play(Cue.BoardStainClean);
        }

        // ── No moves ────────────────────────────────────────────────────────────

        void OnBoardResetStarted()
        {
            Sfx.Play(Cue.BoardNoMoves);
            Schedule(Cue.BoardShuffle, ShuffleDelay);
        }

        void OnBoardResetFinished(BoardResetKind kind) => Sfx.Play(Cue.BoardReset);
    }
}
