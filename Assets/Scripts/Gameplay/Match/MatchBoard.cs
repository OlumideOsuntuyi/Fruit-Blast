using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;

using FruitBlast;
using FruitBlast.Player;
using FruitBlast.Prefab;

using TMPro;
using Unity.VisualScripting;

using UnityEngine;
using UnityEngine.U2D;
using UnityEngine.UI;

public class MatchBoard : Singleton<MatchBoard>
{
    [SerializeField] private MatchAudio audioControl;
    [SerializeField] private MatchItem.PhaseDetails colorBombPhase;
    [SerializeField] private GameData info;
    public BoardContent board;
    public UIElements UI;

    public Vector2Int selected;
    public Vector2 startPos;
    public List<Vector2Int> queuedPops = new();
    public bool popping;
    public GameData _info => info;
    public async void StartMatchBoard(GameData info)
    {
        this.info = info;
        board = new(info);
        info.state = GameData.GameState.beginning;
        popping = false;
        board.Start();
        CheckMatches();
        UI.targetItem.sprite = Gameplay.items[info.data.targetType].phases.Find(p => p.phase == MatchItem.Phase.target).icon;
        UI.boardBG.sprite = await CreateBoard();
        UI.boardBG.size = new Vector2(info.size.x, info.size.y) * (UI.boardSlotSize);
        int changedAmount = await board.ChangeTarget(info.data.targetType, info.data.targetTypeAmount);
    }
    public Slot GetRandomMatch(Vector2Int pos_)
    {
        var item = Gameplay.items[info.data.acceptableTypes.Randomize()];
        var phase = MatchItem.Phase.normal;
        return new Slot(item.itemID, phase, pos_);
    }
    async Task<Sprite> CreateBoard()
    {
        Texture2D texture = new Texture2D(info.size.x * UI.boardSlotSize, info.size.y * UI.boardSlotSize);
        Sprite sprite = null;
        if (info.size.x > 0 && info.size.y > 0)
        {
            // Create a new Texture2D for the board
            float mdSz = UI.boardSlotSize * .5f;
            // Loop through each slot in the board
            for (int x = 0; x < info.size.x; x++)
            {
                for (int y = 0; y < info.size.y; y++)
                {
                    Color col = ((x % 2 == 0 && y % 2 == 1) || (x % 2 == 1 && y % 2 == 0)) ? new Color(.7f, .7f, .7f, 1) : Color.white;
                    int a_ = 0;
                    int b_ = 0;
                    float xC = ((x + .5f) * UI.boardSlotSize);
                    float yC = ((y + .5f) * UI.boardSlotSize);
                    Vector2 center = new Vector2(xC, yC);
                    for (int a = (x * UI.boardSlotSize); a < ((x + 1) * UI.boardSlotSize); a++)
                    {
                        b_ = 0;
                        for (int b = (y * UI.boardSlotSize); b < ((y + 1) * UI.boardSlotSize); b++)
                        {
                            // Check if the current slot is an air slot
                            if (IsAirSlots(x, y))
                            {
                                // If it is, make it transparent
                                texture.SetPixel(a, b, Color.clear);

                                // Check for rounded corners for non-air slots in all directions
                                if (Vector2.Distance(new Vector2(a, b), center) > mdSz - UI.cornerRadius)
                                {
                                    //top
                                    //if slot above which is above visually meaning center < a
                                    if (!IsAirSlots(x, y - 1) && center.y - b > UI.cornerWidth)
                                    {
                                        if (!IsAirSlots(x - 1, y) && center.x - a > UI.cornerWidth)
                                        {
                                            texture.SetPixel(a, b, col);
                                        }
                                        if (!IsAirSlots(x + 1, y) && a - center.x > UI.cornerWidth)
                                        {
                                            texture.SetPixel(a, b, col);
                                        }
                                    }
                                    if (!IsAirSlots(x, y + 1) && b - center.y > UI.cornerWidth)
                                    {
                                        if (!IsAirSlots(x - 1, y) && center.x - a > UI.cornerWidth)
                                        {
                                            texture.SetPixel(a, b, col);
                                        }
                                        if (!IsAirSlots(x + 1, y) && a - center.x > UI.cornerWidth)
                                        {
                                            texture.SetPixel(a, b, col);
                                        }
                                    }
                                }
                            }
                            else
                            {
                                texture.SetPixel(a, b, col);
                                // Check for rounded corners for non-air slots in all directions
                                if (Vector2.Distance(new Vector2(a, b), center) > mdSz - UI.cornerRadius)
                                {
                                    //top
                                    if (IsAirSlots(x, y - 1) && center.y - b > UI.cornerWidth)
                                    {
                                        if (IsAirSlots(x - 1, y) && center.x - a > UI.cornerWidth)
                                        {
                                            texture.SetPixel(a, b, Color.clear);
                                        }
                                        if (IsAirSlots(x + 1, y) && a - center.x > UI.cornerWidth)
                                        {
                                            texture.SetPixel(a, b, Color.clear);
                                        }
                                    }
                                    //bottom
                                    if (IsAirSlots(x, y + 1) && b - center.y > UI.cornerWidth)
                                    {
                                        if (IsAirSlots(x - 1, y) && center.x - a > UI.cornerWidth)
                                        {
                                            texture.SetPixel(a, b, Color.clear);
                                        }
                                        if (IsAirSlots(x + 1, y) && a - center.x > UI.cornerWidth)
                                        {
                                            texture.SetPixel(a, b, Color.clear);
                                        }
                                    }
                                }
                            }
                            b_++;
                        }
                        a_++;
                    }
                    a_ = 0;
                }
                await Task.Delay(10);
            }

            // Apply the changes made to the texture
            texture.Apply();
            sprite = Sprite.Create(texture, new Rect(0.0f, 0.0f, info.size.x * UI.boardSlotSize, info.size.y * UI.boardSlotSize), new Vector2(0.5f, 0.5f));
        }
        info.state = GameData.GameState.running;
        Player.Instance.CanStartGame();
        return sprite;
    }
    bool IsAirSlots(int x, int y)
    {
        if(y >= info.size.y || x >= info.size.x || x < 0 || y < 0)
        {
            return true;
        }
        return info.data.boardInfo[x,y].Type == SlotType.empty;
    }
    void HandlePostRun()
    {
        switch(info.state)
        {
            case GameData.GameState.target_reached:
                {
                    UseRemainingMoves();
                }break;
            case GameData.GameState.target_failed:
                {
                    UI.OnGameOver();
                    info.state = GameData.GameState.quit;
                }
                break;
            default:break;
        }
    }
    void UseRemainingMoves()
    {
        info.state = GameData.GameState.using_last_moves;
        _ = StartCoroutine(MakeSpecialUsingMoves());
    }
    IEnumerator MakeSpecialUsingMoves()
    {
        List<Slot> slots = new List<Slot>();
        foreach (var slo in board.board)
        {
            if (slo.phase == MatchItem.Phase.normal && slo.id > 0)
            {
                slots.Add(slo);
            }
        }
        while (info.MovesLeft > 0)
        {
            info.UseMove();
            MakeRandomSpecial(slots);
            float t = 0;
            float len = 1;
            while(t < len)
            {
                t += Time.deltaTime;
                yield return new WaitForEndOfFrame();
            }
            yield return new WaitForEndOfFrame();
        }
        for (int x = 0; x < board.board.GetLength(0); x++)
        {
            for (int y = 0; y < board.board.GetLength(1); y++)
            {
                var pos = new Vector2Int(x, y);
                if (board.IsSlot(pos))
                {
                    var sl = board.Get(pos);
                    if(sl.id > 0 && sl.canDisplace && sl.phase is not MatchItem.Phase.normal)
                    {
                        queuedPops.Add(pos);
                        CheckMatches();
                        while(popping)
                        {
                            yield return new WaitForEndOfFrame();
                        }
                        float t = 0;
                        float len = 1;
                        while (t < len)
                        {
                            t += Time.deltaTime;
                            yield return new WaitForEndOfFrame();
                        }
                    }
                }
            }
        }
        //TODO: change game state here
        info.state = GameData.GameState.quit;
        UI.OnGameOver();
        yield return null;
    }
    void HandleInput()
    {
        if(Input.touchCount == 1)
        {
            Touch touch = Input.GetTouch(0);
            if (touch.phase is TouchPhase.Began)
            {
                selected = Vector2Int.one * -100;
                Ray ray = Camera.main.ScreenPointToRay(touch.position);
                RaycastHit2D hit = Physics2D.Raycast(ray.origin, ray.direction, Mathf.Infinity, UI.layerMask);
                if(hit.collider)
                {
                    Match match = hit.collider.gameObject.GetComponentInParent<Match>();
                    if(match)
                    {
                        selected = match.Position;
                        startPos = touch.position;
                        Debug.Log("selected");
                    }
                }
            }else if(board.IsSlot(selected))
            {
                var endPos = selected + GetDirection();
                if(selected != endPos && board.IsSlot(endPos))
                {
                    Swipe();
                    selected = Vector2Int.one * -100;
                }
            }
        }
        else if (Input.mousePresent)
        {

        }
    }
    private void Update()
    {
        if (info.state is GameData.GameState.running or GameData.GameState.using_last_moves)
        {
            HandleInput();
            if (info.Popped() >= info.data.targetTypeAmount)
            {
                info.state = GameData.GameState.target_reached;
            }else if((info.MovesLeft <= 0))
            {
                info.state = GameData.GameState.target_failed;
            }
            if (Input.GetKeyUp(KeyCode.Escape))
            {
                info.state = GameData.GameState.target_failed;
            }
            if (info.state is GameData.GameState.target_reached or GameData.GameState.target_failed)
            {
                HandlePostRun();
            }
            UI.Update(info);
        }
        else if (info.state is GameData.GameState.quit)
        {
            info.state = GameData.GameState.none;
        }
    }
    bool CanSwitch(Vector2Int selected, Vector2Int target)
    {
        if(IsBoardSwitch(selected, target))
        {
            if(board.Get(selected).phase != MatchItem.Phase.normal || board.Get(target).phase != MatchItem.Phase.normal)
            {
                if(board.Get(selected).phase is MatchItem.Phase.colorbomb || board.Get(target).phase is MatchItem.Phase.colorbomb)
                {
                    return true;
                }
                if (board.Get(selected).phase is not MatchItem.Phase.normal && board.Get(target).phase is not MatchItem.Phase.normal)
                {
                    return true;
                }
            }
            bool found = CheckMatchAfterSwipe(selected.x, selected.y, target.x, target.y, board.Get(selected).id);
            return found;
        }
        return false;
    }
    bool IsBoardSwitch(Vector2Int a, Vector2Int b)
    {
        bool inBoard = IsInBoard(b) && IsInBoard(a);
        return inBoard;
    }
    void Swipe()
    {
        if (info.state is GameData.GameState.running)
        {
            var direction = GetDirection();
            var endPos = selected + direction;
            bool canSwitch = CanSwitch(selected, endPos);
            bool isInBoard = IsBoardSwitch(selected, endPos);
            List<MatchItem.Phase> combinePhases = new() { MatchItem.Phase.verticalStriped, MatchItem.Phase.horizontalStriped, MatchItem.Phase.bomb };
            if (canSwitch)
            {
                info.UseMove();
                var sel = board.Get(selected);
                var tar = board.Get(endPos);
                if(combinePhases.Contains(sel.phase) && combinePhases.Contains(tar.phase))
                {
                    queuedPops.Add(selected);
                    queuedPops.Add(endPos);
                }else if(sel.phase is MatchItem.Phase.colorbomb || tar.phase is MatchItem.Phase.colorbomb)
                {
                    if(sel.phase == tar.phase)
                    {
                        sel.phase = MatchItem.Phase.normal;
                        tar.phase = MatchItem.Phase.normal;
                        foreach (var slot in board.board)
                        {
                            queuedPops.Add(slot.pos);
                        }
                    }
                    else
                    {
                        var cb = sel.phase is MatchItem.Phase.colorbomb ? sel : tar;
                        var els = cb == sel ? tar : sel;
                        cb.id = els.id;
                        queuedPops.Add(cb.pos);
                    }
                }
                SwapSlots(selected, endPos);
                CheckMatches();
            }
            else
            {
                if (isInBoard)
                {
                    SwapSlotsFail(selected, endPos);
                }
            }
            audioControl.Switch(canSwitch);
        }

    }
    void SwapSlots(Vector2Int a, Vector2Int b)
    {
        board.Swap(a, b);
    }
    void SwapSlotsFail(Vector2Int a_, Vector2Int b_)
    {
        if (board.boardItems[a_.x, a_.y])
        {
            board.boardItems[a_.x, a_.y].OnFailedSwap(GetPosition(b_));
        }
        if (board.boardItems[b_.x, b_.y])
        {
            board.boardItems[b_.x, b_.y].OnFailedSwap(GetPosition(a_));
        }
    }
    bool IsInBoard(Vector2Int boardPos)
    {
        return !IsAirSlots(boardPos.x, boardPos.y) && boardPos.x > -1 && boardPos.y > -1 && boardPos.x < info.size.x && boardPos.y < info.size.y;
    }
    Vector2Int GetDirection()
    {
        Vector2 diff = new Vector2(Input.mousePosition.x, Input.mousePosition.y) - startPos;
        if(diff.magnitude < UI.itemDistance)
        {
            return Vector2Int.zero;
        }
        Vector2Int dir;
        if (Input.touchCount == 1)
        {
            diff = Input.GetTouch(0).position - startPos;
        }
        dir = (Mathf.Abs(diff.x) > Mathf.Abs(diff.y) ? (diff.x > 0 ? Vector2Int.right : diff.x < 0 ? Vector2Int.left : Vector2Int.zero) : (diff.y > 0 ? Vector2Int.up : diff.y < 0 ? Vector2Int.down : Vector2Int.zero));
        return dir;
    }
    public void CheckMatches()
    {
        if (!popping)
        {
            popping = true;
            _ = StartCoroutine(OnClear());
        }
    }
    bool CheckMatchAfterSwipe(int a, int b, int x2, int y2, int id)
    {
        var clone = board.Clone();
        clone.SwapVirtual(new(a, b), new(x2, y2));
        return clone.Check().Count > 0;
    }
    public int gravIteration;
    public void CheckGravity()
    {
        bool found = false;
        for (int x = 0; x < info.size.x; x++)
        {
            for (int y = 0; y < info.size.y; y++)
            {
                Vector2Int position = new(x, y);
                Vector2Int hightstPoint = new(x, y);
                Vector2Int motionDirection = new Vector2Int(0, -1);
                SlotType type = info.data.boardInfo[position.x, position.y].Type;
                if (type is SlotType.normal)
                {
                    switch (info.data.gravity)
                    {
                        case LevelInfo.Gravity.up:
                            {
                                //if slot below is air then slot is bottom slot for creation
                                //else move downward and check
                                motionDirection = Vector2Int.up;
                                while (board.IsSlot(new(x, hightstPoint.y - 1)))
                                {
                                    hightstPoint -= motionDirection;
                                }
                            }
                            break;
                        case LevelInfo.Gravity.down:
                            {
                                //if slot above is air then slot is topmost slot for creation
                                //else move upward and check
                                motionDirection = Vector2Int.down;
                                while (board.IsSlot(new(x, hightstPoint.y + 1)))
                                {
                                    hightstPoint -= motionDirection;
                                }
                            }
                            break;
                        case LevelInfo.Gravity.right:
                            {
                                motionDirection = Vector2Int.right;
                                while (board.IsSlot(new(hightstPoint.x - 1, y)))
                                {
                                    hightstPoint -= motionDirection;
                                }
                            }
                            break;
                        case LevelInfo.Gravity.left:
                            {
                                motionDirection = Vector2Int.left;
                                while (board.IsSlot(new(hightstPoint.x + 1, y)))
                                {
                                    hightstPoint -= motionDirection;
                                }
                            }
                            break;
                        default: break;
                    }
                    bool makeNew = board.Get(position).id == 0 && (position == hightstPoint);
                    if (makeNew)
                    {
                        board.Insert(SlotType.normal, position);
                        if (board.boardItems[x, y] == null)
                        {
                            board.MakeAt(position);
                        }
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
                        if (end.id == 0 && info.data.boardInfo[end.pos.x, end.pos.y].Type == SlotType.normal)
                        {
                            SwapSlots(position, end.pos);
                        }
                        found = true;

                    }
                }
            }
        }
        if (found && gravIteration < 10)
        {
            gravIteration++;
            CheckGravity();
        }
        else
        {
            gravIteration = 0; 
            CheckMatches();
        }
    }
    internal Vector3 GetPosition(Vector2 boardPos)
    {
        float _x = boardPos.x / info.size.x;
        float _y = boardPos.y / info.size.y;
        Vector3 edge = (new Vector3((info.size.x * -0.5f), (info.size.y * 0.5f), 0) * (UI.itemDistance));
        Vector3 a = (new Vector3(boardPos.x - (info.size.x * .5f), boardPos.y - (info.size.x * .5f), 0) * UI.itemDistance) + (new Vector3(0.5f, 0.5f) * UI.itemDistance);
        return a;
    }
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
    internal void ForceDestroySlot(Slot s)
    {
        board.Get(new Vector2Int(s.pos.x, s.pos.y)).id = 0;
        CheckGravity();
    }
    int combo = 1;
    IEnumerator OnClear()
    {
        List<MatchItem.Phase> specials = new() { MatchItem.Phase.verticalStriped, MatchItem.Phase.horizontalStriped, MatchItem.Phase.bomb, MatchItem.Phase.colorbomb };
        var matchedItems = board.Check();
        queuedPops.Clear();
        bool checkGrav = matchedItems.Count > 0;
        bool postMove = info.MovesLeft < info.data.maxMoves;
        bool special = false;
        if (matchedItems.Count > 0)
        {
            if (combo > 1 && postMove)
            {
                audioControl.groups[0].Play(combo - 1);
            }
            foreach (var pos in matchedItems)
            {
                var slot = board.Get(pos);
                if(!special && specials.Contains(slot.phase))
                {
                    special = true;
                }
                if (slot.justMadeSpecial)
                {
                    slot.justMadeSpecial = false;
                }
                else
                {
                    Pop(slot, slot.phase is not MatchItem.Phase.search);
                }
            }
            combo++;
        }
        else
        {
            if (combo > 3 && postMove)
            {
                audioControl.groups[1].Play();
            }
            combo = 1;
        }
        board.MakeSpecial();
        yield return new WaitForSeconds(special ? .25f : 0.1f);
        popping = false;
        if(checkGrav)
        {
            CheckGravity();
        }
        yield break;
    }
    void PopSpecial(Slot slot)
    {
        var trail = new GameObject($"{slot.pos} {slot.phase} trail").AddComponent<SpecialEffectPrefab>();
        trail.OnPopSpecial(slot);

    }

