// Sandbox-only: real-time waits follow the fixed capture clock (unscaled game time) instead of the wall clock.
using UnityEngine;

public sealed class TrailerWaitUnscaled : CustomYieldInstruction
{
    readonly float until;
    public TrailerWaitUnscaled(float seconds) { until = TrailerTime.Unscaled + seconds; }
    public override bool keepWaiting => TrailerTime.Unscaled < until;
}
