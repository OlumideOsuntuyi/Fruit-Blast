using System.Collections.Generic;
using System.Threading.Tasks;

using UnityEngine;

namespace FruitBlast
{
    public class GameBoard
    {
        public static readonly Dictionary<SlotType, List<int>> ids = new()
        {
            {SlotType.empty, new(){0} },
            {SlotType.normal, new(){1, 2, 3, 4, 5, 6} },
            {SlotType.twoBreak, new(){-1} },
            {SlotType.permanent, new(){-10} },
        };
        public static readonly List<Vector2Int> adjacent = new() { new(-1, 0), new(1, 0), new(0, 1), new(0, -1), };

        internal Slot[,] board = new Slot[0, 0];
        internal CellSlotItem[,] boardItems = new CellSlotItem[0, 0];
        int x => MatchBoard.Instance._info.size.x;
        int y => MatchBoard.Instance._info.size.y;

        Dictionary<MatchItem.Phase, List<SpecialInfo>> specials = new();
        public GameBoard(GameData info)
        {
            board = new Slot[info.size.x, info.size.y];
            boardItems = new CellSlotItem[info.size.x, info.size.y];
            specials = new();
            for (int phase = 0; phase < (int)MatchItem.Phase.colorbomb + 1; phase++)
            {
                specials.Add((MatchItem.Phase)phase, new());
            }
        }

        public void SwapVirtual(Vector2Int a, Vector2Int b)
        {
            var a_ = Get(a);
            var b_ = Get(b);
            board[a.x, a.y] = b_;
            board[b.x, b.y] = a_;
        }

        public void Swap(Vector2Int a, Vector2Int b)
        {
            var a_ = Get(a);
            var b_ = Get(b);

            var ai = boardItems[a.x, a.y];
            var bi = boardItems[b.x, b.y];

            b_.pos = a;
            a_.pos = b;

            board[a.x, a.y] = b_;
            board[b.x, b.y] = a_;
            boardItems[a.x, a.y] = bi;
            boardItems[b.x, b.y] = ai;

            if (boardItems[a.x, a.y])
            {
                boardItems[a.x, a.y].Move();
            }
            if (boardItems[b.x, b.y])
            {
                boardItems[b.x, b.y].Move();
            }
        }
        public GameBoard Clone()
        {
            GameBoard clone = new GameBoard(MatchBoard.Instance._info);
            for (int i = 0; i < x; i++)
            {
                for (int j = 0; j < y; j++)
                {
                    clone.board[i, j] = board[i, j].Clone() as Slot;
                    clone.boardItems[i, j] = boardItems[i, j];
                }
            }
            return clone;
        }
        /// <summary>True while the opening board is being filled (presets, overlays, no free matches).</summary>
        bool initialFill;

