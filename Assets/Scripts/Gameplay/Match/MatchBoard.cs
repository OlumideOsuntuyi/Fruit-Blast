using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;

using FruitBlast;
using FruitBlast.Background;
using FruitBlast.Effects;
using FruitBlast.FX;
using FruitBlast.Player;
using FruitBlast.Prefab;

using LostOasis;

using TMPro;

using UnityEngine;
using UnityEngine.SocialPlatforms.Impl;
using UnityEngine.UI;

public class MatchBoard : Singleton<MatchBoard>
{
    [SerializeField] private MatchAudio audioControl;
    [SerializeField] private MatchItem.PhaseDetails colorBombPhase;
    [SerializeField] private GameData info;
    public GameBoard board;
    public UIElements UI;

    public bool popping, matchFound, forceShuffle;
    public Vector2Int selected;
    public Vector2 startPos;
    public List<Vector2Int> queuedPops = new();
    public static readonly List<MatchItem.Phase> swappablePhases = new() { MatchItem.Phase.normal, MatchItem.Phase.horizontalStriped, MatchItem.Phase.verticalStriped, MatchItem.Phase.bomb, MatchItem.Phase.colorbomb, MatchItem.Phase.target };
    public static readonly List<MatchItem.Phase> swapPopPhases = new() { MatchItem.Phase.horizontalStriped, MatchItem.Phase.verticalStriped, MatchItem.Phase.bomb, MatchItem.Phase.colorbomb };
    public static readonly List<MatchItem.Phase> breakablePhases = new() { MatchItem.Phase.breakable_1, MatchItem.Phase.breakable_2, MatchItem.Phase.breakable_3 };
    public static readonly List<MatchItem.Phase> specials = new() { MatchItem.Phase.verticalStriped, MatchItem.Phase.horizontalStriped, MatchItem.Phase.bomb, MatchItem.Phase.colorbomb, MatchItem.Phase.breakable_2, MatchItem.Phase.breakable_1 };
    public GameData _info => info;
    public enum BombShape { Square, Cross, Diamond }

    // Per-level tile systems: gravity with spawners, and the end-of-turn streams / jam.
    GravityResolver gravity;
    TurnEffects turn;
    bool turnPending;
    readonly HashSet<Vector2Int> iceChippedThisPass = new();

    /// <summary>End-of-turn effects for the running level (streams, jam).</summary>
    public TurnEffects Turn => turn;

    /// <summary>HUD icon for the level objective: the target fruit, or the tile the mode is about.</summary>
    public static Sprite ObjectiveIcon(LevelInfo level)
    {
        var tile = TileArt.ObjectiveIcon(level.mode);
        if (tile != null) return tile;
        if (Gameplay.items.TryGetValue(level.targetType, out var item))
        {
            var target = item.phases.Find(p => p.phase == MatchItem.Phase.target);
            if (target != null) return target.icon;
        }
        return null;
    }

    // ── Startup ───────────────────────────────────────────────────────────────

    public async void StartMatchBoard(GameData info)
    {
        LoadingScreen.Instance.OpenThenCloseAfter(4f, () =>
        {
            ScreenManager.Set("Game", "unpaused");
        }, () =>
        {
            ScreenManager.Set("Main", "Game");
        });

        popping = false;
        this.info = info;
        this.info.state = GameData.GameState.beginning;
        gravity = new GravityResolver(this);
        turn = new TurnEffects(this);
        turnPending = false;
        // runtime-only helpers (never serialized into the scene)
        if (GetComponent<BoardFeedback>() == null) gameObject.AddComponent<BoardFeedback>().hideFlags = HideFlags.DontSave;
        if (GetComponent<BoardTilesView>() == null) gameObject.AddComponent<BoardTilesView>().hideFlags = HideFlags.DontSave;
        tapSelected = NoCell;
        pressedCell = NoCell;
        board = new(info);
        board.Start();
        await CheckMatches();
        UI.targetItem.sprite = ObjectiveIcon(info.data);
        CreateBoard();
        int changedAmount = await board.ChangeTarget(info.data.targetType,
                                                      info.data.targetTypeAmount);
    }

