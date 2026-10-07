using UnityEngine;

/// <summary>
/// Board timing on Unity's own clock. <c>Task.Delay</c> runs on wall-clock time: it ignored
/// <see cref="Time.timeScale"/>, kept counting while the app was paused or a frame hitched,
/// and drifted from animations driven by <see cref="Time.deltaTime"/>. These waits resume on the
/// main thread at the start of a frame, in scaled game time.
/// </summary>
public static class GameClock
{
    /// <summary>Waits <paramref name="milliseconds"/> of scaled game time.</summary>
    public static Awaitable Delay(int milliseconds) =>
        milliseconds <= 0 ? Awaitable.NextFrameAsync() : Awaitable.WaitForSecondsAsync(milliseconds / 1000f);

    /// <summary>Waits until the next frame.</summary>
    public static Awaitable NextFrame() => Awaitable.NextFrameAsync();
}
