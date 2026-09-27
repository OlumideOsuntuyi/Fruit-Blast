using System;
using System.Collections.Generic;

using FruitBlast.FX;

using UnityEngine;

namespace FruitBlast
{
    /// <summary>Pointer events from the board's input, for feedback systems.</summary>
    public static class BoardInput
    {
        public static event Action<Vector2Int> Pressed;
        public static event Action<Vector2Int> Released;
        /// <summary>Tap selection changed (the "none" cell is (-100,-100)).</summary>
        public static event Action<Vector2Int> SelectionChanged;
        /// <summary>The player tried to move something that can't move (ice, chains, blockers).</summary>
        public static event Action<Vector2Int> Denied;

        public static void RaisePressed(Vector2Int c) => Pressed?.Invoke(c);
        public static void RaiseReleased(Vector2Int c) => Released?.Invoke(c);
        public static void RaiseSelectionChanged(Vector2Int c) => SelectionChanged?.Invoke(c);
        public static void RaiseDenied(Vector2Int c) => Denied?.Invoke(c);
    }

    /// <summary>
    /// Makes the board feel alive and responsive:
    /// <list type="bullet">
    /// <item>fruit squishes under a finger and springs back;</item>
    /// <item>a tap-selected fruit pulses on a glowing ring;</item>
    /// <item>after a few idle seconds the board hints a valid move;</item>
    /// <item>at level start the fruit pops in as a wave once the loading screen lifts;</item>
    /// <item>neighbours flinch away from a pop; idle fruit occasionally hop;</item>
    /// <item>pinned fruit (ice, chains, blockers) shake "no" when you try to move them.</item>
    /// </list>
    /// Added to the <see cref="MatchBoard"/> at runtime; nothing to set up in the scene.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public sealed class BoardFeedback : MonoBehaviour
    {
        const float HintDelay = 5f;
        const float HintRepeat = 3.2f;
        const float IdleHopEvery = 2.2f;

        static readonly Vector2Int NoCell = new Vector2Int(-100, -100);

        MatchBoard mb;
        Vector2Int selected = NoCell;
        Vector2Int hintA = NoCell, hintB = NoCell;
        float idle, hintClock, hopClock, hintGlow;
        GameData lastGame;
        bool introPending;
        float introWait;
        int nudgesThisFrame;

        void Awake() => mb = GetComponent<MatchBoard>();

        void OnEnable()
        {
            BoardInput.Pressed += OnPressed;
            BoardInput.Released += OnReleased;
            BoardInput.SelectionChanged += OnSelection;
            BoardInput.Denied += OnDenied;
            CellSlotItem.AnyPopped += OnAnyPopped;
            GameEvents.SwapAccepted += OnSwap;
            GameEvents.SwapRejected += OnSwap;
            LostOasis.LoadingScreen.ClosingStarted += OnLoadingClosing;
        }

        void OnDisable()
        {
            BoardInput.Pressed -= OnPressed;
            BoardInput.Released -= OnReleased;
            BoardInput.SelectionChanged -= OnSelection;
            BoardInput.Denied -= OnDenied;
            CellSlotItem.AnyPopped -= OnAnyPopped;
            GameEvents.SwapAccepted -= OnSwap;
            GameEvents.SwapRejected -= OnSwap;
            LostOasis.LoadingScreen.ClosingStarted -= OnLoadingClosing;
        }

        CellSlotItem Item(Vector2Int c)
        {
            if (mb == null || mb.board == null || !mb.board.IsInBoard(c)) return null;
            var item = mb.board.boardItems[c.x, c.y];
            return item != null && !item.popped ? item : null;
        }

        bool Running => mb != null && mb._info != null && mb._info.state is GameData.GameState.running;

        // ─────────────────────────────────────────────────────────── pointer

        void OnPressed(Vector2Int c)
        {
            ResetIdle();
            var item = Item(c);
            if (item != null && c != selected) item.SetPressed(true);
        }

        void OnReleased(Vector2Int c)
        {
            var item = Item(c);
            if (item != null && c != selected) item.SetPressed(false);
        }

        void OnSelection(Vector2Int c)
        {
            ResetIdle();
            var old = Item(selected);
            if (old != null) old.SetSelected(false);
            selected = c;
            var now = Item(c);
            if (now != null) now.SetSelected(true);
        }

        void OnDenied(Vector2Int c)
        {
            ResetIdle();
            var item = Item(c);
            if (item != null) item.PlayJuice(item.Denied());
        }

        void OnSwap(Vector2Int a, Vector2Int b) => ResetIdle();

        void ResetIdle()
        {
            idle = 0f;
            hintClock = 0f;
            hintA = hintB = NoCell;
        }

        // ─────────────────────────────────────────────────────────── pops

        void OnAnyPopped(PopContext ctx)
        {
            if (!Running && !(mb != null && mb._info != null && mb._info.state is GameData.GameState.using_last_moves)) return;
            ResetIdle();
            if (ctx.method != PopMethod.Match || nudgesThisFrame > 24) return;
            foreach (var d in GameBoard.adjacent)
            {
                var n = ctx.boardPosition + d;
                if (n == selected) continue;
                var item = Item(n);
                if (item == null) continue;
                item.PlayJuice(item.Nudge(d, 1f));
                nudgesThisFrame++;
            }
        }

        // ─────────────────────────────────────────────────────────── intro

        void OnLoadingClosing()
        {
            if (introPending) PlayIntro();
        }

        void BeginLevel()
        {
            selected = NoCell;
            ResetIdle();
            introPending = true;
            introWait = 0f;
            ForEachItem((item, _) => item.HideForIntro());
            var screen = LostOasis.LoadingScreen.Current;
            if (screen == null || !screen.IsOpen) PlayIntro();
        }

        void PlayIntro()
        {
            introPending = false;
            if (mb == null || mb.board == null || mb._info == null) return;
            var size = mb._info.size;
            Vector2 centre = new Vector2((size.x - 1) * 0.5f, (size.y - 1) * 0.5f);
            ForEachItem((item, cell) =>
            {
                float delay = Vector2.Distance(cell, centre) * 0.055f + UnityEngine.Random.value * 0.03f;
                item.PlayJuice(item.Intro(delay));
            });
        }

        void ForEachItem(Action<CellSlotItem, Vector2Int> action)
        {
            if (mb?.board?.boardItems == null) return;
            var items = mb.board.boardItems;
            for (int x = 0; x < items.GetLength(0); x++)
                for (int y = 0; y < items.GetLength(1); y++)
                {
                    var item = items[x, y];
                    if (item != null && !item.popped) action(item, new Vector2Int(x, y));
                }
        }

        // ─────────────────────────────────────────────────────────── frame

        void Update()
        {
            nudgesThisFrame = 0;
            if (mb == null) return;
            var game = mb._info;
            if (game == null) return;

            if (!ReferenceEquals(game, lastGame) && game.state is GameData.GameState.running)
            {
                lastGame = game;
                BeginLevel();
            }
            if (introPending)
            {
                introWait += Time.deltaTime;
                var screen = LostOasis.LoadingScreen.Current;
                if (introWait > 7f || screen == null || !screen.IsOpen) PlayIntro();
                return;
            }
            if (!Running || mb.popping)
            {
                idle = 0f;
                return;
            }

            idle += Time.deltaTime;

            // hints: show a valid move after a few idle seconds, repeat while still idle
            if (idle > HintDelay)
            {
                hintClock -= Time.deltaTime;
                if (hintClock <= 0f)
                {
                    hintClock = HintRepeat;
                    if (mb.board.FindMove(out var a, out var b))
                    {
                        hintA = a;
                        hintB = b;
                        hintGlow = 1.3f;
                        var ia = Item(a);
                        var ib = Item(b);
                        if (ia != null && a != selected) ia.PlayJuice(ia.Hint(b - a));
                        if (ib != null && b != selected) ib.PlayJuice(ib.Hint(a - b));
                    }
                }
            }

            // idle life: an occasional fruit hops
            if (idle > 1.5f)
            {
                hopClock -= Time.deltaTime;
                if (hopClock <= 0f)
                {
                    hopClock = IdleHopEvery * UnityEngine.Random.Range(0.6f, 1.4f);
                    var size = game.size;
                    var c = new Vector2Int(UnityEngine.Random.Range(0, size.x), UnityEngine.Random.Range(0, size.y));
                    var item = Item(c);
                    if (item != null && c != selected && c != hintA && c != hintB && mb.board.Get(c).IsMovable)
                        item.PlayJuice(item.IdleHop());
                }
            }
        }

        void LateUpdate()
        {
            var fx = FruitFX.Instance;
            if (fx == null || !Running) return;
            float k = mb.UI.itemDistance * mb.UI.content.lossyScale.x;
            if (selected != NoCell && Item(selected) != null)
            {
                Vector2 p = mb.UI.content.TransformPoint(mb.GetPosition(selected));
                float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 7f);
                fx.Under.Quad(p, 0f, 1.25f * k * pulse, 1.25f * k * pulse, fx.SpriteGlowCore,
                              new Color32(255, 244, 200, 255), 0.85f, 1f);
                fx.Under.Quad(p, Time.time * 1.5f, 1.05f * k, 1.05f * k, fx.SpriteRing,
                              new Color32(255, 255, 255, 255), 0.9f, 1f);
            }
            if (hintGlow > 0f && hintA != NoCell)
            {
                hintGlow -= Time.deltaTime;
                float a = Mathf.Clamp01(hintGlow) * (0.6f + 0.4f * Mathf.Sin(Time.time * 10f));
                HintGlow(fx, hintA, k, a);
                HintGlow(fx, hintB, k, a);
            }
        }

        void HintGlow(FruitFX fx, Vector2Int c, float k, float alpha)
        {
            Vector2 p = mb.UI.content.TransformPoint(mb.GetPosition(c));
            fx.Under.Quad(p, 0f, 1.2f * k, 1.2f * k, fx.SpriteGlowCore, new Color32(255, 255, 255, 255), alpha * 0.7f, 1f);
        }
    }
}
