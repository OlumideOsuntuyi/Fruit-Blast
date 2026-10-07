using System.Collections.Generic;
using System.Reflection;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;

namespace FruitBlast.EditorTools
{
    /// <summary>
    /// Destroys the runtime-built roots (farm UI, backdrop, loading screen, audio hosts, quality governor, …)
    /// when play mode ends. They are created with <see cref="HideFlags.DontSave"/> so they never end up in the
    /// scene file, but that flag also means the editor keeps them after play mode. Left behind they pile up
    /// across play sessions (stale canvases over the new UI, doubled audio and backdrops), and on the next
    /// domain reload their buttons unregister from uGUI's static <c>Selectable</c> list after it was reset,
    /// which throws <c>IndexOutOfRangeException</c> in <c>Selectable.OnDisable</c>.
    /// <para>
    /// None of the game's scripts create DontSave roots in edit mode, so any such root still carrying one of
    /// them outside play mode is a leftover. Once a play scene unloads, a leftover may no longer report a
    /// valid scene, so the game's own components are what identify it, not the scene it is in.
    /// </para>
    /// </summary>
    [InitializeOnLoad]
    static class PlayModeCleanup
    {
        static readonly Assembly Game = typeof(MatchBoard).Assembly;

        static PlayModeCleanup()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            // leftovers that slipped through before this hook existed, or across a script reload
            EditorApplication.delayCall += () => { if (!EditorApplication.isPlayingOrWillChangePlaymode) Sweep(); };
        }

        static void OnPlayModeChanged(PlayModeStateChange change)
        {
            // while exiting, the runtime objects are still alive in a consistent state: destroy them first
            if (change == PlayModeStateChange.ExitingPlayMode || change == PlayModeStateChange.EnteredEditMode) Sweep();
        }

        static void Sweep()
        {
            // collect first: destroying one root can destroy others it owns
            var leftovers = new List<GameObject>();
            foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
            {
                if (go == null || go.transform.parent != null) continue;
                if ((go.hideFlags & HideFlags.DontSaveInEditor) == 0) continue;
                if (EditorUtility.IsPersistent(go)) continue;                                  // prefab or other asset
                if (go.scene.IsValid() && EditorSceneManager.IsPreviewScene(go.scene)) continue; // editor previews
                if (!HasGameScript(go)) continue;                                              // editor-owned
                leftovers.Add(go);
            }
            foreach (var go in leftovers)
                if (go != null) Object.DestroyImmediate(go);
        }

        static bool HasGameScript(GameObject go)
        {
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb != null && mb.GetType().Assembly == Game) return true;
            return false;
        }
    }
}
