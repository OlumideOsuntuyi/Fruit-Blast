
using System.Collections.Generic;
using System.IO;

using Level.Creator;

using UnityEngine;

[System.Serializable]
public class BoardInfo
{
    public string name;
    public int difficulty;
    public int x;
    public int y;
    public int maxItemType = 6;
    public int maxTargetAmount = 10;
    public List<Row> rows = new();
    public List<LevelInfo.Gravity> excludeGravityTypes = new();
    public string SavePath => Path.Combine(BoardEditorList.SavePath, $"{name.Trim()}.board");
    public Row.Column this[int x, int y]
    {
        get
        {
            return rows[x][y];
        }
    }
    public BoardInfo(List<Row> rows, int maxItemType, int maxTargetAmount, List<LevelInfo.Gravity> excludeGravityTypes)
    {
        this.rows = rows;
        this.excludeGravityTypes = excludeGravityTypes;
        x = rows.Count;
        y = rows[0].Length;
        difficulty = (int)Mathf.Sqrt(82 - (x * y));
        this.maxItemType = maxItemType;
        this.maxTargetAmount = maxTargetAmount;

    }
    [System.Serializable]
    public class Row
    {
        public List<Column> columns = new();

        public Column this[int x]
        {
            get
            {
                return columns[x];
            }
        }
        public int Length
        {
            get
            {
                return columns.Count;
            }
        }
        public Row(List<Column> columns)
        {
            this.columns = columns;
        }
        [System.Serializable]
        public class Column
        {
            public SlotType Type => type;
            public SlotType type = SlotType.normal;
            public Column(SlotType type)
            {
                this.type = type;
            }
        }
    }

}