    public Slot GetRandomMatch(Vector2Int pos_)
    {
        var item = Gameplay.items[info.data.acceptableTypes.Randomize()];
        var phase = MatchItem.Phase.normal;
        return new Slot(item.itemID, phase, pos_);
    }

    // ── Board creation ────────────────────────────────────────────────────────

    void CreateBoard()
    {
        bool[,] active = BuildActiveArray();

        // SetBoard generates the texture, assigns it to the SpriteRenderer,
        // and returns the same Sprite so the SpriteMask can use it for item clipping.
        var sprite = UI.boardBG.SetBoard(info.size, active);
        UI.boardMask.sprite = sprite;

        info.state = GameData.GameState.running;
        Player.Instance.CanStartGame();
    }

    bool[,] BuildActiveArray()
    {
        var arr = new bool[info.size.x, info.size.y];
        for (int x = 0; x < info.size.x; x++)
            for (int y = 0; y < info.size.y; y++)
                arr[x, y] = !IsAirSlots(x, y);
        return arr;
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    bool IsAirSlots(int x, int y)
    {
        if (y >= info.size.y || x >= info.size.x || x < 0 || y < 0) return true;
        return info.boardInfo[x, y].Type == SlotType.empty;
    }

    // ── End game ──────────────────────────────────────────────────────────────

    async Task HandleEndGame()
    {
        while (popping) await Task.Delay(10);
        switch (info.state)
        {
            case GameData.GameState.target_reached:
                await UseRemainingMoves(); break;
            case GameData.GameState.target_failed:
                info.state = GameData.GameState.quit;
                await UI.OnGameOver(); break;
            default: break;
        }
    }

    async Task UseRemainingMoves()
    {
        const int delay = 300;
        info.state = GameData.GameState.using_last_moves;
        GameEvents.RaiseBonusRound();
        List<Slot> slots = new();
        foreach (var slo in board.board)
            if (slo.phase == MatchItem.Phase.normal && slo.id > 0)
                slots.Add(slo);

        while (info.MovesLeft > 0)
        {
            info.UseMove();
            MakeRandomSpecial(slots);
            await Task.Delay(delay);
        }

        for (int x = 0; x < board.board.GetLength(0); x++)
        {
            for (int y = 0; y < board.board.GetLength(1); y++)
            {
                var pos = new Vector2Int(x, y);
                if (board.IsSlot(pos))
                {
                    var sl = board.Get(pos);
                    if (sl.id > 0 && sl.canDisplace && sl.phase is not MatchItem.Phase.normal)
                    {
                        queuedPops.Add(pos);
                        await CheckMatches();
                        while (popping) await Task.Delay(10);
                        await Task.Delay(delay);
                    }
                }
            }
        }
            
        if (info.state == GameData.GameState.using_last_moves)
        {
            info.state = GameData.GameState.quit;
            await UI.OnGameOver();
        }
    }

    // ── Input ─────────────────────────────────────────────────────────────────

    static readonly Vector2Int NoCell = Vector2Int.one * -100;
    Vector2Int pressedCell = NoCell;
    Vector2Int tapSelected = NoCell;
    bool pressSwiped;

    /// <summary>The fruit picked by a tap, waiting for a tap on a neighbour (NoCell when none).</summary>
    public Vector2Int TapSelection => tapSelected;

    /// <summary>
    /// Unified touch / mouse input. Swipe a fruit to swap it, or tap one and then tap a
    /// neighbour. A swipe only counts once the pointer travels ~30% of a cell, so taps no
    /// longer turn into accidental swaps.
    /// </summary>
    void HandleInput()
    {
        Vector2 pos;
        bool down, up, held;
        if (Input.touchCount > 0)
        {
            Touch touch = Input.GetTouch(0);
            pos = touch.position;
            down = touch.phase is TouchPhase.Began;
            up = touch.phase is TouchPhase.Ended or TouchPhase.Canceled;
            held = !down && !up;
        }
        else if (Input.mousePresent)
        {
            pos = Input.mousePosition;
            down = Input.GetMouseButtonDown(0);
            up = Input.GetMouseButtonUp(0);
            held = !down && Input.GetMouseButton(0);
        }
        else return;

        if (down)
        {
            pressedCell = PickCell(pos);
            selected = pressedCell;
            startPos = pos;
            pressSwiped = false;
            if (pressedCell != NoCell) BoardInput.RaisePressed(pressedCell);
        }
        else if (held && pressedCell != NoCell && !pressSwiped)
        {
            var dir = SwipeDirection(pos - startPos);
            if (dir != Vector2Int.zero)
            {
                pressSwiped = true;
                BoardInput.RaiseReleased(pressedCell);
                SetTapSelection(NoCell);
                var target = pressedCell + dir;
                if (board.IsInBoard(target)) _ = TrySwap(pressedCell, target);
            }
        }
        else if (up)
        {
            if (pressedCell != NoCell)
            {
                BoardInput.RaiseReleased(pressedCell);
                if (!pressSwiped) OnTap(pressedCell);
            }
            pressedCell = NoCell;
            selected = NoCell;
        }
    }

    Vector2Int PickCell(Vector2 screen)
    {
        var cam = Camera.main;
        if (cam == null) return NoCell;
        Ray ray = cam.ScreenPointToRay(screen);
        RaycastHit2D hit = Physics2D.Raycast(ray.origin, ray.direction, Mathf.Infinity, UI.layerMask);
        if (!hit.collider) return NoCell;
        var t = hit.collider.transform.parent != null ? hit.collider.transform.parent : hit.collider.transform;
        CellSlotItem match = t.GetComponentInParent<CellSlotItem>();
        return match && !match.popped ? match.Position : NoCell;
    }

    Vector2Int SwipeDirection(Vector2 delta)
    {
        if (delta.magnitude < SwipeThresholdPixels()) return Vector2Int.zero;
        return Mathf.Abs(delta.x) > Mathf.Abs(delta.y)
            ? (delta.x > 0 ? Vector2Int.right : Vector2Int.left)
            : (delta.y > 0 ? Vector2Int.up : Vector2Int.down);
    }

    float SwipeThresholdPixels()
    {
        var cam = Camera.main;
        if (cam == null || UI.content == null) return 20f;
        Vector3 a = cam.WorldToScreenPoint(UI.content.TransformPoint(GetPosition(Vector2.zero)));
        Vector3 b = cam.WorldToScreenPoint(UI.content.TransformPoint(GetPosition(Vector2.right)));
        return Mathf.Clamp(Vector2.Distance(a, b) * 0.3f, 14f, 90f);
    }

    void OnTap(Vector2Int cell)
    {
        if (tapSelected == NoCell)
        {
            if (board.CanSwapCell(cell)) SetTapSelection(cell);
            else BoardInput.RaiseDenied(cell);
            return;
        }
        if (cell == tapSelected)
        {
            SetTapSelection(NoCell);
            return;
        }
        var d = cell - tapSelected;
        if (Mathf.Abs(d.x) + Mathf.Abs(d.y) == 1)
        {
            var from = tapSelected;
            SetTapSelection(NoCell);
            _ = TrySwap(from, cell);
        }
        else
        {
            SetTapSelection(board.CanSwapCell(cell) ? cell : NoCell);
        }
    }

    void SetTapSelection(Vector2Int cell)
    {
        if (tapSelected == cell) return;
        tapSelected = cell;
        BoardInput.RaiseSelectionChanged(cell);
    }

    private async void Update()
    {
        if (info.state is GameData.GameState.running && !popping)
        {
            HandleInput();
            if (info.ObjectiveProgress() >= 1)
            {
                info.state = GameData.GameState.target_reached;
            }
            else if (info.MovesLeft <= 0)
            {
                info.state = GameData.GameState.target_failed;
            }

            if (info.state is GameData.GameState.target_reached or GameData.GameState.target_failed)
            {
                await HandleEndGame();
            }
        }
        else if (info.state is GameData.GameState.quit)
            info.state = GameData.GameState.none;

        UI.Update(info);
    }

    // ── Swipe / swap ──────────────────────────────────────────────────────────

    bool CanSwitch(Vector2Int selected, Vector2Int target)
    {
        if (!IsBoardSwitch(selected, target)) return false;
        // blockers, empty cells, frozen and chained fruit can't be swapped
        if (!board.CanSwapCell(selected) || !board.CanSwapCell(target)) return false;
        if (board.Get(selected).phase is not (MatchItem.Phase.normal or MatchItem.Phase.target)
         || board.Get(target).phase is not (MatchItem.Phase.normal or MatchItem.Phase.target))
        {
            if (board.Get(selected).phase is MatchItem.Phase.colorbomb
             || board.Get(target).phase is MatchItem.Phase.colorbomb) return true;
            if (swapPopPhases.Contains(board.Get(selected).phase)
             && swapPopPhases.Contains(board.Get(target).phase)) return true;
        }
        return CheckMatchAfterSwipe(selected.x, selected.y, target.x, target.y,
                                     board.Get(selected).id);
    }

    bool IsBoardSwitch(Vector2Int a, Vector2Int b) => IsInBoard(b) && IsInBoard(a);

    /// <summary>Legacy entry point: swap the pressed fruit in the pointer's drag direction.</summary>
    async void Swipe() => await TrySwap(selected, selected + GetDirection());

    /// <summary>Attempts a player swap between two neighbouring cells.</summary>
    async Task TrySwap(Vector2Int selected, Vector2Int endPos)
    {
        if (info.state is not GameData.GameState.running) return;

        bool canSwitch = CanSwitch(selected, endPos);
        bool isInBoard = IsBoardSwitch(selected, endPos);
        List<MatchItem.Phase> combinePhases = new()
            { MatchItem.Phase.verticalStriped, MatchItem.Phase.horizontalStriped, MatchItem.Phase.bomb };

        if (canSwitch)
        {
            info.UseMove();
            turnPending = true;
            GameEvents.RaiseSwapAccepted(selected, endPos);
            var sel = board.Get(selected);
            var tar = board.Get(endPos);

            if (combinePhases.Contains(sel.phase) && combinePhases.Contains(tar.phase))
            {
                queuedPops.Add(selected);
                queuedPops.Add(endPos);
                GameEvents.RaiseSpecialsCombined(selected, endPos);
            }
            else if (sel.phase is MatchItem.Phase.colorbomb || tar.phase is MatchItem.Phase.colorbomb)
            {
                if (sel.phase == tar.phase)
                {
                    GameEvents.RaiseSpecialsCombined(selected, endPos);
                    sel.phase = MatchItem.Phase.normal;
                    tar.phase = MatchItem.Phase.normal;
                    foreach (var slot in board.board) queuedPops.Add(slot.pos);
                }
                else
                {
                    var cb = sel.phase is MatchItem.Phase.colorbomb ? sel : tar;
                    var els = cb == sel ? tar : sel;
                    cb.id = els.id;
                    queuedPops.Add(els.pos);
                }
            }
            SwapSlots(selected, endPos);
            await CheckMatches();
        }
        else if (isInBoard)
        {
            SwapSlotsFail(selected, endPos);
            GameEvents.RaiseSwapRejected(selected, endPos);
            matchFound = board.CheckMatchAvaliable();
            if (!matchFound) { board.Shuffle(); await CheckMatches(); }
        }
        audioControl.Switch(canSwitch);
    }

    /// <summary>Player swap: both fruit travel on arcs (the moved one lifts over the other).</summary>
    void SwapSlots(Vector2Int a, Vector2Int b)
    {
        var ia = board.boardItems[a.x, a.y];
        var ib = board.boardItems[b.x, b.y];
        if (ia != null) ia.PrepareSwap(1f);
        if (ib != null) ib.PrepareSwap(-1f);
        board.Swap(a, b);
    }

    void SwapSlotsFail(Vector2Int a_, Vector2Int b_)
    {
        // free fruit nudge toward each other and back; pinned ones (ice, chains, blockers) shake "no"
        FailFeedback(a_, b_);
        FailFeedback(b_, a_);
    }

    void FailFeedback(Vector2Int cell, Vector2Int toward)
    {
        var item = board.boardItems[cell.x, cell.y];
        if (!item) return;
        if (board.CanSwapCell(cell)) item.OnFailedSwap(GetPosition(toward));
        else BoardInput.RaiseDenied(cell);
    }

    bool IsInBoard(Vector2Int p) =>
        !IsAirSlots(p.x, p.y) && p.x > -1 && p.y > -1
        && p.x < info.size.x && p.y < info.size.y;

    Vector2Int GetDirection()
    {
        Vector2 diff = new Vector2(Input.mousePosition.x, Input.mousePosition.y) - startPos;
        if (diff.magnitude < UI.itemDistance) return Vector2Int.zero;
        if (Input.touchCount == 1) diff = Input.GetTouch(0).position - startPos;
        return Mathf.Abs(diff.x) > Mathf.Abs(diff.y)
            ? (diff.x > 0 ? Vector2Int.right : diff.x < 0 ? Vector2Int.left : Vector2Int.zero)
            : (diff.y > 0 ? Vector2Int.up : diff.y < 0 ? Vector2Int.down : Vector2Int.zero);
    }

    bool CheckMatchAfterSwipe(int a, int b, int x2, int y2, int id)
    {
        var clone = board.Clone();
        clone.SwapVirtual(new(a, b), new(x2, y2));
        return clone.Check().Count > 0;
    }

    // ── Gravity ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Refills the board with per-cell gravity (spawners, diagonal slides; see
    /// <see cref="GravityResolver"/>), then looks for the cascade.
    /// </summary>
    async Task CheckGravity()
    {
        gravity ??= new GravityResolver(this);
        gravity.Resolve();
        await CheckMatches();
    }

    /// <summary>Re-runs gravity right away (used when the gravity-shift modifier turns the board).</summary>
    public void ApplyGravityNow()
    {
        if (!popping && info != null && info.state is GameData.GameState.running) _ = CheckGravity();
    }

    public Vector3 GetPosition(Vector2 boardPos)
    {
        // centre on the board: x by width, y by height (non-square boards line up with the board sprite)
        Vector3 a = (new Vector3(boardPos.x - info.size.x * .5f,
                                 boardPos.y - info.size.y * .5f, 0) * UI.itemDistance)
                  + new Vector3(0.5f, 0.5f) * UI.itemDistance;
        return a;
    }

    // ── Match / pop ───────────────────────────────────────────────────────────

    void MakeRandomSpecial(List<Slot> slots)
    {
        if (slots.Count == 0) return;
        var slot = slots.Randomize();
        slots.Remove(slot);
        if (!board.IsInBoard(slot.pos) || board.Get(slot.pos) != slot) return;   // the board changed under the bonus round
        if (slot.id > 0 && slot.phase == MatchItem.Phase.normal && !slot.HasOverlay
            && board.boardItems[slot.pos.x, slot.pos.y] != null)
        {
            slot.phase = (MatchItem.Phase)UnityEngine.Random.Range(1, 4);
            board.boardItems[slot.pos.x, slot.pos.y].Set(slot);
        }
    }

    internal async void ForceDestroySlot(Slot s)
    {
        board.Get(new Vector2Int(s.pos.x, s.pos.y)).id = 0;
        await CheckGravity();
    }

    async Task CheckMatches()
    {
        if (!popping) { popping = true; await OnClear(); }
    }

    int combo = 1;
    static readonly int[] cascadeIdTally = new int[16];

    async Task OnClear()
    {
        iceChippedThisPass.Clear();
        var matchedItems = board.Check();
        queuedPops.Clear();
        bool checkGrav = matchedItems.Count > 0;
        bool postMove = info.MovesLeft < info.data.maxMoves;
        bool special = false;

        if (matchedItems.Count > 0)
        {
            if (combo > 1 && postMove) audioControl.groups[0].Play(combo - 1);
            int scoreBefore = info.CurrentScore;
            Vector2 centroid = Vector2.zero;
            System.Array.Clear(cascadeIdTally, 0, cascadeIdTally.Length);
            foreach (var pos in matchedItems)
            {
                var slot = board.Get(pos);
                centroid += pos;
                if ((uint)slot.id < (uint)cascadeIdTally.Length) cascadeIdTally[slot.id]++;
                if (!special && specials.Contains(slot.phase)) special = true;
                Pop(slot, slot.phase is not MatchItem.Phase.search);
            }
            int dominantId = 0;
            for (int i = 1; i < cascadeIdTally.Length; i++)
                if (cascadeIdTally[i] > cascadeIdTally[dominantId]) dominantId = i;
            GameEvents.RaiseCascade(new CascadeInfo(combo, matchedItems.Count, info.CurrentScore - scoreBefore,
                                                    centroid / matchedItems.Count, dominantId));
            combo++;
        }
        else
        {
            if (combo > 3 && postMove) audioControl.groups[1].Play();
            combo = 1;
        }

        board.MakeSpecial();
        await Task.Delay(special ? 500 : 200);
        if (checkGrav)
        {
            popping = false;
            await CheckGravity();
        }
        else if (turnPending && info.state is GameData.GameState.running && !info.IsObjectiveComplete())
        {
            // The move has fully settled: streams carry fruit along and jam spreads, then refill.
            turnPending = false;
            bool changed = turn != null && turn.Run();
            if (changed) await Task.Delay(320);
            popping = false;
            if (changed) await CheckGravity();
        }
        else
        {
            if (info.state is not GameData.GameState.running) turnPending = false;
            popping = false;
        }
    }

    void PopSpecial(Slot slot)
    {
        if (FruitFX.ReplacesLegacyEffects) return;   // FruitFX draws its own line blasts and colour-bomb bolts
        var trail = new GameObject($"{slot.pos} {slot.phase} trail")
            .AddComponent<SpecialEffectPrefab>();
        trail.OnPopSpecial(slot);
    }

    public void Pop(Slot slot, bool instant = true)
    {
        // A Freedom lock only opens from its neighbours; blasting it would lose the goal piece.
        if (slot.IsFreedomLocked) return;

        // Ice and chains soak up the hit; the fruit inside survives until they're gone.
        if (slot.HasOverlay)
        {
            DamageOverlay(slot);
            return;
        }

        if (slot.phase is MatchItem.Phase.horizontalStriped
                       or MatchItem.Phase.verticalStriped
                       or MatchItem.Phase.colorbomb)
        { PopSpecial(slot); Handheld.Vibrate(); }

        var item = board.boardItems[slot.pos.x, slot.pos.y];
        info.OnPop(slot, combo);
        instant = slot.phase is not MatchItem.Phase.search;

        if (item != null && !item.popped)
        {
            var cell = slot.pos;
            switch (slot.phase)
            {
                case MatchItem.Phase.horizontalStriped: ActivateHorizontalSweep(slot); break;
                case MatchItem.Phase.verticalStriped: ActivateVerticalSweep(slot); break;
                case MatchItem.Phase.bomb: ActivateBomb(slot); break;
                case MatchItem.Phase.search: item.PopSearch(); break;
                case MatchItem.Phase.colorbomb: ActivateColorBomb(slot); break;
                default: break;
            }
            if (instant)
            {
                if (slot.IsNormal())
                    foreach (var adj in GameBoard.adjacent)
                    {
                        var pos = slot.pos + adj;
                        if (!board.IsInBoard(pos)) continue;
                        var neighbour = board.Get(pos);
                        if (neighbour.IsBreakable()) neighbour.Break();
                        else if (neighbour.IsFrozen && iceChippedThisPass.Add(pos)) DamageOverlay(neighbour);
                    }
                else if (slot.IsBreakable())
                    BlockerCleared(slot);
                item.Pop();
                CleanFloor(cell);
            }
        }
    }

    /// <summary>A blocker at this slot was destroyed: the cell becomes playable again.</summary>
    void BlockerCleared(Slot slot)
    {
        var c = info.boardInfo[slot.pos.x, slot.pos.y];
        if (ObstacleRules.KindOf(slot.id) == ObstacleKind.Jam && turn != null) turn.JamClearedThisTurn = true;
        c.type = SlotType.normal;
        c.obstacle = 0;
        c.obstacleHp = 0;
        info.objective?.NotifyBlockerCleared();
    }

    /// <summary>Takes one layer off the ice / chain around a fruit.</summary>
    void DamageOverlay(Slot slot)
    {
        var kind = (OverlayKind)slot.overlay;
        slot.overlayHp = Mathf.Max(0, slot.overlayHp - 1);
        if (slot.overlayHp == 0)
        {
            slot.overlay = 0;
            if (kind == OverlayKind.Ice) info.objective?.NotifyIceCleared();
            else if (kind == OverlayKind.Chain) info.objective?.NotifyChainCleared();
        }
        var item = board.boardItems[slot.pos.x, slot.pos.y];
        if (item != null) item.RefreshOverlay();
        GameEvents.RaiseOverlayHit(slot.pos, kind, slot.overlayHp);
    }

    /// <summary>Washes one layer off a juice stain under anything that pops here.</summary>
    void CleanFloor(Vector2Int p)
    {
        var c = info.boardInfo[p.x, p.y];
        if (c.floor == 0) return;
        int hp = Mathf.Max(0, (c.floorHp == 0 ? 1 : c.floorHp) - 1);
        c.floorHp = (byte)hp;
        if (hp == 0)
        {
            c.floor = 0;
            info.objective?.NotifyStainCleared();
        }
        GameEvents.RaiseFloorCleaned(p, hp);
    }

    // ── Specials ──────────────────────────────────────────────────────────────

    void ActivateHorizontalSweep(Slot start)
    {
        for (int i = 0; i < info.size.x; i++)
        {
            var pos = board.Get(new Vector2Int(i, start.pos.y)).pos;
            if (pos == start.pos) continue;
            switch (info.boardInfo[pos.x, pos.y].Type)
            {
                case SlotType.normal:
                    if (board.boardItems[pos.x, pos.y] != null
                     && !board.boardItems[pos.x, pos.y].popped
                     && !queuedPops.Contains(pos))
                        queuedPops.Add(pos);
                    break;
                case SlotType.twoBreak:
                    if (info.MovesLeft < info.data.maxMoves) board.Get(pos).Break(fromSpecial: true);
                    break;
            }
        }
    }

    void ActivateVerticalSweep(Slot start)
    {
        for (int i = 0; i < info.size.y; i++)
        {
            var pos = new Vector2Int(start.pos.x, i);
            if (pos == start.pos) continue;
            switch (info.boardInfo[pos.x, pos.y].Type)
            {
                case SlotType.normal:
                    if (board.boardItems[pos.x, pos.y] != null
                     && !board.boardItems[pos.x, pos.y].popped
                     && !queuedPops.Contains(pos))
                        queuedPops.Add(pos);
                    break;
                case SlotType.twoBreak:
                    if (info.MovesLeft < info.data.maxMoves) board.Get(pos).Break(fromSpecial: true);
                    break;
            }
        }
    }

    // ─── Bomb Range Generator ─────────────────────────────────────────
    private static IEnumerable<Vector2Int> GetBombRange(int radius, BombShape shape)
    {
        for (int row = -radius; row <= radius; row++)
        {
            for (int col = -radius; col <= radius; col++)
            {
                if (row == 0 && col == 0) continue; // skip center

                bool inRange = shape switch
                {
                    BombShape.Square => true,
                    BombShape.Cross => row == 0 || col == 0,
                    BombShape.Diamond => Mathf.Abs(row) + Mathf.Abs(col) <= radius,
                    _ => false
                };

                if (inRange) yield return new Vector2Int(col, row);
            }
        }
    }

    // ─── Improved ActivateBomb ────────────────────────────────────────
    void ActivateBomb(Slot start)
    {
        int radius = 4;// info.bombRadius; // e.g. 1 = 3×3, 2 = 5×5
        BombShape shape = BombShape.Diamond;

        foreach (var offset in GetBombRange(radius, shape))
        {
            var pos = start.pos + offset;

            if (!board.IsInBoard(pos)) continue;

            ProcessBombTarget(pos);
        }
    }

    private void ProcessBombTarget(Vector2Int pos)
    {
        switch (info.boardInfo[pos.x, pos.y].Type)
        {
            case SlotType.normal:
                var item = board.boardItems[pos.x, pos.y];
                if (item != null && !item.popped && !queuedPops.Contains(pos))
                    queuedPops.Add(pos);
                break;

            case SlotType.twoBreak:
                if (info.MovesLeft < info.data.maxMoves)
                    board.Get(pos).Break(fromSpecial: true);
                break;
        }
    }

    internal Slot ActivateSearch(Slot start)
    {
        List<Slot> slots = new();
        for (int x = 0; x < info.size.x; x++)
            for (int y = info.size.y - 1; y > 0; y--)
                if (board.Get(x, y).id == start.id
                 && board.boardItems[x, y] != null
                 && !board.boardItems[x, y].popped
                 && new Vector2Int(x, y) != start.pos)
                    slots.Add(board.Get(x, y));

        if (slots.Count > 0)
            return slots[UnityEngine.Random.Range(0, slots.Count)];
        start.phase = MatchItem.Phase.normal;
        return start;
    }

    void ActivateColorBomb(Slot start)
    {
        foreach (var id in board.OfSameID(start.id))
            queuedPops.Add(id.pos);
    }

    // ── Misc ──────────────────────────────────────────────────────────────────

    internal void ForceClearBoard()
    {
        if (FruitFX.Instance != null) FruitFX.Instance.ClearAll();
        UI.boardBG.SetBoard(Vector2Int.zero, null);
        UI.boardMask.sprite = null;
        MegaUtils.ClearChildren(UI.content);
    }

    internal MatchItem.PhaseDetails GetColorBombPhase() => colorBombPhase;

    public void OnPause()
    {
        info.state = info.state == GameData.GameState.running
            ? GameData.GameState.paused
            : GameData.GameState.running;

        ScreenManager.Set("Game", info.state is GameData.GameState.paused ? "paused" : "unpaused");
    }

    public void OnGoToMainMenu()
    {
        StopAllCoroutines();
        ForceClearBoard();
        info.state = GameData.GameState.none;
        // open main menu8
        ScreenManager.Set("Game", "unpaused");
        ScreenManager.Set("Main", 0);
    }

    public void Quit()
    {
        ScreenManager.Set("Game", "result");
        while (info.MovesLeft > 0)
        {
            info.UseMove();
        }
    }


    [System.Serializable]
    public class UIElements
    {
        public TMP_Text currentScore, moves;
        public ProgressBar progress;
        public Image targetItem;
        public TMP_Text targetAmount;
        public Image[] stars;

        public Transform content;
        public BoardGraphic boardBG;       // was SpriteRenderer — BoardGraphic wraps one
        public SpriteMask boardMask;     // receives the same Sprite from boardBG.SetBoard()
        public CellSlotItem prefab;
        public LayerMask layerMask;
        public float itemDistance = 1f;

        internal void Update(GameData info)
        {
            if (info.state is not GameData.GameState.none or GameData.GameState.quit)
            {
                currentScore.text = MegaUtils.AddCommasToNumber(info.CurrentScore);
                progress.currentValue = info.GetScoreProgress();
                moves.text = $"{info.MovesLeft}";
                targetAmount.text = info.ObjectiveText();
                for (int i = 0; i < 3; i++)
                {
                    bool star = LevelInfo.CalculateStars(info.CurrentScore,
                                    info.data.targetScore) >= i + 1;
                    stars[i].color = star ? Color.yellow : Color.clear;
                }

                targetItem.gameObject.SetActive(info.data.mode is GameMode.Pieces or GameMode.Thaw
                    or GameMode.Unchain or GameMode.Clean or GameMode.Demolish);
            }
        }

        public TMP_Text finalScore;
        public Stars resultPanelStars;
        [Header("Win")] public GameObject winParent;
        [Header("Lose")] public GameObject loseParent;

        public async Task OnGameOver()
        {
            if (Instance.info.state != GameData.GameState.quit) return;

            Instance.info.state = GameData.GameState.none;

            // open gameover screen
            ScreenManager.Set("Game", "result");


            bool won = Instance.info.IsObjectiveComplete();
            winParent.SetActive(won);
            loseParent.SetActive(!won);
            Debug.Log("game finish");

            if (won)
            {
                PlayerHistory.SubmitLevelResult(new GameOverResult()
                {
                    level = Instance.info.level,
                    score = Instance.info.CurrentScore
                });

                Player.Instance.OnWonGame(Instance.info.CurrentScore);
            }

            float targetScore = Instance.info.data.targetScore;
            resultPanelStars.Set(LevelInfo.CalculateStars(Instance.info.CurrentScore, targetScore));

            float time = 0f, length = 1f;
            while (time < length)
            {
                time += Time.deltaTime;
                float score = Mathf.Lerp(0, Instance.info.CurrentScore, time / length);
                int stars = LevelInfo.CalculateStars(score, targetScore);
                finalScore.text = MegaUtils.AddCommasToNumber((int)score);
                await Task.Delay(Mathf.RoundToInt(Time.deltaTime * 1000));
            }
        }
    }
}