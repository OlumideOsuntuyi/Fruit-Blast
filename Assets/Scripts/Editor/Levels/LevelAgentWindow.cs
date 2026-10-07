using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using FruitBlast.EditorTools.Agent;

using UnityEditor;

using UnityEngine;

namespace FruitBlast.EditorTools
{
    /// <summary>
    /// Front end for the <see cref="LevelAgent"/>: designs and play-tests a run of levels on worker
    /// threads, shows how each came out (mode, board, moves, the bot's win rate against the
    /// difficulty curve), and writes them into the level pack.
    /// <para>Open via <b>FruitBlast ▸ Level Agent</b>.</para>
    /// </summary>
    public class LevelAgentWindow : EditorWindow
    {
        AgentSettings settings = new AgentSettings();
        AgentResult[] results;
        Task<AgentResult[]> running;
        CancellationTokenSource cts;
        int done;
        Stopwatch watch;
        string summary = "";
        Vector2 scroll;
        int selected = -1;
        bool replaceWholePack = true;

        [MenuItem("FruitBlast/Level Agent", priority = 21)]
        public static void Open()
        {
            var w = GetWindow<LevelAgentWindow>("Level Agent");
            w.minSize = new Vector2(900, 560);
        }

        void OnEnable() => EditorApplication.update += Poll;

        void OnDisable()
        {
            EditorApplication.update -= Poll;
            cts?.Cancel();
        }

        void Start()
        {
            results = null;
            summary = "";
            selected = -1;
            done = 0;
            cts = new CancellationTokenSource();
            var s = JsonUtility.FromJson<AgentSettings>(JsonUtility.ToJson(settings));
            var token = cts.Token;
            watch = Stopwatch.StartNew();
            running = Task.Run(() => LevelAgent.BuildLevels(s, _ => Interlocked.Increment(ref done), token), token);
        }

        void Poll()
        {
            if (running == null) return;
            if (!running.IsCompleted)
            {
                Repaint();
                return;
            }
            watch.Stop();
            if (running.IsFaulted) summary = "Failed: " + running.Exception?.GetBaseException().Message;
            else if (running.IsCanceled) summary = "Cancelled.";
            else
            {
                results = running.Result;
                summary = LevelAgent.Summary(results, watch.Elapsed);
            }
            running = null;
            Repaint();
        }

