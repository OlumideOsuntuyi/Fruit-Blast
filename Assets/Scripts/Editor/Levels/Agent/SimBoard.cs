using System;
using System.Collections.Generic;

namespace FruitBlast.EditorTools.Agent
{
    /// <summary>Piece phases, numbered like <see cref="MatchItem.Phase"/>.</summary>
    public enum SimPhase : byte { Normal = 0, HStriped = 1, VStriped = 2, Bomb = 3, Search = 4, ColorBomb = 5, Target = 6, Locked = 7 }

    /// <summary>
    /// A level as the simulator sees it: flat arrays, row-major (<c>i = y * W + x</c>), gravity
    /// already resolved per cell. Built once per level and shared (read-only) by every game.
    /// </summary>
    public sealed class SimLevel
    {
        public int W, H, N;
        /// <summary>0 hole, 1 playable, 2 blocker.</summary>
        public byte[] kind;
        public byte[] obstacle, obstacleHp, overlay, overlayHp, floorHp;
        public TileDir[] gravity, current;
        public bool[] spawnFlag;
        public sbyte[] preset;
        public int[] types;
        public GameMode mode;
        public int targetType, targetAmount, targetScore, tileGoal, freedomAmount, freedomLock, liquidAmount;
        /// <summary>Cells the liquid starts in (at least 1).</summary>
        public int liquidSources = 1;

        public static SimLevel From(LevelRecord r)
        {
            var b = LevelPack.DecodeCells(r.w, r.h, r.cells);
            var level = TileDirs.FromGravity((LevelInfo.Gravity)r.gravity);
            int n = r.w * r.h;
            var L = new SimLevel
            {
                W = r.w, H = r.h, N = n,
                kind = new byte[n], obstacle = new byte[n], obstacleHp = new byte[n],
                overlay = new byte[n], overlayHp = new byte[n], floorHp = new byte[n],
                gravity = new TileDir[n], current = new TileDir[n], spawnFlag = new bool[n], preset = new sbyte[n],
                mode = (GameMode)r.mode,
                targetType = r.targetType, targetAmount = r.targetAmount, targetScore = Math.Max(1, r.score),
                tileGoal = r.tileGoal, freedomAmount = r.freedomAmount, freedomLock = Math.Max(1, r.freedomLock),
                liquidAmount = r.liquidAmount,
                liquidSources = Math.Max(1, r.liquidSources),
            };
            var types = new List<int>();
            if (!string.IsNullOrEmpty(r.types))
                foreach (char ch in r.types)
                    if (ch >= '1' && ch <= '9') types.Add(ch - '0');
            if (types.Count == 0) types.AddRange(new[] { 1, 2, 3, 4, 5 });
            L.types = types.ToArray();
            if (L.targetType <= 0) L.targetType = L.types[0];

            for (int x = 0; x < r.w; x++)
                for (int y = 0; y < r.h; y++)
                {
                    var c = b[x, y];
                    int i = y * r.w + x;
                    L.kind[i] = c.IsHole ? (byte)0 : c.type == SlotType.twoBreak ? (byte)2 : (byte)1;
                    L.gravity[i] = c.Gravity == TileDir.None ? level : c.Gravity;
                    L.current[i] = c.Current;
                    L.spawnFlag[i] = c.spawner;
                    L.preset[i] = c.piece;
                    if (L.kind[i] == 2)
                    {
                        var k = c.Obstacle;
                        L.obstacle[i] = (byte)k;
                        L.obstacleHp[i] = (byte)ObstacleRules.ClampHp(k, c.obstacleHp);
                    }
                    if (L.kind[i] == 1 && c.Overlay != OverlayKind.None)
                    {
                        int max = ObstacleRules.MaxOverlayHp(c.Overlay);
                        L.overlay[i] = c.overlay;
                        L.overlayHp[i] = (byte)Math.Clamp(c.overlayHp == 0 ? max : c.overlayHp, 1, max);
                    }
                    if (L.kind[i] != 0 && c.Floor != FloorKind.None)
                        L.floorHp[i] = (byte)Math.Clamp(c.floorHp == 0 ? 1 : c.floorHp, 1, 3);
                }
            return L;
        }

        public int Count(Func<int, bool> pred)
        {
            int n = 0;
            for (int i = 0; i < N; i++) if (pred(i)) n++;
            return n;
        }

        /// <summary>The objective goal before play (mirrors <see cref="LevelInfo.ObjectiveGoal"/>).</summary>
        public int BaseGoal() => mode switch
        {
            GameMode.Target => targetScore,
            GameMode.Pieces => targetAmount,
            GameMode.Freedom => freedomAmount,
            GameMode.Liquid => liquidAmount,
            GameMode.Thaw => tileGoal > 0 ? tileGoal : Count(i => kind[i] == 1 && overlay[i] == (byte)OverlayKind.Ice),
            GameMode.Unchain => tileGoal > 0 ? tileGoal : Count(i => kind[i] == 1 && overlay[i] == (byte)OverlayKind.Chain),
            GameMode.Clean => tileGoal > 0 ? tileGoal : Count(i => floorHp[i] > 0),
            GameMode.Demolish => tileGoal > 0 ? tileGoal : Count(i => kind[i] == 2),
            _ => targetAmount
        };
    }