    public void Pop(Slot slot, bool instant = true)
    {
        if(slot.phase is MatchItem.Phase.horizontalStriped or MatchItem.Phase.verticalStriped or MatchItem.Phase.colorbomb)
        {
            PopSpecial(slot);
        }
        var item = board.boardItems[slot.pos.x, slot.pos.y];
        info.OnPop(slot, combo);
        instant = slot.phase is not MatchItem.Phase.search;
        if (item != null && !item.popped)
        {
            switch (slot.phase)
            {
                case MatchItem.Phase.horizontalStriped:
                    {
                        ActivateHorizontalSweep(slot);
                    }
                    break;
                case MatchItem.Phase.verticalStriped:
                    {
                        ActivateVerticalSweep(slot);
                    }
                    break;
                case MatchItem.Phase.bomb:
                    {
                        ActivateBomb(slot);
                    }
                    break;
                case MatchItem.Phase.search:
                    {
                        item.PopSearch();
                    }
                    break;
                case MatchItem.Phase.colorbomb:
                    {
                        ActivateColorBomb(slot);
                    }
                    break;
                default: break;
            }
            if (instant)
            {
                item.Pop();
            }
        }
    }
    void ActivateHorizontalSweep(Slot start)
    {
        for (int i = 0; i < info.size.x; i++)
        {
            var pos = board.Get(new Vector2Int(i, start.pos.y)).pos;
            if (pos != start.pos)
            {
                switch (info.data.boardInfo[pos.x, pos.y].Type)
                {
                    case SlotType.normal:
                        {
                            if (board.boardItems[pos.x, pos.y] != null && !board.boardItems[pos.x, pos.y].popped)
                            {
                                if (!queuedPops.Contains(pos) && board.boardItems[pos.x, pos.y] != null)
                                {
                                    queuedPops.Add(pos);
                                }
                            }
                        }
                        break;
                    case SlotType.twoBreak:
                        {
                            board.Get(pos).Break();
                        }
                        break;
                }
            }
        }
    }
    void ActivateVerticalSweep(Slot start)
    {
        for (int i = 0; i < info.size.y; i++)
        {
            var pos = new Vector2Int(start.pos.x, i);
            if (pos != start.pos)
            {
                switch(info.data.boardInfo[pos.x, pos.y].Type)
                {
                    case SlotType.normal:
                        {
                            if (board.boardItems[pos.x, pos.y] != null && !board.boardItems[pos.x, pos.y].popped)
                            {
                                if (!queuedPops.Contains(pos) && board.boardItems[pos.x, pos.y] != null)
                                {
                                    queuedPops.Add(pos);
                                }
                            }
                        }
                        break;
                    case SlotType.twoBreak:
                        {
                            board.Get(pos).Break();
                        }
                        break;
                }
            }
        }
    }
    void ActivateBomb(Slot start)
    {
        List<Vector2Int> range = new()
        {
            new(-1, -1), new(-1, 0),new(-1, 1),
            new(0, -1),new(0, 1),
            new(1, -1),new(1, 0),new(1, 1),
        };
        foreach(var point in range)
        {
            var pos = point + start.pos;
            if (pos != start.pos && board.IsInBoard(pos))
            {
                switch (info.data.boardInfo[pos.x, pos.y].Type)
                {
                    case SlotType.normal:
                        {
                            if (board.boardItems[pos.x, pos.y] != null && !board.boardItems[pos.x, pos.y].popped)
                            {
                                if (!queuedPops.Contains(pos) && board.boardItems[pos.x, pos.y] != null)
                                {
                                    queuedPops.Add(pos);
                                }
                            }
                        }
                        break;
                    case SlotType.twoBreak:
                        {
                            board.Get(pos).Break();
                        }
                        break;
                }
            }
        }
    }
    internal Slot ActivateSearch(Slot start)
    {
        List<Slot> slots = new List<Slot>();
        for (int x = 0; x < info.size.x; x++)
        {
            for (int y = info.size.y - 1; y > 0; y--)
            {
                if (board.Get(x, y).id == start.id && board.boardItems[x, y] != null && !board.boardItems[x, y].popped && new Vector2Int(x, y) != start.pos)
                {
                    slots.Add(board.Get(x, y));
                }
            }
        }
        if(slots.Count > 0)
        {
            var pick = slots[UnityEngine.Random.Range(0, slots.Count)];
            return pick;
        }
        start.phase = MatchItem.Phase.normal;
        return start;
    }
    void ActivateColorBomb(Slot start)
    {
        var sameID = board.OfSameID(start.id);
        foreach(var id in sameID)
        {
            queuedPops.Add(id.pos);
        }
    }