        void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(300)))
                {
                    DrawSettings();
                    EditorGUILayout.Space(8);
                    DrawActions();
                    EditorGUILayout.Space(8);
                    DrawCurve();
                    if (!string.IsNullOrEmpty(summary)) EditorGUILayout.HelpBox(summary, MessageType.None);
                }
                using (new EditorGUILayout.VerticalScope())
                {
                    DrawResults();
                }
            }
        }

        void DrawSettings()
        {
            EditorGUILayout.LabelField("Run", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(running != null))
            {
                settings.firstLevel = Mathf.Max(1, EditorGUILayout.IntField("First level", settings.firstLevel));
                settings.count = Mathf.Clamp(EditorGUILayout.IntField("Levels", settings.count), 1, 5000);
                settings.seed = EditorGUILayout.IntField("Seed", settings.seed);
                settings.games = EditorGUILayout.IntSlider(new GUIContent("Games per level", "More games = steadier move counts"), settings.games, 8, 120);
                settings.moveCap = EditorGUILayout.IntSlider("Move cap", settings.moveCap, 30, 120);
                settings.maxAttempts = EditorGUILayout.IntSlider("Redesigns", settings.maxAttempts, 1, 10);
                settings.easiness = EditorGUILayout.Slider(new GUIContent("Easiness", "Scales every win-rate target: 1 = the default curve"), settings.easiness, 0.6f, 1.2f);
                settings.threads = EditorGUILayout.IntSlider(new GUIContent("Threads", "0 = all cores but one"), settings.threads, 0, Environment.ProcessorCount);
                LevelGenerator.IncludeLiquid = EditorGUILayout.ToggleLeft(new GUIContent("Liquid levels",
                    "Fill levels from level " + LevelGenerator.LiquidAt + " on (the juice is drawn automatically, no scene setup)"), LevelGenerator.IncludeLiquid);
            }
            EditorGUILayout.HelpBox(
                $"Mechanics arrive in order: honey {LevelGenerator.HoneyAt}, Demolish {LevelGenerator.DemolishAt}, ice {LevelGenerator.IceAt}, " +
                $"stains {LevelGenerator.StainAt}, crates {LevelGenerator.CrateAt}, chains {LevelGenerator.ChainAt}, streams {LevelGenerator.StreamAt}, " +
                $"jam {LevelGenerator.JamAt}, gravity {LevelGenerator.GravityAt}/{LevelGenerator.MixedGravityAt}, stone {LevelGenerator.StoneAt}, " +
                $"conveyors {LevelGenerator.LoopAt}, Freedom {LevelGenerator.FreedomAt}" +
                (LevelGenerator.IncludeLiquid ? $", Liquid {LevelGenerator.LiquidAt}." : "."), MessageType.None);
        }

        void DrawActions()
        {
            if (running != null)
            {
                var r = GUILayoutUtility.GetRect(100, 20);
                EditorGUI.ProgressBar(r, done / (float)Mathf.Max(1, settings.count), $"{done} / {settings.count}  ({watch.Elapsed.TotalSeconds:0}s)");
                if (GUILayout.Button("Cancel")) cts.Cancel();
                return;
            }
            if (GUILayout.Button($"Generate {settings.count} levels", GUILayout.Height(28))) Start();
            using (new EditorGUI.DisabledScope(results == null))
            {
                replaceWholePack = EditorGUILayout.ToggleLeft(new GUIContent("Replace the whole pack", "Off: write these levels over the same level numbers and keep the rest"), replaceWholePack);
                if (GUILayout.Button("Write to level pack", GUILayout.Height(24))) WritePack();
            }
        }

        void WritePack()
        {
            var records = results.Select(r => r.Record).ToList();
            List<LevelRecord> levels;
            if (replaceWholePack && settings.firstLevel == 1) levels = records;
            else
            {
                levels = LevelAgent.ReadPack().levels ?? new List<LevelRecord>();
                int start = settings.firstLevel - 1;
                if (start > levels.Count)
                {
                    EditorUtility.DisplayDialog("Level Agent", $"The pack has {levels.Count} levels; this run starts at level {settings.firstLevel}. Levels must be contiguous.", "OK");
                    return;
                }
                for (int i = 0; i < records.Count; i++)
                {
                    if (start + i < levels.Count) levels[start + i] = records[i];
                    else levels.Add(records[i]);
                }
            }
            if (!EditorUtility.DisplayDialog("Level Agent", $"Write {records.Count} levels into {LevelAgent.PackPath} ({levels.Count} levels total)?", "Write", "Cancel"))
                return;
            LevelAgent.WritePack(levels, $"Level Agent seed {settings.seed}");
            summary += $"\nWrote {levels.Count} levels.";
        }

        /// <summary>Target win rate by level (line) against what each generated level got (dots).</summary>
        void DrawCurve()
        {
            EditorGUILayout.LabelField("Difficulty curve", EditorStyles.boldLabel);
            var r = GUILayoutUtility.GetRect(280, 110);
            EditorGUI.DrawRect(r, new Color(0.13f, 0.12f, 0.16f));
            int first = settings.firstLevel, n = Mathf.Max(2, settings.count);
            Vector2 P(int i, double win) => new Vector2(r.x + r.width * i / (n - 1f), r.yMax - r.height * (float)Math.Clamp(win, 0, 1));
            Handles.BeginGUI();
            if (results != null)
            {
                Handles.color = new Color(0.4f, 0.9f, 0.5f, 0.8f);
                for (int i = 0; i < results.Length; i++)
                {
                    var p = P(i, results[i].winRate);
                    Handles.DrawSolidDisc(p, Vector3.forward, 1.3f);
                }
            }
            Handles.color = new Color(1f, 0.75f, 0.3f);
            var pts = new List<Vector3>();
            int step = Mathf.Max(1, n / 300);
            for (int i = 0; i < n; i += step) pts.Add(P(i, LevelGenerator.TargetWin(first + i, LevelGenerator.IsIntro(first + i))));
            Handles.DrawAAPolyLine(1.5f, pts.ToArray());
            Handles.EndGUI();
            GUI.Label(new Rect(r.x + 4, r.y + 2, 200, 16), "bot win rate: target (line) / result (dots)", EditorStyles.miniLabel);
        }

        void DrawResults()
        {
            if (results == null)
            {
                EditorGUILayout.HelpBox("Generate a run to see the levels here. Nothing is written to the pack until you choose to.", MessageType.Info);
                return;
            }
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("Level", EditorStyles.miniBoldLabel, GUILayout.Width(44));
                GUILayout.Label("Mode", EditorStyles.miniBoldLabel, GUILayout.Width(66));
                GUILayout.Label("Board", EditorStyles.miniBoldLabel, GUILayout.Width(40));
                GUILayout.Label("Moves", EditorStyles.miniBoldLabel, GUILayout.Width(44));
                GUILayout.Label("Bot win", EditorStyles.miniBoldLabel, GUILayout.Width(80));
                GUILayout.Label("Design", EditorStyles.miniBoldLabel);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                const float RowH = 18f;
                scroll = EditorGUILayout.BeginScrollView(scroll, GUILayout.ExpandHeight(true));
                int count = results.Length;
                int first = Mathf.Clamp((int)(scroll.y / RowH) - 2, 0, Mathf.Max(0, count - 1));
                int last = Mathf.Min(count, first + Mathf.CeilToInt(position.height / RowH) + 4);
                GUILayout.Space(first * RowH);
                for (int i = first; i < last; i++)
                {
                    var res = results[i];
                    var rec = res.Record;
                    var row = GUILayoutUtility.GetRect(10, RowH, GUILayout.ExpandWidth(true));
                    if (i == selected) EditorGUI.DrawRect(row, new Color(0.24f, 0.44f, 0.8f, 0.45f));
                    float x = row.x;
                    GUI.Label(new Rect(x, row.y, 44, RowH), res.plan.level.ToString()); x += 48;
                    GUI.Label(new Rect(x, row.y, 66, RowH), ((GameMode)rec.mode).ToString()); x += 70;
                    GUI.Label(new Rect(x, row.y, 40, RowH), $"{rec.w}×{rec.h}"); x += 44;
                    GUI.Label(new Rect(x, row.y, 44, RowH), rec.moves.ToString()); x += 48;
                    var wr = new Rect(x, row.y + 4, 70, RowH - 8);
                    EditorGUI.DrawRect(wr, new Color(0, 0, 0, 0.3f));
                    EditorGUI.DrawRect(new Rect(wr.x, wr.y, wr.width * (float)res.winRate, wr.height), res.winRate >= res.plan.targetWin - 0.08 ? new Color(0.35f, 0.8f, 0.45f) : new Color(0.95f, 0.55f, 0.25f));
                    x += 84;
                    GUI.Label(new Rect(x, row.y, row.xMax - x, RowH), res.plan.label + (res.note.Length > 0 ? "  — " + res.note : ""), EditorStyles.miniLabel);
                    if (Event.current.type == EventType.MouseDown && row.Contains(Event.current.mousePosition))
                    {
                        selected = i;
                        Event.current.Use();
                        Repaint();
                    }
                }
                GUILayout.Space((count - last) * RowH);
                EditorGUILayout.EndScrollView();

                if (selected >= 0 && selected < results.Length)
                    using (new EditorGUILayout.VerticalScope(GUILayout.Width(250)))
                    {
                        var res = results[selected];
                        var rec = res.Record;
                        var b = LevelPack.DecodeCells(rec.w, rec.h, rec.cells);
                        float cell = Mathf.Floor(240f / Mathf.Max(rec.w, rec.h));
                        var area = GUILayoutUtility.GetRect(cell * rec.w, cell * rec.h, GUILayout.Width(cell * rec.w), GUILayout.Height(cell * rec.h));
                        BoardPainter.DrawBoard(area, b, TileDirs.FromGravity((LevelInfo.Gravity)rec.gravity));
                        EditorGUILayout.LabelField($"Level {res.plan.level}: {(GameMode)rec.mode}", EditorStyles.boldLabel);
                        EditorGUILayout.LabelField(res.plan.label, EditorStyles.wordWrappedMiniLabel);
                        EditorGUILayout.LabelField($"{rec.moves} moves · score {rec.score:N0} · colours {rec.types}", EditorStyles.miniLabel);
                        EditorGUILayout.LabelField($"bot wins {res.winRate:P0} (target {res.plan.targetWin:P0}) · {res.attempts} design(s)", EditorStyles.miniLabel);
                        if (GUILayout.Button("Open in Board Creator (after writing the pack)")) BoardCreatorWindow.OpenLevel(res.plan.level - 1);
                    }
            }
        }
    }
}
