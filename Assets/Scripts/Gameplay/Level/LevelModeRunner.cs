using System;
using System.Collections.Generic;

using UnityEngine;

namespace FruitBlast
{
    /// <summary>
    /// Scene-level orchestrator for game modes and modifiers. Drop one in the gameplay scene (or let
    /// <see cref="ModeRunnerBootstrap"/> add one). It watches <see cref="MatchBoard"/>'s state and,
    /// when a level starts: initialises the Freedom/Liquid systems for the active mode, and runs the
    /// gravity-shift modifier (timer and/or item-clear triggered) if enabled. Pausing keeps the level's
    /// systems; they end when the level does.
    /// <para>
    /// Freedom listens to <see cref="CellSlotItem.AnyPopped"/>; liquid fills from
    /// <see cref="GameEvents.BeforeGravity"/>. No board-engine internals are touched.
    /// </para>
    /// </summary>
    public class LevelModeRunner : MonoBehaviour
    {
        // Default gravity rotation when a level supplies no explicit sequence.
        static readonly LevelInfo.Gravity[] DefaultRing =
        {
            LevelInfo.Gravity.down, LevelInfo.Gravity.left,
            LevelInfo.Gravity.up, LevelInfo.Gravity.right
        };

        /// <summary>
        /// The runner in use. Find* calls skip runtime-created (DontSave) objects, so systems that need
        /// the runner (the liquid renderer binder, save/resume) read it from here.
        /// </summary>
        public static LevelModeRunner Instance { get; private set; }

        GameData.GameState lastState = GameData.GameState.none;
        bool active;
        bool subscribed;

        FreedomLockSystem freedom;
        LiquidSystem liquid;

        /// <summary>
        /// The Liquid-mode system for the running level, or null when no liquid level is active.
        /// Read-only seam for a separate liquid <i>renderer</i> to bind to — the renderer should
        /// consume this (or <see cref="LiquidReady"/>/<see cref="LiquidEnded"/>) without touching
        /// the fill logic.
        /// </summary>
        public LiquidSystem ActiveLiquid { get; private set; }

        /// <summary>
        /// Raised when a Liquid level initialises.  Carries the active system, the board size
        /// in cells, and the level's gravity direction — everything a renderer needs to bind.
        /// </summary>
        public event Action<LiquidSystem, Vector2Int, LevelInfo.Gravity> LiquidReady;

        /// <summary>Raised when a Liquid level ends/tears down so renderers can unbind and clear.</summary>
        public event Action LiquidEnded;

        /// <summary>Raised after the gravity-shift modifier turned gravity (the new direction).</summary>
        public event Action<LevelInfo.Gravity> GravityShifted;

        // Saved liquid cells that arrived before the level's liquid system existed (see RestoreLiquid).
        List<Vector2Int> pendingLiquid;

        float gravityTimer;
        int gravityRingIndex;

        void OnEnable() => Instance = this;

        void OnDisable()
        {
            End();
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            var mb = MatchBoard.Instance;
            var info = mb != null ? mb._info : null;
            var state = info?.state ?? GameData.GameState.none;

            if (state != lastState)
            {
                switch (state)
                {
                    case GameData.GameState.running:
                        // coming back from a pause keeps the level's systems (no re-seeding)
                        if (!active && liquid == null) Begin(info);
                        break;
                    case GameData.GameState.paused:
                        break;
                    case GameData.GameState.target_reached:
                    case GameData.GameState.using_last_moves:
                        // the level is won: modifiers and Freedom stop, the liquid keeps flowing
                        // through the bonus round so it doesn't vanish the moment the goal is met
                        Suspend();
                        break;
                    default:
                        if (active || liquid != null) End();
                        break;
                }
                lastState = state;
            }

            if (active && state == GameData.GameState.running)
                Tick(info);
        }

        /// <summary>
        /// Puts a saved liquid back onto the running level (resume). If the level's liquid system is not
        /// up yet the cells wait for it. Does nothing when no runner exists.
        /// </summary>
        public static void RestoreLiquid(List<Vector2Int> cells)
        {
            if (Instance != null) Instance.ApplyLiquidRestore(cells);
        }