        public void Start()
        {
            TileArt.EnsureItemsRegistered();
            boardItems = new CellSlotItem[x, y];
            initialFill = true;
            try
            {
                for (int i = 0; i < x; i++)
                {
                    for (int j = 0; j < y; j++)
                    {
                        var type = MatchBoard.Instance._info.boardInfo[i, j].Type;
                        if (!boardItems[i, j])
                        {
                            var pos = new Vector2Int(i, j);
                            CreateNewMatchItems(type, pos);
                            MakeAt(pos);
                        }
                    }
                }
            }
            finally
            {
                initialFill = false;
            }
        }
        public async Task<int> ChangeTarget(int target, int amount)
        {
            int changeCount = 0;
            float size = x * y;
            if(size == 0)
            {
                Debug.Log($"size of board is 0");
            }
            int cb = Random.Range(-20, 0 + 1);
            float chance = (amount / size) * 100f;
            int checkCount = 0;
            // guard: a board crowded with ice / blockers may not have enough plain fruit
            int passes = 0;
            while (changeCount < amount && passes++ < 400)
            {
                foreach(var slot in board)
                {
                    var pos = slot.pos;
                    if (changeCount < amount)
                    {
                        if (slot.id > 0)
                        {
                            bool can = slot.phase is MatchItem.Phase.normal && !slot.HasOverlay;
                            foreach (var adj in adjacent)
                            {
                                var pos_ = pos + adj;
                                if (IsSlot(pos_))
                                {
                                    if (Get(pos_).id == target || Get(pos_).phase is MatchItem.Phase.colorbomb)
                                    {
                                        //can = false;
                                        //Debug.Log($"cannot place here - adjacent failed test");
                                        break;
                                    }
                                }
                            }
                            if (can)
                            {
                                checkCount++;
                                bool change = Chance((amount / size) * 100f);
                                if (change)
                                {
                                    slot.id = target;
                                    slot.phase = MatchItem.Phase.target;
                                    boardItems[pos.x, pos.y]?.Set(slot);
                                    changeCount++;
                                    // big collect goals reveal faster so the intro stays ~3 s
                                    await GameClock.Delay(amount > 12 ? Mathf.Max(60, 3000 / amount) : 250);
                                }
                                else
                                {
                                    //Debug.Log($"cannot place here - failed chance pass");
                                }
                                if (cb == 0 && !change)
                                {
                                    bool change2 = Chance((amount / size) * 100f);
                                    if (change2)
                                    {
                                        slot.id = target;
                                        slot.phase = MatchItem.Phase.colorbomb;
                                        boardItems[pos.x, pos.y]?.Set(slot);
                                        cb++;
                                    }
                                }
                            }
                            else
                            {
                                //Debug.Log($"cannot place here - failed adjacent pass");
                            }
                        }
                        else
                        {
                            if (IsInBoard(pos))
                            {
                                //Debug.Log($"cannot place here - is not fruit {slot.Log()}");
                            }
                            else
                            {
                                //Debug.Log($"cannot place here - is out of board");
                            }
                        }
                    }
                    else
                    {
                        break;
                    }
                }
                //Debug.Log($"{changeCount} changed to target of {chance}% chance {amount} amount and size {size} - checked {checkCount} times of size {new Vector2Int(x, y)}");
                await GameClock.Delay(15);
            }
            return changeCount;
        }

        bool Chance(float percentage)
        {
            percentage *= 100;
            return Random.Range(0, 10000) <= percentage;
        }

        public void CreateNewMatchItems(SlotType type, Vector2Int position)
        {
            int id = ids[type].Randomise();
            MatchItem.Phase phase = MatchItem.Phase.normal;
            if(type == SlotType.normal)
            {
                int target = -1;
                // if gamemode is to pop n amount of pieces
                if(MatchBoard.Instance._info.data.mode == GameMode.Pieces)
                {
                    // ensure target always exists in board, 
                    // don't spawn all targets on board at once
                    int targetTypeAmount = MatchBoard.Instance._info.data.targetTypeAmount;
                    int targetTypeGotten = MatchBoard.Instance._info.Popped();
                    target = MatchBoard.Instance._info.data.targetType;
                }

                id = MatchBoard.Instance._info.data.acceptableTypes.Randomise();
                phase = MatchItem.Phase.normal;
            }else if(type == SlotType.twoBreak)
            {
                var obstacle = MatchBoard.Instance._info.boardInfo[position.x, position.y].Obstacle;
                id = ObstacleRules.ItemId(obstacle);
                phase = ObstacleRules.PhaseForHp(ObstacleRules.ClampHp(obstacle,
                            MatchBoard.Instance._info.boardInfo[position.x, position.y].obstacleHp));
            }
            else if (type == SlotType.permanent)
            {
                id = 0;   // walls have no item (there is no id -10 MatchItem)
            }
            var created = new Slot(id, phase, position);
            if (initialFill && type == SlotType.normal) SetupOpeningPiece(created);
            board[position.x, position.y] = created;
        }

        /// <summary>Opening board: designer presets, overlays, and no ready-made matches.</summary>
        void SetupOpeningPiece(Slot slot)
        {
            var info = MatchBoard.Instance._info;
            var cell = info.boardInfo[slot.pos.x, slot.pos.y];
            if (cell.piece > 0) slot.id = cell.piece;
            else slot.id = PickWithoutMatch(slot.pos, info.data.acceptableTypes, slot.id);

            if (cell.Overlay != OverlayKind.None)
            {
                slot.overlay = cell.overlay;
                int max = ObstacleRules.MaxOverlayHp(cell.Overlay);
                slot.overlayHp = Mathf.Clamp(cell.overlayHp == 0 ? max : cell.overlayHp, 1, max);
            }
        }

