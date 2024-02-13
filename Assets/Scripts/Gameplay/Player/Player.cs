using TMPro;

using UnityEngine;

namespace FruitBlast.Player
{
    public class Player : Singleton<Player>
    {
        [SerializeField] PlayerInfo data;
        public UIElements UI;
        private void Awake()
        {
            data = PlayerInfo.Load();
            InvokeRepeating(nameof(Save), 2, 2);
        }
        void Save()
        {
            data.Save();
        }
        private void Update()
        {
            UI.hearts.text = data.Hearts().ToString();
            UI.coins.text = StaticShortcuts.AddCommasToNumber(data.Coins());
            UI.maxScore.text = StaticShortcuts.AddCommasToNumber(data.MaxScore());
            data.Update();
            //UI.timeTillNextHeart.text = data.Hearts() == PlayerInfo.MAX_HEARTS ? "Full" : $"{StaticShortcuts.ShortenTimeInSeconds(data.TimeTillNextHeart())}";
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
        public bool Purchase(int id)
        {
            return data.Purchase(id);
        }
        public void OnWonGame(int score)
        {
            data.WonGame(score);
        }
        [System.Serializable]
        public class UIElements
        {
            public TMP_Text hearts, coins, maxScore;
            public TMP_Text timeTillNextHeart;
        }
    }
}