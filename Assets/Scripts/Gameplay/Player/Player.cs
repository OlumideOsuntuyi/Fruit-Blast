using TMPro;

using UnityEngine;

namespace FruitBlast.Player
{
    public class Player : Singleton<Player>
    {
        [SerializeField] PlayerInfo data;
        public UIElements UI;
        private void Start()
        {
            data = PlayerInfo.Load();
            InvokeRepeating(nameof(Save), 2, 2);
        }
        public void Save()
        {
            data.Save();
        }
        private void Update()
        {
            UI.hearts.text = data.Hearts().ToString();
            UI.coins.text = MegaUtils.AddCommasToNumber(data.Coins());
            UI.maxScore.text = MegaUtils.AddCommasToNumber(data.MaxScore());
            data.Update();
        }
        public bool CanStartGame()
        {
            return data.UseHeart();
        }
        public int Hearts()
        {
            return data.Hearts();
        }
        public int Coins()
        {
            return data.Coins();
        }
        /// <summary>Seconds until the next life regenerates (only meaningful below the maximum).</summary>
        public float TimeTillNextHeart()
        {
            return data != null ? data.TimeTillNextHeart() : 0f;
        }
        public bool HasLoaded => data != null;
        public bool Purchase(int id)
        {
            return data.Purchase(id);
        }
        public void OnWonGame(int score)
        {
            data.WonGame(score);
        }
        public bool CanUseItem(EconomyManager.InventoryItem item)
        {
            return data.CanUse(item);
        }
        public void UseItem(EconomyManager.InventoryItem item)
        {
            data.UseItem(item);
        }
        [System.Serializable]
        public class UIElements
        {
            public TMP_Text hearts, coins, maxScore;
            public TMP_Text timeTillNextHeart;
        }
    }
}