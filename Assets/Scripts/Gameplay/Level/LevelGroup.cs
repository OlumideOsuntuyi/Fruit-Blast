
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

using FruitBlast;

using LostOasis;

using UnityEngine;

[System.Serializable]
[ExecuteInEditMode]
public class LevelGroup : Singleton<LevelGroup>
{
    public const int MIN_MOVE = 20;
    public const int MAX_MOVE = 30;

    public const int MOVE_REDUCTION = -10;
    public const int MOVE_INCREMENT = 10;

    public bool getLevels;
    public int levelCount;
    public int groupSize;
    public List<LevelInfo> Levels = new();
    public LevelResults LevelsData = new();
    public static string SavePath => Path.Combine(Application.dataPath, "Save", "Levels");
    public static string LevelsSave => Path.Combine(SavePath, $"levels.bin");
    public static readonly List<int> scoreMultipliers = new List<int>()
    {
        11, 13, 17, 19, 23, 29, 31, 37, 41, 43, 47, 53, 59
    };
    public static float InverseLerpPrime(int number)
    {
        int[] primeList = { 11, 13, 17, 19, 23, 29, 31, 37, 41, 43, 47, 53, 59};
        int closestPrime = ClosestNumber(primeList, number);
        int totalPrimes = primeList.Length;
        int index = System.Array.IndexOf(primeList, closestPrime);

        float t = index / (totalPrimes - 1f);
        return t;
    }

