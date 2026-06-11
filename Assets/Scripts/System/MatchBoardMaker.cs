using System.Collections;
using System.Collections.Generic;
using System.IO;

using FruitBlast;

using TMPro;

using UnityEngine;
using UnityEngine.UI;

public class MatchBoardMaker : Singleton<MatchBoardMaker>
{
    public Vector2 _size;
    public Vector2Int size => Vector2Int.FloorToInt(_size);
    public Dictionary<Vector2Int, LevelBoardEditSlot> slots = new();
    public int itemSize;
    public bool startEditing, fastEdit, changePermanentToBreakable;
    public Vector2Int selected;
    internal static Dictionary<SlotType, MatchEditorItem> items = new();
    [SerializeField] private List<MatchEditorItem> _allMatchItems = new();
    public BoardData boardData = new();
    public List<Sprite> normalIcons = new();

    // ── Changed: was `public Image content` ──────────────────────────────────
    public BoardGraphic boardGraphic;
    // ─────────────────────────────────────────────────────────────────────────

    private void Awake()
    {
        foreach (var item in _allMatchItems)
            if (!items.ContainsKey(item.slotType))
                items.Add(item.slotType, item);
    }

    private void Update()
    {
        if (startEditing)
        {
            UI.size.text = $"{size.x} x {size.y}";
            UI.mustEnterName.SetActive(UI.boardName.text.Length < 1);
        }
    }

    // ── Board creation ────────────────────────────────────────────────────────
    void CreateBoard()
    {
        if (size.x > 0 && size.y > 0)
            boardGraphic.SetBoard(size, BuildActiveArray());
        else
            boardGraphic.SetBoard(Vector2Int.zero, null);
    }

    bool[,] BuildActiveArray()
    {
        var arr = new bool[size.x, size.y];
        for (int x = 0; x < size.x; x++)
            for (int y = 0; y < size.y; y++)
                arr[x, y] = slots.TryGetValue(new Vector2Int(x, y), out var slot)
                             && slot.slotType != SlotType.empty;
        return arr;
    }

    // ── Lifecycle ─────────────────────────────────────────────────────────────
    void Clear()
    {
        _size = Vector2.zero;
        foreach (var i in slots) Destroy(i.Value.gameObject);
        slots.Clear();
        boardData = new();
    }

    public void LoadBoard(BoardInfo board)
    {
        Clear();
        startEditing = true;
        UI.boardName.text = board.name;
        ChangeSize(0, 0);
        _ = StartCoroutine(OnLoad(board));
    }

    IEnumerator OnLoad(BoardInfo board)
    {
        fastEdit = true;
        for (int row = 0; row < board.x; row++) AddX(1);
        for (int col = 0; col < board.y; col++) AddY(1);

        for (int row = 0; row < board.rows.Count; row++)
            for (int col = 0; col < board.rows[row].columns.Count; col++)
            {
                Select(slots[new(row, col)]);
                int typeVal = changePermanentToBreakable
                             && board[row, col].type == SlotType.permanent
                             ? (int)SlotType.twoBreak
                             : (int)board[row, col].type;
                ChangeSelected(typeVal);
                yield return new WaitForEndOfFrame();
            }

        fastEdit = false;
        CreateBoard();
        UI.control.SetActiveBox(1);
        Debug.Log($"Empty[{board.Count(SlotType.empty)}] - Normal[{board.Count(SlotType.normal)}] - " +
                  $"Breakable[{board.Count(SlotType.twoBreak)}] - Permanent[{board.Count(SlotType.permanent)}]");
    }

    public void StartEditing()
    {
        Clear();
        startEditing = true;
        UI.boardName.text = "";
        UI.control.SetActiveBox(1);
        CreateBoard();
    }

    public void StopEditing()
    {
        startEditing = false;
        UI.control.SetActiveBox(0);
    }

    public void SaveBoard()
    {
        var board = EditedBoard();
        board.name = UI.boardName.text;
        if (!board.name.Contains("default"))
            FileHandler.SaveObject(board, board.SavePath);
    }

    public BoardInfo EditedBoard()
    {
        var rows = new List<BoardInfo.Row>();
        for (int x = 0; x < size.x; x++)
        {
            var cols = new List<BoardInfo.Row.Column>();
            for (int y = 0; y < size.y; y++)
                cols.Add(new BoardInfo.Row.Column(slots[new Vector2Int(x, y)].slotType));
            rows.Add(new(cols));
        }
        return new BoardInfo(rows, boardData.maxItemTypes, boardData.maxTargetAmount,
                             boardData.excludeGravityTypes);
    }

    public void AddX(int dir) { if (size.x + dir >= 0) ChangeSize(dir, 0); }
    public void AddY(int dir) { if (size.y + dir >= 0) ChangeSize(0, dir); }