    /// <summary>
    /// Headless, allocation-light port of the match engine used by the Level Agent and the Board
    /// Creator: matches and special creation (<c>GameBoard.Check</c>), special activation, blockers,
    /// ice / chains, juice stains, per-cell gravity with spawners and diagonal slides
    /// (<see cref="GravityResolver"/>), streams and jam (<see cref="TurnEffects"/>), Freedom locks,
    /// Liquid, and every objective. Pure C#: safe to run one board per thread.
    /// <para>
    /// Differences from the live board are deliberate simplifications: special blasts resolve in the
    /// same cascade pass instead of after the refill, and there is no fish / time / gravity-shift.
    /// </para>
    /// </summary>
    public sealed class SimBoard
    {
        public readonly SimLevel L;
        public readonly int W, H, N;

        // ── dynamic state ──
        public readonly byte[] kind;
        public readonly sbyte[] id;
        public readonly SimPhase[] phase;
        public readonly byte[] obsKind, obsHp, ovKind, ovHp, floorHp, lockLv;
        public readonly bool[] liquid;
        public readonly int[] lastHit;

        public Random rng;
        public int moves, score;
        public int targetsPopped, iceCleared, chainsCleared, stainsCleared, blockersCleared, extraGoal, released, filled;
        public int specialsMade, cascades, shuffles;
        public int madeStriped, madeBomb, madeColor;
        public int baseGoal;
        bool jamClearedThisTurn;
        int combo = 1;

        // ── gravity field (rebuilt when a blocker disappears or jam spreads) ──
        bool fieldDirty = true;
        readonly bool[] spawner;
        readonly int[] order;
        readonly int[] depth;

        // ── scratch ──
        readonly int[] stamp;
        int pass;
        readonly Queue<int> work = new Queue<int>(64);
        readonly List<int> matched = new List<int>(64);
        readonly bool[] inResult;
        readonly List<(int pos, SimPhase phase, sbyte id)> specials = new List<(int, SimPhase, sbyte)>(8);
        readonly HashSet<int> chipped = new HashSet<int>();
        readonly List<int> poppedThisPass = new List<int>(64);
        readonly List<int> tmp = new List<int>(64);
        readonly List<int> tmp2 = new List<int>(64);

        static readonly int[] DX = { -1, 1, 0, 0 };
        static readonly int[] DY = { 0, 0, 1, -1 };

        public SimBoard(SimLevel level, int seed)
        {
            L = level;
            W = level.W; H = level.H; N = level.N;
            kind = new byte[N]; id = new sbyte[N]; phase = new SimPhase[N];
            obsKind = new byte[N]; obsHp = new byte[N]; ovKind = new byte[N]; ovHp = new byte[N];
            floorHp = new byte[N]; lockLv = new byte[N]; liquid = new bool[N]; lastHit = new int[N];
            spawner = new bool[N]; order = new int[N]; depth = new int[N];
            stamp = new int[N]; inResult = new bool[N];
            rng = new Random(seed);
        }

        /// <summary>Copies the whole game state (used by the bot to try moves).</summary>
        public void CopyFrom(SimBoard o)
        {
            Array.Copy(o.kind, kind, N); Array.Copy(o.id, id, N); Array.Copy(o.phase, phase, N);
            Array.Copy(o.obsKind, obsKind, N); Array.Copy(o.obsHp, obsHp, N);
            Array.Copy(o.ovKind, ovKind, N); Array.Copy(o.ovHp, ovHp, N);
            Array.Copy(o.floorHp, floorHp, N); Array.Copy(o.lockLv, lockLv, N);
            Array.Copy(o.liquid, liquid, N); Array.Copy(o.lastHit, lastHit, N);
            moves = o.moves; score = o.score;
            targetsPopped = o.targetsPopped; iceCleared = o.iceCleared; chainsCleared = o.chainsCleared;
            stainsCleared = o.stainsCleared; blockersCleared = o.blockersCleared; extraGoal = o.extraGoal;
            released = o.released; filled = o.filled; specialsMade = o.specialsMade; cascades = o.cascades;
            madeStriped = o.madeStriped; madeBomb = o.madeBomb; madeColor = o.madeColor;
            baseGoal = o.baseGoal; jamClearedThisTurn = o.jamClearedThisTurn; combo = o.combo;
            fieldDirty = true;
        }

        // ─────────────────────────────────────────────────────────── queries

        int X(int i) => i % W;
        int Y(int i) => i / W;
        bool In(int x, int y) => x >= 0 && y >= 0 && x < W && y < H;
        int I(int x, int y) => y * W + x;

        public bool Playable(int i) => kind[i] == 1;
        public bool HasOverlay(int i) => ovKind[i] != 0 && ovHp[i] > 0;
        public bool Frozen(int i) => ovKind[i] == (byte)OverlayKind.Ice && ovHp[i] > 0;
        public bool FreedomLocked(int i) => phase[i] == SimPhase.Locked && lockLv[i] > 0;
        public bool Movable(int i) => kind[i] == 1 && id[i] > 0 && !HasOverlay(i);
        public bool CanMatch(int i) => kind[i] == 1 && id[i] > 0 && !Frozen(i) && !FreedomLocked(i);

        static bool IsCombine(SimPhase p) => p is SimPhase.HStriped or SimPhase.VStriped or SimPhase.Bomb;
        static bool IsSwapPop(SimPhase p) => p is SimPhase.HStriped or SimPhase.VStriped or SimPhase.Bomb or SimPhase.ColorBomb;

        public int Goal => baseGoal + extraGoal;

        public int Current => L.mode switch
        {
            GameMode.Target => score,
            GameMode.Pieces => targetsPopped,
            GameMode.Freedom => released,
            GameMode.Liquid => filled,
            GameMode.Thaw => iceCleared,
            GameMode.Unchain => chainsCleared,
            GameMode.Clean => stainsCleared,
            GameMode.Demolish => blockersCleared,
            _ => targetsPopped
        };

        public bool Complete => Goal > 0 && Current >= Goal;

