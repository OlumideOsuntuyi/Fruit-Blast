using System.Collections;
using System.Collections.Generic;

using TMPro;

using UnityEngine;
using UnityEngine.UI;

public class LevelSelectPrefab : MonoBehaviour
{
    public static List<LevelSelectPrefab> levels = new();
    public Image[] bg, stars;
    public TMP_Text level;
    public Color[] colors;
    public LevelInfo levelInfo;
    public int levelIndex { get; private set; }
    public bool Unlocked => LevelGroup.Instance.LevelsData[levelIndex].Unlocked();
    public int star;

    private void Awake()
    {
        levels.Add(this);
    }

    private void OnDestroy()
    {
        levels.Remove(this);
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
