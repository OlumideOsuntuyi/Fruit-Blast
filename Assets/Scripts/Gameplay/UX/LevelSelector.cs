using System.Collections;
using System.Collections.Generic;

using FruitBlast;
using FruitBlast.Effects;

using LostOasis;

using TMPro;

using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(10)]
public class LevelSelector : Singleton<LevelSelector>
{
    public int currentLevel;
    public UIElements UI;
    public LevelPrefabState levelPrefabState;
    private void Start()
    {
        OnOpen();
    }

    /// <summary>
    /// On Menu Entered
    /// </summary>
    public void OnOpen()
    {
        MegaUtils.ClearChildren(UI.content);
        var levels = LevelGroup.Instance.levelCount;
        int startIndex = 0;// (page * perPage);
        for (int level = startIndex; level < LevelGroup.Instance.levelCount; level++)
        {
            var clone = Instantiate(UI.prefab, UI.content);
            clone.Set(level);
        }

        // return menu control to first page
        ScreenManager.Set("Menu", 0);
    }

    public void OnClose()
    {
        MegaUtils.ClearChildren(UI.content);
    }

    public LevelSelectPrefab GetLevelPrefab(int level)
    {
        return LevelSelectPrefab.levelItemList.Find(l => l.levelIndex == level);
    }

    /// <summary>
    /// Entry point to select level
    /// Level List Item Calls this
    /// </summary>
    /// <param name="level"></param>
    public void OnSelectLevel(LevelSelectPrefab level)
    {
        currentLevel = level.levelIndex;

        // retrieve level info
        var levelInfo = LevelGroup.Instance.Levels[currentLevel];
        var result = PlayerHistory.GetLevelResult(currentLevel);

        UI.match_amount.text = $"X{levelInfo.targetTypeAmount}"; 
        int starCount = LevelInfo.CalculateStars(result.maxScore, levelInfo.targetScore);

        // due to coroutine-active incompatibility
        ThreadsManager.QueueFutureAction(() =>
        {
            UI.stars.Set(starCount);
        }, .2f);

        UI.targetType.sprite = Gameplay.items[levelInfo.targetType].phases.Find(p => p.phase == MatchItem.Phase.target).icon;
        UI.level.text = $"LEVEL {MegaUtils.AddCommasToNumber(currentLevel + 1)}";
        UI.playButton.enabled = FruitBlast.Player.Player.Instance.Hearts() > 0;

        // switch screen
        ScreenManager.Set("Menu", "Level Entry");
    }

    public void Scroll()
    {
        Invoke(nameof(ScrollInvoke), .1f);
    }

    public void ScrollInvoke()
    {
        UI.scroller.value = Mathf.Lerp(0, 1, (currentLevel - 1f) / LevelGroup.Instance.Levels.Count);
    }

    [System.Serializable]
    public class UIElements
    {
        public Transform content;
        public TMP_Text[] pages;
        public LevelSelectPrefab prefab;
        public Scrollbar scroller;

        public Image targetType;
        public TMP_Text level;
        public TMP_Text match_amount;
        public Stars stars;
        public Button playButton;
    }

    [System.Serializable]
    public class LevelPrefabState
    {
        public Color lockedColor, unlockedColor, ultimateColor;
        public Sprite locked, unlocked, ultimate;
        public List<StarState> stars = new();
        public void Set(LevelSelectPrefab levelItem)
        {
            var result = PlayerHistory.GetLevelResult(levelItem.levelIndex);


            int starCount = LevelInfo.CalculateStars(result.maxScore, LevelGroup.Instance.Levels[levelItem.levelIndex].targetScore);
            levelItem.level.color = levelItem.Unlocked ? starCount == 0 ? ultimateColor : unlockedColor : lockedColor;
            levelItem.bg[0].sprite = levelItem.Unlocked ? starCount == 0 ? ultimate : unlocked : locked;
            stars[starCount].Set(levelItem.stars);
        }

        [System.Serializable]
        public class StarState
        {
            public List<Star> stars = new();
            public void Set(Graphic[] stars)
            {
                for (int i = 0; i < 3; i++)
                {
                    stars[i].gameObject.SetActive(this.stars[i].enabled);
                    stars[i].transform.localPosition = this.stars[i].position;
                    stars[i].transform.localEulerAngles = this.stars[i].rotation;
                    stars[i].transform.localScale = this.stars[i].scale;
                }
            }
            [System.Serializable]
            public class Star
            {
                public Vector3 position = Vector3.zero;
                public Vector3 rotation = Vector3.zero;
                public Vector3 scale = Vector3.one;
                public bool enabled = true;
            }
        }
    }
}