    public void ChangeSize(int width, int height)
    {
        if (width > 0) AddSlots(Axis.x, width);
        else RemoveSlots(Axis.x, width);
        if (height > 0) AddSlots(Axis.y, height);
        else RemoveSlots(Axis.y, height);
        _size += new Vector2(width, height);
        if (!fastEdit) CreateBoard();
    }

    void AddSlots(Axis axis, int count)
    {
        for (int j = 0; j < (axis == Axis.x ? size.y : size.x); j++)
            for (int i = (axis == Axis.x ? size.x : size.y);
                     i < (axis == Axis.x ? size.x : size.y) + count; i++)
            {
                var pos = axis == Axis.x ? new Vector2Int(i, j) : new Vector2Int(j, i);
                var g = new GameObject($"{pos}");
                g.transform.parent = boardGraphic.transform;   // was: content.transform
                var slot = g.AddComponent<LevelBoardEditSlot>();
                slot.pos = pos;
                slots.Add(pos, slot);
            }
    }

    void RemoveSlots(Axis axis, int count)
    {
        for (int j = 0; j < (axis == Axis.x ? size.y : size.x); j++)
            for (int i = (axis == Axis.x ? size.x : size.y);
                     i >= (axis == Axis.x ? size.x : size.y) + count; i--)
            {
                var pos = axis == Axis.x ? new Vector2Int(i, j) : new Vector2Int(j, i);
                if (!slots.TryGetValue(pos, out var slot)) continue;
                slots.Remove(pos);
                Destroy(slot.gameObject);
            }
    }

    public bool airSlots(int x, int y) =>
        !slots.TryGetValue(new(x, y), out var s) || s.slotType == SlotType.empty;

    public void Select(LevelBoardEditSlot slot)
    {
        selected = slot.pos;
        UI.currentlySelected.transform.position = slot.transform.position;
    }

    public void Select(Vector2Int cell)
    {
        Select(slots[cell]);
    }

    public void ChangeSelected(int type)
    {
        bool wasEmpty = slots[selected].slotType == SlotType.empty;
        bool willBeEmpty = type == (int)SlotType.empty;

        slots[selected].slotType = (SlotType)type;

        if (!fastEdit && wasEmpty != willBeEmpty)
            CreateBoard();
    }

    // pixelsPerUnit = slotSize  →  1 slot = 1 world unit.
    internal Vector3 GetPosition(Vector2 boardPos)
    {
        return new Vector3(
            boardPos.x - size.x * .5f + .5f,
            boardPos.y - size.y * .5f + .5f,
            0f);
    }

    // ── UI / data ─────────────────────────────────────────────────────────────

    public UIElements UI;

    [System.Serializable]
    public class UIElements
    {
        public ScreenControl control;
        public Numpad numpad;
        public GameObject currentlySelected, mustEnterName, onSave;
        public TMP_InputField boardName;
        public TMP_Text size;
        public Color[] colors;
    }

    [System.Serializable]
    public class BoardData
    {
        public string boardName;
        public List<LevelInfo.Gravity> excludeGravityTypes = new();
        public int maxItemTypes, maxTargetAmount;
    }
}

public enum Axis { x, y }
public enum SlotType { empty, normal, twoBreak, permanent }

public static class List_Extensions
{
    public static T Randomize<T>(this List<T> self)
        => self[UnityEngine.Random.Range(0, self.Count)];

    public static List<T> ShuffleListInChunks<T>(this List<T> list,
        int chunkSize, int subChunkSize, bool randomizeChunk)
    {
        if (list == null) { Debug.LogWarning("List is null."); return null; }

        List<List<T>> chunks = new();
        int possible = Mathf.CeilToInt(list.Count / (chunkSize * 1f));
        for (int c = 0; c < possible; c++)
        {
            int start = c * chunkSize;
            int end = Mathf.Clamp((c + 1) * chunkSize, 0, list.Count);
            List<T> chunk = new();
            for (int i = start; i < end; i++) chunk.Add(list[i]);
            ShuffleChunk(chunk, subChunkSize);
            chunks.Add(chunk);
        }
        if (randomizeChunk) ShuffleChunk(chunks, chunkSize);

        List<T> result = new(list);
        foreach (var c in chunks) foreach (var t in c) result.Add(t);
        return result;
    }

    static void ShuffleChunk<T>(List<T> list, int subChunkSize)
    {
        int end = list.Count, start = 0, chunkSize = end - start;
        while (chunkSize > 0)
        {
            int subEnd = start + Mathf.Min(subChunkSize, chunkSize);
            ShuffleSubChunk(list, start, subEnd);
            chunkSize -= subChunkSize;
            start = subEnd;
        }
    }

    static void ShuffleSubChunk<T>(List<T> list, int start, int end)
    {
        int sz = end - start;
        while (sz > 1)
        {
            sz--;
            int ri = UnityEngine.Random.Range(start, end);
            (list[start + sz], list[ri]) = (list[ri], list[start + sz]);
        }
    }
}