        int PickWithoutMatch(Vector2Int p, List<int> types, int fallback)
        {
            if (types == null || types.Count == 0) return fallback;
            int start = Random.Range(0, types.Count);
            for (int k = 0; k < types.Count; k++)
            {
                int id = types[(start + k) % types.Count];
                if (!MakesOpeningMatch(p, id)) return id;
            }
            return fallback;
        }

        bool MakesOpeningMatch(Vector2Int p, int id)
        {
            bool Same(int ax, int ay) =>
                ax >= 0 && ay >= 0 && ax < x && ay < y && board[ax, ay] != null && board[ax, ay].id == id;
            if (Same(p.x - 1, p.y) && Same(p.x - 2, p.y)) return true;
            if (Same(p.x, p.y - 1) && Same(p.x, p.y - 2)) return true;
            if (Same(p.x - 1, p.y) && Same(p.x, p.y - 1) && Same(p.x - 1, p.y - 1)) return true;
            return false;
        }

        public List<Vector2Int> Check()
        {
            List<Vector2Int> result = new();
            result.AddRange(MatchBoard.Instance.queuedPops);

            // L and T shapes (a run of three across meeting a run of three down) make a jam jar at
            // the corner or crossing. Found before the line checks below so the crossing is still
            // free to take the special; runs of five stay a harvest basket.
            for (int cx = 0; cx < this.x; cx++)
            {
                for (int cy = 0; cy < this.y; cy++)
                {
                    var c = new Vector2Int(cx, cy);
                    if (!IsSlot(c) || result.Contains(c)) continue;
                    int l = Run(c, -1, 0), r = Run(c, 1, 0), d = Run(c, 0, -1), u = Run(c, 0, 1);
                    int h = 1 + l + r, v = 1 + d + u;
                    if (h < 3 || v < 3 || h >= 5 || v >= 5) continue;
                    for (int i = -l; i <= r; i++) { var p = new Vector2Int(cx + i, cy); if (!result.Contains(p)) result.Add(p); }
                    for (int i = -d; i <= u; i++) { var p = new Vector2Int(cx, cy + i); if (!result.Contains(p)) result.Add(p); }
                    AddSpecial(c, MatchItem.Phase.bomb);
                }
            }

            for (int x = 0; x < this.x; x++)
            {
                for (int y = 0; y < this.y; y++)
                {
                    //quintuple
                    if (IsSlot(new Vector2Int(x, y)) && board[x, y].producedSpecial != (int)MatchItem.Phase.colorbomb && !result.Contains(new Vector2Int(x, y)))
                    {
                        if (IsSameItemID(x, y, x + 1, y) && IsSameItemID(x, y, x + 2, y) && IsSameItemID(x, y, x + 3, y) && IsSameItemID(x, y, x + 4, y))
                        {
                            // You have a quintuple match at (x, y), (x + 1, y), (x + 2, y), (x + 3, y), and (x + 4, y)
                            // Check if the matched items are not already in the dictionary
                            if (!result.Contains(new Vector2Int(x, y)))
                            {
                                result.Add(new Vector2Int(x, y));
                            }
                            if (!result.Contains(new Vector2Int(x + 1, y)))
                            {
                                result.Add(new Vector2Int(x + 1, y));
                            }
                            if (!result.Contains(new Vector2Int(x + 2, y)))
                            {
                                result.Add(new Vector2Int(x + 2, y));
                            }
                            if (!result.Contains(new Vector2Int(x + 3, y)))
                            {
                                //add special here
                                result.Add(new Vector2Int(x + 3, y));
                                AddSpecial(new Vector2Int(x + 3, y), MatchItem.Phase.colorbomb);
                            }
                            if (!result.Contains(new Vector2Int(x + 4, y)))
                            {
                                result.Add(new Vector2Int(x + 4, y));
                            }

                            // Implement special candy creation or handling logic here.
                            //colorbomb

                        }
                        if (IsSameItemID(x, y, x, y + 1) && IsSameItemID(x, y, x, y + 2) && IsSameItemID(x, y, x, y + 3) && IsSameItemID(x, y, x, y + 4))
                        {
                            // You have a quintuple match at (x, y), (x, y + 1), (x, y + 2), (x, y + 3), and (x, y + 4)
                            // Check if the matched items are not already in the dictionary
                            if (!result.Contains(new Vector2Int(x, y)))
                            {
                                result.Add(new Vector2Int(x, y));
                            }
                            if (!result.Contains(new Vector2Int(x, y + 1)))
                            {
                                result.Add(new Vector2Int(x, y + 1));
                            }
                            if (!result.Contains(new Vector2Int(x, y + 2)))
                            {
                                result.Add(new Vector2Int(x, y + 2));
                            }
                            if (!result.Contains(new Vector2Int(x, y + 3)))
                            {
                                //add special here
                                result.Add(new Vector2Int(x, y + 3));
                                AddSpecial(new Vector2Int(x, y + 3), MatchItem.Phase.colorbomb);
                            }
                            if (!result.Contains(new Vector2Int(x, y + 4)))
                            {
                                result.Add(new Vector2Int(x, y + 4));
                            }

                            // Implement special candy creation or handling logic here.
                            //colorbomb

                        }
                    }


                    //quadruple
                    if (IsSameItemID(x, y, x + 1, y) && IsSameItemID(x, y, x + 2, y) && IsSameItemID(x, y, x + 3, y))
                    {
                        // You have a quintuple match at (x, y), (x + 1, y), (x + 2, y), (x + 3, y), and (x + 4, y)
                        // Check if the matched items are not already in the dictionary
                        if (!result.Contains(new Vector2Int(x, y)))
                        {
                            result.Add(new Vector2Int(x, y));
                        }
                        if (!result.Contains(new Vector2Int(x + 1, y)))
                        {
                            result.Add(new Vector2Int(x + 1, y));
                        }
                        if (!result.Contains(new Vector2Int(x + 2, y)))
                        {
                            result.Add(new Vector2Int(x + 2, y));
                            AddSpecial(new Vector2Int(x + 2, y), MatchItem.Phase.verticalStriped);
                        }
                        if (!result.Contains(new Vector2Int(x + 3, y)))
                        {
                            //add special here
                            result.Add(new Vector2Int(x + 3, y));
                        }

                    }
                    if (IsSameItemID(x, y, x, y + 1) && IsSameItemID(x, y, x, y + 2) && IsSameItemID(x, y, x, y + 3))
                    {
                        // You have a quintuple match at (x, y), (x, y + 1), (x, y + 2), (x, y + 3), and (x, y + 4)
                        // Check if the matched items are not already in the dictionary
                        if (!result.Contains(new Vector2Int(x, y)))
                        {
                            result.Add(new Vector2Int(x, y));
                        }
                        if (!result.Contains(new Vector2Int(x, y + 1)))
                        {
                            result.Add(new Vector2Int(x, y + 1));
                        }
                        if (!result.Contains(new Vector2Int(x, y + 2)))
                        {
                            result.Add(new Vector2Int(x, y + 2));
                            AddSpecial(new Vector2Int(x, y + 2), MatchItem.Phase.horizontalStriped);
                        }
                        if (!result.Contains(new Vector2Int(x, y + 3)))
                        {
                            //add special here
                            result.Add(new Vector2Int(x, y + 3));
                        }
                        // Implement special candy creation or handling logic here.
                        //verticalStriped

                    }

                    // Check for square match
                    if (IsSlot(new Vector2Int(x, y)) && IsSameItemID(x, y, x + 1, y) && IsSameItemID(x, y, x, y + 1) && IsSameItemID(x, y, x + 1, y + 1))
                    {
                        // You have a square match at (x, y), (x + 1, y), (x, y + 1), and (x + 1, y + 1)

                        // Check if the matched items are not already in the dictionary
                        if (!result.Contains(new Vector2Int(x, y)))
                        {
                            result.Add(new Vector2Int(x, y));
                        }
                        if (!result.Contains(new Vector2Int(x + 1, y)))
                        {
                            result.Add(new Vector2Int(x + 1, y));
                        }
                        if (!result.Contains(new Vector2Int(x, y + 1)))
                        {
                            result.Add(new Vector2Int(x, y + 1));
                            // a 2x2 square makes a bee (the "search" special)
                            AddSpecial(new Vector2Int(x, y + 1), MatchItem.Phase.search);
                        }
                        if (!result.Contains(new Vector2Int(x + 1, y + 1)))
                        {
                            result.Add(new Vector2Int(x + 1, y + 1));
                        }
                        // Implement special candy creation or handling logic here.
                        //bomb
                    }

                    //triple
                    if (IsSameItemID(x, y, x + 1, y) && IsSameItemID(x, y, x + 2, y))
                    {
                        if (!result.Contains(new Vector2Int(x, y)))
                        {
                            result.Add(new Vector2Int(x, y));
                        }
                        if (!result.Contains(new Vector2Int(x + 1, y)))
                        {
                            result.Add(new Vector2Int(x + 1, y));
                        }
                        if (!result.Contains(new Vector2Int(x + 2, y)))
                        {
                            result.Add(new Vector2Int(x + 2, y));
                        }

                    }
                    if (IsSameItemID(x, y, x, y + 1) && IsSameItemID(x, y, x, y + 2))
                    {
                        if (!result.Contains(new Vector2Int(x, y)))
                        {
                            result.Add(new Vector2Int(x, y));
                        }
                        if (!result.Contains(new Vector2Int(x, y + 1)))
                        {
                            result.Add(new Vector2Int(x, y + 1));
                        }
                        if (!result.Contains(new Vector2Int(x, y + 2)))
                        {
                            result.Add(new Vector2Int(x, y + 2));
                        }
                    }

                }
            }
            return result;
        }
        public List<Slot> OfSameID(int id)
        {
            List<Slot> slots = new();
            foreach(var slot in board)
            {
                if(slot.id == id && slot.phase is not (MatchItem.Phase.colorbomb or MatchItem.Phase.locked))
                {
                    slots.Add(slot);
                }
            }
            return slots;
        }
        void PoppedAdjacentTo(List<Slot> slots)
        {
            foreach(var slot in slots)
            {
                if(slot.id is < 0 and > -10)
                {
                    slot.brokenTimes = Mathf.Clamp(slot.brokenTimes - 1, 0, slot.brokenTimes);
                }
            }
        }
        /// <summary>How many cells in a row from <paramref name="c"/> (not counting it) match its fruit.</summary>
        int Run(Vector2Int c, int dx, int dy)
        {
            int n = 0;
            var p = new Vector2Int(c.x + dx, c.y + dy);
            while (IsSameItemID(c, p))
            {
                n++;
                p = new Vector2Int(p.x + dx, p.y + dy);
            }
            return n;
        }