        /// <summary>
        /// Fine-grained objective progress (hit points removed, lock levels, cells filled...). The bot
        /// maximises this; it moves on every hit, not only when a tile is fully cleared.
        /// </summary>
        public double Progress()
        {
            switch (L.mode)
            {
                case GameMode.Target: return score / 250.0;
                case GameMode.Pieces:
                {
                    double p = targetsPopped * 4;
                    return p;
                }
                case GameMode.Freedom:
                {
                    int left = 0;
                    for (int i = 0; i < N; i++) if (FreedomLocked(i)) left += lockLv[i];
                    return released * 3 - left;
                }
                case GameMode.Liquid: return filled;
                case GameMode.Thaw:
                {
                    int left = 0;
                    for (int i = 0; i < N; i++) if (Frozen(i)) left += ovHp[i];
                    return iceCleared * 2 - left;
                }
                case GameMode.Unchain:
                {
                    int left = 0;
                    for (int i = 0; i < N; i++) if (ovKind[i] == (byte)OverlayKind.Chain && ovHp[i] > 0) left += ovHp[i];
                    return chainsCleared * 2 - left;
                }
                case GameMode.Clean:
                {
                    int left = 0;
                    for (int i = 0; i < N; i++) left += floorHp[i];
                    return stainsCleared * 2 - left;
                }
                case GameMode.Demolish:
                {
                    int left = 0;
                    for (int i = 0; i < N; i++) if (kind[i] == 2) left += obsHp[i];
                    return blockersCleared * 3 - left - extraGoal * 3;
                }
            }
            return 0;
        }

        // ─────────────────────────────────────────────────────────── setup

        /// <summary>Fills the opening board like <c>GameBoard.Start</c> and seeds the mode's pieces.</summary>
        public void Setup()
        {
            for (int i = 0; i < N; i++)
            {
                kind[i] = L.kind[i];
                obsKind[i] = L.obstacle[i];
                obsHp[i] = L.obstacleHp[i];
                ovKind[i] = L.overlay[i];
                ovHp[i] = L.overlayHp[i];
                floorHp[i] = L.floorHp[i];
                lockLv[i] = 0;
                liquid[i] = false;
                lastHit[i] = -1;
                phase[i] = SimPhase.Normal;
                id[i] = 0;
            }
            // x-major like the engine, so "left" and "below" are already filled when a cell is picked
            for (int x = 0; x < W; x++)
                for (int y = 0; y < H; y++)
                {
                    int i = I(x, y);
                    if (kind[i] == 2) id[i] = (sbyte)ObstacleRules.ItemId((ObstacleKind)obsKind[i]);
                    else if (kind[i] == 1) id[i] = L.preset[i] > 0 ? L.preset[i] : PickWithoutMatch(x, y);
                }
            baseGoal = L.BaseGoal();
            moves = score = 0;
            targetsPopped = iceCleared = chainsCleared = stainsCleared = blockersCleared = extraGoal = released = filled = 0;
            specialsMade = cascades = shuffles = 0;
            madeStriped = madeBomb = madeColor = 0;
            fieldDirty = true;

            switch (L.mode)
            {
                case GameMode.Pieces: PlaceTargets(L.targetType, L.targetAmount); break;
                case GameMode.Freedom: PlaceLocks(L.freedomAmount, L.freedomLock); break;
                case GameMode.Liquid: SeedLiquid(); break;
            }
            // a dead opening board gets shuffled by the engine on the first failed swipe
            for (int k = 0; k < 8 && !HasMove(); k++) Shuffle();
        }

        sbyte PickWithoutMatch(int x, int y)
        {
            var t = L.types;
            int start = rng.Next(t.Length);
            for (int k = 0; k < t.Length; k++)
            {
                int c = t[(start + k) % t.Length];
                if (!OpeningMatch(x, y, c)) return (sbyte)c;
            }
            return (sbyte)t[start];
        }

        bool OpeningMatch(int x, int y, int c)
        {
            bool Same(int ax, int ay) => In(ax, ay) && kind[I(ax, ay)] == 1 && id[I(ax, ay)] == c;
            if (Same(x - 1, y) && Same(x - 2, y)) return true;
            if (Same(x, y - 1) && Same(x, y - 2)) return true;
            if (Same(x - 1, y) && Same(x, y - 1) && Same(x - 1, y - 1)) return true;
            return false;
        }

        void PlaceTargets(int type, int amount)
        {
            tmp.Clear();
            for (int i = 0; i < N; i++)
                if (kind[i] == 1 && id[i] > 0 && phase[i] == SimPhase.Normal && !HasOverlay(i)) tmp.Add(i);
            Shuffle(tmp);
            int n = Math.Min(amount, tmp.Count);
            for (int k = 0; k < n; k++)
            {
                id[tmp[k]] = (sbyte)type;
                phase[tmp[k]] = SimPhase.Target;
            }
            if (n < amount) baseGoal = n;   // the engine would be stuck; the generator avoids this
        }

        void PlaceLocks(int amount, int levels)
        {
            tmp.Clear();
            for (int i = 0; i < N; i++)
                if (kind[i] == 1 && id[i] > 0 && phase[i] == SimPhase.Normal) tmp.Add(i);
            Shuffle(tmp);
            int n = Math.Min(amount, tmp.Count);
            for (int k = 0; k < n; k++)
            {
                phase[tmp[k]] = SimPhase.Locked;
                lockLv[tmp[k]] = (byte)Math.Max(1, levels);
            }
            if (n < amount) baseGoal = n;
        }

