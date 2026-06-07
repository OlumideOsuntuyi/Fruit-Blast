
using System.Collections.Generic;
using System.IO;

using Level.Creator;

[System.Serializable]
public class BoardInfo
{
    public string name;
    public float difficulty => Difficulty();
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
        this.maxItemType = maxItemType;
        this.maxTargetAmount = maxTargetAmount;

    }
    public int Normal()
    {
        return Count(SlotType.normal);
    }
    public int Breakable()
    {
        return Count(SlotType.twoBreak);
    }
    public int Permanent()
    {
        return Count(SlotType.permanent);
    }
    public int Count(SlotType type)
    {
        int count = 0;
        foreach(var r in rows)
        {
            foreach(var c in r.columns)
            {
                if(c.type == type)
                {
                    count++;
                }
            }
        }
        return count;
    }
    public static readonly Dictionary<SlotType, float> typeScore = new()
    {
        {SlotType.empty, 1.5f }, {SlotType.normal, 1 },{SlotType.twoBreak, 12 },{SlotType.permanent, 24 }
    };
    public float Difficulty()
    {
        float score = 0;
        for (int i = 0; i < (int)SlotType.permanent; i++)
        {
            score += typeScore[(SlotType)i];
        }
        return score / (9 * 9 * .5f);
    }
    public SlotType Heaviest()
    {
        SlotType type = SlotType.empty;
        float maxSxore = float.MinValue;
        for (int i = 0; i < (int)SlotType.permanent; i++)
        {
            var tp = (SlotType)i;
            float scr = typeScore[tp] * Count(tp);
            if (maxSxore <= scr)
            {
                maxSxore = scr;
            }
        }
        return type;
    }
    public float Weight(SlotType type)
    {
        return Count(type) / (x * y * 1f);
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