        void ApplyLiquidRestore(List<Vector2Int> cells)
        {
            if (liquid != null) liquid.Restore(cells);
            else pendingLiquid = cells;
        }

        // ── Level start / stop ──────────────────────────────────────────────────
        void Begin(GameData info)
        {
            active = true;
            gravityTimer = 0f;
            gravityRingIndex = 0;

            switch (info.data.mode)
            {
                case GameMode.Freedom:
                    {
                        freedom = new FreedomLockSystem(info);
                        freedom.Initialize(info.data.freedomReleaseAmount, info.data.freedomLockLevels);
                        break;
                    }
                case GameMode.Liquid:
                    {
                        liquid = new LiquidSystem(info);
                        if (pendingLiquid != null)
                        {
                            liquid.Restore(pendingLiquid);
                            pendingLiquid = null;
                        }
                        else
                        {
                            liquid.Initialize(info.data.liquidSources);
                        }
                        ActiveLiquid = liquid;
                        LiquidReady?.Invoke(liquid, info.data.boardInfo.Size, info.data.gravity);
                        break;
                    }
            }

            Subscribe();
        }

        // The level is won: stop Freedom and the gravity modifier, keep the liquid (and its hook) alive.
        void Suspend()
        {
            active = false;
            freedom = null;
        }

        void End()
        {
            Unsubscribe();
            active = false;
            freedom = null;
            pendingLiquid = null;

            if (liquid != null)
            {
                liquid = null;
                ActiveLiquid = null;
                LiquidEnded?.Invoke();
            }
        }

        // ── Per-frame ──────────────────────────────────────────────────────────
        void Tick(GameData info)
        {
            if (info.data.gravityShiftEnabled && info.data.gravityShiftInterval > 0f)
            {
                gravityTimer += Time.deltaTime;
                if (gravityTimer >= info.data.gravityShiftInterval)
                {
                    gravityTimer = 0f;
                    ShiftGravity(info);
                }
            }
        }

        // ── Event routing ────────────────────────────────────────────────────────
        void OnAnyPop(PopContext ctx)
        {
            var info = MatchBoard.Instance != null ? MatchBoard.Instance._info : null;
            if (info == null || !active) return;

            freedom?.OnAnyPop(ctx);

            if (info.data.gravityShiftEnabled
                && info.data.gravityShiftTriggerItem != -1
                && ctx.itemId == info.data.gravityShiftTriggerItem)
            {
                ShiftGravity(info);
            }
        }

        void OnBeforeGravity(IReadOnlyList<Vector2Int> poppedThisPass)
        {
            liquid?.OnBeforeGravity(poppedThisPass);
        }

        void Subscribe()
        {
            if (subscribed) return;
            CellSlotItem.AnyPopped += OnAnyPop;
            GameEvents.BeforeGravity += OnBeforeGravity;
            subscribed = true;
        }

        void Unsubscribe()
        {
            if (!subscribed) return;
            CellSlotItem.AnyPopped -= OnAnyPop;
            GameEvents.BeforeGravity -= OnBeforeGravity;
            subscribed = false;
        }

        // ── Gravity shifting ─────────────────────────────────────────────────────
        /// <summary>
        /// Advances gravity to the next direction (using the level's sequence if provided,
        /// otherwise a default ring) and applies it.
        /// </summary>
        void ShiftGravity(GameData info)
        {
            var seq = info.data.gravityShiftSequence;
            LevelInfo.Gravity next;
            if (seq != null && seq.Count > 0)
            {
                gravityRingIndex = (gravityRingIndex + 1) % seq.Count;
                next = seq[gravityRingIndex];
            }
            else
            {
                gravityRingIndex = (gravityRingIndex + 1) % DefaultRing.Length;
                next = DefaultRing[gravityRingIndex];
            }

            info.data.gravity = next;
            GravityShifted?.Invoke(next);

            // Re-flow right away (a no-op while a cascade is still resolving: that cascade's own
            // gravity pass already uses the new direction).
            if (MatchBoard.Instance != null) MatchBoard.Instance.ApplyGravityNow();
        }
    }
}