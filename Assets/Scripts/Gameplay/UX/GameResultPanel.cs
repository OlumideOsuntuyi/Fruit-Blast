using System.Collections;

using FruitBlast.Effects;

using TMPro;

using UnityEngine;
using UnityEngine.UI;

namespace FruitBlast.UI
{
    /// <summary>
    /// Win/lose result panel. Shows itself on <see cref="GameEvents.GameOver"/> and animates a
    /// score count-up with star reveal. Also handles the "resumed a timed game" case, which is
    /// routed here directly (timed games can't be resumed mid-play).
    /// </summary>
    public class GameResultPanel : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private GameObject winParent;
        [SerializeField] private GameObject loseParent;
        [SerializeField] private TMP_Text finalScoreText;

        [Header("Stars")]
        [SerializeField] private Stars stars;
        [SerializeField] private Color starOn = Color.yellow;
        [SerializeField] private Color starOff = Color.clear;

        [Header("Animation")]
        [SerializeField] private float countUpSeconds = 1f;

        Coroutine countUp;

        void OnEnable() => GameEvents.GameOver += Show;
        void OnDisable() => GameEvents.GameOver -= Show;

        /// <summary>Displays the result panel for a finished (or non-resumable) game.</summary>
        public void Show(GameOverInfo info)
        {
            if (root) root.SetActive(true);
            if (winParent) winParent.SetActive(info.won);
            if (loseParent) loseParent.SetActive(!info.won);

            if (countUp != null) StopCoroutine(countUp);
            countUp = StartCoroutine(CountUp(info));
        }

        /// <summary>Hook to a Close/Continue button.</summary>
        public void Close()
        {
            if (countUp != null) StopCoroutine(countUp);
            if (root) root.SetActive(false);
        }

        IEnumerator CountUp(GameOverInfo info)
        {
            float time = 0f;
            float length = Mathf.Max(0.01f, countUpSeconds);
            stars.Set(info.stars);

            while (time < length)
            {
                time += Time.unscaledDeltaTime;
                float shown = Mathf.Lerp(0, info.score, time / length);
                if (finalScoreText) finalScoreText.text = Mathf.RoundToInt(shown).ToString("N0");
                yield return null;
            }

            if (finalScoreText) finalScoreText.text = info.score.ToString("N0");
            countUp = null;
        }
    }
}