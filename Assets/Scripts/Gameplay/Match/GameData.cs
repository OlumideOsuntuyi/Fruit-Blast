using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SocialPlatforms.Impl;

namespace FruitBlast
{
    [System.Serializable]
    public class GameData
    {
        [SerializeField] private int moves = 30;
        [SerializeField] private LevelInfo levelData = new();
        [SerializeField] private int _curr_score = 0;
        public GameState state = GameState.none;

        private float startTime, endTime;
        public Vector2Int size => new Vector2Int(levelData.boardInfo.x, levelData.boardInfo.y);
        public int CurrentScore
        {
            get
            {
                return _curr_score;
            }
        }
        public int MovesLeft
        {
            get
            {
                return moves;
            }
        }
        public int TargetScore
        {
            get
            {
                return data.targetScore;
            }
        }
        public int TimeSpent
        {
            get
            {
                return Mathf.RoundToInt(Time.time - startTime);
            }
        }
        public float TimeLeft
        {
            get
            {
                return (endTime > startTime) ? endTime - startTime : 9999999;
            }
        }
        public LevelInfo data => levelData;

        private Dictionary<int, float> PoppedAmount = new Dictionary<int, float>();

        public GameData(LevelInfo levelData)
        {
            this.levelData = levelData;
            moves = levelData.maxMoves;
            startTime = Time.time;
            endTime = startTime + levelData.maxTime;
            PoppedAmount = new();
            state = GameState.begin;
        }
        public void OnPop(Slot pop, int combo)
        {
            if(moves < data.maxMoves)
            {
                int id = pop.item.itemID;
                if(pop.phase is MatchItem.Phase.target)
                {
                    if (!PoppedAmount.ContainsKey(id))
                    {
                        PoppedAmount.Add(id, 0);
                    }
                    PoppedAmount[id] += 1;
                    _curr_score += Mathf.RoundToInt(pop.details.reward * Mathf.Pow(combo, 2.5f));
                }
                _curr_score += Mathf.RoundToInt(pop.details.reward * Mathf.Pow(combo, 1.5f));
            }
        }
        public void UseMove()
        {
            moves -= 1;
        }

        public float GetScoreProgress()
        {
            return CurrentScore / data.targetScore;
        }
        public int Popped()
        {
            float amount = 0;
            _ = PoppedAmount.TryGetValue(data.targetType, out amount);
            return (int)amount;
        }
        public enum GameState { none, begin, beginning, running, paused, target_failed, target_reached, using_last_moves, quit };
    }
}