        void SeedLiquid()
        {
            tmp.Clear();
            for (int i = 0; i < N; i++) if (kind[i] == 1) tmp.Add(i);
            if (tmp.Count == 0) return;
            int sources = Math.Min(Math.Max(1, L.liquidSources), tmp.Count);
            for (int k = 0; k < sources; k++)
            {
                int j = rng.Next(tmp.Count);
                liquid[tmp[j]] = true;
                tmp[j] = tmp[tmp.Count - 1];
                tmp.RemoveAt(tmp.Count - 1);
            }
            filled = sources;
        }

        void Shuffle(List<int> list)
        {
            for (int k = list.Count - 1; k > 0; k--)
            {
                int j = rng.Next(k + 1);
                (list[k], list[j]) = (list[j], list[k]);
            }
        }

        // ─────────────────────────────────────────────────────────── moves

        /// <summary>Would the player's swap of a and b be accepted (<c>MatchBoard.CanSwitch</c>)?</summary>
        public bool CanSwap(int a, int b)
        {
            if (!Movable(a) || !Movable(b)) return false;
            var pa = phase[a];
            var pb = phase[b];
            if (pa is not (SimPhase.Normal or SimPhase.Target) || pb is not (SimPhase.Normal or SimPhase.Target))
            {
                if (pa == SimPhase.ColorBomb || pb == SimPhase.ColorBomb) return true;
                if (IsSwapPop(pa) && IsSwapPop(pb)) return true;
            }
            if (id[a] == id[b]) return false;
            Swap(a, b);
            bool m = MatchAt(a) || MatchAt(b);
            Swap(a, b);
            return m;
        }

        public void ListMoves(List<(int a, int b)> into)
        {
            into.Clear();
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int a = I(x, y);
                    if (!Movable(a)) continue;
                    if (x + 1 < W && CanSwap(a, a + 1)) into.Add((a, a + 1));
                    if (y + 1 < H && CanSwap(a, a + W)) into.Add((a, a + W));
                }
        }

