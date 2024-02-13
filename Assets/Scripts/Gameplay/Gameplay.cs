using System.Collections.Generic;

using FruitBlast;

using LostOasis;

using UnityEngine;

public class Gameplay : MonoBehaviour
{
    public static Gameplay Instance;
    [SerializeField] public MatchBoard board;
    internal static Dictionary<int, MatchItem> items = new();
    [SerializeField] private List<MatchItem> _allMatchItems = new();
    public ScreenControl mainControl;
    private void Awake()
    {
        Instance = this;
        foreach(var item in _allMatchItems)
        {
            if (!items.ContainsKey(item.itemID))
            {
                items.Add(item.itemID, item);
            }
        }
    }
    public bool isPlaying => board._info.state is not (GameData.GameState.none or GameData.GameState.quit);
    public void OnClickPlay()
    {
        if(!isPlaying)
        {
            board.StartMatchBoard(new GameData(DeepCopyHelper.DeepCopy(LevelGroup.Instance.Levels[LevelSelector.Instance.currentLevel])));
        }
    }
    public void OnGameOver()
    {

    }
}
