#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;

using FruitBlast;

using Level.Creator;

using LostOasis;

using UnityEngine;

namespace FruitBlast.EditorTools
{
    /// <summary>
    /// Shared board source for the editor tools. Reads the saved <c>.board</c> files directly and
    /// appends the built-in default boards in the <b>same order</b> <c>BoardGroup</c> produces at
    /// runtime (file boards first, then <c>defaultx9/8/7</c>), so <see cref="LevelInfo.board"/>
    /// indices stay consistent. Independent of any scene <c>BoardGroup</c> instance.
    /// </summary>
    public static class EditorBoardCatalog
    {
        public struct CatalogInfo
        {
            public string folder;
            public bool folderExists;
            public int diskFiles;        // raw *.board files on disk (via System.IO)
            public int loadedFiles;      // boards FileHandler actually returned
            public bool firstRowsOk;     // did the first file board deserialize its rows?
            public int defaults;
            public int boardGroupBoards; // informational: what a scene BoardGroup currently holds

            public string Summary =>
                $"Folder: {folder}\n" +
                $"exists: {folderExists} · .board on disk: {diskFiles} · loaded: {loadedFiles}" +
                (loadedFiles > 0 ? $" · rows ok: {firstRowsOk}" : "") +
                $" · + {defaults} defaults" +
                (boardGroupBoards >= 0 ? $" · scene BoardGroup: {boardGroupBoards}" : "");
        }

        /// <summary>Loads file boards + default boards, plus a diagnostic describing what was found.</summary>
        public static List<BoardInfo> LoadAll(out CatalogInfo info)
        {
            info = new CatalogInfo { folder = BoardEditorList.SavePath, defaults = 3, boardGroupBoards = -1 };

            // Raw disk truth — independent of FileHandler, so we can tell where a break is.
            info.folderExists = Directory.Exists(info.folder);
            info.diskFiles = info.folderExists ? Directory.GetFiles(info.folder, "*.board").Length : 0;

            var list = new List<BoardInfo>();
            var files = FileHandler.GetAllFilesInDirectory<BoardInfo>(BoardEditorList.SavePath, ".board", false);
            if (files != null)
            {
                // Skip anything accidentally named like a default to avoid duplicates.
                foreach (var b in files)
                    if (b != null && (string.IsNullOrEmpty(b.name) || !b.name.StartsWith("default")))
                        list.Add(b);
            }
            info.loadedFiles = list.Count;
            info.firstRowsOk = list.Count > 0 && list[0].rows != null && list[0].rows.Count > 0;

            // Informational: what a scene BoardGroup currently holds (helps spot scriptable-vs-file mismatches).
            var group = Object.FindObjectOfType<BoardGroup>();
            if (group != null && group.boards != null) info.boardGroupBoards = group.boards.Count;

            // Append defaults to mirror BoardGroup.GetDefaultBoards() order/values.
            int[] sizes = { 9, 8, 7 };
            foreach (var s in sizes) list.Add(NormalBoard(s));

            return list;
        }

        /// <summary>Replicates <c>BoardGroup.GetNormalBoard</c> so default indices match runtime exactly.</summary>
        static BoardInfo NormalBoard(int a)
        {
            var rows = new List<BoardInfo.Row>();
            for (int x = 0; x < a; x++)
            {
                var cols = new List<BoardInfo.Row.Column>();
                for (int y = 0; y < a; y++)
                    cols.Add(new BoardInfo.Row.Column(SlotType.normal));
                rows.Add(new BoardInfo.Row(cols));
            }
            return new BoardInfo(rows, 6, 15 - (9 - a), new List<LevelInfo.Gravity>()) { name = $"defaultx{a}" };
        }
    }
}
#endif
