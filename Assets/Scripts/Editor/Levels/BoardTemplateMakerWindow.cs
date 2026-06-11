#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;

using FruitBlast;

using Level.Creator;

using LostOasis;

using UnityEditor;

using UnityEngine;

namespace FruitBlast.EditorTools
{
    /// <summary>
    /// Editor-only board template authoring tool — the replacement for the runtime
    /// <c>MatchBoardMaker</c>. Paint a <see cref="SlotType"/> grid, set the board metadata, and
    /// save a <see cref="BoardInfo"/> <c>.board</c> file in the same location your runtime loads
    /// from (drop-in for <c>BoardGroup.GetBoards()</c>). No play mode, no scene objects.
    /// <para>Open via <b>FruitBlast ▸ Board Template Maker</b>.</para>
    /// </summary>
    public class BoardTemplateMakerWindow : EditorWindow
    {
        enum PaintMode { Paint, Erase, Pick }

        const int MAX_DIM = 16;
        const float CELL = 30f;

        // ── Board being edited ──────────────────────────────────────────────────
        int width = 8;
        int height = 8;
        SlotType[,] cells;

        string boardName = "";
        int maxItemTypes = 6;
        int maxTargetAmount = 10;
        readonly bool[] excludeGravity = new bool[4]; // down, up, left, right

        // ── Tools ───────────────────────────────────────────────────────────────
        PaintMode paintMode = PaintMode.Paint;
        SlotType brush = SlotType.normal;
        bool squareLock = true;

        // ── Existing files ────────────────────────────────────────────────────────
        List<BoardInfo> existing = new();
        string[] existingNames = new string[0];
        int loadIndex;

        // ── View state ──────────────────────────────────────────────────────────
        Vector2 scroll;
        bool hoverValid;
        int hoverX, hoverY;
        string status = "";
        string sourceLabel = "";

        static readonly SlotType[] Types =
            { SlotType.empty, SlotType.normal, SlotType.twoBreak, SlotType.permanent };

        [MenuItem("FruitBlast/Board Template Maker")]
        public static void Open()
        {
            var w = GetWindow<BoardTemplateMakerWindow>("Board Maker");
            w.minSize = new Vector2(640, 460);
        }

        void OnEnable()
        {
            wantsMouseMove = true;
            if (cells == null) NewGrid(fillNormal: true);
            RefreshExisting();
        }

        // ── Grid state ────────────────────────────────────────────────────────────
        void NewGrid(bool fillNormal)
        {
            width = Mathf.Clamp(width, 1, MAX_DIM);
            height = Mathf.Clamp(height, 1, MAX_DIM);
            cells = new SlotType[width, height];
            if (fillNormal)
                for (int x = 0; x < width; x++)
                    for (int y = 0; y < height; y++)
                        cells[x, y] = SlotType.normal;
        }

        /// <summary>Resizes the grid, preserving overlapping cells and defaulting new ones to normal.</summary>
        void Resize(int newWidth, int newHeight)
        {
            newWidth = Mathf.Clamp(newWidth, 1, MAX_DIM);
            newHeight = Mathf.Clamp(newHeight, 1, MAX_DIM);
            var next = new SlotType[newWidth, newHeight];
            for (int x = 0; x < newWidth; x++)
                for (int y = 0; y < newHeight; y++)
                    next[x, y] = (cells != null && x < cells.GetLength(0) && y < cells.GetLength(1))
                        ? cells[x, y] : SlotType.normal;
            cells = next;
            width = newWidth;
            height = newHeight;
        }

        void RefreshExisting()
        {
            existing = EditorBoardCatalog.LoadAll(out var info);
            sourceLabel = info.Summary;

            existingNames = new string[existing.Count];
            for (int i = 0; i < existing.Count; i++)
                existingNames[i] = string.IsNullOrEmpty(existing[i].name) ? $"(unnamed {i})" : existing[i].name;
            loadIndex = Mathf.Clamp(loadIndex, 0, Mathf.Max(0, existing.Count - 1));

            status = info.loadedFiles == 0
                ? "No custom .board files found — only defaults listed."
                : $"Loaded {info.loadedFiles} custom board(s) + {info.defaults} defaults.";
        }

        // ── GUI ───────────────────────────────────────────────────────────────────
        void OnGUI()
        {
            if (cells == null) NewGrid(fillNormal: true);

            DrawToolbar();

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawSidePanel();
                DrawGridArea();
            }

            DrawStatusBar();
        }

