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
        public void Start()
        {
            boardItems = new CellSlotItem[x, y];
            for (int i = 0; i < x; i++)
            {
                for (int j = 0; j < y; j++)
                {
                    var type = MatchBoard.Instance._info.boardInfo[i, j].Type;
                    if (!boardItems[i, j])
                    {
                        var pos = new Vector2Int(i, j);
                        Insert(type, pos);
                        MakeAt(pos);
                    }
                }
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
            while (changeCount < amount)
            {
                foreach(var slot in board)
                {
                    var pos = slot.pos;
                    if (changeCount < amount)
                    {
                        if (slot.id > 0)
                        {
                            bool can = slot.phase is MatchItem.Phase.normal;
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
                                    await Task.Delay(250);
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
                await Task.Delay(15);
            }
            return changeCount;
        }
        bool Chance(float percentage)
        {
            percentage *= 100;
            return Random.Range(0, 10000) <= percentage;
        }
        public void Insert(SlotType type, Vector2Int position)
        {
            int id = ids[type].Randomise();
            MatchItem.Phase phase = MatchItem.Phase.normal;
            if(type == SlotType.normal)
            {
                id = MatchBoard.Instance._info.data.acceptableTypes.Randomise();
                phase = MatchItem.Phase.normal;
            }else if(type == SlotType.twoBreak)
            {
                phase = MatchItem.Phase.breakable_3;
            }
            board[position.x, position.y] = new Slot(id, phase, position);
        }
        public List<Vector2Int> Check()
        {
            List<Vector2Int> result = new();
            result.AddRange(MatchBoard.Instance.queuedPops);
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
                            AddSpecial(new Vector2Int(x, y + 1), MatchItem.Phase.bomb);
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
                if (a_.id <= 0 || b_.id <= 0)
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

        public void MakeAt(Vector2Int pos)
        {
            int i = pos.x;
            int j = pos.y;
            boardItems[i, j] = UnityEngine.Object.Instantiate(MatchBoard.Instance.UI.prefab, MatchBoard.Instance.UI.content);
            boardItems[i, j].transform.localPosition = MatchBoard.Instance.GetPosition(new(i, j));
            boardItems[i, j].Set(board[i, j]);
            boardItems[i, j].Move();
        }
        public bool CheckMatchAvaliable()
        {
            var board = Clone();
            return board.IsMatchAvaliable();
        }
        
        bool IsMatchAvaliable()
        {
            foreach(var slot in board)
            {
                if(slot.id > 0 && slot.phase is not (MatchItem.Phase.locked or MatchItem.Phase.colorbomb))
                {
                    foreach (var adj in adjacent)
                    {
                        var endPos = adj + slot.pos;
                        bool adjFound = false;
                        if (IsInBoard(endPos))
                        {
                            var target = Get(endPos);
                            if (target.id != slot.id && target.id > 0 && target.phase is not (MatchItem.Phase.locked or MatchItem.Phase.colorbomb))
                            {
                                foreach (var adj_ in adjacent)
                                {
                                    var endPosAdj = endPos + adj;
                                    if(IsInBoard(endPosAdj) && Get(endPosAdj).id == slot.id)
                                    {
                                        adjFound = true;
                                        break;
                                    }
                                }
                                if(adjFound)
                                {
                                    Swap(slot.pos, endPos);
                                    if (Check().Count > 0)
                                    {
                                        return true;
                                    }
                                    else
                                    {
                                        Swap(slot.pos, endPos);
                                    }
                                }
                            }
                        }
                    }
                }
            }
            return false;
        }
        public void Shuffle()
        {
            var clone = Clone();
            List<Vector2Int>[] positions = {new(), new() };
            foreach(var slot in board)
            {
                if(slot.id > 0 && MatchBoard.Instance._info.boardInfo[slot.pos.x, slot.pos.y].type is SlotType.normal)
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
        public struct SpecialInfo
        {
            public int id;
            public Vector2Int pos;
        }
    }
}