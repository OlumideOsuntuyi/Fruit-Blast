using System;
using System.Collections.Generic;

using UnityEngine;

namespace FruitBlast
{
    /// <summary>
    /// Scene-level orchestrator for game modes and modifiers. Drop one in the gameplay scene.
    /// It watches <see cref="MatchBoard"/>'s state and, when a level starts: initialises the
    /// Freedom/Liquid systems for the active mode, and runs the gravity-shift modifier
    /// (timer and/or item-clear triggered) if enabled.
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

        float gravityTimer;
        int gravityRingIndex;

        void Update()
        {
            var mb = MatchBoard.Instance;
            var info = mb != null ? mb._info : null;
            var state = info?.state ?? GameData.GameState.none;

            if (state != lastState)
            {
                if (state == GameData.GameState.running) Begin(info);
                else if (lastState == GameData.GameState.running) End();
                lastState = state;
            }

            if (active && state == GameData.GameState.running)
                Tick(info);
        }

        void OnDisable() => End();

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
                        liquid.Initialize();
                        ActiveLiquid = liquid;
                        LiquidReady?.Invoke(liquid, BoardGroup.Instance.boards[info.data.board].Size, info.data.gravity);
                        break;
                    }
            }

            Subscribe();
        }

        void End()
        {
            Unsubscribe();
            active = false;
            freedom = null;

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
            if (info == null) return;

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

            // Takes effect on the next cascade. For an immediate re-flow, add a public
            // method to MatchBoard that runs its gravity pass and call it here, e.g.:
            //   MatchBoard.Instance.ApplyGravityNow();
        }
    }
}