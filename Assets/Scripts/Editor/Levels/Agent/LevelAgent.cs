using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using UnityEditor;

using UnityEngine;

using Debug = UnityEngine.Debug;
using Random = System.Random;

namespace FruitBlast.EditorTools.Agent
{
    /// <summary>
    /// The playtesting bot: tries every legal swap on a scratch board, scores what the swap does
    /// for sure (objective progress, specials made, score, how low on the board it is), adds a
    /// little noise, and plays the best. Greedy like a quick human player, not a solver.
    /// </summary>
    public sealed class AgentBot
    {
        readonly SimBoard scratch;
        readonly List<(int a, int b)> moves = new List<(int, int)>(64);
        readonly Random rng;
        public double noise = 1.2;

        public AgentBot(SimLevel level, int seed)
        {
            scratch = new SimBoard(level, seed ^ 0x3C6EF372);
            rng = new Random(unchecked(seed * 31 + 17));
        }

        public bool Choose(SimBoard board, out int a, out int b)
        {
            board.ListMoves(moves);
            a = b = -1;
            if (moves.Count == 0) return false;
            double p0 = board.Progress();
            double best = double.NegativeInfinity;
            foreach (var m in moves)
            {
                scratch.CopyFrom(board);
                scratch.PlayMoveFirstPass(m.a, m.b);
                double v = (scratch.Progress() - p0) * 10.0;
                v += (scratch.madeStriped - board.madeStriped) * 5.0
                   + (scratch.madeBomb - board.madeBomb) * 7.0
                   + (scratch.madeColor - board.madeColor) * 12.0;
                v += (scratch.score - board.score) * 0.001;
                int low = Math.Min(board.Height(m.a), board.Height(m.b));
                v += (1.0 - low / (double)Math.Max(1, board.H)) * 0.6;
                v += rng.NextDouble() * noise;
                if (v > best)
                {
                    best = v;
                    a = m.a;
                    b = m.b;
                }
            }
            return true;
        }
    }

    public struct GameResult
    {
        /// <summary>Moves the bot needed to finish the objective (int.MaxValue = not within the cap).</summary>
        public int movesNeeded;
        public int scoreAtWin;
        public int finalScore;
    }

    /// <summary>Agent run settings.</summary>
    [Serializable]
    public sealed class AgentSettings
    {
        public int firstLevel = 1;
        public int count = 1000;
        public int seed = 20260927;
        [Tooltip("Games the bot plays per level to estimate its win rate.")]
        public int games = 32;
        [Tooltip("Move cap while measuring how many moves a level needs.")]
        public int moveCap = 70;
        public int maxAttempts = 6;
        [Tooltip("Scales every win-rate target: below 1 = harder levels overall.")]
        public float easiness = 1f;
        [Tooltip("0 = one worker per CPU core.")]
        public int threads = 0;
    }

    /// <summary>A generated, tuned level.</summary>
    public sealed class AgentResult
    {
        public LevelPlan plan;
        public double winRate;
        public double medianMoves;
        public int attempts;
        public bool ok;
        public bool tooEasy;
        public string note = "";
        public LevelRecord Record => plan.record;
    }

    /// <summary>
    /// The Level Agent: designs levels with <see cref="LevelGenerator"/>, plays each one many times
    /// with <see cref="AgentBot"/> on the headless <see cref="SimBoard"/>, and sets the move count
    /// (or score target) so the bot wins about as often as the difficulty curve asks. Levels that
    /// the bot can't finish are redesigned with a lighter feature load. Runs levels in parallel.
    /// </summary>
    public static class LevelAgent
    {
        public const int MinMoves = 10;
        public const int MaxMoves = 40;

        // ─────────────────────────────────────────────────────────── play

        public static GameResult PlayGame(SimLevel level, int seed, int moveCap)
        {
            var board = new SimBoard(level, seed);
            board.Setup();
            var bot = new AgentBot(level, seed);
            for (int m = 1; m <= moveCap; m++)
            {
                if (!bot.Choose(board, out int a, out int b)) break;
                board.PlayMove(a, b);
                if (board.Complete)
                    return new GameResult { movesNeeded = m, scoreAtWin = board.score, finalScore = board.score };
            }
            return new GameResult { movesNeeded = int.MaxValue, finalScore = board.score };
        }

        // ─────────────────────────────────────────────────────────── calibration