    internal void ForceClearBoard()
    {
        UI.boardBG.sprite = null;
        StaticShortcuts.ClearChildren(UI.content);
    }
    internal MatchItem.PhaseDetails GetColorBombPhase()
    {
        return colorBombPhase;
    }
    public void OnPause()
    {
        info.state = info.state == GameData.GameState.running ? GameData.GameState.paused : GameData.GameState.running;
    }
    public void OnGoToMainMenu()
    {
        StopAllCoroutines();
        ForceClearBoard();
        info.state = GameData.GameState.none;
        UI.gameover.SetActive(false);
        UI.mainControl.SetActiveBox(0);
    }
    public void Quit()
    {
        info.state = GameData.GameState.target_failed;
        HandlePostRun();
    }
    private void OnDestroy()
    {
        
    }
    [System.Serializable]
    public class UIElements
    {
        public ScreenControl mainControl;
        public TMP_Text currentScore, moves;
        public ProgressBar progress;
        public Image targetItem;
        public TMP_Text targetAmount;
        public Image[] stars;

        public Transform content;
        public SpriteRenderer boardBG;
        public Match prefab;
        public LayerMask layerMask;
        public int boardSlotSize = 100;
        public int itemSize = 50;
        public float itemDistance = 1;
        public int cornerRadius = -5, cornerWidth = 10;
        internal void Update(GameData info)
        {
            currentScore.text = StaticShortcuts.AddCommasToNumber(info.CurrentScore);
            progress.currentValue = info.GetScoreProgress();
            moves.text = $"{info.MovesLeft}";
            for (int i = 0; i < 3; i++)
            {
                bool star = info.GetScoreProgress() >= (i == 0 ? .5f : i == 1 ? .7f : 1f);
                stars[i].color = star ? Color.yellow : Color.clear;
            }
            targetAmount.text = $"{info.Popped()} / {info.data.targetTypeAmount}";
        }

