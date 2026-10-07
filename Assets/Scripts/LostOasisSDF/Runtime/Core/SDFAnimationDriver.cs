using System.Collections.Generic;
using UnityEngine;

namespace LostOasis.SDF
{
    /// <summary>
    /// Ticks the two things that genuinely need a frame callback:
    ///
    ///  1. Graphics that are *mid transition* between their idle and active
    ///     animation channels.
    ///  2. Canvas shader-channel fixes that were requested from inside the canvas
    ///     rebuild loop and had to be deferred to a safe moment.
    ///
    /// Idle animation itself never appears here: it is evaluated entirely in the
    /// shader from the global clock, so an idle screen full of animated widgets
    /// costs no CPU at all. The driver GameObject is only created when there is
    /// actually something in one of the two queues.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class SDFAnimationDriver : MonoBehaviour
    {
        static SDFAnimationDriver s_Instance;

        static readonly List<SDFGraphic> s_Blending   = new List<SDFGraphic>(16);
        static readonly List<SDFGraphic> s_CanvasFix  = new List<SDFGraphic>(4);

        // -------------------------------------------------------------------
        internal static void Register(SDFGraphic g)
        {
            if (g == null || s_Blending.Contains(g)) return;
            s_Blending.Add(g);
            EnsureInstance();
        }

        internal static void Unregister(SDFGraphic g)
        {
            int i = s_Blending.IndexOf(g);
            if (i >= 0) s_Blending.RemoveAt(i);

            i = s_CanvasFix.IndexOf(g);
            if (i >= 0) s_CanvasFix.RemoveAt(i);
        }

        /// <summary>
        /// Queued when EnsureCanvasChannels is called from inside the canvas
        /// rebuild loop. Writing Canvas.additionalShaderChannels there would
        /// re-dirty every graphic on the canvas mid-rebuild, which is exactly the
        /// "Trying to add ... while we are already inside a graphic rebuild loop"
        /// error - so the write is pushed to the next safe point instead.
        /// </summary>
        internal static void RequestCanvasFix(SDFGraphic g)
        {
            if (g == null || s_CanvasFix.Contains(g)) return;
            s_CanvasFix.Add(g);

            if (Application.isPlaying)
            {
                EnsureInstance();
                return;
            }

#if UNITY_EDITOR
            // Edit mode has no driver instance; the editor loop is the safe point.
            UnityEditor.EditorApplication.delayCall -= FlushCanvasFixes;
            UnityEditor.EditorApplication.delayCall += FlushCanvasFixes;
#endif
        }

        static void FlushCanvasFixes()
        {
            for (int i = s_CanvasFix.Count - 1; i >= 0; i--)
            {
                var g = s_CanvasFix[i];
                s_CanvasFix.RemoveAt(i);
                if (g == null) continue;
                g.EnsureCanvasChannels();
                g.SetAllDirty();
            }
        }

        static void EnsureInstance()
        {
            if (s_Instance != null) return;
            if (!Application.isPlaying) return;

            var go = new GameObject("~LostOasisSDFAnimationDriver")
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            s_Instance = go.AddComponent<SDFAnimationDriver>();
            DontDestroyOnLoad(go);
        }

        // -------------------------------------------------------------------
        void LateUpdate()
        {
            // LateUpdate runs outside the canvas rebuild loop, so both of these
            // are safe places to dirty graphics.
            if (s_CanvasFix.Count > 0) FlushCanvasFixes();

            float dt = Time.unscaledDeltaTime;

            for (int i = s_Blending.Count - 1; i >= 0; i--)
            {
                var g = s_Blending[i];
                if (g == null) { s_Blending.RemoveAt(i); continue; }

                if (!g.TickActiveBlend(dt))
                    s_Blending.RemoveAt(i);
            }
        }
    }
}