        /// <summary>Plays the plan's level and fills in moves / score target. Sets <see cref="AgentResult.ok"/>.</summary>
        public static AgentResult Calibrate(LevelPlan plan, int games, int moveCap, int seed, float easiness = 1f)
        {
            var res = new AgentResult { plan = plan };
            var rec = plan.record;
            var level = SimLevel.From(rec);
            double target = Math.Clamp(plan.targetWin * easiness, 0.2, 0.98);
            var mode = (GameMode)rec.mode;
            if (mode != GameMode.Target && level.BaseGoal() <= 0)
            {
                res.note = "no objective tiles";
                return res;
            }

            if (mode == GameMode.Target)
            {
                level.targetScore = int.MaxValue / 4;
                int budget = Math.Max(MinMoves, plan.scoreMoves);
                var scores = new int[games];
                for (int g = 0; g < games; g++) scores[g] = PlayGame(level, GameSeed(seed, g), budget).finalScore;
                Array.Sort(scores);
                int idx = Math.Clamp((int)Math.Floor((1.0 - target) * games), 0, games - 1);
                int goal = Math.Max(1000, scores[idx] / 250 * 250);
                rec.moves = budget;
                rec.score = goal;
                res.winRate = scores.Count(s => s >= goal) / (double)games;
                rec.winRate = (float)res.winRate;
                res.medianMoves = budget;
                res.ok = true;
                return res;
            }

            var needed = new int[games];
            var winScores = new List<int>(games);
            for (int g = 0; g < games; g++)
            {
                var r = PlayGame(level, GameSeed(seed, g), moveCap);
                needed[g] = r.movesNeeded;
                if (r.movesNeeded != int.MaxValue) winScores.Add(r.scoreAtWin);
            }
            Array.Sort(needed);
            int k = Math.Clamp((int)Math.Ceiling(target * games) - 1, 0, games - 1);
            int m = needed[k];
            int finished = needed.Count(n => n != int.MaxValue);
            res.medianMoves = finished > 0 ? needed[Math.Min(finished - 1, games / 2)] : moveCap;
            if (m == int.MaxValue)
            {
                res.note = $"bot finished {finished}/{games} within {moveCap} moves";
                return res;
            }
            int moves = Math.Max(m, MinMoves);
            if (moves > MaxMoves)
            {
                res.note = $"needs {moves} moves";
                return res;
            }
            rec.moves = moves;
            res.winRate = needed.Count(n => n <= moves) / (double)games;
            rec.winRate = (float)res.winRate;
            res.tooEasy = m < MinMoves && plan.level > 5 && !plan.intro;
            winScores.Sort();
            int stars = winScores.Count > 0 ? winScores[winScores.Count / 2] : 1000;
            rec.score = Math.Max(1000, stars / 100 * 100);
            res.ok = true;
            return res;
        }

        static int GameSeed(int seed, int game) => unchecked(seed * 486187739 + game * 7919 + 1);

        /// <summary>Designs and tunes one level, redesigning it until the bot can play it at the target rate.</summary>
        public static AgentResult BuildOne(int level, GameMode mode, AgentSettings s)
        {
            double intensity = 1.0;
            AgentResult bestOk = null, last = null;
            for (int attempt = 0; attempt < s.maxAttempts; attempt++)
            {
                var plan = LevelGenerator.Make(level, mode, s.seed, attempt, intensity);
                var res = Calibrate(plan, s.games, s.moveCap, unchecked(s.seed ^ (level * 7919) ^ (attempt * 104729)), s.easiness);
                res.attempts = attempt + 1;
                last = res;
                if (res.ok)
                {
                    bestOk = res;
                    // an easy level gets one or two heavier redesigns before we settle for it
                    if (res.tooEasy && attempt < s.maxAttempts - 1 && intensity < 1.7)
                    {
                        intensity *= 1.3;
                        continue;
                    }
                    return res;
                }
                if (bestOk != null) return bestOk;       // the heavier redesign overshot: keep the one that worked
                intensity *= 0.7;
            }
            if (bestOk != null) return bestOk;
            // last resort: the lightest version of the level with a generous move count
            var fallback = LevelGenerator.Make(level, mode, s.seed, 99, 0.25);
            var fr = Calibrate(fallback, Math.Max(8, s.games / 2), s.moveCap, s.seed ^ level ^ 99, s.easiness);
            if (!fr.ok)
            {
                fallback.record.moves = MaxMoves;
                fallback.record.score = Math.Max(fallback.record.score, 1000);
                if ((GameMode)fallback.record.mode == GameMode.Target) fallback.record.score = 5000;
                fr.ok = true;
                fr.note = "fallback: " + (last?.note ?? "");
            }
            fr.attempts = s.maxAttempts + 1;
            return fr;
        }

        /// <summary>Builds a run of levels in parallel. <paramref name="progress"/> is called from worker threads.</summary>
        public static AgentResult[] BuildLevels(AgentSettings s, Action<int> progress, CancellationToken ct)
        {
            var modes = LevelGenerator.PlanModes(s.firstLevel, s.count, s.seed);
            var results = new AgentResult[s.count];
            var options = new ParallelOptions
            {
                CancellationToken = ct,
                MaxDegreeOfParallelism = s.threads > 0 ? s.threads : Math.Max(1, Environment.ProcessorCount - 1),
            };
            Parallel.For(0, s.count, options, i =>
            {
                results[i] = BuildOne(s.firstLevel + i, modes[i], s);
                progress?.Invoke(i);
            });
            return results;
        }

