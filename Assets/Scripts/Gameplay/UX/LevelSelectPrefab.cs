using System.Collections;
using System.Collections.Generic;

using FruitBlast;

using TMPro;

using UnityEngine;
using UnityEngine.UI;

public class LevelSelectPrefab : MonoBehaviour
{
    public static List<LevelSelectPrefab> levelItemList = new();
    public Image[] bg, stars;
    public TMP_Text level;
    public Color[] colors;
    public LevelInfo levelInfo;

    public int levelIndex;
    public int star;
    public bool Unlocked => PlayerHistory.IsLevelUnlocked(levelIndex);

    private void Awake()
    {
        levelItemList.Add(this);
    }

    private void OnDestroy()
    {
        levelItemList.Remove(this);
    }

    public void Set(int level)
    {
        this.level.text = (level + 1).ToString();
        levelIndex = level;
        LevelSelector.Instance.levelPrefabState.Set(this);
    }

    public void Open()
    {
        if (Unlocked)
        {
            LevelSelector.Instance.OnSelectLevel(this);
        }
    }
}