        bool IsSameItemID(int a, int b, int x, int y)
        {
            return IsSameItemID(new(a, b), new(x, y));
        }
        bool IsSameItemID(Vector2Int a, Vector2Int b)
        {
            if (IsSlot(a) && IsSlot(b))
            {
                var a_ = Get(a);
                var b_ = Get(b);
                // frozen fruit sits out of every match until the ice is gone
                if (!a_.CanMatch || !b_.CanMatch)
                {
                    return false;
                }
                return a_.id == b_.id;
            }
            return false;
        }
        public Slot Get(int x, int y)
        {
            return board[x, y];
        }
        public Slot Get(Vector2Int a)
        {
            return board[a.x, a.y];
        }
        public bool IsSlot(Vector2Int a)
        {
            return IsInBoard(a) && (MatchBoard.Instance._info.boardInfo[a.x, a.y].Type == SlotType.normal);
        }
        public bool IsInBoard(Vector2Int a)
        {
            return (a.x >= 0 && a.x < x) && (a.y >= 0 && a.y < y);
        }
        public void AddSpecial(Vector2Int position, MatchItem.Phase phase)
        {
            bool found = false;
            List<MatchItem.Phase> phasesToRemove = new();
            foreach (var p in specials)
            {
                foreach (var pos in p.Value)
                {
                    if (pos.pos == position)
                    {
                        if (phase >= p.Key)
                        {
                            phasesToRemove.Add(p.Key);
                        }
                        else
                        {
                            found = true;
                            break;
                        }
                    }
                }
                if (found)
                {
                    break;
                }
            }
            foreach (var phaseToRemove in phasesToRemove)
            {
                specials[phaseToRemove].Remove(specials[phaseToRemove].Find(p => p.pos == position));
            }
            if (!found)
            {
                specials[phase].Add(new()
                {
                    id = Get(position).id,
                    pos = position
                });
            }
        }
        public void MakeSpecial()
        {
            foreach (var p in specials)
            {
                foreach (var info in p.Value)
                {
                    int i = info.pos.x;
                    int j = info.pos.y;
                    Debug.Log("making special");
                    if (!boardItems[i, j])
                    {
                        board[i, j] = new(info.id, p.Key, info.pos)
                        {
                            justMadeSpecial = false
                        };
                        MakeAt(new Vector2Int(i, j));
                    }
                }
            }
            for (int phase = 0; phase < (int)MatchItem.Phase.colorbomb + 1; phase++)
            {
                specials[(MatchItem.Phase)phase] = new();
            }
        }

