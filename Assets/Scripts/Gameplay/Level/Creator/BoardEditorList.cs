using System.Collections;
using System.Collections.Generic;
using System.IO;

using FruitBlast.Prefab;

using UnityEngine;

namespace Level.Creator
{
    public class BoardEditorList : Singleton<BoardEditorList>
    {
        public Transform content;
        public BoardEditorPrefab prefab;
        public static string SavePath => Path.Combine(Application.dataPath, "Save", "Boards");
        void List()
        {
            StaticShortcuts.ClearChildren(content);
            int index = 0;
            foreach(var board in BoardGroup.Instance.boards)
            {
                var clone = Instantiate(prefab, content);
                clone.Set(index, board);
                index++;
            }
        }
        private void OnEnable()
        {
            if(Application.isEditor)
            {
                BoardGroup.Instance.GetBoards();
            }
            List();
        }
        private void OnDisable()
        {
            StaticShortcuts.ClearChildren(content);
        }
    }
}