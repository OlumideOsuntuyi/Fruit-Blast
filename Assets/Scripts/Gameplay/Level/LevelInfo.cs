using System.Collections.Generic;

using UnityEngine;

[System.Serializable]
public class LevelInfo
{
    public int level;
    public int board;
    public BoardInfo boardInfo => BoardGroup.Instance.boards[board];
    public int maxMoves;
    public int maxTime;
    public int targetScore;
    public int targetTypeAmount;
    public int targetType;
    public Gravity gravity = Gravity.down;
    public List<int> acceptableTypes = new();

    public float difficulty;
    public float Difficulty
    {
        get
        {
            difficulty = GetDifficulty();
            return difficulty;
        }
    }
    public const int SCORE_MULTIPLIER = 1000;
    public const int TIME_MULTIPLIER = 30;

    public float GetDifficulty()
    {
        float gravScore = 0;
        float targetScore = 0;
        float moveScore = Mathf.LerpUnclamped(5, 50, 1 - Mathf.InverseLerp(LevelGroup.MIN_MOVE + LevelGroup.MOVE_REDUCTION, LevelGroup.MAX_MOVE + LevelGroup.MOVE_INCREMENT, maxMoves));
        float typeScore = Mathf.Lerp(5, 20, Mathf.InverseLerp(3, 6, acceptableTypes.Count));
        switch (gravity)
        {
            case Gravity.down:
                {
                    gravScore += 10;
                }break;
            case Gravity.up:
                {
                    gravScore += 12;
                }
                break;
            case Gravity.right:
                {
                    gravScore += 14;
                }
                break;
            case Gravity.left:
                {
                    gravScore += 14;
                }
                break;
        }
        float range = Mathf.InverseLerp(LevelGroup.scoreMultipliers[0] * SCORE_MULTIPLIER, LevelGroup.scoreMultipliers[^1] * SCORE_MULTIPLIER, targetScore);
        targetScore = Mathf.LerpUnclamped(5, 40, range);

        float range2 = Mathf.InverseLerp(6, 15, targetTypeAmount);
        targetScore += Mathf.LerpUnclamped(5, 40, range2);

        return (targetScore * 1f) * (moveScore * 1.0f) * (typeScore * 1f) * (boardInfo.difficulty) * (gravScore * 1f);
    }
    public static int CalculateStars(float score, float targetScore)
    {
        float percentage = (score / targetScore) * 100;

        if (percentage >= 100)
        {
            return 3; // 100% or more = 3 stars
        }
        else if (percentage >= 70)
        {
            return 2; // 75% or more = 2 stars
        }
        else if (percentage >= 50)
        {
            return 1; // 60% or more = 1 star
        }
        else
        {
            return 0; // Less than 60% = 0 stars
        }
    }
    public enum Gravity { down, up, left, right }
}

[System.Serializable]
public class TargetInfo
{
    public TargetType type;
    public Sprite icon;
    public List<Sprite> items;
    public bool affectedByGravity;
    public bool popsOnTop;
    public int[] range;
    public int GetRandomAmount()
    {
        return Random.Range(range[0], range[^1]);
    }
    public enum ObjectiveMode { }
}

[System.Serializable]
public class TargetType
{
    public int id;
    public string name;
    public string goalString;
}