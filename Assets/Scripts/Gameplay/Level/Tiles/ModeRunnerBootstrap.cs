using UnityEngine;
using UnityEngine.SceneManagement;

namespace FruitBlast
{
    /// <summary>
    /// Freedom (and Liquid) levels are driven by a <see cref="LevelModeRunner"/>, which is meant to sit
    /// in the gameplay scene. When a scene with a board has none, one is added at runtime so those
    /// levels still start their mode systems. Nothing is written to the scene.
    /// </summary>
    static class ModeRunnerBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Ensure();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Ensure();

        // Find* calls skip DontSave objects, so the runner we made is remembered here.
        static LevelModeRunner created;

        static void Ensure()
        {
            if (created != null) return;
            // the board can sit on an inactive screen until a level opens
            if (Object.FindAnyObjectByType<MatchBoard>(FindObjectsInactive.Include) == null) return;
            if (Object.FindAnyObjectByType<LevelModeRunner>(FindObjectsInactive.Include) != null) return;
            var go = new GameObject("Level Mode Runner (runtime)") { hideFlags = HideFlags.DontSave };
            created = go.AddComponent<LevelModeRunner>();
        }
    }
}
