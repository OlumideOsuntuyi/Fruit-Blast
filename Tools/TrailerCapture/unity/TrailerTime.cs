// Sandbox-only: an unscaled clock that advances exactly one capture step per frame, so UI that runs
// on unscaled time stays frame-locked with the 60 fps capture however long a frame takes to render.
using UnityEngine;

public static class TrailerTime
{
    public static bool On;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Arm()
    {
#if UNITY_EDITOR
        On = UnityEditor.SessionState.GetBool("TrailerRunner.Active", false);
#endif
    }

    public static float Unscaled => On ? Time.frameCount / 60f : Time.unscaledTime;
    public static double UnscaledAsDouble => On ? Time.frameCount / 60.0 : Time.unscaledTimeAsDouble;
    public static float UnscaledDelta => On ? 1f / 60f : Time.unscaledDeltaTime;
}
