using TMPro;

using UnityEngine;
using UnityEngine.UI;

namespace FruitBlast.UI
{
    /// <summary>
    /// In-game HUD: score, moves, objective progress and stars. Driven entirely by
    /// <see cref="GameEvents"/> — this replaces the HUD logic that used to live inside
    /// <c>MatchBoard.UIElements</c>. Uses plain Image/TMP refs so it has no hard dependency
    /// on project-specific ProgressBar/Stars widgets (swap them in if preferred).
    /// </summary>
    public class GameHudPanel : MonoBehaviour
    {
        [Header("Text")]
        [SerializeField] private TMP_Text scoreText;
        [SerializeField] private TMP_Text movesText;
        [SerializeField] private TMP_Text objectiveText;

        [Header("Objective")]
        [SerializeField] private Image progressFill;   // set .fillAmount 0..1
        [SerializeField] private Image targetIcon;     // shown in Pieces mode

        [Header("Stars")]
        [SerializeField] private Image[] stars;
        [SerializeField] private Color starOn = Color.yellow;
        [SerializeField] private Color starOff = Color.clear;

        void OnEnable()
        {
            GameEvents.LevelStarted += OnLevelStarted;
            GameEvents.Tick += Refresh;
        }

        void OnDisable()
        {
            GameEvents.LevelStarted -= OnLevelStarted;
            GameEvents.Tick -= Refresh;
        }

        void OnLevelStarted(GameData game)
        {
            BindTargetIcon(game);
            Refresh(game);
        }

        void BindTargetIcon(GameData game)
        {
            if (targetIcon == null) return;

            if (game.data.mode == GameMode.Pieces &&
                Gameplay.items.TryGetValue(game.data.targetType, out var item))
            {
                var details = item.GetDetails(MatchItem.Phase.target);
                targetIcon.sprite = details != null ? details.icon : null;
                targetIcon.enabled = targetIcon.sprite != null;
            }
            else
            {
                targetIcon.enabled = false;
            }
        }

        void Refresh(GameData game)
        {
            if (scoreText) scoreText.text = game.CurrentScore.ToString("N0");
            if (movesText) movesText.text = game.MovesLeft.ToString();
            if (objectiveText) objectiveText.text = game.ObjectiveText();
            if (progressFill) progressFill.fillAmount = game.ObjectiveProgress();

            if (stars != null && stars.Length > 0)
            {
                int earned = LevelInfo.CalculateStars(game.CurrentScore, game.data.targetScore);
                for (int i = 0; i < stars.Length; i++)
                    if (stars[i]) stars[i].color = earned >= i + 1 ? starOn : starOff;
            }
        }
    }
}