        public GameObject gameover;
        public TMP_Text finalScore;
        public Image[] resultStars;
        [Header("Win")]
        public GameObject winParent;
        [Header("Lose")]
        public GameObject loseParent;
        public void OnGameOver()
        {
            gameover.SetActive(true);
            bool won = Instance.info.Popped() >= Instance.info.data.targetTypeAmount;
            winParent.SetActive(won);
            loseParent.SetActive(!won);
            _ = Instance.StartCoroutine(OnGameFinish(won));
        }
        IEnumerator OnGameFinish(bool won)
        {
            if (won)
            {
                var result = LevelGroup.Instance.levelsInfo[LevelSelector.Instance.currentLevel];
                result.maxScore = Mathf.Max(result.maxScore, Instance.info.CurrentScore);
                result.lastScore = Instance.info.CurrentScore;
                LevelGroup.Instance.OnSave();
                FruitBlast.Player.Player.Instance.OnWonGame(result.lastScore);
            }
            for (int i = 0; i < 3; i++)
            {
                resultStars[i].color = Color.clear;
            }
            float time = 0;
            float length = 1f;
            while(time < length)
            {
                time += Time.deltaTime;
                float score = Mathf.FloorToInt(Mathf.Lerp(0, Instance.info.CurrentScore, time / length));
                finalScore.text = StaticShortcuts.AddCommasToNumber((int)score);
                for (int i = 0; i < Mathf.Min(3, 3 * (time / length)); i++)
                {
                    bool showStar = (score / Instance.info.data.targetScore) >= (i == 0 ? .5f : i == 1 ? .7f : 1f);
                    resultStars[i].color = showStar ? Color.white : Color.clear;
                }
                yield return new WaitForEndOfFrame();
            }
            yield break;
        }
    }
}