        /// <summary>Plays an existing level (Board Creator "Simulate"): win rate with its own moves.</summary>
        public static (double winRate, double medianMoves, int finished) Evaluate(LevelRecord rec, int games, int seed)
        {
            var level = SimLevel.From(rec);
            int cap = (GameMode)rec.mode == GameMode.Target ? rec.moves : Math.Max(rec.moves, 1);
            var needed = new List<int>(games);
            int wins = 0;
            for (int g = 0; g < games; g++)
            {
                var r = PlayGame(level, GameSeed(seed, g), cap);
                if (r.movesNeeded != int.MaxValue)
                {
                    wins++;
                    needed.Add(r.movesNeeded);
                }
            }
            needed.Sort();
            double median = needed.Count > 0 ? needed[needed.Count / 2] : 0;
            return (wins / (double)games, median, wins);
        }

        // ─────────────────────────────────────────────────────────── pack I/O

        public static string PackPath => LevelPack.AssetPath;

        public static LevelPackFile ReadPack(string path = null)
        {
            path ??= PackPath;
            if (!File.Exists(path)) return new LevelPackFile();
            var file = JsonUtility.FromJson<LevelPackFile>(File.ReadAllText(path));
            return file ?? new LevelPackFile();
        }

        /// <summary>Writes the pack one level per line (diff-friendly) and reimports it.</summary>
        public static void WritePack(IList<LevelRecord> records, string generator, string path = null)
        {
            path ??= PackPath;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var sb = new StringBuilder(records.Count * 1100);
            sb.Append("{\"version\":1,\"generator\":\"").Append((generator ?? "").Replace("\"", "'")).Append("\",\"levels\":[\n");
            for (int i = 0; i < records.Count; i++)
            {
                sb.Append(JsonUtility.ToJson(records[i]));
                if (i < records.Count - 1) sb.Append(',');
                sb.Append('\n');
            }
            sb.Append("]}\n");
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            LevelPack.ClearCache();
            if (path.Replace('\\', '/').StartsWith("Assets/")) AssetDatabase.ImportAsset(path);
        }

        public static string Summary(IReadOnlyList<AgentResult> results, TimeSpan elapsed)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Level Agent: {results.Count} levels in {elapsed.TotalSeconds:0.0}s");
            foreach (var g in results.GroupBy(r => (GameMode)r.Record.mode).OrderBy(g => g.Key))
                sb.AppendLine($"  {g.Key,-9} {g.Count(),4} levels   bot win {g.Average(r => r.winRate):P0}   moves {g.Average(r => r.Record.moves):0.0}");
            sb.AppendLine($"  redesigned {results.Count(r => r.attempts > 1)} · fallbacks {results.Count(r => r.note.StartsWith("fallback"))}");
            return sb.ToString();
        }
    }

    /// <summary>Command-line entry: <c>-executeMethod FruitBlast.EditorTools.Agent.LevelAgentBatch.Generate [-levelCount N] [-levelSeed S] [-levelGames G]</c>.</summary>
    public static class LevelAgentBatch
    {
        public static void Generate()
        {
            var s = new AgentSettings();
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-levelCount") int.TryParse(args[i + 1], out s.count);
                if (args[i] == "-levelSeed") int.TryParse(args[i + 1], out s.seed);
                if (args[i] == "-levelGames") int.TryParse(args[i + 1], out s.games);
            }
            var sw = Stopwatch.StartNew();
            int done = 0;
            var results = LevelAgent.BuildLevels(s, _ =>
            {
                int d = Interlocked.Increment(ref done);
                if (d % 100 == 0) Console.WriteLine($"[LevelAgent] {d}/{s.count} ({sw.Elapsed.TotalSeconds:0}s)");
            }, CancellationToken.None);
            sw.Stop();
            LevelAgent.WritePack(results.Select(r => r.Record).ToList(), $"Level Agent seed {s.seed}");
            Debug.Log(LevelAgent.Summary(results, sw.Elapsed));
            var report = new StringBuilder("level,mode,w,h,moves,score,win,target,attempts,label,note\n");
            foreach (var r in results)
                report.AppendLine($"{r.plan.level},{(GameMode)r.Record.mode},{r.Record.w},{r.Record.h},{r.Record.moves},{r.Record.score}," +
                                  $"{r.winRate:0.00},{r.plan.targetWin:0.00},{r.attempts},\"{r.plan.label}\",\"{r.note}\"");
            Directory.CreateDirectory("Logs");
            File.WriteAllText(Path.Combine("Logs", "LevelAgentReport.csv"), report.ToString());
        }
    }
}
