using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;

using FruitBlast;
using FruitBlast.Background;
using FruitBlast.Effects;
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
        board = new(info);
        board.Start();
        await CheckMatches();
        UI.targetItem.sprite = Gameplay.items[info.data.targetType]
            .phases.Find(p => p.phase == MatchItem.Phase.target).icon;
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

    void HandleInput()
    {
        if (Input.touchCount == 1)
        {
            Touch touch = Input.GetTouch(0);
            if (touch.phase is TouchPhase.Began)
            {
                selected = Vector2Int.one * -100;
                Ray ray = Camera.main.ScreenPointToRay(touch.position);
                RaycastHit2D hit = Physics2D.Raycast(ray.origin, ray.direction,
                    Mathf.Infinity, UI.layerMask);
                if (hit.collider)
                {
                    CellSlotItem match = hit.collider.gameObject.GetComponentInParent<CellSlotItem>();
                    if (match) { selected = match.Position; startPos = touch.position; }
                }
            }
            else if (board.IsSlot(selected))
            {
                var endPos = selected + GetDirection();
                if (selected != endPos && board.IsSlot(endPos))
                { Swipe(); selected = Vector2Int.one * -100; }
            }
        }
        else if (Input.mousePresent)
        {
            if (Input.GetMouseButtonDown(0))
            {
                selected = Vector2Int.one * -100;
                Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
                RaycastHit2D hit = Physics2D.Raycast(ray.origin, ray.direction,
                    Mathf.Infinity, UI.layerMask);
                if (hit.collider)
                {
                    CellSlotItem match = hit.collider.gameObject.GetComponentInParent<CellSlotItem>();
                    if (match) { selected = match.Position; startPos = Input.mousePosition; }
                }
            }
            else if (board.IsSlot(selected))
            {
                var endPos = selected + GetDirection();
                if (selected != endPos && board.IsSlot(endPos))
                { Swipe(); selected = Vector2Int.one * -100; }
            }
        }
    }

    private async void Update()
    {
        if (info.state is GameData.GameState.running && !popping)
        {
            HandleInput();
            if (info.ObjectiveProgress() >= info.ObjectiveGoal())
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

    async void Swipe()
    {
        if (info.state is not GameData.GameState.running) return;

        var direction = GetDirection();
        var endPos = selected + direction;
        bool canSwitch = CanSwitch(selected, endPos);
        bool isInBoard = IsBoardSwitch(selected, endPos);
        List<MatchItem.Phase> combinePhases = new()
            { MatchItem.Phase.verticalStriped, MatchItem.Phase.horizontalStriped, MatchItem.Phase.bomb };

        if (canSwitch)
        {
            info.UseMove();
            var sel = board.Get(selected);
            var tar = board.Get(endPos);

            if (combinePhases.Contains(sel.phase) && combinePhases.Contains(tar.phase))
            {
                queuedPops.Add(selected);
                queuedPops.Add(endPos);
            }
            else if (sel.phase is MatchItem.Phase.colorbomb || tar.phase is MatchItem.Phase.colorbomb)
            {
                if (sel.phase == tar.phase)
                {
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
            matchFound = board.CheckMatchAvaliable();
            if (!matchFound) { board.Shuffle(); await CheckMatches(); }
        }
        audioControl.Switch(canSwitch);
    }

    void SwapSlots(Vector2Int a, Vector2Int b) => board.Swap(a, b);

    void SwapSlotsFail(Vector2Int a_, Vector2Int b_)
    {
        if (board.boardItems[a_.x, a_.y])
            board.boardItems[a_.x, a_.y].OnFailedSwap(GetPosition(b_));
        if (board.boardItems[b_.x, b_.y])
            board.boardItems[b_.x, b_.y].OnFailedSwap(GetPosition(a_));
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

    int gravIteration;

    async Task CheckGravity()
    {
        bool found = false;
        for (int x = 0; x < info.size.x; x++)
            for (int y = 0; y < info.size.y; y++)
            {
                Vector2Int position = new(x, y);
                Vector2Int hightstPoint = new(x, y);
                var motionDirection = new Vector2Int(0, -1);
                SlotType type = info.boardInfo[position.x, position.y].Type;

                if (type is SlotType.normal)
                {
                    switch (info.data.gravity)
                    {
                        case LevelInfo.Gravity.up:
                            motionDirection = Vector2Int.up;
                            while (board.IsSlot(new(x, hightstPoint.y - 1)))
                                hightstPoint -= motionDirection;
                            break;
                        case LevelInfo.Gravity.down:
                            motionDirection = Vector2Int.down;
                            while (board.IsSlot(new(x, hightstPoint.y + 1)))
                                hightstPoint -= motionDirection;
                            break;
                        case LevelInfo.Gravity.right:
                            motionDirection = Vector2Int.right;
                            while (board.IsSlot(new(hightstPoint.x - 1, y)))
                                hightstPoint -= motionDirection;
                            break;
                        case LevelInfo.Gravity.left:
                            motionDirection = Vector2Int.left;
                            while (board.IsSlot(new(hightstPoint.x + 1, y)))
                                hightstPoint -= motionDirection;
                            break;
                        default: break;
                    }

                    bool makeNew = board.Get(position).id == 0 && position == hightstPoint;
                    if (makeNew)
                    {
                        board.Insert(SlotType.normal, position);
                        if (board.boardItems[x, y] == null) board.MakeAt(position);
                        else
                        {
                            board.boardItems[x, y].slot = board.Get(position);
                            board.boardItems[x, y].Move();
                        }
                        found = true;
                    }
                    else if (board.Get(position).id > 0 && board.IsInBoard(position + motionDirection))
                    {
                        var end = board.Get(position + motionDirection);
                        if (end.id == 0 && info.boardInfo[end.pos.x, end.pos.y].Type == SlotType.normal)
                            SwapSlots(position, end.pos);
                        found = true;
                    }
                }
            }

        if (found && gravIteration < 10) { gravIteration++; await CheckGravity(); }
        else { gravIteration = 0; await CheckMatches(); }
    }

    public Vector3 GetPosition(Vector2 boardPos)
    {
        Vector3 a = (new Vector3(boardPos.x - info.size.x * .5f,
                                 boardPos.y - info.size.x * .5f, 0) * UI.itemDistance)
                  + new Vector3(0.5f, 0.5f) * UI.itemDistance;
        return a;
    }

    // ── Match / pop ───────────────────────────────────────────────────────────

    void MakeRandomSpecial(List<Slot> slots)
    {
        var slot = slots.Randomize();
        slots.Remove(slot);
        if (slot.id > 0 && slot.phase == MatchItem.Phase.normal)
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

    async Task OnClear()
    {
        var matchedItems = board.Check();
        queuedPops.Clear();
        bool checkGrav = matchedItems.Count > 0;
        bool postMove = info.MovesLeft < info.data.maxMoves;
        bool special = false;

        if (matchedItems.Count > 0)
        {
            if (combo > 1 && postMove) audioControl.groups[0].Play(combo - 1);
            foreach (var pos in matchedItems)
            {
                var slot = board.Get(pos);
                if (!special && specials.Contains(slot.phase)) special = true;
                Pop(slot, slot.phase is not MatchItem.Phase.search);
            }
            combo++;
        }
        else
        {
            if (combo > 3 && postMove) audioControl.groups[1].Play();
            combo = 1;
        }

        board.MakeSpecial();
        await Task.Delay(special ? 500 : 200);
        popping = false;
        if (checkGrav) await CheckGravity();
    }

    void PopSpecial(Slot slot)
    {
        var trail = new GameObject($"{slot.pos} {slot.phase} trail")
            .AddComponent<SpecialEffectPrefab>();
        trail.OnPopSpecial(slot);
    }

    public void Pop(Slot slot, bool instant = true)
    {
        if (slot.phase is MatchItem.Phase.horizontalStriped
                       or MatchItem.Phase.verticalStriped
                       or MatchItem.Phase.colorbomb)
        { PopSpecial(slot); Handheld.Vibrate(); }

        var item = board.boardItems[slot.pos.x, slot.pos.y];
        info.OnPop(slot, combo);
        instant = slot.phase is not MatchItem.Phase.search;

        if (item != null && !item.popped)
        {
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
                        if (board.IsInBoard(pos) && board.Get(pos).IsBreakable())
                            board.Get(pos).Break();
                    }
                else if (slot.IsBreakable())
                    info.boardInfo[slot.pos.x, slot.pos.y].type = SlotType.normal;
                item.Pop();
            }
        }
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
                    if (info.MovesLeft < info.data.maxMoves) board.Get(pos).Break();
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
                    if (info.MovesLeft < info.data.maxMoves) board.Get(pos).Break();
                    break;
            }
        }
    }

    void ActivateBomb(Slot start)
    {
        List<Vector2Int> range = new()
        {
            new(-1,-1), new(-1, 0), new(-1, 1),
            new( 0,-1),             new( 0, 1),
            new( 1,-1), new( 1, 0), new( 1, 1),
        };
        foreach (var point in range)
        {
            var pos = point + start.pos;
            if (pos == start.pos || !board.IsInBoard(pos)) continue;
            switch (info.boardInfo[pos.x, pos.y].Type)
            {
                case SlotType.normal:
                    if (board.boardItems[pos.x, pos.y] != null
                     && !board.boardItems[pos.x, pos.y].popped
                     && !queuedPops.Contains(pos))
                        queuedPops.Add(pos);
                    break;
                case SlotType.twoBreak:
                    if (info.MovesLeft < info.data.maxMoves) board.Get(pos).Break();
                    break;
            }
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
        ScreenManager.Set("Game", "unpaused");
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
            ScreenManager.Set("Game", "results");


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