    static int ClosestNumber(int[] array, int number)
    {
        int closest = array[0];
        int minDiff = Mathf.Abs(number - closest);

        foreach (int value in array)
        {
            int diff = Mathf.Abs(number - value);
            if (diff < minDiff)
            {
                closest = value;
                minDiff = diff;
            }
        }

        return closest;
    }
    public async Task<List<LevelInfo>> SetLevels()
    {
        List<LevelInfo> levels = new();

        for (int i = 0; i < groupSize; i++)
        {
            levels.Add(GetLevel());
            if(i % 50 == 0)
            {
                await Task.Delay(50);
            }
        }

        levelCount = levels.Count;
        return levels;
    }
    public int GetRandomMove(int min, int max, int reduction, int increment)
    {
        int move = Random.Range(min, max + 1);
        int offset = 0;

        int off_s = Random.Range(reduction, increment + 1);
        float chance = Mathf.Pow(1.04f - (Mathf.Abs(off_s) / Mathf.Max(Mathf.Abs(reduction), Mathf.Abs(increment))), 2);
        if(MegaUtils.GetRandomChance(100 * chance))
        {
            offset = off_s;
        }
        return move + offset;
    }
    public LevelInfo GetLevel()
    {
        LevelInfo level = new();
        level.board = UnityEngine.Random.Range(0, BoardGroup.Instance.boards.Count - 1);
        (List<int> acceptableCountRatio, List<int> GravityRatio, int targetTypeAmount, int moves) = GetData(BoardGroup.Instance.boards[level.board]);

        level.maxMoves = moves;
        level.gravity = (LevelInfo.Gravity)GravityRatio.Randomize();
        level.acceptableTypes = GetAcceptableTypes(acceptableCountRatio.Randomize());
        level.targetScore = (scoreMultipliers.Randomize() * 1000) + UnityEngine.Random.Range(1, 1000);
        level.targetType = level.acceptableTypes.Randomize();
        level.targetTypeAmount = targetTypeAmount;

        return level;
    }
    List<int> GetAcceptableTypes(int count)
    {
        List<int> acceptableTypes = new();
        while (acceptableTypes.Count < count)
        {
            int randNumber = UnityEngine.Random.Range(1, 7);
            if (!acceptableTypes.Contains(randNumber))
            {
                acceptableTypes.Add(randNumber);
            }
        }
        return acceptableTypes;
    }
    int GetTargetTypeAmount(SlotType heaviest, int moves)
    {
        const int MIN = 6;
        const int MAX = 15;
        const int MAXX = 20;
        float moveRange = Mathf.InverseLerp(MIN_MOVE + MOVE_REDUCTION, MAX_MOVE + MOVE_INCREMENT, moves);
        float max = Mathf.LerpUnclamped(MAX, MAXX, moveRange);
        float amount = UnityEngine.Random.Range(MIN, max);
        float multiplier = 1f;
        switch (heaviest)
        {
            case SlotType.empty:
                {
                    multiplier = Mathf.Lerp(.8f, 1.2f, moveRange);
                }
                break;
            case SlotType.normal:
                {
                    multiplier = Mathf.Lerp(.9f, 1.1f, moveRange);
                }
                break;
            case SlotType.twoBreak:
                {
                    multiplier = Mathf.Lerp(.5f, .7f, moveRange);
                }
                break;
            case SlotType.permanent:
                {
                    multiplier = Mathf.Lerp(.5f, .5f, moveRange);
                }
                break;
            default: break;
        }
        return Mathf.Clamp(Mathf.RoundToInt(amount * multiplier), 4, 25);
    }
    (List<int> acceptableCountRatio, List<int> GravityRatio, int targetTypeAmount, int moves) GetData(BoardInfo board)
    {
        SlotType heaviest = board.Heaviest();
        int moves = GetRandomMove(MIN_MOVE, MAX_MOVE, MOVE_REDUCTION, MOVE_INCREMENT);
        (List<int> acceptableCountRatio, List<int> GravityRatio, int targetTypeAmount, int moves) result = (new(), new(), GetTargetTypeAmount(heaviest, moves), moves);
        switch(heaviest)
        {
            case SlotType.empty:
                {
                    result.acceptableCountRatio = new List<int>() { 4, 4, 4, 4, 4, 5, 5, 5, 5, 6, 6 };
                    result.GravityRatio = new List<int>() { 0, 0, 0, 0, 1, 1, 2, 3 };
                }
                break;
            case SlotType.normal:
                {
                    result.acceptableCountRatio = new List<int>() { 4, 4, 4, 4, 4, 5, 5, 5, 5, 6, 6 };
                    result.GravityRatio = new List<int>() { 0, 0, 0, 0, 1, 1, 2, 3 };
                }
                break;
            case SlotType.twoBreak:
                {
                    result.acceptableCountRatio = new List<int>() { 3, 3, 3, 3, 3, 3, 4, 4, 4, 4, 4, 5 };
                    result.GravityRatio = new List<int>() { 0, 0, 0, 0, 1, 1 };
                }
                break;
            case SlotType.permanent:
                {
                    result.acceptableCountRatio = new List<int>() { 3, 3, 3, 3, 3, 3, 4, 4, 4, 4, 4, 5 };
                    result.GravityRatio = new List<int>() { 0, 0, 0, 0, 1, 1 };
                }
                break;
            default: break;
        }
        
        return result;
    }
    private void Awake()
    {
        if(Application.isEditor)
        {
            Levels = FileHandler.LoadObject<List<LevelInfo>>(LevelsSave, false);
        }
        LevelsData = LevelResults.Load();
        LevelsData.Set(Levels);
    }
    private async void Update()
    {
        if(!Application.isPlaying)
        {
            if(getLevels)
            {
                getLevels = false;
                Levels = await SetLevels();
                Levels.Sort((a, b) =>
                {
                    return a.Difficulty.CompareTo(b.Difficulty);
                });
                Levels.ShuffleListInChunks(groupSize / 8, groupSize / 24, true);
                SaveLevels();
            }
        }
    }
    void SaveLevels()
    {
        FileHandler.SaveObject(Levels, LevelsSave, false);
    }
    public void OnSave()
    {
        LevelsData.Save();
    }
    [System.Serializable]
    public class LevelResult
    {
        public int level;
        public int maxScore = 0;
        public int lastScore = 0;
        public bool Unlocked()
        {
            if(level == 0)
            {
                return true;
            }else if(maxScore > 0)
            {
                return true;
            }
            else
            {
                return Instance.LevelsData[level - 1].maxScore > 0;
            }
        }
    }
    [System.Serializable]
    public class LevelResults
    {
        public int currentLevel;
        private List<LevelResult> results = new();
        static string LevelInfoSavePath => Path.Combine(Application.persistentDataPath, "Save", "Levels", "levels_db.bin");
        public LevelResult this[int level]
        {
            get
            {
                return DeepCopyHelper.DeepCopy(results[level]);
            }
        }
        void Clear(int count)
        {
            for (int i = 0; i < count; i++)
            {
                results.Add(new LevelResult()
                {
                    level = i,
                    lastScore = 0,
                    maxScore = 0
                });
            }
            Save();
        }
        public void OnWon()
        {
            int level = LevelSelector.Instance.currentLevel;
            var result = results[level];
            int score = MatchBoard.Instance._info.CurrentScore;
            result.lastScore = score;
            result.maxScore = Mathf.Max(score, result.maxScore);
            Save();
        }
        public void Set(List<LevelInfo> levels)
        {
            if(results.Count == 0)
            {
                Clear(levels.Count);
            }else if(results.Count < levels.Count)
            {
                for (int level = results.Count; level < levels.Count; level++)
                {
                    results.Add(new LevelResult()
                    {
                        level = level,
                        lastScore = 0,
                        maxScore = 0
                    });
                }
            }else if(results.Count > levels.Count)
            {
                for (int level = results.Count - 1; level >= levels.Count; level--)
                {
                    results.RemoveAt(level);
                }
            }

        }
        public void Save()
        {
            FileHandler.SaveObject(this, LevelInfoSavePath, true);
        }
        public static LevelResults Load()
        {
            return FileHandler.LoadObject<LevelResults>(LevelInfoSavePath, true);
        }
    }
}