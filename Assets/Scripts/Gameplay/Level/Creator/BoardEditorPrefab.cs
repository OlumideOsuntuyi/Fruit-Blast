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
            details.text = $"X: {board.x} y: {board.y} -> {board.maxItemType} Max";
            this.board = board;
        }
        public void Open()
        {
            MatchBoardMaker.Instance.LoadBoard(board);
        }
    }
}
