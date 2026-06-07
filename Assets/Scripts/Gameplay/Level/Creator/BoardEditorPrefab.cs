using LostOasis;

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
            this.board = board;
            title.text = $"{index + 1}. {board.name}";
            details.text = $"{board.Count(SlotType.twoBreak)} breakable - {board.Count(SlotType.permanent)} permanent";
        }
        public void Open()
        {
            MatchBoardMaker.Instance.LoadBoard(DeepCopyHelper.DeepCopy(board));
        }
    }
}
