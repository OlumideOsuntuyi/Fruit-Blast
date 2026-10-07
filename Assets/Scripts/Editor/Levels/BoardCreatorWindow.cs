using System;
using System.Collections.Generic;
using System.Linq;

using FruitBlast.EditorTools.Agent;

using UnityEditor;

using UnityEngine;

namespace FruitBlast.EditorTools
{
    /// <summary>
    /// Board Creator: edits the levels in the level pack (<c>Resources/Levels/FruitLevels.json</c>).
    /// Paint holes, blockers (honey, crates, stone, jam), ice, chains, juice stains, stream paths
    /// (drag to draw), per-cell gravity, spawners and preset fruit, with mirror symmetry and undo;
    /// set the mode, goal, moves, colours, gravity and backdrop; let the Level Agent simulate the
    /// level, tune its moves, or design a fresh layout; then playtest it in play mode.
    /// <para>Open via <b>FruitBlast ▸ Board Creator</b>.</para>
    /// </summary>
    public class BoardCreatorWindow : EditorWindow
    {
        enum Tool { Playable, Hole, Honey, Crate, Stone, Jam, Ice, Chain, Stain, Gravity, Stream, Spawner, Fruit, Erase }
        enum Symmetry { None, MirrorX, MirrorY, Both }

        static readonly string[] BackdropNames = { "Auto (by chapter)", "Farm", "Beach", "Orchard", "Sunset Bay" };
        static readonly string[] GravityNames = { "Down", "Up", "Left", "Right" };
        const int MinSize = 4, MaxSize = 9;

        LevelPackFile pack;
        int index = -1;
        LevelRecord rec;
        BoardInfo board;
        bool dirty;

        Tool tool = Tool.Ice;
        int hp = 1;
        TileDir dir = TileDir.Right;
        int fruit;
        Symmetry symmetry = Symmetry.MirrorX;
        int shapeIndex;

        Vector2 listScroll, sideScroll;
        string filter = "";
        int modeFilter;
        List<int> visibleLevels = new List<int>();
        bool listDirty = true;
        Vector2Int hover = new Vector2Int(-1, -1);
        Vector2Int strokeLast = new Vector2Int(-1, -1);
        bool stroking, strokeValue;
        string status = "";
        string simText = "";
        float tuneWin = 0.7f;
        int simGames = 40;
        int agentAttempt;
        readonly List<string> undo = new List<string>();
        int newW = 9, newH = 9;

        [MenuItem("FruitBlast/Board Creator", priority = 20)]
        public static void Open()
        {
            var w = GetWindow<BoardCreatorWindow>("Board Creator");
            w.minSize = new Vector2(1060, 640);
        }

        /// <summary>Opens the window on a level (0-based).</summary>
        public static void OpenLevel(int levelIndex)
        {
            Open();
            var w = GetWindow<BoardCreatorWindow>();
            w.Reload();
            w.Select(levelIndex);
        }

        void OnEnable()
        {
            wantsMouseMove = true;
            if (pack == null) Reload();
        }

        // ─────────────────────────────────────────────────────────── pack

        void Reload()
        {
            pack = LevelAgent.ReadPack();
            pack.levels ??= new List<LevelRecord>();
            dirty = false;
            listDirty = true;
            undo.Clear();
            Select(Mathf.Clamp(index, 0, pack.levels.Count - 1));
            status = pack.levels.Count == 0
                ? "The pack is empty: add a level, or fill it with FruitBlast ▸ Level Agent."
                : $"Loaded {pack.levels.Count} levels from {LevelAgent.PackPath}";
        }

        void Save()
        {
            if (rec != null) Commit();
            LevelAgent.WritePack(pack.levels, string.IsNullOrEmpty(pack.generator) ? "Board Creator" : pack.generator);
            dirty = false;
            status = $"Saved {pack.levels.Count} levels.";
        }

        void Select(int i)
        {
            if (rec != null && board != null) Commit();
            if (pack == null || pack.levels.Count == 0)
            {
                index = -1;
                rec = null;
                board = null;
                return;
            }
            index = Mathf.Clamp(i, 0, pack.levels.Count - 1);
            rec = pack.levels[index];
            if (rec.w <= 0 || rec.h <= 0) { rec.w = 9; rec.h = 9; }
            board = LevelPack.DecodeCells(rec.w, rec.h, rec.cells, "L" + (index + 1));
            simText = "";
            agentAttempt = 0;
            newW = rec.w;
            newH = rec.h;
        }

        void Commit()
        {
            if (rec == null || board == null) return;
            rec.w = board.x;
            rec.h = board.y;
            rec.cells = LevelPack.EncodeCells(board);
        }

        void Snapshot()
        {
            if (rec == null) return;
            Commit();
            undo.Add(JsonUtility.ToJson(rec));
            if (undo.Count > 60) undo.RemoveAt(0);
        }

        void Undo()
        {
            if (undo.Count == 0 || rec == null) return;
            JsonUtility.FromJsonOverwrite(undo[undo.Count - 1], rec);
            undo.RemoveAt(undo.Count - 1);
            board = LevelPack.DecodeCells(rec.w, rec.h, rec.cells);
            dirty = true;
            Repaint();
        }

