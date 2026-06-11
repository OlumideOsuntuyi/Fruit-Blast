
using System.Collections.Generic;

using FruitBlast;

using Level.Creator;

using LostOasis;

using UnityEngine;

[ExecuteInEditMode]
public class BoardGroup : Singleton<BoardGroup>
{
    public List<BoardInfo> boards = new();
    [SerializeField] private BoardListScriptable scriptable;
    public void GetBoards()
    {
        if(Application.isPlaying)
        {
            boards = DeepCopyHelper.DeepCopy(scriptable.boards);
        }
        else
        {
            var boards = FileHandler.GetAllFilesInDirectory<BoardInfo>(BoardEditorList.SavePath, ".board", false);
            this.boards = boards;
            scriptable.boards = DeepCopyHelper.DeepCopy(boards);
        }
        GetDefaultBoards();
    }

    void GetDefaultBoards()
    {
        int[] sizes = { 9, 8, 7 };
        foreach(var s in sizes)
        {
            boards.Add(GetNormalBoard(s));
        }
    }

    private void Awake()
    {
        if(Application.isEditor)
        {
            GetBoards();
        }
    }

    public bool IsValidName(string name)
    {
        foreach(var b in boards)
        {
            if(name.Trim() == b.name.Trim())
            {
                return false;
            }
        }
        return true;
    }

    public BoardInfo GetNormalBoard(int a)
    {
        List<BoardInfo.Row> rows = new();
        for (int x = 0; x < a; x++)
        {
            List<BoardInfo.Row.Column> columns = new();
            for (int y = 0; y < a; y++)
            {
                columns.Add(new BoardInfo.Row.Column(SlotType.normal));
            }
            rows.Add(new(columns));
        }
        var b = new BoardInfo(rows, 6, 15 - (9 - a), new());
        b.name = $"defaultx{a}";
        return b;
    }
}