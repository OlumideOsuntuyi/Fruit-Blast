using System.IO;

using UnityEngine;

namespace FruitBlast
{
    /// <summary>
    /// Player History class - Containing entry point for accessing player level gameplay data
    /// </summary>
    [System.Serializable]
    public static class PlayerHistory
    {
        private static PlayerHistoryMetadata _playerHistoryData;
        private static bool playerHistoryDataLoaded;

        public static int CurrentLevel
        {
            get
            {
                TryLoadPlayerHistoryData();
                return _playerHistoryData.currentLevel;
            }
        }

        /// <summary>The highest level index the player may play (every level below it has been beaten).</summary>
        public static int MaxLevel
        {
            get
            {
                TryLoadPlayerHistoryData();
                return _playerHistoryData.maxLevel;
            }
        }

        private static string GetLevelPath(int level)
        {
            return Path.Combine(Application.persistentDataPath, "local", "history", "levels", $"level_{level}_data.bin");
        }

        private static string GetMetaDataPath()
        {
            return Path.Combine(Application.persistentDataPath, "local", "history", "levels", $"level_metadata.bin");
        }

        private static void UpdateLevelData(LevelResult data)
        {
            string path = GetLevelPath(data.level);
            FileHandler.SaveObject(data, path);
            FileHandler.SaveObject(_playerHistoryData, GetMetaDataPath());
        }

        private static void TryLoadPlayerHistoryData()
        {
            if (playerHistoryDataLoaded) return;

            string path = Path.Combine(Application.persistentDataPath, "local", "history", "levels", $"level_metadata.bin");
            _playerHistoryData = FileHandler.LoadObject<PlayerHistoryMetadata>(path);
            playerHistoryDataLoaded = true;
        }

        public static bool HasLevel(int level)
        {
            return File.Exists(GetLevelPath(level));
        }

        public static bool IsLevelUnlocked(int level)
        {
            TryLoadPlayerHistoryData();
            return level == 0 || (_playerHistoryData.maxLevel >= level);
        }

        public static LevelResult GetLevelResult(int level)
        {
            var path = GetLevelPath(level);
            return FileHandler.LoadObject<LevelResult>(path);
        }

        /// <summary>
        /// Submit result upon finishing level
        /// </summary>
        /// <param name="result"></param>
        public static void SubmitLevelResult(GameOverResult result)
        {
            // turn this to data struct - instead of raw score
            var data = GetLevelResult(result.level);

            // update data
            data.level = result.level; // incase of new level
            data.maxScore = Mathf.Max(data.maxScore, result.score);
            data.lastScore = result.score;

            // update level
            _playerHistoryData = new()
            {
                currentLevel = result.level + 1,
                maxLevel = Mathf.Max(_playerHistoryData.maxLevel, result.level + 1)
            };

            // save
            UpdateLevelData(data);
        }

        /// <summary>
        /// clear player level data
        /// </summary>
        public static void Reset()
        {
            string path = Path.Combine(Application.persistentDataPath, "local", "history", "levels");
            if (!Directory.Exists(path)) return;

            Directory.Delete(path, true);
            playerHistoryDataLoaded = false;
        }

        [System.Serializable]
        private struct PlayerHistoryMetadata
        {
            public int currentLevel;
            public int maxLevel;
        }
    }

    [System.Serializable]
    public struct LevelResult
    {
        public int level;
        public int maxScore;
        public int lastScore;
        public bool Unlocked()
        {
            // level 1 is always playable, 
            // if a level has been played, it has obviusly been unlocked
            // else check if previous level was played
            return (level == 0 || maxScore > 0) || PlayerHistory.IsLevelUnlocked(level - 1);
        }
    }

    [System.Serializable]
    public struct GameOverResult
    {
        public int level;
        public int score;
    }
}