        public void MakeAt(Vector2Int pos) => MakeAt(pos, pos);

        /// <summary>
        /// Creates the view for the slot at <paramref name="pos"/>, starting it at board position
        /// <paramref name="from"/> so it visibly slides in (spawners drop fruit in from upstream).
        /// </summary>
        public void MakeAt(Vector2Int pos, Vector2 from)
        {
            int i = pos.x;
            int j = pos.y;
            boardItems[i, j] = CellSlotItemPool.Get(MatchBoard.Instance.UI.prefab, MatchBoard.Instance.UI.content);
            boardItems[i, j].transform.localPosition = MatchBoard.Instance.GetPosition(from);
            boardItems[i, j].Set(board[i, j]);
            boardItems[i, j].Move();
        }

        public bool CheckMatchAvaliable() => FindMove(out _, out _);

        /// <summary>
        /// Finds a swap that makes a match (or fires a colour bomb), without touching the live
        /// board or its views. Used for hints and the no-moves shuffle.
        /// </summary>
        public bool FindMove(out Vector2Int from, out Vector2Int to)
        {
            from = to = default;
            var probe = Clone();
            var dirs = new[] { new Vector2Int(1, 0), new Vector2Int(0, 1) };
            for (int i = 0; i < x; i++)
                for (int j = 0; j < y; j++)
                {
                    var a = new Vector2Int(i, j);
                    if (!probe.CanSwapCell(a)) continue;
                    foreach (var d in dirs)
                    {
                        var b = a + d;
                        if (!probe.CanSwapCell(b)) continue;
                        var sa = probe.Get(a);
                        var sb = probe.Get(b);
                        if (sa.phase is MatchItem.Phase.colorbomb || sb.phase is MatchItem.Phase.colorbomb
                            || (MatchBoard.swapPopPhases.Contains(sa.phase) && MatchBoard.swapPopPhases.Contains(sb.phase)))
                        {
                            from = a; to = b;
                            return true;
                        }
                        if (sa.id == sb.id) continue;
                        probe.SwapVirtual(a, b);
                        bool match = probe.HasMatchAt(a) || probe.HasMatchAt(b);
                        probe.SwapVirtual(a, b);
                        if (match)
                        {
                            from = a; to = b;
                            return true;
                        }
                    }
                }
            return false;
        }

