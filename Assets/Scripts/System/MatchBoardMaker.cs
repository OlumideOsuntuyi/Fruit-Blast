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
    public int slotSize;
    public int itemSize;
    public int cornerRadius, cornerWidth;
    public bool startEditing, fastEdit;
    public Image content;
    public Vector2Int selected;
    internal static Dictionary<SlotType, MatchEditorItem> items = new();
    [SerializeField] private List<MatchEditorItem> _allMatchItems = new();
    public BoardData boardData = new();
    public List<Sprite> normalIcons = new();
    private void Awake()
    {
        foreach (var item in _allMatchItems)
        {
            if (!items.ContainsKey(item.slotType))
            {
                items.Add(item.slotType, item);
            }
        }
    }
    private void Update()
    {
        if (startEditing)
        {
            UI.size.text = $"{size.x} x {size.y}";
            UI.mustEnterName.SetActive(UI.boardName.text.Length < 1);
        }
    }
    void Clear()
    {
        _size = new(0, 0);
        foreach (var i in slots)
        {
            Destroy(i.Value.gameObject);
        }
        slots.Clear();
        boardData = new();
    }
    public void LoadBoard(BoardInfo board)
    {
        Clear();
        startEditing = true;
        UI.boardName.text = board.name;
        ChangeSize(board.x, board.y);
        for (int row = 0; row < board.rows.Count; row++)
        {
            for (int column = 0; column < board.rows[row].columns.Count; column++)
            {
                selected = new(row, column);
                ChangeSelected((int)board[row, column].Type);
            }
        }
        
        UI.control.SetActiveBox(1);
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
        if(!board.name.Contains("default"))
        {
            FileHandler.SaveObject(board, board.SavePath);
        }
    }
    public BoardInfo EditedBoard()
    {
        List<BoardInfo.Row> rows = new();
        for (int x = 0; x < size.x; x++)
        {
            List<BoardInfo.Row.Column> columns = new();
            for (int y = 0; y < size.y; y++)
            {
                columns.Add(new BoardInfo.Row.Column(slots[new Vector2Int(x, y)].slotType));
            }
            rows.Add(new(columns));
        }
        return new BoardInfo(rows, boardData.maxItemTypes, boardData.maxTargetAmount, boardData.excludeGravityTypes);
    }
    void CreateBoard()
    {
        if (size.x > 0 && size.y > 0)
        {
            // Create a new Texture2D for the board
            Texture2D texture = new Texture2D(size.x * slotSize, size.y * slotSize);
            float mdSz = slotSize * .5f;
            // Loop through each slot in the board
            for (int x = 0; x < size.x; x++)
            {
                for (int y = 0; y < size.y; y++)
                {
                    Color col = ((x % 2 == 0 && y % 2 == 1) || (x % 2 == 1&& y % 2 == 0)) ? new Color(.7f, .7f, .7f, 1) : Color.white;
                    int a_ = 0;
                    int b_ = 0;
                    float xC = ((x + .5f) * slotSize);
                    float yC = ((y + .5f) * slotSize);
                    Vector2 center = new Vector2(xC, yC);
                    for (int a = (x * slotSize); a < ((x + 1) * slotSize); a++)
                    {
                        b_ = 0;
                        for (int b = (y * slotSize); b < ((y + 1) * slotSize); b++)
                        {
                            // Check if the current slot is an air slot
                            if (airSlots(x, y))
                            {
                                // If it is, make it transparent
                                texture.SetPixel(a, b, Color.clear);

                                // Check for rounded corners for non-air slots in all directions
                                if (Vector2.Distance(new Vector2(a, b), center) > mdSz - cornerRadius)
                                {
                                    //top
                                    //if slot above which is above visually meaning center < a
                                    if (!airSlots(x, y - 1) && center.y - b > cornerWidth)
                                    {
                                        if (!airSlots(x - 1, y) && center.x - a > cornerWidth)
                                        {
                                            texture.SetPixel(a, b, col);
                                        }
                                        if (!airSlots(x + 1, y) && a - center.x > cornerWidth)
                                        {
                                            texture.SetPixel(a, b, col);
                                        }
                                    }
                                    if (!airSlots(x, y + 1) && b - center.y > cornerWidth)
                                    {
                                        if (!airSlots(x - 1, y) && center.x - a > cornerWidth)
                                        {
                                            texture.SetPixel(a, b, col);
                                        }
                                        if (!airSlots(x + 1, y) && a - center.x > cornerWidth)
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
                                if (Vector2.Distance(new Vector2(a, b), center) > mdSz - cornerRadius)
                                {
                                    //top
                                    if (airSlots(x, y - 1) && center.y - b > cornerWidth)
                                    {
                                        if (airSlots(x - 1, y) && center.x - a > cornerWidth)
                                        {
                                            texture.SetPixel(a, b, Color.clear);
                                        }
                                        if (airSlots(x + 1, y) && a - center.x > cornerWidth)
                                        {
                                            texture.SetPixel(a, b, Color.clear);
                                        }
                                    }
                                    //bottom
                                    if (airSlots(x, y + 1) && b - center.y > cornerWidth)
                                    {
                                        if (airSlots(x - 1, y) && center.x - a > cornerWidth)
                                        {
                                            texture.SetPixel(a, b, Color.clear);
                                        }
                                        if (airSlots(x + 1, y) && a - center.x > cornerWidth)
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
            }

            // Apply the changes made to the texture
            texture.Apply();

            // Create a new Sprite using the texture
            Sprite sprite = Sprite.Create(texture, new Rect(0.0f, 0.0f, size.x * slotSize, size.y * slotSize), new Vector2(0.5f, 0.5f));
            content.sprite = sprite;
        }
        else
        {
            content.sprite = null;
        }
        content.rectTransform.sizeDelta = Vector2.Scale(new Vector2(size.x, size.y) * (slotSize), Vector2.one * 1);
    }

    internal Vector3 GetPosition(Vector2 boardPos)
    {
        float _x = boardPos.x / size.x;
        float _y = boardPos.y / size.y;
        Vector3 edge = (new Vector3((size.x * -0.5f), (size.y * 0.5f), 0) * (slotSize));
        Vector3 a = (new Vector3(boardPos.x - (size.x * .5f), boardPos.y - (size.x * .5f), 0) * slotSize) + (new Vector3(0.5f, 0.5f, 0) * slotSize);
        return a;
    }
    public void AddX(int dir)
    {
        if(size.x + dir >= 0)
        {
            ChangeSize(dir, 0);
        }
    }
    public void AddY(int dir)
    {
        if (size.y + dir >= 0)
        {
            ChangeSize(0, dir);
        }
    }
    public void ChangeSize(int width, int height)
    {
        Vector2Int sz = new(width, height);
        int diffX = sz.x;
        int diffY = sz.y;
        if(diffX > 0)
        {
            AddSlots(Axis.x, diffX);
        }
        else
        {
            RemoveSlots(Axis.x, diffX);
        }

        if(diffY > 0)
        {
            AddSlots(Axis.y, diffY);
        }
        else
        {
            RemoveSlots(Axis.y, diffY);
        }
        _size += sz;
        if(!fastEdit)
        {
            CreateBoard();
        }
    }
    void AddSlots(Axis axis, int start)
    {
        for (int j = 0; j < (axis is Axis.x ? size.y : size.x); j++)
        {
            for (int i = (axis is Axis.x ? size.x : size.y); i < (axis is Axis.x ? size.x : size.y) + start; i++)
            {
                var pos = (axis is Axis.x ? new Vector2Int(i, j) : new Vector2Int(j, i));
                GameObject g = new($"{pos}");
                g.transform.parent = content.transform;
                LevelBoardEditSlot slot = g.AddComponent<LevelBoardEditSlot>();
                slot.pos = pos;
                slots.Add(pos, slot);
            }
        }
    }
    void RemoveSlots(Axis axis, int start)
    {
        for (int j = 0; j < (axis is Axis.x ? size.y : size.x); j++)
        {
            for (int i = (axis is Axis.x ? size.x : size.y); i >= (axis is Axis.x ? size.x : size.y) + start; i--)
            {
                var pos = (axis is Axis.x ? new Vector2Int(i, j) : new Vector2Int(j, i));
                if (slots.ContainsKey(pos))
                {
                    var slot = slots[pos];
                    slots.Remove(pos);
                    Destroy(slot.gameObject);
                }
            }
        }
    }
    public bool airSlots(int x, int y)
    {
        if(slots.ContainsKey(new(x, y)))
        {
            return slots[new(x, y)].slotType == SlotType.empty;
        }
        return true;
    }
    public void Select(LevelBoardEditSlot slot)
    {
        selected = slot.pos;
        UI.currentlySelected.transform.position = slot.transform.position;
    }
    public void ChangeSelected(int type)
    {
        SlotType tp = type == 0 ? SlotType.empty : (type == 1 ? SlotType.normal : (type == 2 ? SlotType.permanent : SlotType.twoBreak));
        slots[selected].slotType = tp;
        if(!fastEdit)
        {
            CreateBoard();
        }
    }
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
public enum Axis { x, y}
public enum SlotType { empty, normal, permanent, twoBreak }


public static class List_Extensions
{
    public static T Randomize<T>(this List<T> self)
    {
        return self[UnityEngine.Random.Range(0, self.Count)];
    }
    public static List<T> ShuffleListInChunks<T>(this List<T> list, int chunkSize, int subChunkSize, bool randomizeChunk)
    {
        if (list == null)
        {
            Debug.LogWarning("List is null. Cannot shuffle.");
            return null;
        }
        List<List<T>> chunks = new();
        int possibleAmunt = Mathf.CeilToInt(list.Count / (chunkSize * 1f));
        
        for (int c = 0; c < possibleAmunt; c++)
        {
            int start = c * chunkSize;
            int end = Mathf.Clamp((c + 1) * chunkSize, 0, list.Count);
            List<T> chunk = new();
            for (int index = start; index < end; index++)
            {
                chunk.Add(list[index]);
            }
            ShuffleChunk(chunk, subChunkSize);
            chunks.Add(chunk);
        }
        if(randomizeChunk)
        {
            ShuffleChunk(chunks, chunkSize);
        }
        List<T> shuffledList = new List<T>(list);
        foreach(var c in chunks)
        {
            foreach(var t in c)
            {
                shuffledList.Add(t);
            }
        }
        return shuffledList;
    }
    private static void ShuffleChunk<T>(List<T> list, int start, int end, int subChunkSize)
    {
        System.Random rng = new System.Random();

        int chunkSize = end - start;
        while (chunkSize > 0)
        {
            int subChunkEnd = start + Mathf.Min(subChunkSize, chunkSize);
            ShuffleSubChunk(list, start, subChunkEnd);
            chunkSize -= subChunkSize;
            start = subChunkEnd;
        }
    }

    private static void ShuffleSubChunk<T>(List<T> list, int start, int end)
    {
        int subChunkSize = end - start;
        while (subChunkSize > 1)
        {
            subChunkSize--;
            int randomIndex = UnityEngine.Random.Range(start, end);

            // Swap elements within the sub-chunk
            T value = list[randomIndex];
            list[randomIndex] = list[start + subChunkSize];
            list[start + subChunkSize] = value;
        }
    }
    private static void ShuffleChunk<T>(List<T> list, int subChunkSize)
    {
        System.Random rng = new System.Random();
        int end = list.Count;
        int start = 0;
        int chunkSize = end - start;
        while (chunkSize > 0)
        {
            int subChunkEnd = start + Mathf.Min(subChunkSize, chunkSize);
            ShuffleSubChunk(list, start, subChunkEnd);
            chunkSize -= subChunkSize;
            start = subChunkEnd;
        }
    }
}