        void Changed()
        {
            dirty = true;
            simText = "";
            Commit();
        }

        LevelRecord NewRecord(int w, int h)
        {
            var b = LevelPack.NewBoard(w, h);
            return new LevelRecord
            {
                w = w, h = h, cells = LevelPack.EncodeCells(b), mode = (int)GameMode.Pieces, moves = 25, score = 5000,
                targetType = 1, targetAmount = 15, types = "12345", freedomAmount = 4, freedomLock = 2, liquidAmount = 30,
                gravityShiftTrigger = -1, designer = "hand",
            };
        }

        // ─────────────────────────────────────────────────────────── GUI

        void OnGUI()
        {
            HandleShortcuts();
            DrawToolbar();
            using (new EditorGUILayout.HorizontalScope())
            {
                DrawLevelList();
                DrawBoardArea();
                DrawSidePanel();
            }
            EditorGUILayout.LabelField(status, EditorStyles.miniLabel);
        }

        void HandleShortcuts()
        {
            var e = Event.current;
            if (e.type != EventType.KeyDown) return;
            if ((e.control || e.command) && e.keyCode == KeyCode.Z) { Undo(); e.Use(); }
            if ((e.control || e.command) && e.keyCode == KeyCode.S) { Save(); e.Use(); }
            if (e.keyCode == KeyCode.PageDown) { Select(index + 1); e.Use(); }
            if (e.keyCode == KeyCode.PageUp) { Select(index - 1); e.Use(); }
        }