        /// <summary>Can the piece in this cell be swapped by the player?</summary>
        public bool CanSwapCell(Vector2Int p) => IsSlot(p) && Get(p) != null && Get(p).IsMovable;

        /// <summary>Is <paramref name="p"/> part of a line of 3 or a 2x2 square?</summary>
        public bool HasMatchAt(Vector2Int p)
        {
            if (!IsSlot(p) || !Get(p).CanMatch) return false;
            int h = 1 + Run(p, new Vector2Int(1, 0)) + Run(p, new Vector2Int(-1, 0));
            int v = 1 + Run(p, new Vector2Int(0, 1)) + Run(p, new Vector2Int(0, -1));
            if (h >= 3 || v >= 3) return true;
            for (int dx = -1; dx <= 0; dx++)
                for (int dy = -1; dy <= 0; dy++)
                {
                    var o = p + new Vector2Int(dx, dy);
                    if (IsSameItemID(o, o + new Vector2Int(1, 0)) && IsSameItemID(o, o + new Vector2Int(0, 1))
                        && IsSameItemID(o, o + new Vector2Int(1, 1)))
                        return true;
                }
            return false;
        }

        int Run(Vector2Int p, Vector2Int d)
        {
            int n = 0;
            var q = p + d;
            while (IsSameItemID(p, q)) { n++; q += d; }
            return n;
        }