        void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("New", EditorStyles.toolbarButton, GUILayout.Width(46)))
                {
                    boardName = "";
                    for (int i = 0; i < 4; i++) excludeGravity[i] = false;
                    NewGrid(fillNormal: true);
                    status = "New board.";
                }

                GUILayout.Space(8);
                using (new EditorGUI.DisabledScope(existing.Count == 0))
                {
                    loadIndex = EditorGUILayout.Popup(loadIndex, existingNames, EditorStyles.toolbarPopup, GUILayout.Width(170));
                    if (GUILayout.Button("Load", EditorStyles.toolbarButton, GUILayout.Width(46)))
                        LoadSelected();
                }
                if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(60)))
                    RefreshExisting();

                GUILayout.FlexibleSpace();

                using (new EditorGUI.DisabledScope(!CanSave()))
                    if (GUILayout.Button("Save Template", EditorStyles.toolbarButton, GUILayout.Width(110)))
                        Save();
            }
        }

        void DrawSidePanel()
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(248)))
            {
                if (!string.IsNullOrEmpty(sourceLabel))
                    EditorGUILayout.HelpBox(sourceLabel, MessageType.None);

                // Board
                EditorGUILayout.LabelField("Board", EditorStyles.boldLabel);
                boardName = EditorGUILayout.TextField("Name", boardName);
                if (string.IsNullOrWhiteSpace(boardName))
                    EditorGUILayout.HelpBox("Enter a name before saving.", MessageType.Info);
                else if (boardName.Contains("default"))
                    EditorGUILayout.HelpBox("'default' is reserved for generated boards.", MessageType.Error);

                EditorGUILayout.Space(6);

                // Size
                EditorGUILayout.LabelField("Size", EditorStyles.boldLabel);
                squareLock = EditorGUILayout.ToggleLeft("Square (lock W = H)", squareLock);
                EditorGUI.BeginChangeCheck();
                int w = EditorGUILayout.IntSlider("Width (x)", width, 1, MAX_DIM);
                int h = EditorGUILayout.IntSlider("Height (y)", height, 1, MAX_DIM);
                if (EditorGUI.EndChangeCheck())
                {
                    if (squareLock)
                    {
                        if (w != width) h = w;
                        else if (h != height) w = h;
                    }
                    Resize(w, h);
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("7×7")) Resize(7, 7);
                    if (GUILayout.Button("8×8")) Resize(8, 8);
                    if (GUILayout.Button("9×9")) Resize(9, 9);
                }

                EditorGUILayout.Space(6);

                // Tools
                EditorGUILayout.LabelField("Tools", EditorStyles.boldLabel);
                paintMode = (PaintMode)GUILayout.Toolbar((int)paintMode, new[] { "Paint", "Erase", "Pick" });

                EditorGUILayout.LabelField("Slot type", EditorStyles.miniBoldLabel);
                DrawBrushPalette();

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Fill brush")) FillAll(brush);
                    if (GUILayout.Button("Fill normal")) FillAll(SlotType.normal);
                    if (GUILayout.Button("Clear (empty)")) FillAll(SlotType.empty);
                }

                EditorGUILayout.Space(6);

                // Tuning
                EditorGUILayout.LabelField("Tuning", EditorStyles.boldLabel);
                maxItemTypes = EditorGUILayout.IntSlider("Max item types", maxItemTypes, 3, 6);
                maxTargetAmount = EditorGUILayout.IntField("Max target amount", maxTargetAmount);

                EditorGUILayout.LabelField("Exclude gravity", EditorStyles.miniBoldLabel);
                string[] g = { "Down", "Up", "Left", "Right" };
                using (new EditorGUILayout.HorizontalScope())
                    for (int i = 0; i < 4; i++)
                        excludeGravity[i] = GUILayout.Toggle(excludeGravity[i], g[i], "Button");

                EditorGUILayout.Space(6);
                DrawStats();
            }
        }

        void DrawBrushPalette()
        {
            // Single-select, one row per type — robust (no toggle-group ambiguity).
            for (int i = 0; i < Types.Length; i++)
            {
                var t = Types[i];
                bool selected = brush == t;
                using (new EditorGUILayout.HorizontalScope())
                {
                    var rect = GUILayoutUtility.GetRect(20, 18, GUILayout.Width(20));
                    EditorGUI.DrawRect(rect, ColorFor(t));
                    EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 1), new Color(0, 0, 0, .3f));

                    var style = selected ? EditorStyles.miniButtonMid : EditorStyles.miniButton;
                    string label = (selected ? "● " : "") + Label(t);
                    if (GUILayout.Button(label, style))
                    {
                        brush = t;
                        if (paintMode == PaintMode.Erase) paintMode = PaintMode.Paint;
                    }
                }
            }
        }

        void DrawStats()
        {
            EditorGUILayout.LabelField("Stats", EditorStyles.boldLabel);
            int empty = Count(SlotType.empty), normal = Count(SlotType.normal);
            int brk = Count(SlotType.twoBreak), perm = Count(SlotType.permanent);
            int playable = width * height - empty;

            StatRow(SlotType.normal, "Normal", normal);
            StatRow(SlotType.twoBreak, "Breakable", brk);
            StatRow(SlotType.permanent, "Permanent", perm);
            StatRow(SlotType.empty, "Empty (holes)", empty);
            EditorGUILayout.LabelField($"Playable: {playable} / {width * height}");

            var temp = BuildBoard();
            EditorGUILayout.LabelField($"Type difficulty: {temp.Difficulty():F3}");
            EditorGUILayout.LabelField($"Heaviest: {Label(temp.Heaviest())}");

            var a = BoardDifficulty.Analyze(temp);
            EditorGUILayout.LabelField($"Base difficulty: {a.raw:F3}");
            EditorGUILayout.LabelField($"Accessibility: {a.accessibility:P0}");
            EditorGUILayout.LabelField($"Fragmentation: {a.fragmentation:F2}  (regions {a.components})");
        }

        void StatRow(SlotType t, string label, int value)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                var r = GUILayoutUtility.GetRect(12, 12, GUILayout.Width(12));
                EditorGUI.DrawRect(r, ColorFor(t));
                EditorGUILayout.LabelField($"{label}: {value}");
            }
        }

        void DrawGridArea()
        {
            using (new EditorGUILayout.VerticalScope())
            {
                using var sv = new EditorGUILayout.ScrollViewScope(scroll);
                scroll = sv.scrollPosition;

                Rect area = GUILayoutUtility.GetRect(width * CELL + 2, height * CELL + 2,
                                                     GUILayout.ExpandWidth(false), GUILayout.ExpandHeight(false));
                area.width = width * CELL;
                area.height = height * CELL;

                // Background.
                EditorGUI.DrawRect(new Rect(area.x - 1, area.y - 1, area.width + 2, area.height + 2),
                                   new Color(0, 0, 0, .4f));

                for (int x = 0; x < width; x++)
                    for (int y = 0; y < height; y++)
                    {
                        var r = CellRect(area, x, y);
                        EditorGUI.DrawRect(r, ColorFor(cells[x, y]));
                        // thin separators
                        EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, 1), new Color(0, 0, 0, .18f));
                        EditorGUI.DrawRect(new Rect(r.x, r.y, 1, r.height), new Color(0, 0, 0, .18f));
                    }

                // Hover highlight + brush preview.
                if (hoverValid)
                {
                    var hr = CellRect(area, hoverX, hoverY);
                    var c = paintMode == PaintMode.Erase ? ColorFor(SlotType.empty) : ColorFor(brush);
                    EditorGUI.DrawRect(new Rect(hr.x, hr.y, hr.width, 2), Color.white);
                    EditorGUI.DrawRect(new Rect(hr.x, hr.yMax - 2, hr.width, 2), Color.white);
                    EditorGUI.DrawRect(new Rect(hr.x, hr.y, 2, hr.height), Color.white);
                    EditorGUI.DrawRect(new Rect(hr.xMax - 2, hr.y, 2, hr.height), Color.white);
                    var inner = new Rect(hr.x + 6, hr.y + 6, hr.width - 12, hr.height - 12);
                    EditorGUI.DrawRect(inner, new Color(c.r, c.g, c.b, .5f));
                }

                HandleMouse(area);
            }
        }

        void DrawStatusBar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                string hover = hoverValid ? $"  •  cell ({hoverX}, {hoverY})" : "";
                EditorGUILayout.LabelField($"{paintMode} · {Label(brush)}{hover}", EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                if (!string.IsNullOrEmpty(status))
                    EditorGUILayout.LabelField(status, EditorStyles.miniLabel, GUILayout.Width(260));
            }
        }

        // ── Mouse ───────────────────────────────────────────────────────────────────
        Rect CellRect(Rect area, int x, int y) =>
            new Rect(area.x + x * CELL, area.y + (height - 1 - y) * CELL, CELL, CELL);

        void HandleMouse(Rect area)
        {
            var e = Event.current;
            bool inside = area.Contains(e.mousePosition);

            int x = Mathf.FloorToInt((e.mousePosition.x - area.x) / CELL);
            int screenRow = Mathf.FloorToInt((e.mousePosition.y - area.y) / CELL);
            int y = height - 1 - screenRow;
            bool inGrid = inside && (uint)x < (uint)width && (uint)y < (uint)height;

            if (e.type == EventType.MouseMove)
            {
                if (!inGrid) { if (hoverValid) { hoverValid = false; Repaint(); } }
                else if (!hoverValid || hoverX != x || hoverY != y) { hoverValid = true; hoverX = x; hoverY = y; Repaint(); }
            }

            if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && inGrid)
            {
                if (e.button == 1) cells[x, y] = SlotType.empty;          // right-click = erase
                else if (e.button == 0) ApplyPaint(x, y);
                e.Use();
                Repaint();
            }
        }

        void ApplyPaint(int x, int y)
        {
            switch (paintMode)
            {
                case PaintMode.Paint: cells[x, y] = brush; break;
                case PaintMode.Erase: cells[x, y] = SlotType.empty; break;
                case PaintMode.Pick:
                    brush = cells[x, y];
                    paintMode = PaintMode.Paint;
                    status = $"Picked {Label(brush)}.";
                    break;
            }
        }

        // ── Operations ──────────────────────────────────────────────────────────────
        void FillAll(SlotType t)
        {
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                    cells[x, y] = t;
            status = $"Filled with {Label(t)}.";
            Repaint();
        }

        void LoadSelected()
        {
            if (existing == null || loadIndex < 0 || loadIndex >= existing.Count) return;
            var b = existing[loadIndex];

            // Derive true dimensions from the data, not just the stored x/y (more robust).
            int bx = b.rows != null ? b.rows.Count : 0;
            int by = bx > 0 && b.rows[0]?.columns != null ? b.rows[0].columns.Count : 0;
            if (bx <= 0 || by <= 0) { status = $"Could not load '{b.name}' (empty layout)."; return; }

            boardName = b.name;
            maxItemTypes = Mathf.Clamp(b.maxItemType <= 0 ? 6 : b.maxItemType, 3, 6);
            maxTargetAmount = b.maxTargetAmount <= 0 ? 10 : b.maxTargetAmount;

            width = Mathf.Clamp(bx, 1, MAX_DIM);
            height = Mathf.Clamp(by, 1, MAX_DIM);
            cells = new SlotType[width, height];
            for (int x = 0; x < width; x++)
            {
                var row = x < b.rows.Count ? b.rows[x] : null;
                for (int y = 0; y < height; y++)
                    cells[x, y] = (row != null && row.columns != null && y < row.columns.Count)
                        ? row.columns[y].type : SlotType.normal;
            }

            for (int i = 0; i < 4; i++) excludeGravity[i] = false;
            if (b.excludeGravityTypes != null)
                foreach (var ex in b.excludeGravityTypes)
                    if ((int)ex >= 0 && (int)ex < 4) excludeGravity[(int)ex] = true;

            scroll = Vector2.zero;
            hoverValid = false;
            status = $"Loaded '{b.name}' ({width}×{height}).";
            Repaint();
        }

        bool CanSave() => !string.IsNullOrWhiteSpace(boardName) && !boardName.Contains("default");

        void Save()
        {
            var board = BuildBoard();
            board.name = boardName.Trim();
            Directory.CreateDirectory(BoardEditorList.SavePath);
            FileHandler.SaveObject(board, board.SavePath);
            AssetDatabase.Refresh();

            RefreshExisting();
            int idx = existing.FindIndex(x => x.name == board.name);
            if (idx >= 0) loadIndex = idx;

            status = $"Saved '{board.name}'.";
            Debug.Log($"Saved board template '{board.name}' → {board.SavePath}");
        }

        // ── Helpers ───────────────────────────────────────────────────────────────
        BoardInfo BuildBoard()
        {
            var rows = new List<BoardInfo.Row>();
            for (int x = 0; x < width; x++)
            {
                var cols = new List<BoardInfo.Row.Column>();
                for (int y = 0; y < height; y++)
                    cols.Add(new BoardInfo.Row.Column(cells[x, y]));
                rows.Add(new BoardInfo.Row(cols));
            }

            var excl = new List<LevelInfo.Gravity>();
            for (int i = 0; i < 4; i++) if (excludeGravity[i]) excl.Add((LevelInfo.Gravity)i);

            return new BoardInfo(rows, maxItemTypes, maxTargetAmount, excl) { name = boardName };
        }

        int Count(SlotType t)
        {
            int c = 0;
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                    if (cells[x, y] == t) c++;
            return c;
        }

        static string Label(SlotType t) => t switch
        {
            SlotType.empty => "Empty",
            SlotType.normal => "Normal",
            SlotType.twoBreak => "Breakable",
            SlotType.permanent => "Permanent",
            _ => t.ToString()
        };

        static Color ColorFor(SlotType t) => t switch
        {
            SlotType.empty => new Color(0.12f, 0.12f, 0.14f),
            SlotType.normal => new Color(0.92f, 0.92f, 0.92f),
            SlotType.twoBreak => new Color(0.95f, 0.6f, 0.2f),
            SlotType.permanent => new Color(0.45f, 0.45f, 0.55f),
            _ => Color.magenta
        };
    }
}
#endif
