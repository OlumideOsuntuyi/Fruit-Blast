using System.Collections;
using System.Collections.Generic;

using TMPro;

using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(10)]
public class LevelSelector : Singleton<LevelSelector>
{
    public int currentLevel;
    public int perPage = 45;
    public int page = 0;
    public int maxPages => (LevelGroup.Instance.levelCount / perPage) + 1;
    public UIElements UI;
    private void Start()
    {
        OnOpen();
    }
    public void OnOpen()
    {
        StaticShortcuts.ClearChildren(UI.content);
        var levels = LevelGroup.Instance.levelCount;
        int startIndex = 0;// (page * perPage);
        for (int level = startIndex; level < LevelGroup.Instance.levelCount; level++)
        {
            var clone = Instantiate(UI.prefab, UI.content);
            clone.Set(level);
        }
        UI.selector.SetActive(false);
    }
    public void ChangePage(int dir)
    {
        page = Mathf.Clamp(page + dir, 0, maxPages);
        if(UI.content.childCount > 0)
        {
            OnOpen();
        }
    }
    public void OnClose()
    {
        StaticShortcuts.ClearChildren(UI.content);
        UI.selector.SetActive(false);
    }
    public LevelSelectPrefab GetLevelPrefab(int level)
    {
        return LevelSelectPrefab.levels.Find(l => l.levelIndex == level);
    }
    public void SelectLevel(LevelSelectPrefab level)
    {
        currentLevel = level.levelIndex;
        var levelInfo = LevelGroup.Instance.Levels[currentLevel];
        var result = LevelGroup.Instance.levelsInfo[currentLevel];
        UI.match_amount.text = $"X{levelInfo.targetTypeAmount}";
        for (int star = 0; star < 3; star++)
        {
            bool awarded = ((result.maxScore * 1f) / levelInfo.targetScore) >= (star == 0 ? .5f : star == 1 ? .7f : 1f);
            UI.stars[star].color = awarded ? Color.yellow : Color.clear;
        }
        UI.targetType.sprite = Gameplay.items[levelInfo.targetType].phases.Find(p => p.phase == MatchItem.Phase.target).icon;
        UI.level.text = $"LEVEL {StaticShortcuts.AddCommasToNumber(currentLevel + 1)}";
        UI.selector.SetActive(true);
        UI.playButton.enabled = FruitBlast.Player.Player.Instance.Hearts() > 0;
    }
    [System.Serializable]
    public class UIElements
    {
        public GameObject selector;
        public Transform content;
        public TMP_Text[] pages;
        public LevelSelectPrefab prefab;


        public Image targetType;
        public TMP_Text hearts;
        public TMP_Text level;
        public TMP_Text match_amount;
        public Image[] stars;

        public Button playButton;
    }
}