        public void Shuffle()
        {
            var clone = Clone();
            List<Vector2Int>[] positions = {new(), new() };
            foreach(var slot in board)
            {
                // frozen / chained fruit and obstacles stay where they are
                if(slot.IsMovable && MatchBoard.Instance._info.boardInfo[slot.pos.x, slot.pos.y].type is SlotType.normal)
                {
                    for (int i = 0; i < 2; i++)
                    {
                        positions[i].Add(slot.pos);
                    }
                }
            }
            
            foreach(var position in positions[1])
            {
                var rand = positions[0].Randomise();
                positions[0].Remove(rand);

                clone.board[rand.x, rand.y].pos = position;
                board[position.x, position.y] = clone.board[rand.x, rand.y];
                boardItems[position.x, position.y]?.Set(board[position.x, position.y]);
            }
        }

        /// <summary>
        /// Fixes a board with no possible swap. First it shuffles the pieces until a move exists
        /// (preferring layouts without a ready-made match, so the reset doesn't play itself);
        /// if no shuffle finds one - too few movable pieces, or too many colours - the normal
        /// fruit are re-rolled from the level's colours instead.
        /// </summary>
        /// <returns>What ran, or null when the board already had a move.</returns>
        public BoardResetKind? MakePlayable(IReadOnlyList<int> colours)
        {
            if (CheckMatchAvaliable()) return null;

            const int ShuffleTries = 24;
            for (int attempt = 0; attempt < ShuffleTries; attempt++)
            {
                Shuffle();
                // late attempts accept a free match rather than failing over to a refill
                if (CheckMatchAvaliable() && (attempt >= ShuffleTries / 2 || !HasAnyMatch()))
                    return BoardResetKind.Shuffle;
            }

            if (colours == null || colours.Count == 0) return BoardResetKind.Shuffle;
            const int RefillTries = 40;
            for (int attempt = 0; attempt < RefillTries; attempt++)
            {
                foreach (var slot in board)
                {
                    if (slot == null || !slot.IsMovable || slot.phase is not (MatchItem.Phase.normal)) continue;
                    if (MatchBoard.Instance._info.boardInfo[slot.pos.x, slot.pos.y].type is not SlotType.normal) continue;
                    slot.id = colours[Random.Range(0, colours.Count)];
                }
                if (CheckMatchAvaliable() && (attempt >= RefillTries / 2 || !HasAnyMatch())) break;
            }
            foreach (var slot in board)
                if (slot != null) boardItems[slot.pos.x, slot.pos.y]?.Set(slot);
            return BoardResetKind.Refill;
        }

        /// <summary>Is any cell already part of a line of 3 or a 2x2?</summary>
        public bool HasAnyMatch()
        {
            for (int i = 0; i < x; i++)
                for (int j = 0; j < y; j++)
                    if (HasMatchAt(new Vector2Int(i, j))) return true;
            return false;
        }
        public struct SpecialInfo
        {
            public int id;
            public Vector2Int pos;
        }
    }
}