using System.Collections;
using System.Collections.Generic;

using TMPro;

using UnityEngine;

namespace FruitBlast.Prefab
{
    public class BoardEditorPrefab : MonoBehaviour
    {
        public TMP_Text title, details;
        public BoardInfo board;
        public void Set(int index, BoardInfo board)
        {
            title.text = $"{index + 1}. {board.name}";
            details.text = $"X: {board.x} y: {board.y} -> {Count(SlotType.normal)} normal - {Count(SlotType.empty)} empty";
            this.board = board;
        }
        int Count(SlotType type)
        {
            int count = 0;
            foreach(var r in board.rows)
            {
                foreach(var c in r.columns)
                {
                    if(c.Type == type)
                    {
                        count++;
                    }
                }
            }
            return 0;
        }
        public void Open()
        {
            MatchBoardMaker.Instance.LoadBoard(board);
        }
    }
}
