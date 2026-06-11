using UnityEngine;

namespace FruitBlast.UI
{
    /// <summary>
    /// Loading overlay shown while a level builds and hidden once it starts running.
    /// Call <see cref="Show"/> when kicking off a level; it hides itself on
    /// <see cref="GameEvents.LevelStarted"/>.
    /// </summary>
    public class GameLoadingPanel : MonoBehaviour
    {
        [SerializeField] private GameObject root;

        void OnEnable() => GameEvents.LevelStarted += OnLevelStarted;
        void OnDisable() => GameEvents.LevelStarted -= OnLevelStarted;

        /// <summary>Shows the loading overlay (call before starting/resuming a level).</summary>
        public void Show()
        {
            if (root) root.SetActive(true);
        }

        void OnLevelStarted(GameData _) => Hide();

        void Hide()
        {
            if (root) root.SetActive(false);
        }
    }
}