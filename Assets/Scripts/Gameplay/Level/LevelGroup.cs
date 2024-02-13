
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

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
    public Dictionary<int, LevelResult> levelsInfo = new();
    public List<LevelResult> results = new();
    public static string SavePath => Path.Combine(Application.dataPath, "Save", "Levels");
    public static string LevelsSave => Path.Combine(SavePath, $"levels.bin");
    public static string LevelInfoSavePath => Path.Combine(Application.persistentDataPath, "Save", "Levels", "levels_db.bin");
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
        if(StaticShortcuts.GetRandomChance(100 * chance))
        {
            offset = off_s;
        }
        return move + offset;
    }
    public LevelInfo GetLevel()
    {
        LevelInfo level = new();
        level.board = UnityEngine.Random.Range(0, BoardGroup.Instance.boards.Count - 1);
        level.maxMoves = GetRandomMove(MIN_MOVE, MAX_MOVE, MOVE_REDUCTION, MOVE_INCREMENT);
        level.gravity = (LevelInfo.Gravity)new List<int>() { 0, 0, 0, 0, 1, 1, 2, 3 }.Randomize();

        int acceptableTypeCount = new List<int>() {4, 4, 4, 4, 4, 5, 5, 5, 5, 6, 6}.Randomize();
        List<int> acceptableTypes = new();
        while(acceptableTypes.Count < acceptableTypeCount)
        {
            int randNumber = UnityEngine.Random.Range(1, 7);
            if(!acceptableTypes.Contains(randNumber))
            {
                acceptableTypes.Add(randNumber);
            }
        }
        level.acceptableTypes = acceptableTypes;
        level.targetScore = (scoreMultipliers.Randomize() * 1000) + UnityEngine.Random.Range(1, 1000);

        level.targetType = acceptableTypes.Randomise();
        level.targetTypeAmount = UnityEngine.Random.Range(6, 15);

        return level;
    }
    private void Awake()
    {
        if(Application.isEditor)
        {
            Levels = FileHandler.LoadObject<List<LevelInfo>>(LevelsSave, false);
        }
        levelsInfo = DictionarySerializer<int, LevelResult>.LoadFromFile(LevelInfoSavePath);
        results = new();
        for (int i = 0; i < Levels.Count; i++)
        {
            if (!levelsInfo.ContainsKey(i))
            {
                levelsInfo.Add(i, new LevelResult());
            }
            results.Add(levelsInfo[i]);
        }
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
                Levels.ShuffleListInChunks(groupSize / 4, groupSize / 16, true);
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
        DictionarySerializer<int, LevelResult> dic = new(levelsInfo);
        dic.SaveToFile(LevelInfoSavePath);
    }
    [System.Serializable]
    public class LevelResult
    {
        public int maxScore = 0;
        public int lastScore = 0;
    }
}