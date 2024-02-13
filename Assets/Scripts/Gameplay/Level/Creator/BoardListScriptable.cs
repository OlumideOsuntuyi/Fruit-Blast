using System.Collections.Generic;
using UnityEngine;

namespace FruitBlast
{
    [CreateAssetMenu(fileName = "Boards", menuName = "FruitBlast/Boards")]
    public class BoardListScriptable : ScriptableObject
    {
        public List<BoardInfo> boards = new();
    }
}