        public bool HasMove()
        {
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int a = I(x, y);
                    if (!Movable(a)) continue;
                    if (x + 1 < W && CanSwap(a, a + 1)) return true;
                    if (y + 1 < H && CanSwap(a, a + W)) return true;
                }
            return false;
        }

        bool Same(int a, int b) => CanMatch(a) && CanMatch(b) && id[a] == id[b];

        bool SameXY(int ax, int ay, int bx, int by) => In(ax, ay) && In(bx, by) && Same(I(ax, ay), I(bx, by));

        /// <summary>Is the piece at i in a line of three or a 2x2 square?</summary>
        public bool MatchAt(int i)
        {
            if (!CanMatch(i)) return false;
            int x = X(i), y = Y(i);
            int h = 1, v = 1;
            for (int k = x + 1; k < W && Same(i, I(k, y)); k++) h++;
            for (int k = x - 1; k >= 0 && Same(i, I(k, y)); k--) h++;
            if (h >= 3) return true;
            for (int k = y + 1; k < H && Same(i, I(x, k)); k++) v++;
            for (int k = y - 1; k >= 0 && Same(i, I(x, k)); k--) v++;
            if (v >= 3) return true;
            for (int dx = -1; dx <= 0; dx++)
                for (int dy = -1; dy <= 0; dy++)
                {
                    int ox = x + dx, oy = y + dy;
                    if (SameXY(ox, oy, ox + 1, oy) && SameXY(ox, oy, ox, oy + 1) && SameXY(ox, oy, ox + 1, oy + 1)) return true;
                }
            return false;
        }

        void Swap(int a, int b)
        {
            (id[a], id[b]) = (id[b], id[a]);
            (phase[a], phase[b]) = (phase[b], phase[a]);
            (ovKind[a], ovKind[b]) = (ovKind[b], ovKind[a]);
            (ovHp[a], ovHp[b]) = (ovHp[b], ovHp[a]);
            (lockLv[a], lockLv[b]) = (lockLv[b], lockLv[a]);
        }

        /// <summary>Plays a whole move: the swap, every cascade, the end-of-turn effects.</summary>
        public void PlayMove(int a, int b)
        {
            StartMove(a, b);
            Settle();
        }

        /// <summary>
        /// Plays only the swap and the first pop pass (no refill). The bot scores moves with this:
        /// what the move does for sure, not what lucky refills might do.
        /// </summary>
        public void PlayMoveFirstPass(int a, int b)
        {
            StartMove(a, b);
            combo = 1;
            PopPass();
        }

        void StartMove(int a, int b)
        {
            moves++;
            combo = 1;
            work.Clear();
            var pa = phase[a];
            var pb = phase[b];
            if (IsCombine(pa) && IsCombine(pb))
            {
                queued.Add(a);
                queued.Add(b);
            }
            else if (pa == SimPhase.ColorBomb || pb == SimPhase.ColorBomb)
            {
                if (pa == pb)
                {
                    phase[a] = phase[b] = SimPhase.Normal;
                    for (int i = 0; i < N; i++) if (kind[i] != 0) queued.Add(i);
                }
                else
                {
                    int cb = pa == SimPhase.ColorBomb ? a : b;
                    int other = cb == a ? b : a;
                    id[cb] = id[other];
                    queued.Add(other);          // after the swap the colour bomb sits here
                }
            }
            Swap(a, b);
        }

        readonly List<int> queued = new List<int>(96);

        /// <summary>Cascades until the board is still, runs streams / jam once, and shuffles a dead board.</summary>
        void Settle()
        {
            bool turnDone = false;
            for (int guard = 0; guard < 400; guard++)
            {
                if (PopPass())
                {
                    Gravity();
                    continue;
                }
                combo = 1;
                if (!turnDone)
                {
                    turnDone = true;
                    if (!Complete && TurnEffects())
                    {
                        Gravity();
                        continue;
                    }
                }
                if (!HasMove() && shuffles < 64)
                {
                    shuffles++;
                    Shuffle();
                    continue;
                }
                break;
            }
            jamClearedThisTurn = false;
        }

        // ─────────────────────────────────────────────────────────── one pass

        /// <summary>Finds matches, pops them (and everything specials hit), creates specials. True if anything popped.</summary>
        bool PopPass()
        {
            pass++;
            chipped.Clear();
            poppedThisPass.Clear();
            FindMatches();
            if (matched.Count == 0 && queued.Count == 0) return false;
            cascades++;
            foreach (int p in matched) work.Enqueue(p);
            foreach (int p in queued) work.Enqueue(p);
            queued.Clear();
            while (work.Count > 0)
            {
                int i = work.Dequeue();
                if (stamp[i] == pass) continue;
                stamp[i] = pass;
                PopCell(i);
            }
            foreach (var s in specials)
            {
                if (kind[s.pos] != 1 || id[s.pos] != 0) continue;
                id[s.pos] = s.id;
                phase[s.pos] = s.phase;
                specialsMade++;
                if (s.phase == SimPhase.ColorBomb) madeColor++;
                else if (s.phase == SimPhase.Bomb) madeBomb++;
                else madeStriped++;
            }
            specials.Clear();
            SpreadLiquid();
            combo++;
            return true;
        }

        void PopCell(int i)
        {
            if (kind[i] == 0) return;
            if (kind[i] == 2)
            {
                ClearBlocker(i);
                return;
            }
            if (id[i] <= 0) return;
            if (FreedomLocked(i)) return;
            if (HasOverlay(i))
            {
                DamageOverlay(i);
                return;
            }
            var ph = phase[i];
            sbyte pid = id[i];
            score += (int)Math.Round(Reward(ph) * Math.Pow(combo, ph == SimPhase.Target ? 0.85 : 0.65));
            if (ph == SimPhase.Target) targetsPopped++;
            id[i] = 0;
            phase[i] = SimPhase.Normal;
            int x = X(i), y = Y(i);
            switch (ph)
            {
                case SimPhase.HStriped:
                    for (int k = 0; k < W; k++) Blast(I(k, y), i);
                    break;
                case SimPhase.VStriped:
                    for (int k = 0; k < H; k++) Blast(I(x, k), i);
                    break;
                case SimPhase.Bomb:
                    for (int dy = -4; dy <= 4; dy++)
                        for (int dx = -4; dx <= 4; dx++)
                        {
                            if (Math.Abs(dx) + Math.Abs(dy) > 4 || (dx == 0 && dy == 0)) continue;
                            if (In(x + dx, y + dy)) Blast(I(x + dx, y + dy), i);
                        }
                    break;
                case SimPhase.ColorBomb:
                    for (int k = 0; k < N; k++)
                        if (kind[k] == 1 && id[k] == pid && phase[k] is not (SimPhase.ColorBomb or SimPhase.Locked))
                            work.Enqueue(k);
                    break;
                case SimPhase.Search:
                {
                    // the bee: a goal tile first (goal fruit, iced or tied), else one of its colour
                    int pick = -1;
                    for (int k = 0; k < N && pick < 0; k++)
                        if (k != i && kind[k] == 1 && id[k] != 0 && (phase[k] == SimPhase.Target || ovHp[k] > 0)) pick = k;
                    for (int k = 0; k < N && pick < 0; k++)
                        if (k != i && kind[k] == 1 && id[k] == pid) pick = k;
                    if (pick >= 0) Blast(pick, i);
                    break;
                }
            }
            for (int d = 0; d < 4; d++)
            {
                int nx = x + DX[d], ny = y + DY[d];
                if (!In(nx, ny)) continue;
                int n = I(nx, ny);
                if (kind[n] == 2) Hit(n, false);
                else if (Frozen(n) && chipped.Add(n)) DamageOverlay(n);
            }
            AnyPopped(i);
            CleanFloor(i);
            poppedThisPass.Add(i);
        }

        void Blast(int k, int self)
        {
            if (k == self) return;
            if (kind[k] == 1 && id[k] != 0) work.Enqueue(k);
            else if (kind[k] == 2) Hit(k, true);
        }

        void Hit(int i, bool fromSpecial)
        {
            if (!fromSpecial && obsKind[i] == (byte)ObstacleKind.Stone) return;
            if (lastHit[i] == moves) return;
            lastHit[i] = moves;
            if (obsHp[i] <= 1) work.Enqueue(i);
            else obsHp[i]--;
        }

        void ClearBlocker(int i)
        {
            var k = (ObstacleKind)obsKind[i];
            score += (int)Math.Round(BlockerReward(k) * Math.Pow(combo, 0.65));
            if (k == ObstacleKind.Jam) jamClearedThisTurn = true;
            kind[i] = 1;
            id[i] = 0;
            phase[i] = SimPhase.Normal;
            obsKind[i] = 0;
            obsHp[i] = 0;
            blockersCleared++;
            fieldDirty = true;
            AnyPopped(i);
            CleanFloor(i);
            poppedThisPass.Add(i);
        }

        void DamageOverlay(int i)
        {
            var k = (OverlayKind)ovKind[i];
            ovHp[i] = (byte)Math.Max(0, ovHp[i] - 1);
            if (ovHp[i] == 0)
            {
                ovKind[i] = 0;
                if (k == OverlayKind.Ice) iceCleared++;
                else if (k == OverlayKind.Chain) chainsCleared++;
            }
        }

        void CleanFloor(int i)
        {
            if (floorHp[i] == 0) return;
            floorHp[i]--;
            if (floorHp[i] == 0) stainsCleared++;
        }

        /// <summary>Freedom: every pop loosens the 8 neighbouring locks.</summary>
        void AnyPopped(int i)
        {
            if (L.mode != GameMode.Freedom) return;
            int x = X(i), y = Y(i);
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if ((dx == 0 && dy == 0) || !In(x + dx, y + dy)) continue;
                    int n = I(x + dx, y + dy);
                    if (kind[n] != 1 || !FreedomLocked(n)) continue;
                    lockLv[n]--;
                    if (lockLv[n] == 0)
                    {
                        phase[n] = SimPhase.Normal;
                        released++;
                    }
                }
        }

        void SpreadLiquid()
        {
            if (L.mode != GameMode.Liquid || poppedThisPass.Count == 0) return;
            work.Clear();
            for (int i = 0; i < N; i++) if (liquid[i]) work.Enqueue(i);
            tmp2.Clear();
            foreach (int p in poppedThisPass) tmp2.Add(p);
            while (work.Count > 0)
            {
                int c = work.Dequeue();
                int x = X(c), y = Y(c);
                for (int d = 0; d < 4; d++)
                {
                    int nx = x + DX[d], ny = y + DY[d];
                    if (!In(nx, ny)) continue;
                    int n = I(nx, ny);
                    if (kind[n] != 1 || liquid[n]) continue;
                    if (id[n] != 0 && !tmp2.Contains(n)) continue;
                    liquid[n] = true;
                    filled++;
                    work.Enqueue(n);
                }
            }
        }

        static int Reward(SimPhase p) => p switch
        {
            SimPhase.Normal => 30,
            SimPhase.HStriped or SimPhase.VStriped => 400,
            SimPhase.Bomb => 500,
            SimPhase.Search => 100,
            SimPhase.ColorBomb => 1000,
            SimPhase.Target => 1000,
            _ => 30
        };

        static int BlockerReward(ObstacleKind k) => k switch
        {
            ObstacleKind.Honey => 200,
            ObstacleKind.Stone => 150,
            ObstacleKind.Jam => 60,
            _ => 100
        };

        // ─────────────────────────────────────────────────────────── match detection

        /// <summary>Port of <c>GameBoard.Check</c>: fills <see cref="matched"/> and the specials to create.</summary>
        void FindMatches()
        {
            matched.Clear();
            specials.Clear();
            Array.Clear(inResult, 0, N);
            // L / T shapes make a jam jar (bomb) at the crossing, before the line checks
            for (int cx = 0; cx < W; cx++)
                for (int cy = 0; cy < H; cy++)
                {
                    if (kind[I(cx, cy)] != 1 || inResult[I(cx, cy)]) continue;
                    int l = RunXY(cx, cy, -1, 0), r = RunXY(cx, cy, 1, 0), d = RunXY(cx, cy, 0, -1), u = RunXY(cx, cy, 0, 1);
                    int h = 1 + l + r, v = 1 + d + u;
                    if (h < 3 || v < 3 || h >= 5 || v >= 5) continue;
                    for (int k = -l; k <= r; k++) Add(cx + k, cy);
                    for (int k = -d; k <= u; k++) if (k != 0) Add(cx, cy + k);
                    AddSpecial(I(cx, cy), SimPhase.Bomb);
                }
            for (int x = 0; x < W; x++)
                for (int y = 0; y < H; y++)
                {
                    int i = I(x, y);
                    if (kind[i] == 1)
                    {
                        if (SameXY(x, y, x + 1, y) && SameXY(x, y, x + 2, y) && SameXY(x, y, x + 3, y) && SameXY(x, y, x + 4, y))
                        {
                            Add(x, y); Add(x + 1, y); Add(x + 2, y);
                            if (Add(x + 3, y)) AddSpecial(I(x + 3, y), SimPhase.ColorBomb);
                            Add(x + 4, y);
                        }
                        if (SameXY(x, y, x, y + 1) && SameXY(x, y, x, y + 2) && SameXY(x, y, x, y + 3) && SameXY(x, y, x, y + 4))
                        {
                            Add(x, y); Add(x, y + 1); Add(x, y + 2);
                            if (Add(x, y + 3)) AddSpecial(I(x, y + 3), SimPhase.ColorBomb);
                            Add(x, y + 4);
                        }
                    }
                    if (SameXY(x, y, x + 1, y) && SameXY(x, y, x + 2, y) && SameXY(x, y, x + 3, y))
                    {
                        Add(x, y); Add(x + 1, y);
                        if (Add(x + 2, y)) AddSpecial(I(x + 2, y), SimPhase.VStriped);
                        Add(x + 3, y);
                    }
                    if (SameXY(x, y, x, y + 1) && SameXY(x, y, x, y + 2) && SameXY(x, y, x, y + 3))
                    {
                        Add(x, y); Add(x, y + 1);
                        if (Add(x, y + 2)) AddSpecial(I(x, y + 2), SimPhase.HStriped);
                        Add(x, y + 3);
                    }
                    if (kind[i] == 1 && SameXY(x, y, x + 1, y) && SameXY(x, y, x, y + 1) && SameXY(x, y, x + 1, y + 1))
                    {
                        Add(x, y); Add(x + 1, y);
                        if (Add(x, y + 1)) AddSpecial(I(x, y + 1), SimPhase.Search);   // 2x2 makes a bee
                        Add(x + 1, y + 1);
                    }
                    if (SameXY(x, y, x + 1, y) && SameXY(x, y, x + 2, y))
                    {
                        Add(x, y); Add(x + 1, y); Add(x + 2, y);
                    }
                    if (SameXY(x, y, x, y + 1) && SameXY(x, y, x, y + 2))
                    {
                        Add(x, y); Add(x, y + 1); Add(x, y + 2);
                    }
                }
        }

        int RunXY(int x, int y, int dx, int dy)
        {
            int n = 0;
            int px = x + dx, py = y + dy;
            while (SameXY(x, y, px, py)) { n++; px += dx; py += dy; }
            return n;
        }

        /// <summary>Adds a cell to the result; false when it was already there.</summary>
        bool Add(int x, int y)
        {
            int i = I(x, y);
            if (inResult[i]) return false;
            inResult[i] = true;
            matched.Add(i);
            return true;
        }

        void AddSpecial(int pos, SimPhase ph)
        {
            for (int k = 0; k < specials.Count; k++)
            {
                if (specials[k].pos != pos) continue;
                if (ph >= specials[k].phase) specials.RemoveAt(k);
                else return;
                break;
            }
            specials.Add((pos, ph, id[pos]));
        }

        // ─────────────────────────────────────────────────────────── gravity

        void BuildField()
        {
            fieldDirty = false;
            var fed = new bool[N];
            for (int i = 0; i < N; i++)
            {
                if (kind[i] == 0) continue;
                var g = L.gravity[i].ToVector();
                int tx = X(i) + g.x, ty = Y(i) + g.y;
                if (In(tx, ty)) fed[I(tx, ty)] = true;
            }
            for (int i = 0; i < N; i++) spawner[i] = kind[i] == 1 && (L.spawnFlag[i] || !fed[i]);
            for (int i = 0; i < N; i++)
            {
                int d = 0, q = i;
                while (d < N)
                {
                    var g = L.gravity[q].ToVector();
                    int nx = X(q) + g.x, ny = Y(q) + g.y;
                    if (!In(nx, ny) || kind[I(nx, ny)] != 1) break;
                    q = I(nx, ny);
                    d++;
                }
                depth[i] = d;
                order[i] = i;
            }
            Array.Sort(order, (p, q) => depth[p] != depth[q] ? depth[p].CompareTo(depth[q]) : p.CompareTo(q));
        }

        bool Empty(int i) => kind[i] == 1 && id[i] == 0;

        /// <summary>Cells between i and the end of its gravity chain (0 = where fruit settles).</summary>
        public int Height(int i)
        {
            if (fieldDirty) BuildField();
            return depth[i];
        }

        int Next(int i)
        {
            var g = L.gravity[i].ToVector();
            int nx = X(i) + g.x, ny = Y(i) + g.y;
            return In(nx, ny) ? I(nx, ny) : -1;
        }

        void Gravity()
        {
            if (fieldDirty) BuildField();
            for (int guard = 0; guard < 256; guard++)
            {
                bool moved = false;
                for (int k = 0; k < N; k++)
                {
                    int p = order[k];
                    if (!Movable(p)) continue;
                    int t = Next(p);
                    if (t < 0 || !Empty(t)) continue;
                    Move(p, t);
                    moved = true;
                }
                for (int i = 0; i < N; i++)
                {
                    if (!spawner[i] || !Empty(i)) continue;
                    id[i] = (sbyte)L.types[rng.Next(L.types.Length)];
                    phase[i] = SimPhase.Normal;
                    moved = true;
                }
                if (!moved) moved = DiagonalPass();
                if (!moved) break;
            }
        }

        /// <summary>Moves the piece at p into the empty cell t (overlays never move: movable pieces have none).</summary>
        void Move(int p, int t)
        {
            id[t] = id[p]; phase[t] = phase[p]; lockLv[t] = lockLv[p];
            id[p] = 0; phase[p] = SimPhase.Normal; lockLv[p] = 0;
        }

        bool DiagonalPass()
        {
            bool moved = false;
            for (int k = 0; k < N; k++)
            {
                int e = order[k];
                if (spawner[e] || !Empty(e)) continue;
                var g = L.gravity[e].ToVector();
                int ex = X(e), ey = Y(e);
                int px = g.y, py = g.x;   // perpendicular
                int ax = ex - g.x + px, ay = ey - g.y + py;
                int bx = ex - g.x - px, by = ey - g.y - py;
                if (rng.Next(2) == 0) { (ax, bx) = (bx, ax); (ay, by) = (by, ay); }
                if (TrySlide(ax, ay, e) || TrySlide(bx, by, e)) moved = true;
            }
            return moved;
        }

        bool TrySlide(int dx, int dy, int e)
        {
            if (!In(dx, dy)) return false;
            int d = I(dx, dy);
            if (!Movable(d)) return false;
            int straight = Next(d);
            if (straight >= 0 && Empty(straight)) return false;
            Move(d, e);
            return true;
        }

        // ─────────────────────────────────────────────────────────── end of turn

        bool TurnEffects()
        {
            bool changed = Streams();
            changed |= SpreadJam();
            return changed;
        }

        bool IsStream(int x, int y) => In(x, y) && kind[I(x, y)] != 0 && L.current[I(x, y)] != TileDir.None;

        bool StreamBlocker(int i) => kind[i] != 1 || (id[i] != 0 && !Movable(i));

        bool Streams()
        {
            bool any = false;
            var inDeg = new int[N];
            var seen = new bool[N];
            for (int i = 0; i < N; i++)
            {
                if (!IsStream(X(i), Y(i))) continue;
                any = true;
                var v = L.current[i].ToVector();
                int nx = X(i) + v.x, ny = Y(i) + v.y;
                if (IsStream(nx, ny)) inDeg[I(nx, ny)]++;
            }
            if (!any) return false;
            bool changed = false;
            for (int pass2 = 0; pass2 < 2; pass2++)
                for (int i = 0; i < N; i++)
                {
                    if (!IsStream(X(i), Y(i)) || seen[i]) continue;
                    if (pass2 == 0 && inDeg[i] != 0) continue;
                    tmp.Clear();
                    int qx = X(i), qy = Y(i);
                    while (IsStream(qx, qy) && !seen[I(qx, qy)])
                    {
                        int q = I(qx, qy);
                        seen[q] = true;
                        tmp.Add(q);
                        var v = L.current[q].ToVector();
                        qx += v.x; qy += v.y;
                    }
                    if (pass2 == 1 && In(qx, qy) && I(qx, qy) == tmp[0]) changed |= Rotate(tmp);
                    else changed |= FlowOpen(tmp, qx, qy);
                }
            return changed;
        }

        bool FlowOpen(List<int> c, int mx, int my)
        {
            bool inBoard = In(mx, my);
            int mouth = inBoard ? I(mx, my) : -1;
            bool washOut = !inBoard || kind[mouth] == 0;
            bool destFree = washOut || (kind[mouth] == 1 && id[mouth] == 0);
            bool changed = false;
            for (int k = c.Count - 1; k >= 0; k--)
            {
                int cur = c[k];
                int dest = k == c.Count - 1 ? mouth : c[k + 1];
                if (kind[cur] != 1) { destFree = false; continue; }
                if (id[cur] == 0) { destFree = true; continue; }
                if (StreamBlocker(cur) || !destFree) { destFree = false; continue; }
                if (k == c.Count - 1 && washOut)
                {
                    if (!(Movable(cur) && phase[cur] == SimPhase.Normal)) { destFree = false; continue; }
                    id[cur] = 0;
                    phase[cur] = SimPhase.Normal;
                }
                else Move(cur, dest);
                destFree = true;
                changed = true;
            }
            return changed;
        }

        bool Rotate(List<int> loop)
        {
            if (loop.Count < 2) return false;
            bool anyPiece = false;
            foreach (int p in loop)
            {
                if (StreamBlocker(p)) return false;
                if (id[p] != 0) anyPiece = true;
            }
            if (!anyPiece) return false;
            int last = loop[loop.Count - 1];
            sbyte lid = id[last]; var lph = phase[last]; byte llk = lockLv[last];
            for (int k = loop.Count - 1; k > 0; k--)
            {
                id[loop[k]] = id[loop[k - 1]];
                phase[loop[k]] = phase[loop[k - 1]];
                lockLv[loop[k]] = lockLv[loop[k - 1]];
            }
            id[loop[0]] = lid; phase[loop[0]] = lph; lockLv[loop[0]] = llk;
            return true;
        }

        bool SpreadJam()
        {
            if (jamClearedThisTurn) return false;
            tmp.Clear();
            for (int i = 0; i < N; i++)
            {
                if (kind[i] != 2 || obsKind[i] != (byte)ObstacleKind.Jam) continue;
                int x = X(i), y = Y(i);
                for (int d = 0; d < 4; d++)
                {
                    int nx = x + DX[d], ny = y + DY[d];
                    if (!In(nx, ny)) continue;
                    int n = I(nx, ny);
                    if (kind[n] == 1 && id[n] > 0 && Movable(n) && phase[n] == SimPhase.Normal) tmp.Add(n);
                }
            }
            if (tmp.Count == 0) return false;
            int t = tmp[rng.Next(tmp.Count)];
            kind[t] = 2;
            obsKind[t] = (byte)ObstacleKind.Jam;
            obsHp[t] = 1;
            id[t] = (sbyte)ObstacleRules.ItemId(ObstacleKind.Jam);
            phase[t] = SimPhase.Normal;
            ovKind[t] = 0;
            ovHp[t] = 0;
            lastHit[t] = moves;       // fresh jam can't be chipped by this move's leftovers
            if (L.mode == GameMode.Demolish) extraGoal++;
            fieldDirty = true;
            return true;
        }

        // ─────────────────────────────────────────────────────────── shuffle

        void Shuffle()
        {
            tmp.Clear();
            for (int i = 0; i < N; i++) if (Movable(i)) tmp.Add(i);
            tmp2.Clear();
            foreach (int p in tmp) tmp2.Add(p);
            Shuffle(tmp2);
            var ids = new sbyte[tmp.Count];
            var phs = new SimPhase[tmp.Count];
            var lks = new byte[tmp.Count];
            for (int k = 0; k < tmp.Count; k++) { ids[k] = id[tmp2[k]]; phs[k] = phase[tmp2[k]]; lks[k] = lockLv[tmp2[k]]; }
            for (int k = 0; k < tmp.Count; k++) { id[tmp[k]] = ids[k]; phase[tmp[k]] = phs[k]; lockLv[tmp[k]] = lks[k]; }
        }

        // ─────────────────────────────────────────────────────────── debug

        public override string ToString()
        {
            var sb = new System.Text.StringBuilder();
            for (int y = H - 1; y >= 0; y--)
            {
                for (int x = 0; x < W; x++)
                {
                    int i = I(x, y);
                    char c = kind[i] == 0 ? ' ' : kind[i] == 2 ? '#' : id[i] == 0 ? '.' : (char)('0' + id[i]);
                    if (kind[i] == 1 && Frozen(i)) c = char.ToLowerInvariant((char)('a' + id[i] - 1));
                    sb.Append(c);
                }
                sb.Append('\n');
            }
            return sb.ToString();
        }
    }
}