        void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                using (new EditorGUI.DisabledScope(!dirty))
                    if (GUILayout.Button(dirty ? "Save Pack *" : "Save Pack", EditorStyles.toolbarButton, GUILayout.Width(84))) Save();
                if (GUILayout.Button("Reload", EditorStyles.toolbarButton, GUILayout.Width(56)))
                {
                    if (!dirty || EditorUtility.DisplayDialog("Reload pack", "Discard unsaved changes?", "Discard", "Cancel")) Reload();
                }
                GUILayout.Space(8);
                if (GUILayout.Button("New Level", EditorStyles.toolbarButton, GUILayout.Width(72))) InsertLevel(NewRecord(9, 9));
                using (new EditorGUI.DisabledScope(rec == null))
                {
                    if (GUILayout.Button("Duplicate", EditorStyles.toolbarButton, GUILayout.Width(70)))
                    {
                        Commit();
                        InsertLevel(JsonUtility.FromJson<LevelRecord>(JsonUtility.ToJson(rec)));
                    }
                    if (GUILayout.Button("Delete", EditorStyles.toolbarButton, GUILayout.Width(52))
                        && EditorUtility.DisplayDialog("Delete level", $"Delete level {index + 1}? Later levels move up by one.", "Delete", "Cancel"))
                    {
                        pack.levels.RemoveAt(index);
                        rec = null;
                        board = null;
                        dirty = true;
                        listDirty = true;
                        Select(Mathf.Min(index, pack.levels.Count - 1));
                    }
                    if (GUILayout.Button("◀", EditorStyles.toolbarButton, GUILayout.Width(24))) Select(index - 1);
                    if (GUILayout.Button("▶", EditorStyles.toolbarButton, GUILayout.Width(24))) Select(index + 1);
                }
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(rec == null || EditorApplication.isPlayingOrWillChangePlaymode))
                    if (GUILayout.Button("▶ Playtest", EditorStyles.toolbarButton, GUILayout.Width(80))) Playtest();
                if (GUILayout.Button("Level Agent…", EditorStyles.toolbarButton, GUILayout.Width(90))) LevelAgentWindow.Open();
            }
        }

        void InsertLevel(LevelRecord r)
        {
            int at = index < 0 ? pack.levels.Count : index + 1;
            pack.levels.Insert(at, r);
            dirty = true;
            listDirty = true;
            Select(at);
            status = $"Inserted level {at + 1}.";
        }

        void Playtest()
        {
            Save();
            EditorPrefs.SetInt(PlaytestHook.Key, index);
            EditorApplication.isPlaying = true;
        }

        // ─────────────────────────────────────────────────────────── level list

        static Color ModeColor(GameMode m) => m switch
        {
            GameMode.Pieces => new Color(1f, 0.62f, 0.2f),
            GameMode.Target => new Color(1f, 0.85f, 0.25f),
            GameMode.Freedom => new Color(0.3f, 0.85f, 0.75f),
            GameMode.Liquid => new Color(0.35f, 0.65f, 1f),
            GameMode.Thaw => new Color(0.65f, 0.9f, 1f),
            GameMode.Unchain => new Color(0.75f, 0.78f, 0.85f),
            GameMode.Clean => new Color(1f, 0.45f, 0.65f),
            GameMode.Demolish => new Color(0.85f, 0.6f, 0.35f),
            _ => Color.white
        };

        void RebuildList()
        {
            listDirty = false;
            visibleLevels.Clear();
            if (pack == null) return;
            string f = filter.Trim().ToLowerInvariant();
            for (int i = 0; i < pack.levels.Count; i++)
            {
                var r = pack.levels[i];
                if (modeFilter > 0 && r.mode != modeFilter - 1) continue;
                if (f.Length > 0 && !(i + 1).ToString().StartsWith(f) && (r.designer ?? "").ToLowerInvariant().IndexOf(f, StringComparison.Ordinal) < 0)
                    continue;
                visibleLevels.Add(i);
            }
        }

        void DrawLevelList()
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(250)))
            {
                EditorGUI.BeginChangeCheck();
                filter = EditorGUILayout.TextField(filter, EditorStyles.toolbarSearchField);
                var modes = new[] { "All modes" }.Concat(Enum.GetNames(typeof(GameMode))).ToArray();
                modeFilter = EditorGUILayout.Popup(modeFilter, modes);
                if (EditorGUI.EndChangeCheck()) listDirty = true;
                if (listDirty) RebuildList();

                const float RowH = 20f;
                listScroll = EditorGUILayout.BeginScrollView(listScroll, GUILayout.ExpandHeight(true));
                int count = visibleLevels.Count;
                int first = Mathf.Clamp((int)(listScroll.y / RowH) - 2, 0, Mathf.Max(0, count - 1));
                int shown = Mathf.CeilToInt(position.height / RowH) + 4;
                int last = Mathf.Min(count, first + shown);
                GUILayout.Space(first * RowH);
                for (int k = first; k < last; k++)
                {
                    int i = visibleLevels[k];
                    var r = pack.levels[i];
                    var row = GUILayoutUtility.GetRect(10, RowH, GUILayout.ExpandWidth(true));
                    if (i == index) EditorGUI.DrawRect(row, new Color(0.24f, 0.44f, 0.8f, 0.45f));
                    else if (row.Contains(Event.current.mousePosition)) EditorGUI.DrawRect(row, new Color(1, 1, 1, 0.05f));
                    var mode = (GameMode)r.mode;
                    EditorGUI.DrawRect(new Rect(row.x + 2, row.y + 4, 4, RowH - 8), ModeColor(mode));
                    GUI.Label(new Rect(row.x + 10, row.y + 1, 44, RowH), (i + 1).ToString(), EditorStyles.boldLabel);
                    GUI.Label(new Rect(row.x + 50, row.y + 1, 70, RowH), mode.ToString());
                    GUI.Label(new Rect(row.x + 118, row.y + 1, 120, RowH),
                              $"{r.w}×{r.h} · {r.moves} mv" + (r.winRate > 0 ? $" · {r.winRate:P0}" : ""), EditorStyles.miniLabel);
                    if (Event.current.type == EventType.MouseDown && row.Contains(Event.current.mousePosition))
                    {
                        Select(i);
                        Event.current.Use();
                    }
                }
                GUILayout.Space((count - last) * RowH);
                EditorGUILayout.EndScrollView();
                EditorGUILayout.LabelField($"{count} of {pack?.levels.Count ?? 0} levels", EditorStyles.centeredGreyMiniLabel);
            }
        }

        // ─────────────────────────────────────────────────────────── board

        void DrawBoardArea()
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true)))
            {
                if (rec == null)
                {
                    GUILayout.FlexibleSpace();
                    EditorGUILayout.HelpBox("No level selected. Add one with New Level, or generate a pack with the Level Agent.", MessageType.Info);
                    GUILayout.FlexibleSpace();
                    return;
                }
                EditorGUILayout.LabelField($"Level {index + 1}", new GUIStyle(EditorStyles.boldLabel) { fontSize = 15 });
                EditorGUILayout.LabelField(rec.designer ?? "", EditorStyles.wordWrappedMiniLabel);

                var avail = GUILayoutUtility.GetRect(200, 200, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
                float cell = Mathf.Floor(Mathf.Min(avail.width / board.x, avail.height / board.y));
                cell = Mathf.Clamp(cell, 16, 72);
                var area = new Rect(avail.x + (avail.width - cell * board.x) * 0.5f, avail.y + 6, cell * board.x, cell * board.y);
                EditorGUI.DrawRect(new Rect(area.x - 4, area.y - 4, area.width + 8, area.height + 8), new Color(0.12f, 0.08f, 0.18f));
                BoardPainter.DrawBoard(area, board, TileDirs.FromGravity((LevelInfo.Gravity)rec.gravity));
                HandleBoardInput(area, cell);
                if (hover.x >= 0)
                {
                    var hr = BoardPainter.CellRect(area, board.x, board.y, hover.x, hover.y);
                    Handles.BeginGUI();
                    Handles.color = new Color(1, 1, 1, 0.9f);
                    Handles.DrawSolidRectangleWithOutline(hr, new Color(1, 1, 1, 0.08f), Color.white);
                    Handles.EndGUI();
                    var c = board[hover.x, hover.y];
                    GUI.Label(new Rect(area.x, area.yMax + 6, area.width, 18), $"({hover.x}, {hover.y})  {Describe(c)}", EditorStyles.miniLabel);
                }
            }
        }

        static string Describe(BoardInfo.Row.Column c)
        {
            if (c.type == SlotType.empty) return "hole";
            var parts = new List<string>();
            if (c.type == SlotType.twoBreak) parts.Add($"{ObstacleRules.Name(c.Obstacle)} hp {ObstacleRules.ClampHp(c.Obstacle, c.obstacleHp)}");
            else parts.Add(c.piece > 0 ? BoardPainter.FruitName(c.piece) : "random fruit");
            if (c.Overlay != OverlayKind.None) parts.Add($"{c.Overlay} ×{(c.overlayHp == 0 ? ObstacleRules.MaxOverlayHp(c.Overlay) : c.overlayHp)}");
            if (c.Floor != FloorKind.None) parts.Add($"stain ×{Mathf.Max(1, (int)c.floorHp)}");
            if (c.Current != TileDir.None) parts.Add($"stream {c.Current}");
            if (c.Gravity != TileDir.None) parts.Add($"gravity {c.Gravity}");
            if (c.spawner) parts.Add("spawner");
            return string.Join(" · ", parts);
        }

        void HandleBoardInput(Rect area, float cell)
        {
            var e = Event.current;
            Vector2Int CellAt(Vector2 p)
            {
                if (!area.Contains(p)) return new Vector2Int(-1, -1);
                int x = Mathf.Clamp((int)((p.x - area.x) / cell), 0, board.x - 1);
                int y = board.y - 1 - Mathf.Clamp((int)((p.y - area.y) / cell), 0, board.y - 1);
                return new Vector2Int(x, y);
            }
            var at = CellAt(e.mousePosition);
            if (e.type == EventType.MouseMove || e.type == EventType.MouseDrag)
            {
                if (at != hover) { hover = at; Repaint(); }
            }
            switch (e.type)
            {
                case EventType.MouseDown when at.x >= 0 && e.button == 0:
                    Snapshot();
                    stroking = true;
                    strokeLast = new Vector2Int(-1, -1);
                    strokeValue = tool == Tool.Spawner ? !board[at.x, at.y].spawner : true;
                    Paint(at);
                    e.Use();
                    break;
                case EventType.MouseDown when at.x >= 0 && e.button == 1:
                    Pick(at);
                    e.Use();
                    break;
                case EventType.MouseDrag when stroking && at.x >= 0:
                    if (at != strokeLast) Paint(at);
                    e.Use();
                    break;
                case EventType.MouseUp when stroking:
                    stroking = false;
                    Changed();
                    e.Use();
                    break;
            }
        }

        void Paint(Vector2Int p)
        {
            if (tool == Tool.Stream && strokeLast.x >= 0 && Mathf.Abs(p.x - strokeLast.x) + Mathf.Abs(p.y - strokeLast.y) == 1)
            {
                // dragging draws the river: each cell flows toward the next one
                var d = Dir(p - strokeLast);
                ApplySym(strokeLast, Tool.Stream, d);
                ApplySym(p, Tool.Stream, d);
            }
            else ApplySym(p, tool, dir);
            strokeLast = p;
            dirty = true;
            Repaint();
        }

        static TileDir Dir(Vector2Int v) =>
            v.x > 0 ? TileDir.Right : v.x < 0 ? TileDir.Left : v.y > 0 ? TileDir.Up : TileDir.Down;

        static TileDir MirrorX(TileDir d) => d == TileDir.Left ? TileDir.Right : d == TileDir.Right ? TileDir.Left : d;
        static TileDir MirrorY(TileDir d) => d == TileDir.Up ? TileDir.Down : d == TileDir.Down ? TileDir.Up : d;

        void ApplySym(Vector2Int p, Tool t, TileDir d)
        {
            int mx = board.x - 1 - p.x, my = board.y - 1 - p.y;
            Apply(p.x, p.y, t, d);
            if (symmetry is Symmetry.MirrorX or Symmetry.Both) Apply(mx, p.y, t, MirrorX(d));
            if (symmetry is Symmetry.MirrorY or Symmetry.Both) Apply(p.x, my, t, MirrorY(d));
            if (symmetry == Symmetry.Both) Apply(mx, my, t, MirrorX(MirrorY(d)));
        }

        void Apply(int x, int y, Tool t, TileDir d)
        {
            var c = board[x, y];
            void Plain()
            {
                c.type = SlotType.normal;
                c.obstacle = c.obstacleHp = c.overlay = c.overlayHp = 0;
                c.piece = 0;
            }
            switch (t)
            {
                case Tool.Playable:
                    if (c.IsHole) { Plain(); c.floor = c.floorHp = 0; c.current = 0; c.gravity = 0; c.spawner = false; }
                    break;
                case Tool.Hole:
                    Plain();
                    c.type = SlotType.empty;
                    c.floor = c.floorHp = c.current = c.gravity = 0;
                    c.spawner = false;
                    break;
                case Tool.Honey: case Tool.Crate: case Tool.Stone: case Tool.Jam:
                {
                    var k = t switch { Tool.Honey => ObstacleKind.Honey, Tool.Crate => ObstacleKind.Crate, Tool.Stone => ObstacleKind.Stone, _ => ObstacleKind.Jam };
                    Plain();
                    c.type = SlotType.twoBreak;
                    c.obstacle = (byte)k;
                    c.obstacleHp = (byte)ObstacleRules.ClampHp(k, hp);
                    c.current = 0;
                    break;
                }
                case Tool.Ice: case Tool.Chain:
                {
                    var k = t == Tool.Ice ? OverlayKind.Ice : OverlayKind.Chain;
                    if (c.type != SlotType.normal) Plain();
                    c.overlay = (byte)k;
                    c.overlayHp = (byte)Mathf.Clamp(hp, 1, ObstacleRules.MaxOverlayHp(k));
                    break;
                }
                case Tool.Stain:
                    if (c.IsHole) break;
                    c.floor = (byte)FloorKind.Juice;
                    c.floorHp = (byte)Mathf.Clamp(hp, 1, 2);
                    break;
                case Tool.Gravity:
                    if (!c.IsHole) c.gravity = (byte)d;
                    break;
                case Tool.Stream:
                    if (c.IsHole) break;
                    if (c.type == SlotType.twoBreak) Plain();
                    c.current = (byte)d;
                    break;
                case Tool.Spawner:
                    if (!c.IsHole) c.spawner = strokeValue;
                    break;
                case Tool.Fruit:
                    if (c.type != SlotType.normal) Plain();
                    c.piece = (sbyte)fruit;
                    break;
                case Tool.Erase:
                    if (c.IsHole) break;
                    Plain();
                    c.floor = c.floorHp = c.current = c.gravity = 0;
                    c.spawner = false;
                    break;
            }
        }

        /// <summary>Right-click: take the tool and settings from a cell.</summary>
        void Pick(Vector2Int p)
        {
            var c = board[p.x, p.y];
            if (c.type == SlotType.empty) tool = Tool.Hole;
            else if (c.type == SlotType.twoBreak)
            {
                tool = c.Obstacle switch { ObstacleKind.Crate => Tool.Crate, ObstacleKind.Stone => Tool.Stone, ObstacleKind.Jam => Tool.Jam, _ => Tool.Honey };
                hp = ObstacleRules.ClampHp(c.Obstacle, c.obstacleHp);
            }
            else if (c.Overlay != OverlayKind.None)
            {
                tool = c.Overlay == OverlayKind.Ice ? Tool.Ice : Tool.Chain;
                hp = c.overlayHp == 0 ? ObstacleRules.MaxOverlayHp(c.Overlay) : c.overlayHp;
            }
            else if (c.Current != TileDir.None) { tool = Tool.Stream; dir = c.Current; }
            else if (c.Floor != FloorKind.None) { tool = Tool.Stain; hp = Mathf.Max(1, (int)c.floorHp); }
            else if (c.piece > 0) { tool = Tool.Fruit; fruit = c.piece; }
            else tool = Tool.Playable;
            status = $"Picked {tool}";
            Repaint();
        }

        // ─────────────────────────────────────────────────────────── side panel

        void DrawSidePanel()
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(330)))
            {
                sideScroll = EditorGUILayout.BeginScrollView(sideScroll);
                if (rec != null)
                {
                    DrawTools();
                    EditorGUILayout.Space(6);
                    DrawSettings();
                    EditorGUILayout.Space(6);
                    DrawBoardOps();
                    EditorGUILayout.Space(6);
                    DrawAgent();
                    EditorGUILayout.Space(6);
                    DrawValidation();
                }
                EditorGUILayout.EndScrollView();
            }
        }

        void Section(string title) => EditorGUILayout.LabelField(title, EditorStyles.boldLabel);

        bool ToolButton(Tool t, Sprite icon, string label)
        {
            var content = new GUIContent(label);
            var r = GUILayoutUtility.GetRect(content, GUI.skin.button, GUILayout.Width(76), GUILayout.Height(40));
            bool on = tool == t;
            if (on) EditorGUI.DrawRect(r, new Color(0.25f, 0.5f, 0.95f, 0.5f));
            if (GUI.Button(r, GUIContent.none)) { tool = t; return true; }
            var ir = new Rect(r.x + 3, r.y + 4, 32, 32);
            if (icon != null) BoardPainter.DrawSprite(ir, icon);
            else EditorGUI.DrawRect(new Rect(ir.x + 6, ir.y + 6, 20, 20), t == Tool.Hole ? BoardPainter.HoleColor : BoardPainter.CellA);
            GUI.Label(new Rect(r.x + 36, r.y, r.width - 36, r.height), label, EditorStyles.miniLabel);
            return false;
        }

        void DrawTools()
        {
            Section("Paint");
            var tools = new (Tool t, Sprite icon, string label)[]
            {
                (Tool.Playable, null, "Cell"), (Tool.Hole, null, "Hole"), (Tool.Erase, null, "Erase"), (Tool.Fruit, BoardPainter.Fruit(fruit > 0 ? fruit : 5), "Fruit"),
                (Tool.Honey, TileArt.ObstacleSprite(ObstacleKind.Honey, 3), "Honey"), (Tool.Crate, TileArt.ObstacleSprite(ObstacleKind.Crate, 3), "Crate"),
                (Tool.Stone, TileArt.ObstacleSprite(ObstacleKind.Stone, 3), "Stone"), (Tool.Jam, TileArt.ObstacleSprite(ObstacleKind.Jam, 1), "Jam"),
                (Tool.Ice, TileArt.OverlaySprite(OverlayKind.Ice, 3), "Ice"), (Tool.Chain, TileArt.OverlaySprite(OverlayKind.Chain, 2), "Chain"),
                (Tool.Stain, TileArt.FloorSprite(2), "Stain"), (Tool.Stream, TileArt.Water, "Stream"),
                (Tool.Gravity, TileArt.GravityArrow, "Gravity"), (Tool.Spawner, TileArt.Spawner, "Spawner"),
            };
            for (int i = 0; i < tools.Length; i += 4)
                using (new EditorGUILayout.HorizontalScope())
                    for (int j = i; j < Mathf.Min(i + 4, tools.Length); j++)
                        ToolButton(tools[j].t, tools[j].icon, tools[j].label);

            if (tool is Tool.Honey or Tool.Crate or Tool.Stone or Tool.Ice or Tool.Chain or Tool.Stain)
            {
                int max = tool switch { Tool.Chain or Tool.Stain => 2, _ => 3 };
                hp = Mathf.Clamp(hp, 1, max);
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Hit points", GUILayout.Width(70));
                    for (int v = 1; v <= max; v++)
                        if (GUILayout.Toggle(hp == v, v.ToString(), EditorStyles.miniButton, GUILayout.Width(30))) hp = v;
                }
            }
            if (tool is Tool.Gravity or Tool.Stream)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Direction", GUILayout.Width(70));
                    if (GUILayout.Toggle(dir == TileDir.None, tool == Tool.Gravity ? "Level" : "None", EditorStyles.miniButtonLeft, GUILayout.Width(44))) dir = TileDir.None;
                    if (GUILayout.Toggle(dir == TileDir.Down, "↓", EditorStyles.miniButtonMid, GUILayout.Width(28))) dir = TileDir.Down;
                    if (GUILayout.Toggle(dir == TileDir.Up, "↑", EditorStyles.miniButtonMid, GUILayout.Width(28))) dir = TileDir.Up;
                    if (GUILayout.Toggle(dir == TileDir.Left, "←", EditorStyles.miniButtonMid, GUILayout.Width(28))) dir = TileDir.Left;
                    if (GUILayout.Toggle(dir == TileDir.Right, "→", EditorStyles.miniButtonRight, GUILayout.Width(28))) dir = TileDir.Right;
                }
                if (tool == Tool.Stream) EditorGUILayout.HelpBox("Drag across cells to draw a stream; each cell flows toward the next. A stream that runs off the board or into a hole washes fruit away; a closed loop turns like a conveyor.", MessageType.None);
            }
            if (tool == Tool.Fruit)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Toggle(fruit == 0, "Random", EditorStyles.miniButton, GUILayout.Width(56))) fruit = 0;
                    for (int id = 1; id <= 6; id++)
                    {
                        var r = GUILayoutUtility.GetRect(30, 30, GUILayout.Width(30));
                        if (fruit == id) EditorGUI.DrawRect(r, new Color(0.25f, 0.5f, 0.95f, 0.5f));
                        if (GUI.Button(r, GUIContent.none, GUIStyle.none)) fruit = id;
                        BoardPainter.DrawSprite(r, BoardPainter.Fruit(id));
                    }
                }
            }
            symmetry = (Symmetry)EditorGUILayout.EnumPopup("Symmetry", symmetry);
            EditorGUILayout.LabelField("Left-drag paints · right-click picks · Ctrl+Z undo · PgUp/PgDn levels", EditorStyles.miniLabel);
        }

        void DrawSettings()
        {
            Section("Level");
            EditorGUI.BeginChangeCheck();
            var mode = (GameMode)EditorGUILayout.EnumPopup("Mode", (GameMode)rec.mode);
            if (mode != (GameMode)rec.mode) { Snapshot(); rec.mode = (int)mode; }
            rec.moves = Mathf.Clamp(EditorGUILayout.IntField("Moves", rec.moves), 1, 99);
            rec.score = Mathf.Max(1, EditorGUILayout.IntField(mode == GameMode.Target ? "Score target" : "3-star score", rec.score));
            switch (mode)
            {
                case GameMode.Pieces:
                {
                    var types = Types();
                    int ti = Mathf.Max(0, types.IndexOf(rec.targetType));
                    ti = EditorGUILayout.Popup("Collect fruit", ti, types.Select(BoardPainter.FruitName).ToArray());
                    if (types.Count > 0) rec.targetType = types[Mathf.Clamp(ti, 0, types.Count - 1)];
                    rec.targetAmount = Mathf.Max(1, EditorGUILayout.IntField("Collect amount", rec.targetAmount));
                    break;
                }
                case GameMode.Freedom:
                    rec.freedomAmount = Mathf.Max(1, EditorGUILayout.IntField("Locked specials", rec.freedomAmount));
                    rec.freedomLock = Mathf.Clamp(EditorGUILayout.IntField("Lock levels", rec.freedomLock), 1, 9);
                    break;
                case GameMode.Liquid:
                    rec.liquidAmount = Mathf.Max(1, EditorGUILayout.IntField("Cells to fill", rec.liquidAmount));
                    rec.liquidSources = Mathf.Clamp(EditorGUILayout.IntField(new GUIContent("Sources", "Cells the juice starts in (more = easier)"),
                        Mathf.Max(1, rec.liquidSources)), 1, 6);
                    rec.liquidFlavour = EditorGUILayout.Popup("Juice", Mathf.Clamp(rec.liquidFlavour, 0, FluidSettings.FlavourCount),
                        new[] { "Automatic", "Orange", "Berry", "Apple", "Grape" });
                    break;
                case GameMode.Thaw: case GameMode.Unchain: case GameMode.Clean: case GameMode.Demolish:
                    rec.tileGoal = Mathf.Max(0, EditorGUILayout.IntField(new GUIContent("Tile goal", "0 = every one on the board"), rec.tileGoal));
                    break;
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel("Colours");
                var types = Types();
                for (int id = 1; id <= 6; id++)
                {
                    var r = GUILayoutUtility.GetRect(28, 28, GUILayout.Width(28));
                    bool on = types.Contains(id);
                    EditorGUI.DrawRect(r, on ? new Color(0.25f, 0.5f, 0.95f, 0.45f) : new Color(0, 0, 0, 0.2f));
                    BoardPainter.DrawSprite(r, BoardPainter.Fruit(id), 0, on ? Color.white : new Color(1, 1, 1, 0.3f));
                    if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                    {
                        Snapshot();
                        if (on && types.Count > 3) types.Remove(id);
                        else if (!on) types.Add(id);
                        types.Sort();
                        rec.types = string.Concat(types.Select(t => (char)('0' + t)));
                        dirty = true;
                    }
                }
            }
            rec.gravity = EditorGUILayout.Popup("Level gravity", Mathf.Clamp(rec.gravity, 0, 3), GravityNames);
            rec.backdrop = EditorGUILayout.Popup("Backdrop", Mathf.Clamp(rec.backdrop, 0, BackdropNames.Length - 1), BackdropNames);
            rec.designer = EditorGUILayout.TextField("Label", rec.designer);
            if (EditorGUI.EndChangeCheck()) { dirty = true; simText = ""; listDirty = true; }
        }

        List<int> Types()
        {
            var list = new List<int>();
            foreach (char ch in rec.types ?? "") if (ch >= '1' && ch <= '6' && !list.Contains(ch - '0')) list.Add(ch - '0');
            if (list.Count == 0) list.AddRange(new[] { 1, 2, 3, 4, 5 });
            return list;
        }

        void DrawBoardOps()
        {
            Section("Board");
            using (new EditorGUILayout.HorizontalScope())
            {
                newW = EditorGUILayout.IntSlider(newW, MinSize, MaxSize);
                GUILayout.Label("×", GUILayout.Width(12));
                newH = EditorGUILayout.IntSlider(newH, MinSize, MaxSize);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(newW == board.x && newH == board.y))
                    if (GUILayout.Button("Resize")) { Snapshot(); Resize(newW, newH); Changed(); }
                shapeIndex = EditorGUILayout.Popup(shapeIndex, LevelGenerator.Shapes);
                if (GUILayout.Button("Apply shape"))
                {
                    Snapshot();
                    var holes = LevelGenerator.Shape(LevelGenerator.Shapes[shapeIndex], board.x, board.y, Environment.TickCount);
                    for (int x = 0; x < board.x; x++)
                        for (int y = 0; y < board.y; y++)
                        {
                            if (holes[x, y]) Apply(x, y, Tool.Hole, TileDir.None);
                            else if (board[x, y].IsHole) Apply(x, y, Tool.Playable, TileDir.None);
                        }
                    Changed();
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Clear features"))
                {
                    Snapshot();
                    for (int x = 0; x < board.x; x++) for (int y = 0; y < board.y; y++) Apply(x, y, Tool.Erase, TileDir.None);
                    Changed();
                }
                if (GUILayout.Button("Stain all"))
                {
                    Snapshot();
                    for (int x = 0; x < board.x; x++) for (int y = 0; y < board.y; y++) Apply(x, y, Tool.Stain, TileDir.None);
                    Changed();
                }
                if (GUILayout.Button("Mark spawners"))
                {
                    Snapshot();
                    MarkSpawners();
                    Changed();
                }
            }
        }

        void Resize(int w, int h)
        {
            var next = LevelPack.NewBoard(w, h);
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                    if (x < board.x && y < board.y) next.rows[x].columns[y] = board[x, y];
            board = next;
        }

        /// <summary>Flags the cells nothing flows into, so players can see where fruit enter.</summary>
        void MarkSpawners()
        {
            var level = TileDirs.FromGravity((LevelInfo.Gravity)rec.gravity);
            var fed = new bool[board.x, board.y];
            for (int x = 0; x < board.x; x++)
                for (int y = 0; y < board.y; y++)
                {
                    var c = board[x, y];
                    if (c.IsHole) continue;
                    var v = (c.Gravity == TileDir.None ? level : c.Gravity).ToVector();
                    int tx = x + v.x, ty = y + v.y;
                    if (tx >= 0 && ty >= 0 && tx < board.x && ty < board.y) fed[tx, ty] = true;
                }
            for (int x = 0; x < board.x; x++)
                for (int y = 0; y < board.y; y++)
                    board[x, y].spawner = board[x, y].type == SlotType.normal && !fed[x, y];
        }

        void DrawAgent()
        {
            Section("Level Agent");
            simGames = EditorGUILayout.IntSlider("Games", simGames, 10, 200);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("Simulate", "The bot plays the level with its current moves")))
                {
                    Commit();
                    var (win, median, finished) = LevelAgent.Evaluate(rec, simGames, Environment.TickCount);
                    simText = $"Bot wins {win:P0} with {rec.moves} moves" + (finished > 0 && (GameMode)rec.mode != GameMode.Target ? $" (median {median:0} moves)" : "");
                    rec.winRate = (float)win;
                    dirty = true;
                }
                if (GUILayout.Button(new GUIContent("Tune moves", "Sets moves (or the score target) so the bot wins at the chosen rate")))
                {
                    Commit();
                    Snapshot();
                    var plan = new LevelPlan { level = index + 1, record = rec, targetWin = tuneWin, scoreMoves = rec.moves };
                    var res = LevelAgent.Calibrate(plan, simGames, 70, Environment.TickCount);
                    simText = res.ok
                        ? $"Tuned: {rec.moves} moves, bot wins {res.winRate:P0}" + ((GameMode)rec.mode == GameMode.Target ? $" (score {rec.score:N0})" : "")
                        : $"Couldn't tune: {res.note}";
                    if (res.ok) rec.winRate = (float)res.winRate;
                    dirty = true;
                    listDirty = true;
                }
            }
            tuneWin = EditorGUILayout.Slider("Target win rate", tuneWin, 0.2f, 0.98f);
            if (GUILayout.Button(new GUIContent("Agent design", "Designs a new layout for this level number and mode, tuned by the bot")))
            {
                Snapshot();
                var mode = (GameMode)rec.mode;
                var plan = LevelGenerator.Make(index + 1, mode, Environment.TickCount, agentAttempt++);
                var res = LevelAgent.Calibrate(plan, simGames, 70, Environment.TickCount);
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(plan.record), rec);
                rec.winRate = (float)res.winRate;
                board = LevelPack.DecodeCells(rec.w, rec.h, rec.cells);
                newW = rec.w;
                newH = rec.h;
                simText = res.ok ? $"New design: {plan.label} · {rec.moves} moves · bot wins {res.winRate:P0}" : $"New design needs tuning: {res.note}";
                dirty = true;
                listDirty = true;
            }
            if (!string.IsNullOrEmpty(simText)) EditorGUILayout.HelpBox(simText, MessageType.Info);
        }

        void DrawValidation()
        {
            Section("Check");
            int playable = 0, fruitCells = 0, ice = 0, chains = 0, stains = 0, blockers = 0, stones = 0, streams = 0;
            for (int x = 0; x < board.x; x++)
                for (int y = 0; y < board.y; y++)
                {
                    var c = board[x, y];
                    if (c.IsHole) continue;
                    playable++;
                    if (c.type == SlotType.twoBreak) { blockers++; if (c.Obstacle == ObstacleKind.Stone) stones++; }
                    else if (c.Overlay == OverlayKind.None) fruitCells++;
                    if (c.Overlay == OverlayKind.Ice) ice++;
                    if (c.Overlay == OverlayKind.Chain) chains++;
                    if (c.Floor != FloorKind.None) stains++;
                    if (c.Current != TileDir.None) streams++;
                }
            EditorGUILayout.LabelField($"{playable} cells · {blockers} blockers · {ice} ice · {chains} chains · {stains} stains · {streams} stream", EditorStyles.wordWrappedMiniLabel);
            var mode = (GameMode)rec.mode;
            void Warn(string m) => EditorGUILayout.HelpBox(m, MessageType.Warning);
            if (playable < 12) Warn("Very few playable cells.");
            if (mode == GameMode.Thaw && ice == 0) Warn("Thaw mode needs ice.");
            if (mode == GameMode.Unchain && chains == 0) Warn("Unchain mode needs chains.");
            if (mode == GameMode.Clean && stains == 0) Warn("Clean mode needs juice stains.");
            if (mode == GameMode.Demolish && blockers == 0) Warn("Demolish mode needs blockers.");
            if (mode == GameMode.Pieces && rec.targetAmount > fruitCells) Warn($"Collect amount {rec.targetAmount} is more than the {fruitCells} free fruit on the opening board.");
            if (mode == GameMode.Liquid && rec.liquidAmount > playable) Warn("More cells to fill than the board has.");
            if (mode == GameMode.Freedom && rec.freedomAmount > fruitCells) Warn("More locked specials than free fruit.");
            if (stones > 0) EditorGUILayout.HelpBox("Stone only breaks to striped, bomb and colour-bomb blasts.", MessageType.None);
            int goal = mode switch
            {
                GameMode.Thaw => ice, GameMode.Unchain => chains, GameMode.Clean => stains, GameMode.Demolish => blockers, _ => 0
            };
            if (goal > 0 && rec.tileGoal > goal) Warn($"Tile goal {rec.tileGoal} is more than the {goal} on the board.");
        }
    }
}
