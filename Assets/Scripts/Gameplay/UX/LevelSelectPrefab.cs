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
        levelInfo = LevelGroup.Instance.Levels[level]; 
        var save = LevelGroup.Instance.levelsInfo[level];
        for (int i = 0; i < 3; i++)
        {
            bool star = ((save.maxScore * 1f) / levelInfo.targetScore) >= (i == 0 ? .5f : i == 1 ? .7f : 1f);
            if(star)
            {
                this.star = i + 1;
            }
            stars[i].color = star ? Color.yellow : Color.clear;
        }
    }
    public void Open()
    {
        LevelSelector.Instance.SelectLevel(this);
    }
}
