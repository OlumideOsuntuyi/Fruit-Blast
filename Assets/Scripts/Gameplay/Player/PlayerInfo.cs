using System.IO;

using UnityEngine;

namespace FruitBlast.Player
{
    [System.Serializable]
    public class PlayerInfo
    {
        public const int HeartGenerationSpeed = 15 * 60;
        public const int MAX_HEARTS = 5;

        private bool generated;
        [SerializeField] private int hearts;
        [SerializeField] private int coins;
        [SerializeField] private int maxScore;
        private string nextHeartTime;
        private string lastLoginTime;

        public string username;
        public int avatar;

        private static string SAVEPATH => Path.Combine(Application.persistentDataPath, "Save", "Player", "local_player.dat");
        public void Update()
        {
            lastLoginTime = System.DateTime.UtcNow.ConvertDatetimeToString();
            if (hearts < MAX_HEARTS)
            {
                if(nextHeartTime.ToDateTime() < System.DateTime.UtcNow)
                {
                    AddHeart();
                }
            }
        }
        void AddHeart()
        {
            if (nextHeartTime.ToDateTime() < System.DateTime.UtcNow)
            {
                hearts = Mathf.Clamp(hearts + 1, 0, MAX_HEARTS);
                if(hearts < MAX_HEARTS)
                {
                    nextHeartTime = nextHeartTime.ToDateTime().AddSeconds(HeartGenerationSpeed).ConvertDatetimeToString();
                }
            }
        }
        public bool UseHeart()
        {
            if(hearts == 0)
            {
                return false;
            }
            if(hearts == MAX_HEARTS)
            {
                nextHeartTime = System.DateTime.UtcNow.AddSeconds(HeartGenerationSpeed).ConvertDatetimeToString();
            }
            hearts = Mathf.Clamp(hearts - 1, 0, MAX_HEARTS);
            return true;
        }
        public int Hearts()
        {
            return Mathf.Clamp(hearts, 0, MAX_HEARTS);
        }
        public int Coins()
        {
            return coins;
        }
        public int MaxScore()
        {
            return maxScore;
        }
        public void WonGame(int score)
        {
            coins += (int)Mathf.LerpUnclamped(3, 8, Mathf.Clamp((score * 1f) / LevelGroup.Instance.Levels[LevelSelector.Instance.currentLevel].targetScore, 0, 2));
            Debug.Log($"set won game - {coins} coins");
            maxScore = Mathf.Max(maxScore, score);
            if(hearts < MAX_HEARTS)
            {
                hearts = Mathf.Clamp(hearts + 1, 0, MAX_HEARTS);
                if (hearts < MAX_HEARTS)
                {
                    //nextHeartTime = System.DateTime.UtcNow.AddSeconds(HeartGenerationSpeed).ConvertDatetimeToString();
                }
            }
        }
        public float TimeTillNextHeart()
        {
            return Worldtime.SubtractDateTimes(System.DateTime.UtcNow, nextHeartTime.ToDateTime());
        }
        void OnLoad()
        {
            if(generated)
            {

            }
            else
            {
                username = MegaUtils.GenerateRandomLetters(10);
                hearts = 5;
                coins = 10;
                generated = true;
            }
        }
        public bool Purchase(int id)
        {
            var item = EconomyManager.Items[id];
            if(coins >= item.price)
            {
                coins -= item.price;
                return true;
            }
            return false;
        }
        public void UseItem(EconomyManager.InventoryItem item)
        {
            if(item.item.value > 0)
            {
                switch(item.id)
                {
                    case 0:
                        {
                            hearts++;
                        }break;
                    default: break;
                }
            }
        }
        public bool CanUse(EconomyManager.InventoryItem item)
        {
            if (item.item.value > 0)
            {
                switch (item.id)
                {
                    case 0:
                        {
                            return hearts < MAX_HEARTS;
                        }
                    default: break;
                }
                return true;
            }
            else
            {
                return false;
            }
        }
        public void Save()
        {
            FileHandler.SaveObject(this, SAVEPATH, false);
        }
        public static PlayerInfo Load()
        {
            var data = FileHandler.LoadObject<PlayerInfo>(SAVEPATH, true);
            data.OnLoad();
            return data;
        }
    }
}