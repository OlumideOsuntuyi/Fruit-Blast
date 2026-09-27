#if UNITY_EDITOR
using System.Collections;

using UnityEngine;

namespace FruitBlast
{
    /// <summary>
    /// Board Creator "Playtest" (editor only): the window stores a level index and enters play mode;
    /// this starts that level as soon as the menu, the level list and the loading screen are ready.
    /// </summary>
    public static class PlaytestHook
    {
        public const string Key = "FruitBlast.Playtest";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            int level = UnityEditor.EditorPrefs.GetInt(Key, -1);
            if (level < 0) return;
            UnityEditor.EditorPrefs.DeleteKey(Key);
            var go = new GameObject("Playtest") { hideFlags = HideFlags.HideAndDontSave };
            Object.DontDestroyOnLoad(go);
            go.AddComponent<Runner>().level = level;
        }

        sealed class Runner : MonoBehaviour
        {
            public int level;

            IEnumerator Start()
            {
                for (float t = 0f; t < 20f; t += Time.unscaledDeltaTime)
                {
                    var group = FindAnyObjectByType<LevelGroup>();
                    var selector = FindAnyObjectByType<LevelSelector>();
                    var gameplay = FindAnyObjectByType<Gameplay>();
                    var loading = LostOasis.LoadingScreen.Current;
                    bool ready = group != null && selector != null && gameplay != null
                                 && group.Levels != null && group.Levels.Count > level
                                 && (loading == null || !loading.IsOpen) && t > 0.5f;
                    if (ready)
                    {
                        selector.currentLevel = level;
                        gameplay.OnClickPlay();
                        Debug.Log($"[Playtest] Level {level + 1}");
                        break;
                    }
                    yield return null;
                }
                Destroy(gameObject);
            }
        }
    }
}
#endif
